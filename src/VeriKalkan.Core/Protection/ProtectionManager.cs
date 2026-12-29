using System.Runtime.InteropServices;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Firewall;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.Protection;

/// <summary>
/// Tasarruf Modu'nu açar, kapatır ve çökme sonrası düzeltir.
///
/// Açarken: ağ türü ayarlarını kaydeder → izin kurallarını ekler → Windows'un diğer giden
/// izin kurallarını geçici olarak kapatır → giden trafiği varsayılan olarak engeller.
/// Kapatırken: tam tersini yapar ve kaydedilen her şeyi geri yükler.
/// Her adımdan önce durum diske yazılır.
/// </summary>
public sealed class ProtectionManager
{
    private const string StateFile = "protection";
    private const int AccessDeniedHResult = unchecked((int)0x80070005);

    private readonly IFirewallService _fw;
    private readonly JsonStore _store;
    private readonly AllowListStore _allowList;
    private readonly RuleBuilder _rules;
    private readonly IConnectionResetter? _connections;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ProtectionState _state;

    public ProtectionManager(
        IFirewallService firewall,
        JsonStore store,
        AllowListStore allowList,
        RuleBuilder rules,
        IConnectionResetter? connections = null)
    {
        _fw = firewall;
        _store = store;
        _allowList = allowList;
        _rules = rules;
        _connections = connections;
        _state = store.TryLoad<ProtectionState>(StateFile) ?? new ProtectionState();
    }

    /// <summary>Durum değişince (açıldı, kapandı, düzeltildi) tetiklenir.</summary>
    public event EventHandler? Changed;

    public bool IsOn => _state.Phase == ProtectionPhase.On;

    public bool IsFake => _fw.IsFake;

    public Task EnableAsync() => RunAsync(() =>
    {
        EnableCore();
        ResetConnections();
    });

    public Task DisableAsync() => RunAsync(DisableCore);

    /// <summary>
    /// Kuralları listelerle eşitler. Mod açıksa izinleri ve sistemi de denetler (yeni eklenen
    /// Windows kuralları dahil); kapalıysa yalnızca "her zaman engelle" kurallarını eşitler.
    /// </summary>
    public Task SyncAsync() => RunAsync(() =>
    {
        if (IsOn)
            SyncCore();
        else
            SyncOurRules(includeAllow: false);
        ResetConnections();
    });

    public Task<RecoveryResult> RecoverAsync() => RunAsync(RecoverCore);

    /// <summary>Modu kapatır, kalıntıları ve kalıcı engelleri temizler, listeleri siler.</summary>
    public Task ResetAsync() => RunAsync(() =>
    {
        DisableCore();
        _allowList.Reset();
        SyncOurRules(includeAllow: false);
    });

    // ---- Çekirdek işlemler (yalnızca _gate altında çağrılır) ----

    internal void EnableCore()
    {
        if (_state.Phase == ProtectionPhase.On)
        {
            SyncCore();
            return;
        }
        if (_state.Phase != ProtectionPhase.Off)
            DisableCore();

        if (!_fw.CanModifyLocalPolicy)
            throw new ProtectionException(ProtectionError.ManagedByPolicy, "Yerel güvenlik duvarı ayarları grup ilkesiyle yönetiliyor.");

        _state = new ProtectionState
        {
            Phase = ProtectionPhase.Enabling,
            Profiles = FirewallConstants.Profiles.Select(p => new ProfileSnapshot
            {
                Profile = p,
                FirewallEnabled = _fw.GetFirewallEnabled(p),
                OutboundBlocked = _fw.GetOutboundBlocked(p),
            }).ToList(),
        };
        Save();

        try
        {
            SyncOurRules(includeAllow: true);
            DisableForeignRules();
            foreach (var s in _state.Profiles)
            {
                if (!s.FirewallEnabled)
                    _fw.SetFirewallEnabled(s.Profile, true);
                _fw.SetOutboundBlocked(s.Profile, true);
            }

            if (FirewallConstants.Profiles.Any(p => !_fw.GetFirewallEnabled(p)))
                throw new ProtectionException(ProtectionError.FirewallUnavailable, "Windows Güvenlik Duvarı etkinleştirilemedi.");

            _state.Phase = ProtectionPhase.On;
            Save();
        }
        catch
        {
            try
            {
                DisableCore();
            }
            catch
            {
                // Geri alma da başarısız olursa durum "Disabling" kalır; bir sonraki açılışta tekrar denenir.
            }
            throw;
        }
    }

    internal void DisableCore()
    {
        var hadOurRules = _fw.GetRules().Any(RuleBuilder.IsOurAllow);
        if (_state.Phase == ProtectionPhase.Off && !hadOurRules)
        {
            _store.Delete(StateFile);
            return;
        }

        _state.Phase = ProtectionPhase.Disabling;
        Save();

        Exception? first = null;
        void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                first ??= ex;
            }
        }

        if (_state.Profiles.Count > 0)
        {
            foreach (var s in _state.Profiles)
            {
                Try(() => _fw.SetOutboundBlocked(s.Profile, s.OutboundBlocked));
                if (!s.FirewallEnabled)
                    Try(() => _fw.SetFirewallEnabled(s.Profile, false));
            }
        }
        else
        {
            // Kayıt yok ama kalıntı kural var: Windows'un varsayılanına (giden trafik serbest) dön.
            foreach (var p in FirewallConstants.Profiles)
                Try(() => _fw.SetOutboundBlocked(p, false));
        }

        Try(() => _fw.SetRulesEnabled(_state.DisabledRules, true));
        // İzin kurallarını siler; "her zaman engelle" kuralları yerinde kalır.
        Try(() => SyncOurRules(includeAllow: false));

        if (first is not null)
        {
            Save();
            throw first;
        }

        _state = new ProtectionState();
        _store.Delete(StateFile);
    }

    internal RecoveryResult RecoverCore()
    {
        switch (_state.Phase)
        {
            case ProtectionPhase.Off:
                if (!_fw.GetRules().Any(RuleBuilder.IsOurAllow))
                {
                    SyncOurRules(includeAllow: false);
                    return RecoveryResult.Nothing;
                }
                DisableCore();
                return RecoveryResult.RestoredOff;

            case ProtectionPhase.Enabling:
            case ProtectionPhase.Disabling:
                DisableCore();
                return RecoveryResult.RestoredOff;

            default:
                return SyncCore() > 0 ? RecoveryResult.ResyncedOn : RecoveryResult.Nothing;
        }
    }

    /// <summary>Mod açıkken her şeyin yerinde olduğundan emin olur. Yapılan değişiklik sayısını döner.</summary>
    internal int SyncCore()
    {
        // Kuralların okunması pahalıdır (yüzlerce COM nesnesi): tek okuma iki adımda da kullanılır.
        var rules = _fw.GetRules();
        var changes = SyncOurRules(includeAllow: true, rules) + DisableForeignRules(rules);
        foreach (var p in FirewallConstants.Profiles)
        {
            if (!_fw.GetFirewallEnabled(p))
            {
                _fw.SetFirewallEnabled(p, true);
                changes++;
            }
            if (!_fw.GetOutboundBlocked(p))
            {
                _fw.SetOutboundBlocked(p, true);
                changes++;
            }
        }
        return changes;
    }

    private int SyncOurRules(bool includeAllow, IReadOnlyList<FirewallRule>? rules = null)
    {
        var desired = _rules.BuildBlocks(_allowList.Blocked)
            .Concat(includeAllow ? _rules.Build(_allowList.Allowed) : [])
            .ToList();
        var desiredNames = desired.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
        var current = (rules ?? _fw.GetRules()).Where(RuleBuilder.IsOurs).ToList();
        var changes = 0;

        // Artık istenmeyen ya da iki kez eklenmiş kuralları sil.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in current)
        {
            if (!desiredNames.Contains(rule.Name) || !seen.Add(rule.Name))
            {
                _fw.RemoveRule(rule.Name);
                changes++;
            }
        }

        foreach (var rule in desired.Where(r => !seen.Contains(r.Name)))
        {
            _fw.AddRule(rule);
            changes++;
        }
        return changes;
    }

    private int DisableForeignRules(IReadOnlyList<FirewallRule>? rules = null)
    {
        var toDisable = (rules ?? _fw.GetRules())
            .Where(IsForeignOutboundAllow)
            .GroupBy(RuleFingerprint.Of)
            .ToDictionary(g => g.Key, g => g.Count());
        if (toDisable.Count == 0)
            return 0;

        // Önce kaydet, sonra kapat: arada çökerse neyin kapatıldığı bilinsin.
        foreach (var (key, count) in toDisable)
            _state.DisabledRules[key] = _state.DisabledRules.GetValueOrDefault(key) + count;
        Save();

        return _fw.SetRulesEnabled(toDisable, false);
    }

    internal static bool IsForeignOutboundAllow(FirewallRule r) =>
        r.Enabled
        && r.Direction == RuleDirection.Outbound
        && r.Action == RuleAction.Allow
        && !RuleBuilder.IsOurs(r)
        && !string.Equals(r.Grouping, FirewallConstants.CoreNetworkingGroup, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// İzinsiz (mod açıkken) ya da her zaman engelli (mod kapalıyken) uygulamaların açık
    /// bağlantılarını keser. Güvenlik duvarı yalnızca yeni bağlantıları engellediği için gerekir.
    /// En iyi çaba: hata modu etkilemez.
    /// </summary>
    private void ResetConnections()
    {
        if (_connections is null || (!IsOn && _allowList.Blocked.Count == 0))
            return;
        try
        {
            _connections.Reset(new ConnectionPolicy(IsOn, _allowList.Allowed, _allowList.Blocked));
        }
        catch (Exception)
        {
        }
    }

    private void Save()
    {
        _state.ChangedAt = DateTime.Now;
        _store.Save(StateFile, _state);
    }

    // ---- Eşzamanlılık ve hata çevirisi ----

    private Task RunAsync(Action work) => RunAsync(() =>
    {
        work();
        return true;
    });

    private async Task<T> RunAsync<T>(Func<T> work)
    {
        await _gate.WaitAsync();
        var wasOn = IsOn;
        try
        {
            return await Task.Run(() =>
            {
                try
                {
                    return work();
                }
                catch (UnauthorizedAccessException ex)
                {
                    throw new ProtectionException(ProtectionError.AccessDenied, "Yönetici yetkisi gerekiyor.", ex);
                }
                catch (COMException ex) when (ex.HResult == AccessDeniedHResult)
                {
                    throw new ProtectionException(ProtectionError.AccessDenied, "Yönetici yetkisi gerekiyor.", ex);
                }
                catch (Exception ex) when (ex is not ProtectionException)
                {
                    throw new ProtectionException(ProtectionError.Unknown, ex.Message, ex);
                }
            });
        }
        finally
        {
            var changed = IsOn != wasOn;
            _gate.Release();
            // Düzenli denetimler durumu değiştirmez; arayüz boşuna yenilenmesin.
            if (changed)
                Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}

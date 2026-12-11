using VeriKalkan.Core.Firewall;

namespace VeriKalkan.Core.Protection;

public enum ProtectionPhase
{
    Off,
    Enabling,
    On,
    Disabling,
}

/// <summary>Tasarruf Modu açılmadan önceki ağ türü ayarı.</summary>
public sealed class ProfileSnapshot
{
    public FirewallProfile Profile { get; set; }
    public bool FirewallEnabled { get; set; }
    public bool OutboundBlocked { get; set; }
}

/// <summary>
/// protection.json: Tasarruf Modu'nun durumu ve geri dönmek için gereken her şey.
/// Her adımdan önce diske yazılır; uygulama çökse bile bir sonraki açılışta düzeltilebilir.
/// </summary>
public sealed class ProtectionState
{
    public ProtectionPhase Phase { get; set; } = ProtectionPhase.Off;

    public List<ProfileSnapshot> Profiles { get; set; } = [];

    /// <summary>Geçici olarak kapatılan Windows kuralları: parmak izi → adet.</summary>
    public Dictionary<string, int> DisabledRules { get; set; } = [];

    public DateTime ChangedAt { get; set; }
}

public enum ProtectionError
{
    /// <summary>Ağ ayarlarını kurum (grup ilkesi) yönetiyor.</summary>
    ManagedByPolicy,

    /// <summary>Yönetici yetkisi yok.</summary>
    AccessDenied,

    /// <summary>Başka bir güvenlik programı Windows Güvenlik Duvarı'nı devre dışı tutuyor.</summary>
    FirewallUnavailable,

    Unknown,
}

public sealed class ProtectionException(ProtectionError error, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public ProtectionError Error { get; } = error;
}

public enum RecoveryResult
{
    /// <summary>Her şey yolundaydı.</summary>
    Nothing,

    /// <summary>Yarım kalmış bir işlem tamamlanıp her şey eski haline döndürüldü.</summary>
    RestoredOff,

    /// <summary>Mod açıktı; eksik ya da bozulmuş ayarlar düzeltildi.</summary>
    ResyncedOn,
}

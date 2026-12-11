namespace VeriKalkan.Core.Firewall;

/// <summary>Windows Güvenlik Duvarı ağ türleri (NET_FW_PROFILE_TYPE2).</summary>
[Flags]
public enum FirewallProfile
{
    Domain = 1,
    Private = 2,
    Public = 4,
}

public enum RuleDirection
{
    Inbound = 1,
    Outbound = 2,
}

public enum RuleAction
{
    Block = 0,
    Allow = 1,
}

public static class FirewallConstants
{
    public const int AllProfiles = 0x7FFFFFFF;
    public const int ProtocolAny = 256;
    public const int ProtocolTcp = 6;
    public const int ProtocolUdp = 17;

    /// <summary>Windows'un "Temel Ağ İletişimi" (Core Networking) kural grubu. Bu kurallara dokunulmaz.</summary>
    public const string CoreNetworkingGroup = "@FirewallAPI.dll,-25000";

    public static readonly FirewallProfile[] Profiles = [FirewallProfile.Domain, FirewallProfile.Private, FirewallProfile.Public];
}

/// <summary>Bir güvenlik duvarı kuralının uygulama için önemli alanları.</summary>
public sealed record FirewallRule
{
    public required string Name { get; init; }
    public string? Description { get; init; }
    public string? ApplicationName { get; init; }
    public string? ServiceName { get; init; }

    /// <summary>Store uygulamaları için paket SID'i (LocalAppPackageId).</summary>
    public string? PackageSid { get; init; }

    public string? Grouping { get; init; }
    public int Protocol { get; init; } = FirewallConstants.ProtocolAny;
    public string? LocalPorts { get; init; }
    public string? RemotePorts { get; init; }
    public string? RemoteAddresses { get; init; }
    public RuleDirection Direction { get; init; } = RuleDirection.Outbound;
    public RuleAction Action { get; init; } = RuleAction.Allow;
    public bool Enabled { get; init; } = true;
    public int Profiles { get; init; } = FirewallConstants.AllProfiles;
}

/// <summary>
/// Kural adları benzersiz olmadığı için kuralı tanımak üzere kullanılan parmak izi.
/// Kapatılan kuralları daha sonra doğru şekilde geri açmak için kullanılır.
/// </summary>
public static class RuleFingerprint
{
    public static string Of(FirewallRule r) => string.Join('|',
        N(r.Name), N(r.ApplicationName), N(r.ServiceName), N(r.PackageSid), N(r.Grouping),
        r.Protocol, N(r.LocalPorts), N(r.RemotePorts), N(r.RemoteAddresses), r.Profiles,
        (int)r.Direction, (int)r.Action);

    private static string N(string? s) => (s ?? string.Empty).Trim().ToLowerInvariant();
}

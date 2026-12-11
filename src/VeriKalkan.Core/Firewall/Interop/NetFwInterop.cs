using System.Runtime.InteropServices;

namespace VeriKalkan.Core.Firewall.Interop;

// Windows Güvenlik Duvarı COM arayüzleri (netfw.h / FirewallAPI.dll).
// Sıra önemlidir: üyeler vtable sırasıyla tanımlanır. Türetilmiş arayüzlerde
// .NET COM birlikte çalışması kalıtımı desteklemediği için taban üyeler tekrar yazılır.

[ComImport]
[Guid("98325047-C671-4174-8D81-DEFCD3F03186")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetFwPolicy2
{
    int CurrentProfileTypes { get; }

    [return: MarshalAs(UnmanagedType.VariantBool)]
    bool get_FirewallEnabled(int profileType);

    void set_FirewallEnabled(int profileType, [MarshalAs(UnmanagedType.VariantBool)] bool enabled);

    object get_ExcludedInterfaces(int profileType);

    void set_ExcludedInterfaces(int profileType, object interfaces);

    [return: MarshalAs(UnmanagedType.VariantBool)]
    bool get_BlockAllInboundTraffic(int profileType);

    void set_BlockAllInboundTraffic(int profileType, [MarshalAs(UnmanagedType.VariantBool)] bool block);

    [return: MarshalAs(UnmanagedType.VariantBool)]
    bool get_NotificationsDisabled(int profileType);

    void set_NotificationsDisabled(int profileType, [MarshalAs(UnmanagedType.VariantBool)] bool disabled);

    [return: MarshalAs(UnmanagedType.VariantBool)]
    bool get_UnicastResponsesToMulticastBroadcastDisabled(int profileType);

    void set_UnicastResponsesToMulticastBroadcastDisabled(int profileType, [MarshalAs(UnmanagedType.VariantBool)] bool disabled);

    INetFwRules Rules { get; }

    [return: MarshalAs(UnmanagedType.IUnknown)]
    object get_ServiceRestriction();

    void EnableRuleGroup(int profileTypesBitmask, [MarshalAs(UnmanagedType.BStr)] string group, [MarshalAs(UnmanagedType.VariantBool)] bool enable);

    [return: MarshalAs(UnmanagedType.VariantBool)]
    bool IsRuleGroupEnabled(int profileTypesBitmask, [MarshalAs(UnmanagedType.BStr)] string group);

    void RestoreLocalFirewallDefaults();

    int get_DefaultInboundAction(int profileType);

    void set_DefaultInboundAction(int profileType, int action);

    int get_DefaultOutboundAction(int profileType);

    void set_DefaultOutboundAction(int profileType, int action);

    [return: MarshalAs(UnmanagedType.VariantBool)]
    bool get_IsRuleGroupCurrentlyEnabled([MarshalAs(UnmanagedType.BStr)] string group);

    /// <summary>0: değiştirilebilir, 1: grup ilkesi geçersiz kılıyor, 2: gelen trafik engelli.</summary>
    int LocalPolicyModifyState { get; }
}

[ComImport]
[Guid("9C4C6277-5027-441E-AFAE-CA1F542DA009")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetFwRules
{
    int Count { get; }

    void Add([MarshalAs(UnmanagedType.Interface)] INetFwRule3 rule);

    void Remove([MarshalAs(UnmanagedType.BStr)] string name);

    [return: MarshalAs(UnmanagedType.Interface)]
    INetFwRule3 Item([MarshalAs(UnmanagedType.BStr)] string name);

    [return: MarshalAs(UnmanagedType.IUnknown)]
    object get__NewEnum();
}

[ComImport]
[Guid("B21563FF-D696-4222-AB46-4E89B73AB34A")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetFwRule3
{
    // INetFwRule
    string Name { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string Description { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string ApplicationName { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string ServiceName { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    int Protocol { get; set; }
    string LocalPorts { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string RemotePorts { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string LocalAddresses { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string RemoteAddresses { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string IcmpTypesAndCodes { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    int Direction { get; set; }
    object Interfaces { get; set; }
    string InterfaceTypes { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    bool Enabled { [return: MarshalAs(UnmanagedType.VariantBool)] get; [param: MarshalAs(UnmanagedType.VariantBool)] set; }
    string Grouping { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    int Profiles { get; set; }
    bool EdgeTraversal { [return: MarshalAs(UnmanagedType.VariantBool)] get; [param: MarshalAs(UnmanagedType.VariantBool)] set; }
    int Action { get; set; }

    // INetFwRule2
    int EdgeTraversalOptions { get; set; }

    // INetFwRule3
    string LocalAppPackageId { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string LocalUserOwner { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string LocalUserAuthorizedList { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string RemoteUserAuthorizedList { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    string RemoteMachineAuthorizedList { [return: MarshalAs(UnmanagedType.BStr)] get; [param: MarshalAs(UnmanagedType.BStr)] set; }
    int SecureFlags { get; set; }
}

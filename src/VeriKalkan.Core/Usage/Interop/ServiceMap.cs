using System.Runtime.InteropServices;

namespace VeriKalkan.Core.Usage.Interop;

/// <summary>Hangi svchost sürecinde hangi Windows hizmetlerinin çalıştığını bulur.</summary>
internal static class ServiceMap
{
    private const uint ScManagerEnumerateService = 0x0004;
    private const int ScEnumProcessInfo = 0;
    private const uint ServiceWin32 = 0x30;
    private const uint ServiceActive = 0x1;
    private const int ErrorMoreData = 234;

    public static Dictionary<int, List<string>> Snapshot()
    {
        var result = new Dictionary<int, List<string>>();
        var scm = OpenSCManagerW(null, null, ScManagerEnumerateService);
        if (scm == IntPtr.Zero)
            return result;
        try
        {
            uint resume = 0;
            var buffer = IntPtr.Zero;
            uint size = 0;
            while (true)
            {
                var ok = EnumServicesStatusExW(scm, ScEnumProcessInfo, ServiceWin32, ServiceActive, buffer, size,
                    out var needed, out var count, ref resume, null);
                var error = Marshal.GetLastWin32Error();
                if (ok || error == ErrorMoreData)
                {
                    var itemSize = Marshal.SizeOf<EnumServiceStatusProcess>();
                    for (var i = 0; i < count; i++)
                    {
                        var item = Marshal.PtrToStructure<EnumServiceStatusProcess>(buffer + i * itemSize);
                        var name = Marshal.PtrToStringUni(item.ServiceName);
                        if (name is null || item.Status.ProcessId == 0)
                            continue;
                        if (!result.TryGetValue((int)item.Status.ProcessId, out var list))
                            result[(int)item.Status.ProcessId] = list = [];
                        list.Add(name);
                    }
                }

                if (ok)
                    break;
                if (error != ErrorMoreData)
                    break;
                if (needed > size)
                {
                    if (buffer != IntPtr.Zero)
                        Marshal.FreeHGlobal(buffer);
                    size = needed;
                    buffer = Marshal.AllocHGlobal((int)size);
                }
            }
            if (buffer != IntPtr.Zero)
                Marshal.FreeHGlobal(buffer);
        }
        finally
        {
            CloseServiceHandle(scm);
        }
        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatusProcess
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
        public uint ProcessId;
        public uint ServiceFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EnumServiceStatusProcess
    {
        public IntPtr ServiceName;
        public IntPtr DisplayName;
        public ServiceStatusProcess Status;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManagerW(string? machine, string? database, uint access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumServicesStatusExW(IntPtr scm, int infoLevel, uint serviceType, uint serviceState,
        IntPtr services, uint bufferSize, out uint bytesNeeded, out uint servicesReturned, ref uint resumeHandle, string? groupName);

    [DllImport("advapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr handle);
}

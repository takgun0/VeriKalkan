using System.Runtime.InteropServices;
using Windows.Management.Deployment;

namespace VeriKalkan.Core.Apps;

public sealed record PackageLocation(string FamilyName, string? InstallPath, string? Sid);

public interface IPackageLocator
{
    PackageLocation? Find(string familyName);
}

/// <summary>Store paketinin kurulum klasörünü ve güvenlik duvarının tanıdığı paket SID'ini bulur.</summary>
public sealed class PackageLocator : IPackageLocator
{
    public PackageLocation? Find(string familyName)
    {
        string? path = null;
        try
        {
            var package = new PackageManager().FindPackagesForUser(string.Empty, familyName).FirstOrDefault();
            path = package?.InstalledLocation?.Path;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or ArgumentException)
        {
        }

        return new PackageLocation(familyName, path, SidFor(familyName));
    }

    /// <summary>Paket ailesi adından AppContainer SID'i ("S-1-15-2-...").</summary>
    public static string? SidFor(string familyName)
    {
        if (DeriveAppContainerSidFromAppContainerName(familyName, out var sid) != 0 || sid == IntPtr.Zero)
            return null;
        try
        {
            if (!ConvertSidToStringSidW(sid, out var str))
                return null;
            try
            {
                return Marshal.PtrToStringUni(str);
            }
            finally
            {
                LocalFree(str);
            }
        }
        finally
        {
            FreeSid(sid);
        }
    }

    [DllImport("userenv.dll", CharSet = CharSet.Unicode)]
    private static extern int DeriveAppContainerSidFromAppContainerName(string appContainerName, out IntPtr sid);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertSidToStringSidW(IntPtr sid, out IntPtr stringSid);

    [DllImport("advapi32.dll")]
    private static extern IntPtr FreeSid(IntPtr sid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr mem);
}

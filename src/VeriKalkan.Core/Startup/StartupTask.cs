using System.Diagnostics;
using System.Security;
using System.Security.Principal;

namespace VeriKalkan.Core.Startup;

/// <summary>"Windows ile başlat" ayarı.</summary>
public interface IStartupTask
{
    bool IsEnabled();

    void Enable(string exePath);

    void Disable();
}

/// <summary>
/// Yönetici isteyen uygulamalar Run kayıt anahtarından açılamaz; bu yüzden Görev Zamanlayıcı'da
/// "oturum açıldığında, en yüksek yetkiyle" çalışan bir görev kullanılır.
/// </summary>
public sealed class ScheduledStartupTask(string taskName = ScheduledStartupTask.DefaultName) : IStartupTask
{
    public const string DefaultName = "VeriKalkan";

    /// <summary>Uygulama bu argümanla açılırsa pencere gösterilmez, tepside bekler.</summary>
    public const string TrayArgument = "--tepside";

    public bool IsEnabled() => Run("/Query", "/TN", taskName) == 0;

    public void Enable(string exePath)
    {
        var xml = BuildXml(exePath, WindowsIdentity.GetCurrent().Name);
        var file = Path.Combine(Path.GetTempPath(), $"VeriKalkan-gorev-{Guid.NewGuid():N}.xml");
        try
        {
            // Görev Zamanlayıcı XML'i UTF-16 bekler.
            File.WriteAllText(file, xml, System.Text.Encoding.Unicode);
            if (Run("/Create", "/F", "/TN", taskName, "/XML", file) != 0)
                throw new InvalidOperationException("Başlangıç görevi oluşturulamadı.");
        }
        finally
        {
            File.Delete(file);
        }
    }

    public void Disable()
    {
        if (IsEnabled())
            Run("/Delete", "/F", "/TN", taskName);
    }

    internal static string BuildXml(string exePath, string user) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo>
            <Description>VeriKalkan oturum açılınca tepside başlar.</Description>
          </RegistrationInfo>
          <Triggers>
            <LogonTrigger>
              <Enabled>true</Enabled>
              <UserId>{SecurityElement.Escape(user)}</UserId>
            </LogonTrigger>
          </Triggers>
          <Principals>
            <Principal id="Author">
              <UserId>{SecurityElement.Escape(user)}</UserId>
              <LogonType>InteractiveToken</LogonType>
              <RunLevel>HighestAvailable</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
            <Priority>5</Priority>
          </Settings>
          <Actions Context="Author">
            <Exec>
              <Command>"{SecurityElement.Escape(exePath)}"</Command>
              <Arguments>{TrayArgument}</Arguments>
            </Exec>
          </Actions>
        </Task>
        """;

    private static int Run(params string[] args)
    {
        var psi = new ProcessStartInfo("schtasks.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args)
            psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode;
    }
}

/// <summary>Deneme modu: Görev Zamanlayıcı'ya dokunmaz.</summary>
public sealed class FakeStartupTask : IStartupTask
{
    public bool Enabled { get; private set; }

    public string? ExePath { get; private set; }

    public bool IsEnabled() => Enabled;

    public void Enable(string exePath)
    {
        Enabled = true;
        ExePath = exePath;
    }

    public void Disable() => Enabled = false;
}

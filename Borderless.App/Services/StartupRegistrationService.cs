using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace Borderless.App.Services;

/// <summary>
/// Registers / unregisters a logon Task Scheduler entry so Borderless can start elevated
/// (HKCU Run cannot elevate at startup when the app requests highestAvailable).
/// </summary>
public sealed class StartupRegistrationService
{
    private const string TaskName = "Borderless";
    private const string LegacyRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string LegacyRunValueName = "Borderless";

    public void Apply(bool enabled)
    {
        // Old Run-key entries never elevate at logon; clear them either way.
        RemoveLegacyRunRegistration();

        if (enabled)
        {
            RegisterLogonTask();
        }
        else
        {
            UnregisterLogonTask();
        }
    }

    /// <summary>
    /// Deletes the legacy HKCU Run value used before Task Scheduler startup.
    /// Safe to call repeatedly.
    /// </summary>
    public void RemoveLegacyRunRegistration()
    {
        using var key = Registry.CurrentUser.OpenSubKey(LegacyRunKeyPath, writable: true);
        if (key?.GetValue(LegacyRunValueName) is not null)
        {
            key.DeleteValue(LegacyRunValueName, throwOnMissingValue: false);
        }
    }

    // schtasks.exe + task XML instead of the TaskScheduler package: its COM wrappers cannot run under NativeAOT.
    private static void RegisterLogonTask()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            return;
        }

        var user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
        var xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Starts Borderless at user logon with the highest available privileges.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{user}</UserId>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{user}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <StartWhenAvailable>true</StartWhenAvailable>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{SecurityElement.Escape(exe)}</Command>
                </Exec>
              </Actions>
            </Task>
            """;

        var path = Path.Combine(Path.GetTempPath(), $"borderless-task-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(path, xml, Encoding.Unicode); // schtasks /XML wants UTF-16
            var (code, output) = RunSchtasks("/Create", "/TN", TaskName, "/XML", path, "/F");
            if (code != 0)
            {
                throw new InvalidOperationException($"schtasks /Create failed ({code}): {output}");
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void UnregisterLogonTask()
    {
        // Exit code 1 = task does not exist, which is the goal anyway.
        _ = RunSchtasks("/Delete", "/TN", TaskName, "/F");
    }

    private static (int Code, string Output) RunSchtasks(params string[] args)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("schtasks.exe did not start");
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output.Trim());
    }
}

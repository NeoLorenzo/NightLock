using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace NightLock;

/// <summary>
/// Turns NightLock on by copying the exe to %LOCALAPPDATA%\NightLock and registering one
/// scheduled task for the current user. It runs "NightLock.exe --run" at the warning time,
/// at logon and on every unlock; the program itself decides whether to do anything.
/// </summary>
static class TaskInstaller
{
    public const string TaskName = "NightLock";
    public static string InstalledExe => Path.Combine(Config.Dir, "NightLock.exe");

    public static bool IsOn() => Schtasks($"/query /tn \"{TaskName}\"").Code == 0;

    public static void TurnOn(Config c)
    {
        Directory.CreateDirectory(Config.Dir);
        // Copy the app's files (just the exe for a single-file build; exe + dlls otherwise).
        var sourceDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\');
        if (!string.Equals(sourceDir, Path.GetFullPath(Config.Dir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                if (Path.GetFileName(file).Equals("config.json", StringComparison.OrdinalIgnoreCase)) continue;
                var dest = Path.Combine(Config.Dir, Path.GetFileName(file));
                try { File.Copy(file, dest, overwrite: true); }
                catch (IOException) when (File.Exists(dest)) { /* the installed copy is running right now; keep it */ }
            }
        }

        var xmlPath = Path.Combine(Path.GetTempPath(), "nightlock-task.xml");
        File.WriteAllText(xmlPath, TaskXml(c, InstalledExe, WindowsIdentity.GetCurrent().Name), Encoding.Unicode);
        try
        {
            var (code, output) = Schtasks($"/create /tn \"{TaskName}\" /xml \"{xmlPath}\" /f");
            if (code != 0) throw new InvalidOperationException(output.Trim());
        }
        finally { File.Delete(xmlPath); }

        CreateStartMenuShortcut();
    }

    public static void TurnOff()
    {
        var (code, output) = Schtasks($"/delete /tn \"{TaskName}\" /f");
        if (code != 0 && IsOn()) throw new InvalidOperationException(output.Trim());
        File.Delete(StartMenuShortcut);
    }

    /// <summary>Start menu entry, so Windows search finds NightLock.</summary>
    public static string StartMenuShortcut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "NightLock.lnk");

    static void CreateStartMenuShortcut()
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic link = shell.CreateShortcut(StartMenuShortcut);
            link.TargetPath = InstalledExe;
            link.WorkingDirectory = Config.Dir;
            link.Description = "NightLock settings";
            link.Save();
        }
        finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
    }

    internal static string TaskXml(Config c, string exe, string user)
    {
        var warnAt = Schedule.WarningStart(c).ToString("HH:mm:ss");
        var u = SecurityElement.Escape(user);
        var limitMinutes = c.WarningMinutes + c.GraceMinutes + 60;
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>NightLock: warns before your sleep hours and locks this PC during them.</Description>
              </RegistrationInfo>
              <Triggers>
                <CalendarTrigger>
                  <StartBoundary>2026-01-01T{warnAt}</StartBoundary>
                  <Enabled>true</Enabled>
                  <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
                </CalendarTrigger>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{u}</UserId>
                </LogonTrigger>
                <SessionStateChangeTrigger>
                  <Enabled>true</Enabled>
                  <StateChange>SessionUnlock</StateChange>
                  <UserId>{u}</UserId>
                </SessionStateChangeTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{u}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>LeastPrivilege</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <StartWhenAvailable>true</StartWhenAvailable>
                <ExecutionTimeLimit>PT{limitMinutes}M</ExecutionTimeLimit>
                <Enabled>true</Enabled>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{SecurityElement.Escape(exe)}</Command>
                  <Arguments>--run</Arguments>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    static (int Code, string Output) Schtasks(string args)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args)
        {
            RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
        };
        using var p = Process.Start(psi)!;
        var output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, output);
    }
}

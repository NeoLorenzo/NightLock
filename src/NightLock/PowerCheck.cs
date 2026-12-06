using System.Runtime.InteropServices;

namespace NightLock;

/// <summary>
/// Reads the active power plan's sleep and hibernate timers. Locking leaves every program
/// running; sleeping or hibernating pauses them all, so overnight jobs stop.
/// </summary>
static class PowerCheck
{
    static readonly Guid SubSleep = new("238C9FA8-0AAD-41ED-83F4-97BE242C8F20");
    static readonly Guid StandbyIdle = new("29F6C1DB-86DA-48C5-9FDB-F2B67B1F44DA");
    static readonly Guid HibernateIdle = new("9D7815A6-7EE4-497E-8888-515A05F02364");

    /// <summary>One line per timer that will put the PC to sleep; empty when nothing will.</summary>
    public static List<string> SleepTimers()
    {
        var found = new List<string>();
        if (PowerGetActiveScheme(IntPtr.Zero, out var schemePtr) != 0) return found;
        try
        {
            var scheme = Marshal.PtrToStructure<Guid>(schemePtr);
            var hasBattery = !SystemInformation.PowerStatus.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery);
            Check(scheme, StandbyIdle, "Sleep", found, hasBattery);
            Check(scheme, HibernateIdle, "Hibernate", found, hasBattery);
        }
        finally { LocalFree(schemePtr); }
        return found;
    }

    static void Check(Guid scheme, Guid setting, string name, List<string> found, bool hasBattery)
    {
        var sub = SubSleep;
        if (PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out var ac) == 0 && ac > 0)
            found.Add($"{name} after {Describe(ac)} when plugged in");
        if (hasBattery && PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out var dc) == 0 && dc > 0)
            found.Add($"{name} after {Describe(dc)} on battery");
    }

    static string Describe(uint seconds) => seconds switch
    {
        < 60 => $"{seconds} seconds",
        < 3600 => seconds / 60 == 1 ? "1 minute" : $"{seconds / 60} minutes",
        _ => seconds / 3600 == 1 ? "1 hour" : $"{seconds / 3600} hours",
    };

    [DllImport("powrprof.dll")]
    static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    static extern uint PowerReadACValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, out uint value);

    [DllImport("powrprof.dll")]
    static extern uint PowerReadDCValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, out uint value);

    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr mem);
}

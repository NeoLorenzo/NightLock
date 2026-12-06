using System.Runtime.InteropServices;

namespace NightLock;

/// <summary>Sleep and hibernate timers of the active power plan, plugged in and on battery.</summary>
sealed record PowerTimers(List<string> PluggedIn, List<string> OnBattery, bool HasBattery);

/// <summary>
/// Reads the active power plan's sleep and hibernate timers. Locking leaves every program
/// running; sleeping or hibernating pauses them all, so overnight jobs stop.
/// </summary>
static class PowerCheck
{
    static readonly Guid SubSleep = new("238C9FA8-0AAD-41ED-83F4-97BE242C8F20");
    static readonly Guid StandbyIdle = new("29F6C1DB-86DA-48C5-9FDB-F2B67B1F44DA");
    static readonly Guid HibernateIdle = new("9D7815A6-7EE4-497E-8888-515A05F02364");

    public static PowerTimers Read()
    {
        var hasBattery = !SystemInformation.PowerStatus.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery);
        var result = new PowerTimers(new(), new(), hasBattery);
        if (PowerGetActiveScheme(IntPtr.Zero, out var schemePtr) != 0) return result;
        try
        {
            var scheme = Marshal.PtrToStructure<Guid>(schemePtr);
            foreach (var (setting, name) in new[] { (StandbyIdle, "sleeps"), (HibernateIdle, "hibernates") })
            {
                var sub = SubSleep;
                var s = setting;
                if (PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref s, out var ac) == 0 && ac > 0)
                    result.PluggedIn.Add($"{name} after {Describe(ac)}");
                if (hasBattery && PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref s, out var dc) == 0 && dc > 0)
                    result.OnBattery.Add($"{name} after {Describe(dc)}");
            }
        }
        finally { LocalFree(schemePtr); }
        return result;
    }

    /// <summary>What to tell the user. Only sleeping while plugged in is a problem worth warning about.</summary>
    public static (bool Problem, string Text) Summary(PowerTimers t)
    {
        static string Join(List<string> parts) => string.Join(" and ", parts);
        const string Stops = "Locking leaves your programs running, but sleep and hibernate pause everything, " +
                             "so agents, builds and other overnight jobs will stop.";
        if (t.PluggedIn.Count > 0)
        {
            var text = $"When plugged in, this PC {Join(t.PluggedIn)}. {Stops} To keep them running, set the " +
                       "\"plugged in\" timers to Never in power settings.";
            if (t.OnBattery.Count > 0) text += $" On battery it {Join(t.OnBattery)}.";
            return (true, text);
        }
        if (t.OnBattery.Count > 0)
            return (false, "Plugged in, this PC stays awake, so agents and other overnight jobs keep running while it's " +
                           $"locked. On battery it {Join(t.OnBattery)}, which would stop them, so leave it plugged in overnight.");
        return (false, "This PC never goes to sleep on its own, so agents and other overnight jobs keep running while it's locked.");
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

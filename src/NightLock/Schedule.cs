namespace NightLock;

public enum Mode
{
    /// <summary>Outside the warning period and the lock window: do nothing.</summary>
    None,
    /// <summary>Before the lock: count down to the lock start, then lock.</summary>
    Warn,
    /// <summary>Inside the lock window: show the sleep message, then lock after the grace period.</summary>
    Sleep,
}

public static class Schedule
{
    public static bool InLockWindow(Config c, DateTime t)
    {
        var x = TimeOnly.FromDateTime(t);
        if (c.LockStart == c.LockEnd) return false;
        return c.LockStart < c.LockEnd
            ? x >= c.LockStart && x < c.LockEnd
            : x >= c.LockStart || x < c.LockEnd; // window crosses midnight
    }

    public static DateTime NextLockStart(Config c, DateTime now)
    {
        var today = now.Date + c.LockStart.ToTimeSpan();
        return today > now ? today : today.AddDays(1);
    }

    public static TimeOnly WarningStart(Config c) => c.LockStart.AddMinutes(-c.WarningMinutes);

    /// <summary>When the lock window that <paramref name="now"/> falls in (or last fell in) began.</summary>
    public static DateTime NightStart(Config c, DateTime now)
    {
        var today = now.Date + c.LockStart.ToTimeSpan();
        return today <= now ? today : today.AddDays(-1);
    }

    public const int MinGraceSeconds = 10;

    /// <summary>
    /// Time allowed after an unlock: the full grace period the first time in a night,
    /// then half of the previous one each time (5 min, 2.5 min, 1:15, ...), never under 10 s.
    /// </summary>
    public static TimeSpan Grace(Config c, int earlierUnlocksTonight)
    {
        var seconds = c.GraceMinutes * 60 / Math.Pow(2, earlierUnlocksTonight);
        return TimeSpan.FromSeconds(Math.Max(MinGraceSeconds, Math.Round(seconds)));
    }

    /// <summary>What to do when the scheduled task fires at <paramref name="now"/>, and when to lock.</summary>
    public static (Mode Mode, DateTime Target) Decide(Config c, DateTime now, int earlierUnlocksTonight = 0)
    {
        if (c.LockStart == c.LockEnd) return (Mode.None, default);
        if (InLockWindow(c, now)) return (Mode.Sleep, now + Grace(c, earlierUnlocksTonight));
        var next = NextLockStart(c, now);
        return next - now <= TimeSpan.FromMinutes(c.WarningMinutes)
            ? (Mode.Warn, next)
            : (Mode.None, default);
    }
}

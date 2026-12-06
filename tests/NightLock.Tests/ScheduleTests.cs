namespace NightLock.Tests;

public class ScheduleTests
{
    static Config Midnight() => new() { LockStart = new(0, 0), LockEnd = new(8, 0), WarningMinutes = 30, GraceMinutes = 5 };
    static Config Wrapping() => new() { LockStart = new(23, 0), LockEnd = new(7, 0), WarningMinutes = 30, GraceMinutes = 5 };
    static DateTime At(int h, int m, int s = 0) => new(2026, 12, 6, h, m, s);

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(3, 0, true)]
    [InlineData(7, 59, true)]
    [InlineData(8, 0, false)]
    [InlineData(12, 0, false)]
    [InlineData(23, 59, false)]
    public void Window_from_midnight(int h, int m, bool expected) =>
        Assert.Equal(expected, Schedule.InLockWindow(Midnight(), At(h, m)));

    [Theory]
    [InlineData(23, 0, true)]
    [InlineData(23, 30, true)]
    [InlineData(6, 59, true)]
    [InlineData(7, 0, false)]
    [InlineData(22, 59, false)]
    [InlineData(12, 0, false)]
    public void Window_across_midnight(int h, int m, bool expected) =>
        Assert.Equal(expected, Schedule.InLockWindow(Wrapping(), At(h, m)));

    [Fact]
    public void Warns_before_lock_and_targets_next_start()
    {
        var (mode, target) = Schedule.Decide(Midnight(), At(23, 40));
        Assert.Equal(Mode.Warn, mode);
        Assert.Equal(new DateTime(2026, 12, 7, 0, 0, 0), target);
    }

    [Fact]
    public void Warning_starts_exactly_at_warning_time()
    {
        Assert.Equal(Mode.Warn, Schedule.Decide(Midnight(), At(23, 30)).Mode);
        Assert.Equal(Mode.None, Schedule.Decide(Midnight(), At(23, 29, 59)).Mode);
    }

    [Fact]
    public void Warns_same_day_when_start_is_after_midnight()
    {
        var c = new Config { LockStart = new(1, 0), LockEnd = new(8, 0), WarningMinutes = 30 };
        var (mode, target) = Schedule.Decide(c, At(0, 45));
        Assert.Equal(Mode.Warn, mode);
        Assert.Equal(At(1, 0), target);
    }

    [Fact]
    public void Unlock_in_window_gives_grace_period()
    {
        var (mode, target) = Schedule.Decide(Midnight(), At(2, 0));
        Assert.Equal(Mode.Sleep, mode);
        Assert.Equal(At(2, 5), target);
    }

    [Fact]
    public void Daytime_does_nothing() =>
        Assert.Equal(Mode.None, Schedule.Decide(Midnight(), At(16, 30)).Mode);

    [Fact]
    public void Empty_window_does_nothing()
    {
        var c = new Config { LockStart = new(0, 0), LockEnd = new(0, 0) };
        Assert.Equal(Mode.None, Schedule.Decide(c, At(0, 0)).Mode);
        Assert.False(Schedule.InLockWindow(c, At(0, 0)));
    }

    [Fact]
    public void Warning_time_wraps_to_previous_day() =>
        Assert.Equal(new TimeOnly(23, 30), Schedule.WarningStart(Midnight()));
}

public class ConfigTests
{
    [Fact]
    public void Round_trips_through_json()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nightlock-test-{Guid.NewGuid():N}.json");
        try
        {
            var c = new Config { LockStart = new(23, 15), LockEnd = new(6, 45), GraceMinutes = 9, SleepTitle = "Go to bed" };
            c.Save(path);
            var back = Config.Load(path);
            Assert.Equal(new TimeOnly(23, 15), back.LockStart);
            Assert.Equal(new TimeOnly(6, 45), back.LockEnd);
            Assert.Equal(9, back.GraceMinutes);
            Assert.Equal("Go to bed", back.SleepTitle);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Broken_or_missing_file_gives_defaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nightlock-test-{Guid.NewGuid():N}.json");
        Assert.Equal(new TimeOnly(0, 0), Config.Load(path).LockStart);
        File.WriteAllText(path, "{ not json");
        try { Assert.Equal(new TimeOnly(8, 0), Config.Load(path).LockEnd); }
        finally { File.Delete(path); }
    }
}

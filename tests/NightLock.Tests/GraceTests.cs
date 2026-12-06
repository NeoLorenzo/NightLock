namespace NightLock.Tests;

public class GraceTests
{
    static Config Midnight() => new() { LockStart = new(0, 0), LockEnd = new(8, 0), GraceMinutes = 5 };

    [Theory]
    [InlineData(0, 300)]
    [InlineData(1, 150)]
    [InlineData(2, 75)]
    [InlineData(3, 38)]
    [InlineData(4, 19)]
    [InlineData(5, 10)]   // 9.4 s, raised to the 10 s floor
    [InlineData(20, 10)]
    public void Halves_with_each_unlock(int earlierUnlocks, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), Schedule.Grace(Midnight(), earlierUnlocks));

    [Fact]
    public void Decide_uses_the_halved_grace()
    {
        var now = new DateTime(2026, 12, 7, 2, 0, 0);
        Assert.Equal(now.AddSeconds(150), Schedule.Decide(Midnight(), now, earlierUnlocksTonight: 1).Target);
    }

    [Fact]
    public void Night_start_for_window_from_midnight() =>
        Assert.Equal(new DateTime(2026, 12, 7, 0, 0, 0), Schedule.NightStart(Midnight(), new DateTime(2026, 12, 7, 3, 0, 0)));

    [Fact]
    public void Night_start_for_window_across_midnight()
    {
        var c = new Config { LockStart = new(23, 0), LockEnd = new(7, 0) };
        var night = new DateTime(2026, 12, 6, 23, 0, 0);
        Assert.Equal(night, Schedule.NightStart(c, new DateTime(2026, 12, 6, 23, 30, 0)));
        Assert.Equal(night, Schedule.NightStart(c, new DateTime(2026, 12, 7, 2, 0, 0)));
    }

    [Fact]
    public void Unlock_count_resets_on_a_new_night()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nightlock-state-{Guid.NewGuid():N}.json");
        try
        {
            var night1 = new DateTime(2026, 12, 7);
            Assert.Equal(0, NightState.UnlocksSoFar(night1, path));
            NightState.Record(night1, 2, path);
            Assert.Equal(2, NightState.UnlocksSoFar(night1, path));
            Assert.Equal(0, NightState.UnlocksSoFar(night1.AddDays(1), path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(300, "Five minutes")]
    [InlineData(150, "2.5 minutes")]
    [InlineData(75, "1.25 minutes")]
    [InlineData(60, "One minute")]
    [InlineData(38, "38 seconds")]
    public void Describes_durations(int seconds, string expected) =>
        Assert.Equal(expected, CountdownSession.Describe(TimeSpan.FromSeconds(seconds)));
}

namespace NightLock.Tests;

public class PowerSummaryTests
{
    [Fact]
    public void Battery_only_sleep_is_not_a_problem()
    {
        var (problem, text) = PowerCheck.Summary(new(new(), new() { "sleeps after 10 minutes", "hibernates after 3 hours" }, true));
        Assert.False(problem);
        Assert.StartsWith("Plugged in, this PC stays awake", text);
        Assert.Contains("On battery it sleeps after 10 minutes and hibernates after 3 hours", text);
    }

    [Fact]
    public void Plugged_in_sleep_is_a_problem()
    {
        var (problem, text) = PowerCheck.Summary(new(new() { "sleeps after 30 minutes" }, new(), false));
        Assert.True(problem);
        Assert.StartsWith("When plugged in, this PC sleeps after 30 minutes.", text);
        Assert.DoesNotContain("On battery", text);
    }

    [Fact]
    public void No_timers_is_fine()
    {
        var (problem, text) = PowerCheck.Summary(new(new(), new(), false));
        Assert.False(problem);
        Assert.StartsWith("This PC never goes to sleep", text);
    }
}

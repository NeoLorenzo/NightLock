namespace NightLock;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var config = Config.Load();

        if (args.Contains("--run"))
        {
            // Started by the scheduled task (warning time, logon, unlock).
            var now = DateTime.Now;
            var night = Schedule.NightStart(config, now);
            var unlocks = NightState.UnlocksSoFar(night);
            var (mode, target) = Schedule.Decide(config, now, unlocks);
            if (mode == Mode.None) return 0;
            if (mode == Mode.Sleep) NightState.Record(night, unlocks + 1);
            var session = new CountdownSession(config, mode, target, lockAtEnd: true);
            var context = new ApplicationContext();
            session.Finished += context.ExitThread;
            session.Start();
            Application.Run(context);
            return 0;
        }

        if (args.Contains("--preview"))
        {
            // Shows the unlock screen for 20 seconds without locking.
            var session = new CountdownSession(config, Mode.Sleep, DateTime.Now.AddSeconds(20), lockAtEnd: false);
            var context = new ApplicationContext();
            session.Finished += context.ExitThread;
            session.Start();
            Application.Run(context);
            return 0;
        }

#pragma warning disable WFO5001 // dark mode for native controls (spin buttons, scrollbars) is still marked experimental
        Application.SetColorMode(SystemColorMode.Dark);
#pragma warning restore WFO5001
        Application.Run(new SettingsForm(config));
        return 0;
    }
}

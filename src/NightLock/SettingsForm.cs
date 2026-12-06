using System.Diagnostics;

namespace NightLock;

/// <summary>The window you see when you open NightLock.exe: edit settings, preview, turn on or off.</summary>
sealed class SettingsForm : Form
{
    readonly Config _config;
    readonly DateTimePicker _start = TimePicker();
    readonly DateTimePicker _end = TimePicker();
    readonly NumericUpDown _warnMinutes = Number(1, 240);
    readonly NumericUpDown _finalSeconds = Number(10, 600);
    readonly NumericUpDown _graceMinutes = Number(1, 60);
    readonly CheckBox _sound = new() { Text = "Play an alarm with the final warning", AutoSize = true };
    readonly TextBox _sleepTitle = TextField(1);
    readonly TextBox _sleepMessage = TextField(6);
    readonly TextBox _finalTitle = TextField(1);
    readonly TextBox _finalMessage = TextField(3);
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(560, 0) };
    readonly Label _power = new() { AutoSize = true, MaximumSize = new Size(560, 0) };
    readonly Button _powerSettings = new() { Text = "Open power settings", AutoSize = true };
    readonly Button _onOff = new() { AutoSize = true };
    readonly Button _save = new() { Text = "Save", AutoSize = true };
    readonly Button _previewSleep = new() { Text = "Preview unlock screen", AutoSize = true };
    readonly Button _previewFinal = new() { Text = "Preview final warning", AutoSize = true };

    public SettingsForm(Config config)
    {
        _config = config;
        Text = "NightLock";
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);
        StartPosition = FormStartPosition.CenterScreen;

        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        Header(grid, "Schedule");
        Row(grid, "Lock from", _start);
        Row(grid, "Until", _end);
        Row(grid, "Countdown starts", WithSuffix(_warnMinutes, "minutes before the lock"));
        Row(grid, "Final warning", WithSuffix(_finalSeconds, "seconds before the lock"));
        Row(grid, "After unlocking", WithSuffix(_graceMinutes, "minutes until it locks again (half that after each later unlock)"));
        Row(grid, "", _sound);

        Header(grid, "Messages");
        Row(grid, "Unlock title", _sleepTitle);
        Row(grid, "Unlock message", _sleepMessage);
        Row(grid, "Final warning title", _finalTitle);
        Row(grid, "Final warning message", _finalMessage);
        Row(grid, "", Flow(_previewSleep, _previewFinal));

        Header(grid, "Overnight jobs");
        Span(grid, _power);
        Span(grid, _powerSettings);

        Header(grid, "Status");
        Span(grid, _status);
        Span(grid, Flow(_save, _onOff));

        Controls.Add(grid);

        LoadFields(_config);
        _save.Click += (_, _) => Save();
        _onOff.Click += (_, _) => ToggleOnOff();
        _previewSleep.Click += (_, _) => Preview(Mode.Sleep);
        _previewFinal.Click += (_, _) => Preview(Mode.Warn);
        _powerSettings.Click += (_, _) => Process.Start(new ProcessStartInfo("ms-settings:powersleep") { UseShellExecute = true });
        Activated += (_, _) => RefreshPower(); // re-check after you come back from power settings
        RefreshStatus();
    }

    void LoadFields(Config c)
    {
        _start.Value = DateTime.Today + c.LockStart.ToTimeSpan();
        _end.Value = DateTime.Today + c.LockEnd.ToTimeSpan();
        _warnMinutes.Value = Math.Clamp(c.WarningMinutes, 1, 240);
        _finalSeconds.Value = Math.Clamp(c.FinalWarningSeconds, 10, 600);
        _graceMinutes.Value = Math.Clamp(c.GraceMinutes, 1, 60);
        _sound.Checked = c.PlaySound;
        _sleepTitle.Text = c.SleepTitle;
        _sleepMessage.Text = c.SleepMessage.Replace("\n", "\r\n");
        _finalTitle.Text = c.FinalTitle;
        _finalMessage.Text = c.FinalMessage.Replace("\n", "\r\n");
    }

    Config FromFields()
    {
        var c = _config.Clone();
        c.LockStart = new TimeOnly(_start.Value.Hour, _start.Value.Minute);
        c.LockEnd = new TimeOnly(_end.Value.Hour, _end.Value.Minute);
        c.WarningMinutes = (int)_warnMinutes.Value;
        c.FinalWarningSeconds = (int)_finalSeconds.Value;
        c.GraceMinutes = (int)_graceMinutes.Value;
        c.PlaySound = _sound.Checked;
        c.SleepTitle = _sleepTitle.Text.Trim();
        c.SleepMessage = _sleepMessage.Text.Replace("\r\n", "\n").Trim();
        c.FinalTitle = _finalTitle.Text.Trim();
        c.FinalMessage = _finalMessage.Text.Replace("\r\n", "\n").Trim();
        return c;
    }

    bool Save()
    {
        var c = FromFields();
        if (c.LockStart == c.LockEnd)
        {
            MessageBox.Show(this, "The lock start and end can't be the same time.", "NightLock");
            return false;
        }
        try
        {
            c.Save();
            CopyInto(c, _config);
            if (TaskInstaller.IsOn()) TaskInstaller.TurnOn(_config); // new times need a new task
        }
        catch (Exception e)
        {
            MessageBox.Show(this, "Couldn't save: " + e.Message, "NightLock");
            return false;
        }
        RefreshStatus();
        return true;
    }

    void ToggleOnOff()
    {
        try
        {
            if (TaskInstaller.IsOn()) TaskInstaller.TurnOff();
            else if (Save()) TaskInstaller.TurnOn(_config);
        }
        catch (Exception e)
        {
            MessageBox.Show(this, "Couldn't change the scheduled task: " + e.Message, "NightLock");
        }
        RefreshStatus();
    }

    void Preview(Mode mode)
    {
        // Short countdown with the current (unsaved) text; never locks.
        var session = new CountdownSession(FromFields(), mode, DateTime.Now.AddSeconds(20), lockAtEnd: false);
        _previewSleep.Enabled = _previewFinal.Enabled = false;
        session.Finished += () => _previewSleep.Enabled = _previewFinal.Enabled = true;
        session.Start();
    }

    void RefreshStatus()
    {
        var on = TaskInstaller.IsOn();
        _status.Text = on
            ? $"On. The countdown starts at {Schedule.WarningStart(_config):HH:mm}, and this PC locks from " +
              $"{_config.LockStart:HH:mm} to {_config.LockEnd:HH:mm}."
            : "Off. Nothing will lock.";
        _onOff.Text = on ? "Turn off" : "Turn on";
        RefreshPower();
    }

    void RefreshPower()
    {
        var timers = PowerCheck.SleepTimers();
        _powerSettings.Visible = timers.Count > 0;
        _power.ForeColor = timers.Count > 0 ? Color.FromArgb(170, 70, 0) : Color.FromArgb(20, 110, 50);
        _power.Text = timers.Count > 0
            ? "Your PC is set to go to sleep on its own: " + string.Join("; ", timers) + ".\n\n" +
              "Locking leaves your programs running, but sleep and hibernate pause everything, so agents, " +
              "builds and other overnight jobs will stop. To keep them running while the PC is locked, " +
              "set these to Never in power settings."
            : "Your PC won't go to sleep on its own, so agents and other overnight jobs keep running while it's locked.";
    }

    static void CopyInto(Config from, Config to)
    {
        foreach (var p in typeof(Config).GetProperties().Where(p => p.CanWrite))
            p.SetValue(to, p.GetValue(from));
    }

    // ---- layout helpers ----
    static DateTimePicker TimePicker() =>
        new() { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = 90 };

    static NumericUpDown Number(int min, int max) => new() { Minimum = min, Maximum = max, Width = 70 };

    static TextBox TextField(int lines) => new()
    {
        Width = 420, Multiline = lines > 1, AcceptsReturn = lines > 1,
        Height = lines > 1 ? 22 * lines : 26, ScrollBars = lines > 1 ? ScrollBars.Vertical : ScrollBars.None,
    };

    static Control WithSuffix(Control c, string suffix) =>
        Flow(c, new Label { Text = suffix, AutoSize = true, Padding = new Padding(0, 6, 0, 0) });

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        f.Controls.AddRange(controls);
        return f;
    }

    static void Header(TableLayoutPanel grid, string text)
    {
        var label = new Label
        {
            Text = text, AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold),
            Margin = new Padding(0, grid.RowCount == 0 ? 0 : 14, 0, 4),
        };
        grid.Controls.Add(label, 0, grid.RowCount);
        grid.SetColumnSpan(label, 2);
        grid.RowCount++;
    }

    static void Row(TableLayoutPanel grid, string label, Control control)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(0, 6, 12, 0) }, 0, grid.RowCount);
        grid.Controls.Add(control, 1, grid.RowCount);
        grid.RowCount++;
    }

    static void Span(TableLayoutPanel grid, Control control)
    {
        grid.Controls.Add(control, 0, grid.RowCount);
        grid.SetColumnSpan(control, 2);
        grid.RowCount++;
    }
}

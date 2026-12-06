using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NightLock;

/// <summary>The window you see when you open NightLock.exe: edit settings, preview, turn on or off.</summary>
sealed class SettingsForm : Form
{
    readonly Config _config;
    readonly MaskedTextBox _start = TimePicker();
    readonly MaskedTextBox _end = TimePicker();
    readonly NumericUpDown _warnMinutes = Number(1, 240);
    readonly NumericUpDown _finalSeconds = Number(10, 600);
    readonly NumericUpDown _graceMinutes = Number(1, 60);
    readonly CheckBox _sound = new() { Text = "Play an alarm with the final warning", AutoSize = true, ForeColor = Ui.Text };
    readonly TextBox _sleepTitle = TextField(1);
    readonly TextBox _sleepMessage = TextField(6);
    readonly TextBox _finalTitle = TextField(1);
    readonly TextBox _finalMessage = TextField(3);
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(360, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 9, 0, 0) };
    readonly Label _badge = new() { AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Padding = new Padding(10, 4, 10, 4), Anchor = AnchorStyles.Right };
    readonly Label _power = new() { AutoSize = true, MaximumSize = new Size(Ui.CardWidth - 64, 0) };
    readonly Panel _powerBox = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(14, 12, 14, 12), Margin = Padding.Empty, MinimumSize = new Size(Ui.CardWidth - 36, 0) };
    readonly Button _powerSettings = Ui.SecondaryButton("Open power settings");
    readonly Button _onOff = Ui.PrimaryButton("Turn on");
    readonly Button _save = Ui.SecondaryButton("Save");
    readonly Button _previewSleep = Ui.SecondaryButton("Preview unlock screen");
    readonly Button _previewFinal = Ui.SecondaryButton("Preview final warning");

    public SettingsForm(Config config)
    {
        _config = config;
        Text = "NightLock";
        Icon = Ui.AppIcon;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.5f);
        ForeColor = Ui.Text;
        BackColor = Ui.Page;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.CenterScreen;

        var schedule = Ui.Grid();
        Row(schedule, "Lock from", Flow(_start, Ui.Note("until"), _end));
        Row(schedule, "Countdown starts", WithSuffix(_warnMinutes, "minutes before the lock"));
        Row(schedule, "Final warning", WithSuffix(_finalSeconds, "seconds before the lock"));
        Row(schedule, "After unlocking", WithSuffix(_graceMinutes, "minutes, then half that after each later unlock"));
        Row(schedule, "", _sound);

        var messages = Ui.Grid();
        Row(messages, "Unlock title", _sleepTitle);
        Row(messages, "Unlock message", _sleepMessage);
        Row(messages, "Final warning title", _finalTitle);
        Row(messages, "Final warning message", _finalMessage);
        Row(messages, "", Flow(_previewSleep, _previewFinal));

        var power = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        _powerBox.Controls.Add(_power);
        power.Controls.Add(_powerBox);
        _powerSettings.Margin = new Padding(0, 10, 0, 0);
        power.Controls.Add(_powerSettings);

        var footer = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.CardWidth - 230));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
        footer.Controls.Add(_status, 0, 0);
        var buttons = Flow(_save, _onOff);
        buttons.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        footer.Controls.Add(buttons, 1, 0);

        var body = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(20, 16, 20, 18), Margin = Padding.Empty,
        };
        body.Controls.Add(Ui.Card("Schedule", schedule));
        body.Controls.Add(Ui.Card("Messages", messages));
        body.Controls.Add(Ui.Card("Overnight jobs", power));
        body.Controls.Add(footer);

        var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, Padding = Padding.Empty };
        layout.Controls.Add(HeaderBand(), 0, 0);
        layout.Controls.Add(body, 0, 1);
        Controls.Add(layout);

        LoadFields(_config);
        _save.Click += (_, _) => Save();
        _onOff.Click += (_, _) => ToggleOnOff();
        _previewSleep.Click += (_, _) => Preview(Mode.Sleep);
        _previewFinal.Click += (_, _) => Preview(Mode.Warn);
        _powerSettings.Click += (_, _) => Process.Start(new ProcessStartInfo("ms-settings:powersleep") { UseShellExecute = true });
        Activated += (_, _) => RefreshPower(); // re-check after you come back from power settings
        HandleCreated += (_, _) => Ui.UseDarkTitleBar(Handle);
        RefreshStatus();
    }

    Control HeaderBand()
    {
        var band = new TableLayoutPanel
        {
            ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill, AutoSize = true,
            BackColor = Ui.Header, Padding = new Padding(20, 14, 20, 14), Margin = Padding.Empty,
        };
        band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        band.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        band.Controls.Add(new PictureBox
        {
            Image = new Icon(Ui.AppIcon, 48, 48).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(40, 40), Margin = new Padding(0, 0, 12, 0),
        }, 0, 0);
        var titles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        titles.Controls.Add(new Label { Text = "NightLock", AutoSize = true, ForeColor = Ui.Text, Font = new Font("Segoe UI", 14, FontStyle.Bold), Margin = Padding.Empty });
        titles.Controls.Add(new Label { Text = "Locks this PC during your sleep hours", AutoSize = true, ForeColor = Ui.Muted, Margin = Padding.Empty });
        band.Controls.Add(titles, 1, 0);
        band.Controls.Add(_badge, 2, 0);
        return band;
    }

    void LoadFields(Config c)
    {
        _start.Text = c.LockStart.ToString("HH:mm");
        _end.Text = c.LockEnd.ToString("HH:mm");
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
        if (TryTime(_start, out var start)) c.LockStart = start;
        if (TryTime(_end, out var end)) c.LockEnd = end;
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
        if (!TryTime(_start, out _) || !TryTime(_end, out _))
        {
            MessageBox.Show(this, "Enter the lock times as hours and minutes, like 00:00 or 23:30.", "NightLock");
            return false;
        }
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
            ? $"Countdown at {Schedule.WarningStart(_config):HH:mm}, locked from {_config.LockStart:HH:mm} to {_config.LockEnd:HH:mm}."
            : "Nothing will lock until you turn it on.";
        _badge.Text = on ? "ON" : "OFF";
        _badge.BackColor = on ? Ui.GoodBack : Ui.Field;
        _badge.ForeColor = on ? Ui.GoodText : Ui.Muted;
        _onOff.Text = on ? "Turn off" : "Turn on";
        RefreshPower();
    }

    void RefreshPower()
    {
        var (problem, text) = PowerCheck.Summary(PowerCheck.Read());
        _power.Text = text;
        _power.ForeColor = problem ? Ui.WarnText : Ui.GoodText;
        _powerBox.BackColor = problem ? Ui.WarnBack : Ui.GoodBack;
        _powerSettings.Visible = problem;
    }

    static void CopyInto(Config from, Config to)
    {
        foreach (var p in typeof(Config).GetProperties().Where(p => p.CanWrite))
            p.SetValue(to, p.GetValue(from));
    }

    // ---- layout helpers ----
    // A masked text box instead of a DateTimePicker: the picker can't be drawn dark.
    static MaskedTextBox TimePicker() => new()
    {
        Mask = "00:00", Width = 56, TextAlign = HorizontalAlignment.Center,
        BackColor = Ui.Field, ForeColor = Ui.Text, BorderStyle = BorderStyle.FixedSingle,
    };

    static bool TryTime(MaskedTextBox box, out TimeOnly time) =>
        TimeOnly.TryParseExact(box.Text, "HH:mm", out time);

    static NumericUpDown Number(int min, int max) => new()
    {
        Minimum = min, Maximum = max, Width = 64, BackColor = Ui.Field, ForeColor = Ui.Text, BorderStyle = BorderStyle.FixedSingle,
    };

    static TextBox TextField(int lines) => new()
    {
        Width = Ui.CardWidth - 210, Multiline = lines > 1, AcceptsReturn = lines > 1,
        Height = lines > 1 ? 21 * lines + 6 : 26, ScrollBars = lines > 1 ? ScrollBars.Vertical : ScrollBars.None,
        BackColor = Ui.Field, ForeColor = Ui.Text, BorderStyle = BorderStyle.FixedSingle,
    };

    static Control WithSuffix(Control c, string suffix) => Flow(c, Ui.Note(suffix));

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        f.Controls.AddRange(controls);
        return f;
    }

    static void Row(TableLayoutPanel grid, string label, Control control)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Ui.Muted, Padding = new Padding(0, 6, 12, 0) }, 0, grid.RowCount);
        control.Margin = new Padding(0, 3, 0, 5);
        grid.Controls.Add(control, 1, grid.RowCount);
        grid.RowCount++;
    }
}

/// <summary>Colours and small building blocks for the dark settings window.</summary>
static class Ui
{
    public const int CardWidth = 640;
    public static readonly Color Page = Color.FromArgb(24, 24, 28);
    public static readonly Color Header = Color.FromArgb(17, 17, 20);
    public static readonly Color CardBack = Color.FromArgb(33, 33, 39);
    public static readonly Color Border = Color.FromArgb(48, 48, 56);
    public static readonly Color Field = Color.FromArgb(44, 44, 52);
    public static readonly Color Text = Color.FromArgb(236, 236, 240);
    public static readonly Color Muted = Color.FromArgb(160, 160, 172);
    public static readonly Color Accent = Color.FromArgb(94, 106, 210);
    public static readonly Color WarnBack = Color.FromArgb(58, 44, 18);
    public static readonly Color WarnText = Color.FromArgb(245, 196, 110);
    public static readonly Color GoodBack = Color.FromArgb(20, 48, 32);
    public static readonly Color GoodText = Color.FromArgb(126, 214, 160);

    public static Icon AppIcon { get; } = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;

    public static Label Note(string text) =>
        new() { Text = text, AutoSize = true, ForeColor = Muted, Padding = new Padding(4, 6, 8, 0) };

    public static TableLayoutPanel Grid()
    {
        var g = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
        g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        return g;
    }

    public static Control Card(string title, Control content)
    {
        var card = new Panel
        {
            BackColor = CardBack, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(CardWidth, 0), Padding = new Padding(18, 14, 18, 16), Margin = new Padding(0, 0, 0, 14),
        };
        card.Paint += (_, e) => e.Graphics.DrawRectangle(new Pen(Border), 0, 0, card.Width - 1, card.Height - 1);
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        stack.Controls.Add(new Label
        {
            Text = title, AutoSize = true, ForeColor = Text, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 8),
        });
        stack.Controls.Add(content);
        card.Controls.Add(stack);
        return card;
    }

    public static Button PrimaryButton(string text) => MakeButton(text, Accent, Accent, Color.White);
    public static Button SecondaryButton(string text) => MakeButton(text, Field, Border, Text);

    static Button MakeButton(string text, Color back, Color border, Color fore)
    {
        var b = new Button
        {
            Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore,
            Padding = new Padding(10, 3, 10, 3), Margin = new Padding(0, 0, 8, 0), Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderColor = border;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.15f);
        return b;
    }

    /// <summary>Dark title bar to match (Windows 10 2004+ / Windows 11).</summary>
    public static void UseDarkTitleBar(IntPtr handle)
    {
        var on = 1;
        DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

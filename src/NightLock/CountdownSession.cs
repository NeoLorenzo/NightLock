using System.Media;
using System.Runtime.InteropServices;

namespace NightLock;

/// <summary>
/// One countdown: a corner timer on the primary screen, full-screen messages on every
/// monitor, and a lock when the timer reaches zero (only inside the lock window).
/// </summary>
public sealed class CountdownSession
{
    readonly Config _config;
    readonly Mode _mode;
    readonly DateTime _target;
    readonly bool _lockAtEnd;
    readonly CornerForm _corner;
    readonly List<MessageForm> _messages = new();
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 250 };
    bool _finalShown;

    public event Action? Finished;

    public CountdownSession(Config config, Mode mode, DateTime target, bool lockAtEnd)
    {
        _config = config;
        _mode = mode;
        _target = target;
        _lockAtEnd = lockAtEnd;
        _corner = new CornerForm(mode == Mode.Warn ? "Wrap up and close your apps" : "Then this computer locks again");
        _timer.Tick += (_, _) => Tick();
    }

    public void Start()
    {
        UpdateCorner();
        _corner.Show();
        if (_mode == Mode.Sleep)
            ShowMessages(_config.SleepTitle, _config.SleepMessage, $"Fine. {Describe(_target - DateTime.Now)}.");
        _timer.Start();
    }

    void Tick()
    {
        var left = _target - DateTime.Now;
        if (left <= TimeSpan.Zero)
        {
            Finish();
            return;
        }
        if (_mode == Mode.Warn && !_finalShown && left.TotalSeconds <= _config.FinalWarningSeconds)
        {
            _finalShown = true;
            if (_config.PlaySound) PlayAlarm();
            ShowMessages(_config.FinalTitle, _config.FinalMessage, "Saving now");
        }
        UpdateCorner();
    }

    void Finish()
    {
        _timer.Stop();
        CloseMessages();
        // Only lock inside the window, e.g. not if the PC slept through to the morning.
        if (_lockAtEnd && Schedule.InLockWindow(_config, DateTime.Now))
            LockWorkStation();
        _corner.CloseForGood();
        _timer.Dispose();
        Finished?.Invoke();
    }

    void UpdateCorner()
    {
        var left = _target - DateTime.Now;
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        var clock = left.TotalHours >= 1
            ? $"{(int)left.TotalHours}:{left.Minutes:00}:{left.Seconds:00}"
            : $"{(int)left.TotalMinutes:00}:{left.Seconds:00}";
        _corner.SetTime(_mode == Mode.Warn ? $"Bedtime in {clock}" : $"Locking in {clock}");
    }

    void ShowMessages(string title, string body, string button)
    {
        CloseMessages();
        foreach (var screen in Screen.AllScreens)
        {
            var form = new MessageForm(screen, title, body, button);
            form.FormClosed += (_, _) => CloseMessages();
            _messages.Add(form);
            form.Show();
        }
        _messages.FirstOrDefault(m => m.IsOnPrimary)?.Activate();
        _corner.BringAboveTopmost();
    }

    void CloseMessages()
    {
        var open = _messages.ToList();
        _messages.Clear();
        foreach (var f in open)
            if (!f.IsDisposed) f.Close();
    }

    /// <summary>"Five minutes", "2.5 minutes", "1.25 minutes", "37 seconds".</summary>
    internal static string Describe(TimeSpan span)
    {
        var seconds = (int)Math.Round(span.TotalSeconds);
        if (seconds < 60) return $"{seconds} seconds";
        var minutes = seconds / 60.0;
        return minutes switch
        {
            1 => "One minute", 2 => "Two minutes", 3 => "Three minutes", 5 => "Five minutes", 10 => "Ten minutes",
            _ => $"{minutes:0.##} minutes",
        };
    }

    static void PlayAlarm()
    {
        var wav = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Media\Alarm01.wav");
        if (File.Exists(wav)) new SoundPlayer(wav).Play();
        else SystemSounds.Exclamation.Play();
    }

    [DllImport("user32.dll")]
    static extern bool LockWorkStation();
}

/// <summary>Small always-on-top countdown in the top-right corner that doesn't take focus.</summary>
sealed class CornerForm : Form
{
    readonly Label _time;
    bool _allowClose;

    public CornerForm(string hint)
    {
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Background;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(18, 10, 18, 12);
        AutoScaleMode = AutoScaleMode.Dpi;

        _time = new Label { AutoSize = true, ForeColor = Theme.Text, Font = new Font("Segoe UI", 16, FontStyle.Bold) };
        var hintLabel = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 10), Text = hint };
        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        stack.Controls.Add(_time);
        stack.Controls.Add(hintLabel);
        Controls.Add(stack);
        SizeChanged += (_, _) => MoveToCorner();
        Shown += (_, _) => MoveToCorner();
    }

    public void SetTime(string text) => _time.Text = text;

    public void BringAboveTopmost()
    {
        TopMost = false;
        TopMost = true;
    }

    public void CloseForGood()
    {
        _allowClose = true;
        Close();
    }

    void MoveToCorner()
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(area.Right - Width - 24, area.Top + 24);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return cp;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Alt+F4 can't close the countdown, but Windows shutting down can.
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        base.OnFormClosing(e);
    }
}

/// <summary>Full-screen message on one monitor with a button that dismisses all of them.</summary>
sealed class MessageForm : Form
{
    public bool IsOnPrimary { get; }

    public MessageForm(Screen screen, string title, string body, string button)
    {
        IsOnPrimary = screen.Primary;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = screen.Bounds;
        // A monitor with a different display scale resizes the window as it moves there,
        // so fit it to the screen again once it's shown.
        Shown += (_, _) => Bounds = screen.Bounds;
        DpiChanged += (_, _) => BeginInvoke(() => Bounds = screen.Bounds);
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Theme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        layout.Controls.Add(new Label
        {
            Text = title, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomCenter,
            ForeColor = Theme.Text, Font = new Font("Segoe UI", 40, FontStyle.Bold),
            Padding = new Padding(0, 0, 0, 30),
        }, 0, 0);
        layout.Controls.Add(new Label
        {
            Text = body, Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopCenter,
            ForeColor = Theme.Body, Font = new Font("Segoe UI", 22),
            Padding = new Padding(40, 30, 40, 0),
        }, 0, 1);
        var ok = new Button
        {
            Text = button, AutoSize = true, Anchor = AnchorStyles.Top,
            FlatStyle = FlatStyle.Flat, ForeColor = Theme.Text, Font = new Font("Segoe UI", 14),
            Padding = new Padding(20, 8, 20, 8),
        };
        ok.Click += (_, _) => Close();
        layout.Controls.Add(ok, 0, 2);
        Controls.Add(layout);
    }
}

static class Theme
{
    public static readonly Color Background = Color.FromArgb(18, 18, 24);
    public static readonly Color Text = Color.White;
    public static readonly Color Body = Color.FromArgb(215, 215, 225);
    public static readonly Color Muted = Color.FromArgb(170, 170, 185);
}

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PopupHost;

internal static class NativeMethods
{
    [DllImport("user32.dll")]
    internal static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    internal static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    internal struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    internal static readonly IntPtr HWND_TOPMOST = new(-1);
    internal const uint SWP_NOMOVE = 0x0002;
    internal const uint SWP_NOSIZE = 0x0001;
    internal const uint SWP_SHOWWINDOW = 0x0040;
    internal const int SW_MINIMIZE = 6;
}

/// <summary>
/// Full-screen notice that stays up until the user clicks the "Understood" button.
/// </summary>
public class WarningPopup : Form
{
    private readonly Label _messageLabel;
    private readonly Label _countdownLabel;
    private readonly Label _detailLabel;
    private readonly Button _okButton;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly System.Windows.Forms.Timer _checkTimer;
    private readonly string _processName;
    private readonly string _appName;
    private readonly string _closingTemplate;
    private readonly string _closedTemplate;
    private readonly string _closingNowText;
    private int _secondsRemaining;

    public WarningPopup(
        string appName,
        int totalSeconds,
        string message,
        string processName,
        string reason = "",
        string detail = "",
        string closingTemplate = "Closing {app} in {seconds} seconds...",
        string closedTemplate = "{app} was closed.",
        string closingNowText = "Closing...",
        string okText = "Understood",
        MoreTimeOptions? moreTime = null)
    {
        _secondsRemaining = totalSeconds;
        _processName = processName;
        _appName = appName;
        _closingTemplate = closingTemplate;
        _closedTemplate = closedTemplate;
        _closingNowText = closingNowText;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1280, 720);
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(30, 30, 46);

        _messageLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(reason) ? message : reason,
            ForeColor = Color.FromArgb(255, 200, 100),
            Font = new Font("Segoe UI", 40, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };

        _countdownLabel = new Label
        {
            Text = totalSeconds > 0
                ? FormatCountdown(totalSeconds)
                : FormatTemplate(closedTemplate, 0),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 28, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };

        _detailLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(detail) ? message : detail,
            ForeColor = Color.FromArgb(190, 190, 205),
            Font = new Font("Segoe UI", 18, FontStyle.Regular),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };

        _okButton = CreateButton(okText, Color.FromArgb(255, 200, 100), Color.FromArgb(30, 30, 46));
        _okButton.Click += (_, _) => Close();
        AcceptButton = _okButton;

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.None,
            BackColor = Color.Transparent
        };
        buttons.Controls.Add(_okButton);

        if (moreTime != null)
        {
            // Parent away: the child asks and the parent gets a notification.
            if (moreTime.CanAsk)
            {
                var askButton = CreateButton(moreTime.AskText, Color.FromArgb(60, 60, 90), Color.White);
                askButton.Click += (_, _) =>
                {
                    askButton.Enabled = false;
                    askButton.Text = moreTime.AskSentText;
                    // DeviceMon reads this line from our standard output and alerts the parent.
                    Console.Out.WriteLine(MoreTimeOptions.RequestSignal);
                    Console.Out.Flush();
                };
                buttons.Controls.Add(askButton);
            }

            // Parent here: open the dashboard on this PC. The notice closes so it does not cover the browser.
            if (IsLocalDashboardUrl(moreTime.DashboardUrl))
            {
                var parentButton = CreateButton(moreTime.ParentHereText, Color.FromArgb(60, 60, 90), Color.White);
                parentButton.Click += (_, _) =>
                {
                    try { Process.Start(new ProcessStartInfo(moreTime.DashboardUrl) { UseShellExecute = true }); }
                    catch { /* the notice still closes; the parent can open the dashboard by hand */ }
                    Close();
                };
                buttons.Controls.Add(parentButton);
            }
        }

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.Controls.Add(_messageLabel, 0, 1);
        layout.Controls.Add(_countdownLabel, 0, 2);
        layout.Controls.Add(_detailLabel, 0, 3);
        layout.Controls.Add(buttons, 0, 4);
        Controls.Add(layout);

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };

        // The popup stays up after the app is gone; it only updates the status text.
        _checkTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _checkTimer.Tick += (s, e) =>
        {
            if (!string.IsNullOrEmpty(_processName) && !IsProcessRunning(_processName))
            {
                _checkTimer.Stop();
                _timer.Stop();
                _countdownLabel.Text = FormatTemplate(_closedTemplate, 0);
            }
        };
        _checkTimer.Start();
        _timer.Tick += (s, e) =>
        {
            _secondsRemaining--;
            if (_secondsRemaining <= 0)
            {
                _timer.Stop();
                _countdownLabel.Text = string.IsNullOrEmpty(_processName)
                    ? FormatTemplate(_closedTemplate, 0)
                    : _closingNowText;
            }
            else
            {
                _countdownLabel.Text = FormatCountdown(_secondsRemaining);
            }
        };
        if (totalSeconds > 0)
            _timer.Start();
    }

    private static Button CreateButton(string text, Color back, Color fore)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(260, 70),
            Padding = new Padding(16, 0, 16, 0),
            Margin = new Padding(12, 0, 12, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = fore,
            Font = new Font("Segoe UI", 16, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private static bool IsLocalDashboardUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;

    private static bool IsProcessRunning(string processName)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(processName));
        try { return processes.Length > 0; }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }
    }

    private string FormatCountdown(int seconds) => FormatTemplate(_closingTemplate, seconds);

    private string FormatTemplate(string template, int seconds) =>
        template
            .Replace("{app}", _appName)
            .Replace("{seconds}", seconds.ToString());

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // Minimize the foreground window only if it's fullscreen
        var fg = NativeMethods.GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != Handle)
        {
            if (NativeMethods.GetWindowRect(fg, out var rect))
            {
                var screenW = Screen.PrimaryScreen?.Bounds.Width ?? 0;
                var screenH = Screen.PrimaryScreen?.Bounds.Height ?? 0;
                var w = rect.Right - rect.Left;
                var h = rect.Bottom - rect.Top;
                if (w >= screenW && h >= screenH)
                    NativeMethods.ShowWindow(fg, NativeMethods.SW_MINIMIZE);
            }
        }

        TopMost = true;
        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
        BringToFront();
        Activate();
        _okButton.Focus();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _checkTimer.Stop();
        _timer.Stop();
        base.OnFormClosing(e);
    }
}

/// <summary>The "ask for more time" buttons of a limit notice.</summary>
public sealed record MoreTimeOptions(
    bool CanAsk, string AskText, string AskSentText, string ParentHereText, string DashboardUrl)
{
    /// <summary>Line written to standard output when the child asks; DeviceMon reads it.</summary>
    public const string RequestSignal = "request-time";
}

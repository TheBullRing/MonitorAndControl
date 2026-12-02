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
        string okText = "Understood")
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

        _okButton = new Button
        {
            Text = okText,
            Size = new Size(260, 70),
            Anchor = AnchorStyles.None,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(255, 200, 100),
            ForeColor = Color.FromArgb(30, 30, 46),
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _okButton.FlatAppearance.BorderSize = 0;
        _okButton.Click += (_, _) => Close();
        AcceptButton = _okButton;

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
        layout.Controls.Add(_okButton, 0, 4);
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

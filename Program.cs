using System.Drawing.Drawing2D;
using System.Media;
using System.Runtime.InteropServices;

namespace GotifyWindows;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "GotifyWindows.SingleInstance", out bool isNew);
        if (!isNew) return;
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayContext());
    }
}

class TrayContext : ApplicationContext
{
    readonly AppSettings _settings = AppSettings.Load();
    readonly NotifyIcon _tray;
    readonly ToolStripMenuItem _status = new("Starting...") { Enabled = false };
    readonly Control _ui = new();
    readonly System.Windows.Forms.Timer _trayClickTimer = new();
    readonly List<RecentEntry> _recent = new();
    GotifyClient? _client;
    SettingsForm? _form;
    Icon? _trayIcon;
    bool _announce;

    public TrayContext()
    {
        _ui.CreateControl();
        _ = _ui.Handle;
        var menu = new ContextMenuStrip();
        menu.Items.Add(_status);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Settings...", null, (_, _) => ShowSettings());
        menu.Items.Add("Send test popup", null, (_, _) => ShowToast(new GotifyMessage("Test", "Gotify notifications are working.", 5, "Gotify")));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Exit());

        _trayIcon = MakeIcon(false);
        _tray = new NotifyIcon { Icon = _trayIcon, Text = "Gotify", ContextMenuStrip = menu, Visible = true };
        _trayClickTimer.Interval = SystemInformation.DoubleClickTime;
        _trayClickTimer.Tick += (_, _) =>
        {
            _trayClickTimer.Stop();
            ShowRecent();
        };
        _tray.Click += (_, _) =>
        {
            _trayClickTimer.Stop();
            _trayClickTimer.Start();
        };
        _tray.DoubleClick += (_, _) =>
        {
            _trayClickTimer.Stop();
            ShowSettings();
        };

        _settings.ApplyAutostart();
        Connect();
        if (string.IsNullOrEmpty(_settings.ServerUrl)) ShowSettings();
    }

    void Connect()
    {
        _client?.Dispose();
        _client = new GotifyClient(_settings);
        _client.StatusChanged += s => _ui.BeginInvoke(() =>
        {
            _status.Text = s;
            if (_announce && (s == "Connected" || s.StartsWith("Disconnected") || s == "Not configured"))
            {
                _announce = false;
                ShowToast(new GotifyMessage(s == "Connected" ? "Connected" : "Connection problem",
                    s == "Connected" ? "Listening for Gotify notifications." : s, 5, "Gotify"));
            }
            _tray.Text = ("Gotify - " + s).Length > 63 ? ("Gotify - " + s)[..63] : "Gotify - " + s;
        });
        _client.MessageReceived += m => _ui.BeginInvoke(() => AddMessage(m));
        _client.Start();
    }

    void AddMessage(GotifyMessage message)
    {
        var entry = new RecentEntry(message);
        _recent.Add(entry);
        if (_recent.Count > 100) _recent.RemoveAt(0);
        UpdateUnreadIcon();
        ShowToast(message, () => MarkSeen(entry));
    }

    void ShowRecent()
    {
        var entries = _recent.TakeLast(_settings.RecentCount).ToArray();
        foreach (var entry in _recent) entry.Seen = true;
        UpdateUnreadIcon();

        foreach (var entry in entries.Reverse())
            ShowToast(entry.Message, () => MarkSeen(entry), false);
    }

    void MarkSeen(RecentEntry entry)
    {
        entry.Seen = true;
        UpdateUnreadIcon();
    }

    void UpdateUnreadIcon()
    {
        var hasUnread = _recent.Any(entry => !entry.Seen);
        var icon = MakeIcon(hasUnread);
        var oldIcon = _trayIcon;
        _trayIcon = icon;
        _tray.Icon = icon;
        oldIcon?.Dispose();
    }

    void ShowToast(GotifyMessage m, Action? onSeen = null, bool playSound = true)
    {
        if (playSound && _settings.PlaySound) SystemSounds.Asterisk.Play();
        new ToastForm(m, _settings.PopupSeconds, onSeen).Show();
    }

    void ShowSettings()
    {
        if (_form is { IsDisposed: false }) { _form.Activate(); return; }
        _form = new SettingsForm(_settings, () => { _announce = true; Connect(); });
        _form.Show();
        _form.Activate();
    }

    void Exit()
    {
        _client?.Dispose();
        _trayClickTimer.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _trayIcon?.Dispose();
        Application.Exit();
    }

    static Icon MakeIcon(bool unread)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(Color.FromArgb(0, 150, 220));
            g.FillEllipse(b, 1, 1, 30, 30);
            using var f = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
            g.DrawString("G", f, Brushes.White, 6, 5);
            if (unread)
            {
                using var badge = new SolidBrush(Color.OrangeRed);
                g.FillEllipse(badge, 20, 1, 11, 11);
                g.DrawEllipse(Pens.White, 20, 1, 11, 11);
            }
        }
        var handle = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DestroyIcon(IntPtr hIcon);

    sealed class RecentEntry(GotifyMessage message)
    {
        public GotifyMessage Message { get; } = message;
        public bool Seen { get; set; }
    }
}

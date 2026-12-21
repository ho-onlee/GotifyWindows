using System.Drawing.Drawing2D;
using System.Media;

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
    GotifyClient? _client;
    SettingsForm? _form;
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

        _tray = new NotifyIcon { Icon = MakeIcon(), Text = "Gotify", ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => ShowSettings();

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
        _client.MessageReceived += m => _ui.BeginInvoke(() => ShowToast(m));
        _client.Start();
    }

    void ShowToast(GotifyMessage m)
    {
        if (_settings.PlaySound) SystemSounds.Asterisk.Play();
        new ToastForm(m, _settings.PopupSeconds).Show();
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
        _tray.Visible = false;
        _tray.Dispose();
        Application.Exit();
    }

    static Icon MakeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(Color.FromArgb(0, 150, 220));
            g.FillEllipse(b, 1, 1, 30, 30);
            using var f = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
            g.DrawString("G", f, Brushes.White, 6, 5);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}

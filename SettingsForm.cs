namespace GotifyWindows;

public class SettingsForm : Form
{
    readonly TextBox _url = new() { Width = 280 };
    readonly TextBox _token = new() { Width = 280, UseSystemPasswordChar = true };
    readonly NumericUpDown _secs = new() { Minimum = 1, Maximum = 60, Width = 60 };
    readonly NumericUpDown _recentCount = new() { Minimum = 1, Maximum = 20, Width = 60 };
    readonly NumericUpDown _prio = new() { Minimum = 0, Maximum = 10, Width = 60 };
    readonly CheckBox _sound = new() { Text = "Play sound", AutoSize = true };
    readonly CheckBox _boot = new() { Text = "Launch on Windows startup", AutoSize = true };

    public SettingsForm(AppSettings s, Action onSaved)
    {
        Text = "Gotify Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        _url.Text = s.ServerUrl;
        _token.Text = s.ClientToken;
        _secs.Value = Math.Clamp(s.PopupSeconds, 1, 60);
        _recentCount.Value = Math.Clamp(s.RecentCount, 1, 20);
        _prio.Value = Math.Clamp(s.MinPriority, 0, 10);
        _sound.Checked = s.PlaySound;
        _boot.Checked = s.LaunchOnBoot;

        var show = new CheckBox { Text = "Show", AutoSize = true };
        show.CheckedChanged += (_, _) => _token.UseSystemPasswordChar = !show.Checked;
        var save = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        cancel.Click += (_, _) => Close();
        var test = new Button { Text = "Test connection", AutoSize = true };
        var result = new Label { AutoSize = false, Width = 440, Height = 36, Margin = new Padding(3, 6, 3, 6) };
        test.Click += async (_, _) =>
        {
            test.Enabled = false;
            result.ForeColor = SystemColors.ControlText;
            result.Text = "Testing...";
            var (ok, msg) = await GotifyClient.TestAsync(_url.Text, _token.Text);
            result.ForeColor = ok ? Color.Green : Color.Firebrick;
            result.Text = (ok ? "✔ " : "✘ ") + msg;
            test.Enabled = true;
        };
        save.Click += (_, _) =>
        {
            s.ServerUrl = _url.Text.Trim();
            s.ClientToken = _token.Text.Trim();
            s.PopupSeconds = (int)_secs.Value;
            s.RecentCount = (int)_recentCount.Value;
            s.MinPriority = (int)_prio.Value;
            s.PlaySound = _sound.Checked;
            s.LaunchOnBoot = _boot.Checked;
            s.Save();
            onSaved();
            Close();
        };
        AcceptButton = save;
        CancelButton = cancel;

        var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 3 };
        void Row(string label, Control c, Control? extra = null)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 12, 6) });
            t.Controls.Add(c);
            if (extra != null) t.Controls.Add(extra); else t.Controls.Add(new Label());
        }
        Row("Server URL (e.g. https://gotify.example.com)", _url);
        Row("Client token", _token, show);
        Row("Popup duration (seconds)", _secs);
        Row("Recent entries to show", _recentCount);
        Row("Minimum priority", _prio);
        t.Controls.Add(_sound); t.SetColumnSpan(_sound, 3);
        t.Controls.Add(_boot); t.SetColumnSpan(_boot, 3);
        t.Controls.Add(result); t.SetColumnSpan(result, 3);
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Right };
        buttons.Controls.AddRange(new Control[] { cancel, save, test });
        t.Controls.Add(buttons); t.SetColumnSpan(buttons, 3);
        Controls.Add(t);
    }
}

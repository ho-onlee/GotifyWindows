using System.Runtime.InteropServices;

namespace GotifyWindows;

// Steam-style popup that slides up from the bottom-right corner without stealing focus.
public class ToastForm : Form
{
    static readonly List<ToastForm> Active = new();
    readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    readonly System.Windows.Forms.Timer _life = new();
    readonly Action? _onSeen;
    int _targetY;
    int? _mouseDownX;
    bool _closing;

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE | TOOLWINDOW | TOPMOST
            return cp;
        }
    }

    public ToastForm(GotifyMessage msg, int seconds, Action? onSeen = null)
    {
        _onSeen = onSeen;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Size = new Size(340, 96);
        BackColor = Color.FromArgb(27, 40, 56);
        Cursor = Cursors.Hand;

        var accent = new Panel { Dock = DockStyle.Left, Width = 5, BackColor = msg.Priority >= 8 ? Color.OrangeRed : Color.FromArgb(102, 192, 244) };
        var app = new Label
        {
            Text = msg.AppName.ToUpperInvariant(), ForeColor = Color.FromArgb(102, 192, 244),
            Font = new Font("Segoe UI", 8f, FontStyle.Bold), Left = 16, Top = 8, Width = 300, Height = 16
        };
        var title = new Label
        {
            Text = msg.Title, ForeColor = Color.White, AutoEllipsis = true,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Left = 16, Top = 26, Width = 310, Height = 22
        };
        var body = new Label
        {
            Text = msg.Message, ForeColor = Color.FromArgb(190, 200, 210), AutoEllipsis = true,
            Font = new Font("Segoe UI", 9f), Left = 16, Top = 50, Width = 310, Height = 40
        };
        Controls.AddRange(new Control[] { accent, app, title, body });
        foreach (Control c in Controls) AttachInteraction(c);
        AttachInteraction(this);

        var wa = Screen.PrimaryScreen!.WorkingArea;
        int stackY = wa.Bottom - 12;
        foreach (var t in Active) stackY -= t.Height + 8;
        _targetY = stackY - Height;
        Location = new Point(wa.Right - Width - 12, wa.Bottom);
        Active.Add(this);

        _anim.Tick += (_, _) =>
        {
            int dest = _closing ? Screen.PrimaryScreen!.WorkingArea.Bottom + 10 : _targetY;
            int step = Math.Max(2, Math.Abs(dest - Top) / 4);
            Top += Math.Sign(dest - Top) * Math.Min(step, Math.Abs(dest - Top));
            if (Top == dest && _closing) { _anim.Stop(); Close(); }
        };
        _life.Interval = Math.Max(1, seconds) * 1000;
        _life.Tick += (_, _) => Dismiss();
        Shown += (_, _) => { _anim.Start(); _life.Start(); };
        FormClosed += (_, _) => { Active.Remove(this); Reflow(); };
    }

    void AttachInteraction(Control control)
    {
        control.MouseDown += (_, e) => _mouseDownX = control.PointToScreen(e.Location).X;
        control.MouseUp += (_, e) =>
        {
            if (_mouseDownX is int startX && Math.Abs(control.PointToScreen(e.Location).X - startX) >= 50)
                Dismiss(true);
            _mouseDownX = null;
        };
        control.Click += (_, _) => Dismiss(true);
    }

    void Dismiss(bool seen = false)
    {
        if (_closing) return;
        _life.Stop();
        _closing = true;
        if (seen) _onSeen?.Invoke();
        _anim.Start();
    }

    static void Reflow()
    {
        var wa = Screen.PrimaryScreen!.WorkingArea;
        int y = wa.Bottom - 12;
        foreach (var t in Active)
        {
            y -= t.Height;
            t._targetY = y;
            y -= 8;
            if (!t._closing) t._anim.Start();
        }
    }
}

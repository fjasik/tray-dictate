using System.Drawing;
using System.Windows.Forms;

namespace TrayDictate.Ui;

/// <summary>A small hint bar at the top of the screen. It never takes focus and clicks pass through it.</summary>
sealed class Banner : Form
{
    const int WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;
    readonly Label _label = new() { AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 11f), Padding = new Padding(16, 9, 16, 9) };
    readonly System.Windows.Forms.Timer _hide = new();

    public Banner()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(32, 32, 36);
        Opacity = 0.94;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Controls.Add(_label);
        _hide.Tick += (_, _) => { _hide.Stop(); Hide(); };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    public void ShowMessage(string text, TimeSpan duration)
    {
        _label.Text = text;
        PerformLayout();
        var screen = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(screen.Left + (screen.Width - PreferredSize.Width) / 2, screen.Top + 12);
        if (!Visible) Show();
        _hide.Stop();
        _hide.Interval = (int)duration.TotalMilliseconds;
        _hide.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _hide.Dispose();
        base.Dispose(disposing);
    }
}

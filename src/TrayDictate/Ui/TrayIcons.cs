using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace TrayDictate.Ui;

enum TrayState { Idle, Recording, Finishing, Error }

/// <summary>Tray icons are drawn at runtime so state colours need no image assets.</summary>
static class TrayIcons
{
    static readonly Dictionary<TrayState, Icon> Cache = new();

    public static Icon For(TrayState state)
    {
        if (Cache.TryGetValue(state, out var icon)) return icon;
        icon = Draw(state);
        Cache[state] = icon;
        return icon;
    }

    static Icon Draw(TrayState state)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var fill = state switch
            {
                TrayState.Recording => Color.FromArgb(220, 38, 38),
                TrayState.Finishing => Color.FromArgb(234, 179, 8),
                TrayState.Error => Color.FromArgb(220, 38, 38),
                _ => Color.FromArgb(140, 140, 140),
            };
            // A microphone capsule on a stand, readable at 16 px.
            using var brush = new SolidBrush(fill);
            using var pen = new Pen(fill, 3f);
            using var capsule = Rounded(new RectangleF(10, 2, 12, 19), 6);
            g.FillPath(brush, capsule);
            g.DrawArc(pen, 5, 8, 22, 18, 0, 180);
            g.DrawLine(pen, 16, 26, 16, 30);
            g.DrawLine(pen, 10, 30, 22, 30);
            if (state == TrayState.Error)
            {
                using var white = new SolidBrush(Color.White);
                using var font = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel);
                g.DrawString("!", font, white, 12.5f, 2.5f);
            }
        }
        var handle = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(handle).Clone();
        DestroyIcon(handle);
        return icon;
    }

    static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        var d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    [DllImport("user32")] static extern bool DestroyIcon(IntPtr handle);
}

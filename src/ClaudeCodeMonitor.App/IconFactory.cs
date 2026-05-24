namespace ClaudeCodeMonitor.App;

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ClaudeCodeMonitor.Core;

internal static class IconFactory
{
    private const int IconSize = 16;

    public static Icon Create(MonitorStatusKind kind, int frame = 0)
    {
        using var bitmap = new Bitmap(IconSize, IconSize, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);

        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        DrawFrame(graphics, kind, frame);

        var iconHandle = bitmap.GetHicon();
        try
        {
            using var icon = Icon.FromHandle(iconHandle);
            return (Icon)icon.Clone();
        }
        finally
        {
            DestroyIcon(iconHandle);
        }
    }

    private static void DrawFrame(Graphics graphics, MonitorStatusKind kind, int frame)
    {
        if (kind == MonitorStatusKind.WaitingPermission && frame % 2 == 1)
        {
            DrawCircle(graphics, Color.Black, Color.DarkGoldenrod);
            using var accentBrush = new SolidBrush(Color.Gold);
            graphics.FillEllipse(accentBrush, 5, 5, 6, 6);
            return;
        }

        var (fill, border) = kind switch
        {
            MonitorStatusKind.Running => (Color.LimeGreen, Color.ForestGreen),
            MonitorStatusKind.WaitingPermission => (Color.Gold, Color.Goldenrod),
            MonitorStatusKind.Idle => (Color.Gray, Color.DimGray),
            MonitorStatusKind.Error => (Color.Crimson, Color.DarkRed),
            _ => (Color.Crimson, Color.DarkRed)
        };

        DrawCircle(graphics, fill, border);
    }

    private static void DrawCircle(Graphics graphics, Color fill, Color border)
    {
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, 2);

        graphics.FillEllipse(brush, 2, 2, 12, 12);
        graphics.DrawEllipse(pen, 2, 2, 12, 12);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}

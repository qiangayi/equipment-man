using System.Drawing.Drawing2D;

namespace EquipmentMan.App;

/// <summary>统一的配色与绘制小工具。</summary>
internal static class Theme
{
    public static readonly Color Surface = Color.FromArgb(28, 28, 30);
    public static readonly Color Surface2 = Color.FromArgb(35, 35, 38);
    public static readonly Color Surface3 = Color.FromArgb(43, 43, 47);
    public static readonly Color Slot = Color.FromArgb(45, 45, 45);
    public static readonly Color SlotOffline = Color.FromArgb(38, 38, 38);
    public static readonly Color Text = Color.FromArgb(235, 235, 235);
    public static readonly Color TextMuted = Color.FromArgb(150, 150, 150);
    public static readonly Color Accent = Color.FromArgb(96, 205, 255);
    public static readonly Color Good = Color.FromArgb(110, 220, 160);
    public static readonly Color Warn = Color.FromArgb(245, 200, 90);
    public static readonly Color Critical = Color.FromArgb(240, 110, 110);

    public static Color BatteryColor(int? percent, int warn = 20, int critical = 10) => percent switch
    {
        null => TextMuted,
        var p when p <= critical => Critical,
        var p when p <= warn => Warn,
        _ => Good,
    };

    public static GraphicsPath Rounded(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var d = Math.Max(2, radius * 2);
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void EnableDoubleBuffer(Control control)
    {
        typeof(Control)
            .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(control, true);
    }
}

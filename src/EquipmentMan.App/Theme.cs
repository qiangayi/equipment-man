using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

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

    /// <summary>Win11 深色标题栏，和界面配色统一。</summary>
    public static void UseDarkTitleBar(Form form)
    {
        void Apply()
        {
            try
            {
                var enabled = 1;
                DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int));
            }
            catch
            {
                // 老系统没有这个属性，忽略。
            }
        }

        if (form.IsHandleCreated)
        {
            Apply();
        }
        else
        {
            form.HandleCreated += (_, _) => Apply();
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    /// <summary>把容器自带的滚动条换成暗色，避免白条突兀。</summary>
    public static void UseDarkScrollbars(Control control)
    {
        void Apply()
        {
            try
            {
                SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            }
            catch
            {
                // 主题接口失败不影响功能。
            }
        }

        if (control.IsHandleCreated)
        {
            Apply();
        }
        else
        {
            control.HandleCreated += (_, _) => Apply();
        }
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(nint hWnd, string? subAppName, string? subIdList);

    /// <summary>滚动条是容器的子窗口，必须逐个找出来换主题，只给容器设置没用。</summary>
    public static void ApplyScrollbarTheme(Control control)
    {
        if (!control.IsHandleCreated)
        {
            return;
        }

        try
        {
            EnumChildWindows(control.Handle, (handle, _) =>
            {
                var name = new System.Text.StringBuilder(64);
                GetClassName(handle, name, name.Capacity);
                if (name.ToString().Contains("ScrollBar", StringComparison.OrdinalIgnoreCase))
                {
                    SetWindowTheme(handle, "DarkMode_Explorer", null);
                }

                return true;
            }, 0);
        }
        catch
        {
            // 主题失败不影响功能。
        }
    }

    private delegate bool EnumChildProc(nint handle, nint param);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint parent, EnumChildProc callback, nint param);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, System.Text.StringBuilder name, int count);

    public static void EnableDoubleBuffer(Control control)
    {
        typeof(Control)
            .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(control, true);
    }
}

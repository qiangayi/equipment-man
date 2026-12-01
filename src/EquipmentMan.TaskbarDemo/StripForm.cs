using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace EquipmentMan.TaskbarDemo;

/// <summary>
/// 任务栏嵌入的最小验证：把窗口 SetParent 到 Shell_TrayWnd，画两个假设备槽。
/// 锚点 --anchor=left|tray，偏移 --offset=N（96 DPI 下的像素）。
/// </summary>
internal sealed class StripForm : Form
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const int WsChild = 0x40000000;
    private const int WsVisible = 0x10000000;
    private const int WsClipSiblings = 0x04000000;
    private const int WsExLayered = 0x00080000;
    private const uint LwaAlpha = 0x00000002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    private readonly string _anchor;
    private readonly int _offset;
    private readonly System.Windows.Forms.Timer _guard = new() { Interval = 2000 };
    private nint _taskbar;
    private int _createdMessage;

    public StripForm(string anchor, int offset)
    {
        _anchor = anchor;
        _offset = offset;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(32, 32, 32);
        DoubleBuffered = true;
        Text = "设备面板 · 任务栏条 Demo";

        _guard.Tick += (_, _) => EnsureAttached();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WsExLayered;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetLayeredWindowAttributes(Handle, 0, 255, LwaAlpha);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _createdMessage = RegisterWindowMessage("TaskbarCreated");
        Attach();
        _guard.Start();
    }

    protected override void WndProc(ref Message m)
    {
        if (_createdMessage != 0 && m.Msg == _createdMessage)
        {
            BeginInvoke(Attach);
        }

        base.WndProc(ref m);
    }

    private void EnsureAttached()
    {
        if (_taskbar == 0 || !IsWindow(_taskbar) || GetParent(Handle) != _taskbar)
        {
            Attach();
        }
    }

    private void Attach()
    {
        _taskbar = FindWindow("Shell_TrayWnd", null);
        if (_taskbar == 0)
        {
            return;
        }

        if (GetParent(Handle) == _taskbar)
        {
            Reposition();
            return;
        }

        SetParent(Handle, _taskbar);

        var style = GetWindowLongPtr(Handle, GwlStyle).ToInt64();
        style |= WsChild | WsVisible | WsClipSiblings;
        style &= ~unchecked((long)0x80000000);
        SetWindowLongPtr(Handle, GwlStyle, new nint(style));

        // Win11 任务栏是 XAML 合成层，普通 GDI 子窗口会被合成面盖住；
        // 分层样式在建窗口时就要带上（CreateParams），事后补设无效。
        Reposition();
    }

    private void Reposition()
    {
        if (_taskbar == 0)
        {
            return;
        }

        GetWindowRect(_taskbar, out var bar);
        var dpi = GetDpiForWindow(_taskbar);
        var scale = dpi <= 0 ? 1.0 : dpi / 96.0;

        var width = (int)Math.Round(152 * scale);
        var height = Math.Max(24, bar.Bottom - bar.Top - (int)Math.Round(8 * scale));

        int x;
        if (_anchor.Equals("tray", StringComparison.OrdinalIgnoreCase))
        {
            var tray = FindWindowEx(_taskbar, 0, "TrayNotifyWnd", null);
            var right = bar.Right - (int)Math.Round(16 * scale);
            if (tray != 0 && GetWindowRect(tray, out var trayRect))
            {
                right = trayRect.Left;
            }

            x = right - width;
        }
        else
        {
            x = bar.Left + (int)Math.Round(_offset * scale);
        }

        var y = bar.Top + (bar.Bottom - bar.Top - height) / 2;
        SetWindowPos(Handle, 0, x - bar.Left, y - bar.Top, width, height, SwpNoZOrder | SwpNoActivate);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        var scale = DeviceDpi / 96f;
        var slotWidth = (ClientSize.Width - 3 * (int)(6 * scale)) / 2;
        var slotHeight = ClientSize.Height - (int)(8 * scale);

        DrawSlot(g, new Rectangle((int)(6 * scale), (int)(4 * scale), slotWidth, slotHeight), "70", Color.FromArgb(120, 220, 160), scale);
        DrawSlot(g, new Rectangle((int)(6 * scale) * 2 + slotWidth, (int)(4 * scale), slotWidth, slotHeight), "—", Color.FromArgb(140, 140, 140), scale);
    }

    private static void DrawSlot(Graphics g, Rectangle rect, string text, Color accent, float scale)
    {
        using var path = Rounded(rect, (int)(6 * scale));
        using var fill = new SolidBrush(Color.FromArgb(48, 48, 48));
        g.FillPath(fill, path);

        var radius = (int)(4 * scale);
        using var dot = new SolidBrush(accent);
        g.FillEllipse(dot, rect.Left + (int)(7 * scale), rect.Top + (rect.Height - radius * 2) / 2, radius * 2, radius * 2);

        using var font = new Font("Segoe UI", 9f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Color.FromArgb(235, 235, 235));
        var label = text == "—" ? "—" : text + "%";
        var size = g.MeasureString(label, font);
        g.DrawString(label, font, brush, rect.Right - (int)(8 * scale) - size.Width, rect.Top + (rect.Height - size.Height) / 2);
    }

    private static GraphicsPath Rounded(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Right)
        {
            Close();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string? className, string? windowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint after, string? className, string? windowName);

    [DllImport("user32.dll")]
    private static extern nint SetParent(nint child, nint newParent);

    [DllImport("user32.dll")]
    private static extern nint GetParent(nint child);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hWnd, int index, nint value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hWnd, nint after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hWnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string message);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetLayeredWindowAttributes(nint hWnd, uint colorKey, byte alpha, uint flags);
}

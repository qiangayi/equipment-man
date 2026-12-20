using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using EquipmentMan.App.Controls;
using EquipmentMan.Core;

namespace EquipmentMan.App;

/// <summary>
/// 任务栏条：作为 Shell_TrayWnd 的子窗口贴在任务栏上。
/// WS_EX_LAYERED 必须在 CreateParams 里声明，否则 Windows 11 的 XAML 任务栏会把它整块盖住。
/// </summary>
internal sealed class TaskbarStrip : Form
{
    private const int GwlStyle = -16;
    private const int WsChild = 0x40000000;
    private const int WsVisible = 0x10000000;
    private const int WsClipSiblings = 0x04000000;
    private const int WsExLayered = 0x00080000;
    private const uint LwaColorKey = 0x00000001;

    // 用色键做透明：窗口背景涂成这个颜色，Windows 把它当透明区，任务栏就从缝隙里透出来。
    // 颜色取接近任务栏的深色，圆角抗锯齿的边缘不会出现明显的彩色描边。
    private static readonly Color KeyColor = Color.FromArgb(18, 18, 20);
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    private const int SlotWidth = 116;

    /// <summary>已连接但没电量读数的设备要多显示"已连接"三个字，槽位加宽一点，避免设备名被挤掉。</summary>
    private static int SlotWidthFor(DeviceSnapshot device) =>
        SlotWidth + (device.IsConnected && device.BatteryPercent is null ? 20 : 0);
    private const int SlotGap = 6;
    private const int SlotPadding = 6;
    private const int MaxAnchorOffset = 800;

    private readonly Action _openPanel;
    private readonly Action _openSettings;
    private readonly Action _exit;
    private readonly System.Windows.Forms.Timer _guard = new() { Interval = 2000 };
    private readonly System.Windows.Forms.Timer _pulse = new() { Interval = 110 };
    private float _pulsePhase;

    private IReadOnlyList<DeviceSnapshot> _devices = [];
    private int _anchorOffset = 56;
    private bool _positioned;
    private nint _taskbar;
    private int _createdMessage;

    public TaskbarStrip(Action openPanel, Action openSettings, Action exit)
    {
        _openPanel = openPanel;
        _openSettings = openSettings;
        _exit = exit;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        // 挂上任务栏之前放在屏幕外，避免开机瞬间以浮动窗口形式出现在桌面上。
        Location = new Point(-30000, -30000);
        BackColor = KeyColor;
        DoubleBuffered = true;
        Text = "设备面板";
        ContextMenuStrip = BuildMenu();

        _guard.Tick += (_, _) => EnsureAttached();

        // 连接中：光点呼吸，靠定时器驱动重绘。
        _pulse.Tick += (_, _) =>
        {
            _pulsePhase += 0.14f;
            if (_pulsePhase > 1f)
            {
                _pulsePhase = 0f;
            }

            Invalidate();
        };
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
        var key = (uint)(KeyColor.R | KeyColor.G << 8 | KeyColor.B << 16);
        SetLayeredWindowAttributes(Handle, key, 0, LwaColorKey);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _createdMessage = RegisterWindowMessage("TaskbarCreated");
        Attach();
        _guard.Start();
    }

    /// <summary>任务栏条相对任务栏左端的偏移，0 表示紧贴左端。</summary>
    public void SetAnchorOffset(int pixels)
    {
        var clamped = Math.Clamp(pixels, 0, MaxAnchorOffset);
        if (clamped == _anchorOffset)
        {
            return;
        }

        _anchorOffset = clamped;
        Reposition();
    }

    public void SetDevices(IReadOnlyList<DeviceSnapshot> devices)
    {
        if (_positioned && DeviceList.IsSame(_devices, devices))
        {
            return;
        }

        _devices = devices;
        _positioned = true;
        Reposition();
        Invalidate();

        if (_devices.Any(device => device.Busy))
        {
            if (!_pulse.Enabled)
            {
                _pulse.Start();
            }
        }
        else if (_pulse.Enabled)
        {
            _pulse.Stop();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (_createdMessage != 0 && m.Msg == _createdMessage)
        {
            BeginInvoke(Attach);
        }

        base.WndProc(ref m);
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = DarkMenu.Create();
        menu.Items.Add(DarkMenu.Item("打开面板", (_, _) => _openPanel()));
        menu.Items.Add(DarkMenu.Item("设置", (_, _) => _openSettings()));
        menu.Items.Add(DarkMenu.Separator());
        menu.Items.Add(DarkMenu.Item("退出", (_, _) => _exit()));
        return menu;
    }

    public bool IsAttached
    {
        get
        {
            try
            {
                return _taskbar != 0 && IsWindow(_taskbar) && Handle != 0 && GetParent(Handle) == _taskbar;
            }
            catch
            {
                return false;
            }
        }
    }

    private void EnsureAttached()
    {
        try
        {
            if (_taskbar == 0 || !IsWindow(_taskbar) || GetParent(Handle) != _taskbar)
            {
                Attach();
            }
        }
        catch
        {
            // 任务栏重建时窗口可能已销毁，交给外层重建。
        }
    }

    private void Attach()
    {
        _taskbar = FindWindow("Shell_TrayWnd", null);
        // 不要用 Visible 开关来隐藏/显示：任务栏没就绪时窗口留在屏幕外即可。
        // Form.Visible 从 false 变 true 会让 WinForms 把外部 SetParent 设的父窗口清掉。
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

        Reposition();
        AppLog.Info("任务栏条已挂载");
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

        var count = Math.Max(1, _devices.Count);
        var content = 0;
        foreach (var item in _devices)
        {
            content += SlotWidthFor(item);
        }

        if (_devices.Count == 0)
        {
            content = SlotWidth;
        }

        var width = (int)Math.Round((SlotPadding * 2 + content + (count - 1) * SlotGap) * scale);
        var height = Math.Max(24, bar.Bottom - bar.Top - (int)Math.Round(10 * scale));

        var x = bar.Left + (int)Math.Round(_anchorOffset * scale);
        var y = bar.Top + (bar.Bottom - bar.Top - height) / 2;

        SetWindowPos(Handle, 0, x - bar.Left, y - bar.Top, width, height, SwpNoZOrder | SwpNoActivate);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        var scale = DeviceDpi / 96f;
        var slotHeight = ClientSize.Height - (int)(8 * scale);
        var gap = (int)(SlotGap * scale);
        var left = (int)(SlotPadding * scale);

        if (_devices.Count == 0)
        {
            using var font = UiFont(11f * scale);
            using var brush = new SolidBrush(Theme.TextMuted);
            var text = "设备面板";
            var size = g.MeasureString(text, font);
            g.DrawString(text, font, brush, (ClientSize.Width - size.Width) / 2, (ClientSize.Height - size.Height) / 2);
            return;
        }

        var x = left;
        foreach (var device in _devices)
        {
            var slotWidth = (int)(SlotWidthFor(device) * scale);
            var rect = new Rectangle(x, (int)(4 * scale), slotWidth, slotHeight);
            DrawSlot(g, rect, device, scale);
            x += slotWidth + gap;
        }
    }

    private void DrawSlot(Graphics g, Rectangle rect, DeviceSnapshot device, float scale)
    {
        using var path = Theme.Rounded(rect, (int)(7 * scale));
        using var fill = new SolidBrush(device.IsConnected ? Theme.Slot : Theme.SlotOffline);
        g.FillPath(fill, path);

        var dotSize = device.Busy ? (int)(8 * scale) : (int)(7 * scale);
        // 已连接但系统没给电量时，别按"电量未知=灰"画成未连接的样子。
        var color = device.Busy
            ? Color.FromArgb(90 + (int)(150 * _pulsePhase), 96, 205, 255)
            : !device.IsConnected ? Theme.TextMuted
            : device.BatteryPercent is { } level ? Theme.BatteryColor(level) : Theme.Good;
        var dotLeft = rect.Left + (int)(9 * scale);
        using var dot = new SolidBrush(color);
        g.FillEllipse(dot, dotLeft, rect.Top + (rect.Height - dotSize) / 2, dotSize, dotSize);

        using var font = UiFont(10.5f * scale);

        // 右侧电量
        var percent = device.Busy
            ? "…"
            : device.IsConnected
                ? device.BatteryPercent is null ? "已连接" : device.BatteryText
                : device.BatteryText;
        var percentSize = TextRenderer.MeasureText(g, percent, font, Size.Empty, TextFormatFlags.NoPadding);
        var percentRect = new Rectangle(
            rect.Right - (int)(9 * scale) - percentSize.Width, rect.Top, percentSize.Width, rect.Height);
        TextRenderer.DrawText(g, percent, font, percentRect,
            device.Busy ? Theme.Accent
                : device.IsConnected ? (device.BatteryPercent is null ? Theme.Good : Theme.Text) : Theme.TextMuted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        // 中间是设备名，放不下就省略号
        var nameLeft = dotLeft + dotSize + (int)(5 * scale);
        var nameWidth = percentRect.Left - nameLeft - (int)(6 * scale);
        if (nameWidth <= 6)
        {
            return;
        }

        var nameRect = new Rectangle(nameLeft, rect.Top, nameWidth, rect.Height);
        TextRenderer.DrawText(g, device.Name, font, nameRect,
            device.IsConnected ? Theme.Text : Theme.TextMuted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private static Font UiFont(float size) => new("Microsoft YaHei UI", size, FontStyle.Regular, GraphicsUnit.Pixel);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _guard.Dispose();
            _pulse.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left)
        {
            _openPanel();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string? className, string? windowName);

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

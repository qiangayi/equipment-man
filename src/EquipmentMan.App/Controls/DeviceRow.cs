using System.Drawing.Drawing2D;
using EquipmentMan.Core;

namespace EquipmentMan.App.Controls;

/// <summary>
/// 设备行：图标、名称、状态，右侧是电量条或连接按钮，全部自绘。
/// 只负责画和命中测试，业务动作通过事件抛给面板。
/// </summary>
internal sealed class DeviceRow : Control
{
    private bool _hover;
    private Rectangle _actionRect;

    public DeviceRow()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Height = 60;
        Cursor = Cursors.Default;
    }

    public event EventHandler? ActionInvoked;

    public DeviceSnapshot Device { get; private set; } = new("", "", DeviceKind.Other, false, null);

    public void SetDevice(DeviceSnapshot device)
    {
        Device = device;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _actionRect.Contains(e.Location))
        {
            ActionInvoked?.Invoke(this, EventArgs.Empty);
        }

        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.Rounded(rect, 10))
        using (var fill = new SolidBrush(_hover ? Theme.Surface3 : Theme.Surface2))
        {
            g.FillPath(fill, path);
        }

        var scale = DeviceDpi / 96f;
        var glyph = new Rectangle((int)(12 * scale), (Height - (int)(34 * scale)) / 2, (int)(34 * scale), (int)(34 * scale));
        DrawGlyph(g, glyph, scale);

        var textLeft = glyph.Right + (int)(11 * scale);
        var nameFont = new Font("Microsoft YaHei UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
        var subFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);

        var nameRect = new Rectangle(textLeft, (int)(9 * scale), Width - textLeft - (int)(90 * scale), (int)(20 * scale));
        TextRenderer.DrawText(
            g, Device.Name, nameFont, nameRect,
            Device.IsConnected ? Theme.Text : Color.FromArgb(201, 201, 207),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        DrawSubLine(g, new Point(textLeft, (int)(31 * scale)), subFont, scale);

        nameFont.Dispose();
        subFont.Dispose();

        if (Device.Busy)
        {
            // 连接中不画按钮，避免重复点击。
            DrawBusyBadge(g, scale);
        }
        else if (Device.CanControl)
        {
            DrawAction(g, scale);
        }
        else
        {
            DrawMeter(g, scale);
        }
    }

    private void DrawSubLine(Graphics g, Point origin, Font font, float scale)
    {
        var dotSize = Math.Max(4, (int)(5 * scale));
        var color = Device.Transport == Transport.Hid
            ? Color.FromArgb(183, 164, 255)
            : Device.IsConnected ? Theme.Good : Theme.TextMuted;

        using (var dot = new SolidBrush(color))
        {
            g.FillEllipse(dot, origin.X, origin.Y + (int)(6 * scale), dotSize, dotSize);
        }

        var x = origin.X + dotSize + (int)(6 * scale);

        if (Device.Transport == Transport.Hid)
        {
            var tagRect = new Rectangle(x, origin.Y, (int)(30 * scale), (int)(14 * scale));
            using (var tagPath = Theme.Rounded(tagRect, 4))
            using (var tagBrush = new SolidBrush(Color.FromArgb(36, 183, 164, 255)))
            {
                g.FillPath(tagBrush, tagPath);
            }

            var tagFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, "2.4G", tagFont, tagRect, Color.FromArgb(198, 184, 255),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            tagFont.Dispose();

            x = tagRect.Right + (int)(6 * scale);
            TextRenderer.DrawText(g, "刚读取", font, new Point(x, origin.Y), color, TextFormatFlags.NoPrefix);
            return;
        }

        if (Device.Busy)
        {
            TextRenderer.DrawText(g, "连接中…", font, new Point(x, origin.Y), Color.FromArgb(96, 205, 255), TextFormatFlags.NoPrefix);
            return;
        }

        if (Device.HasComponents)
        {
            // 分部件电量：左耳 / 右耳 / 充电盒（没有厂商协议时按序号标注）。
            var parts = Device.Components.Select(c => $"{c.Label} {(c.Percent is { } value ? value + "%" : "—")}");
            var joined = string.Join(" · ", parts);
            var width = Width - x - (int)(16 * scale);
            TextRenderer.DrawText(g, joined, font, new Rectangle(x, origin.Y, Math.Max(40, width), (int)(16 * scale)),
                Theme.TextMuted, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            return;
        }

        var text = Device.IsConnected
            ? (Device.BatteryPercent is null ? "已连接" : $"已连接 · {Device.BatteryText}")
            : "未连接";
        TextRenderer.DrawText(g, text, font, new Point(x, origin.Y), color, TextFormatFlags.NoPrefix);
    }

    private void DrawMeter(Graphics g, float scale)
    {
        var percent = Device.BatteryPercent ?? 0;
        var barWidth = (int)(52 * scale);
        var barHeight = Math.Max(3, (int)(4 * scale));
        var right = Width - (int)(14 * scale);
        var pctText = Device.BatteryText;
        var pctFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        var pctSize = TextRenderer.MeasureText(g, pctText, pctFont, Size.Empty, TextFormatFlags.NoPadding);

        var pctRect = new Rectangle(right - pctSize.Width, (Height - pctSize.Height) / 2, pctSize.Width, pctSize.Height);
        TextRenderer.DrawText(g, pctText, pctFont, pctRect, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        pctFont.Dispose();

        var barRect = new Rectangle(pctRect.Left - barWidth - (int)(8 * scale), (Height - barHeight) / 2, barWidth, barHeight);
        using (var trackPath = Theme.Rounded(barRect, barHeight / 2))
        using (var trackBrush = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
        {
            g.FillPath(trackBrush, trackPath);
        }

        var filled = Math.Max(2, (int)Math.Round(barRect.Width * percent / 100.0));
        var fillRect = new Rectangle(barRect.Left, barRect.Top, filled, barHeight);
        using (var fillPath = Theme.Rounded(fillRect, barHeight / 2))
        using (var fillBrush = new SolidBrush(Theme.BatteryColor(Device.BatteryPercent)))
        {
            g.FillPath(fillBrush, fillPath);
        }
    }

    private void DrawBusyBadge(Graphics g, float scale)
    {
        var width = (int)(62 * scale);
        var height = (int)(28 * scale);
        var rect = new Rectangle(Width - width - (int)(12 * scale), (Height - height) / 2, width, height);
        using var path = Theme.Rounded(rect, (int)(7 * scale));
        using var fill = new SolidBrush(Color.FromArgb(26, 96, 205, 255));
        g.FillPath(fill, path);

        var font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, "…", font, rect, Color.FromArgb(150, 210, 245),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        font.Dispose();
    }

    private void DrawAction(Graphics g, float scale)
    {
        var width = (int)(62 * scale);
        var height = (int)(28 * scale);
        _actionRect = new Rectangle(Width - width - (int)(12 * scale), (Height - height) / 2, width, height);

        var connected = Device.IsConnected;
        using var path = Theme.Rounded(_actionRect, (int)(7 * scale));

        if (connected)
        {
            using var fill = new SolidBrush(_hover ? Color.FromArgb(24, 255, 255, 255) : Color.Transparent);
            g.FillPath(fill, path);
        }
        else
        {
            using var fill = new SolidBrush(_hover ? Color.FromArgb(72, 150, 220, 255) : Color.FromArgb(52, 96, 205, 255));
            g.FillPath(fill, path);
            using var pen = new Pen(Color.FromArgb(90, 96, 205, 255));
            g.DrawPath(pen, path);
        }

        var font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(
            g, connected ? "断开" : "连接", font, _actionRect,
            connected ? Theme.TextMuted : Color.FromArgb(198, 236, 255),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        font.Dispose();
    }

    private void DrawGlyph(Graphics g, Rectangle rect, float scale)
    {
        var hid = Device.Transport == Transport.Hid;
        var background = hid
            ? Color.FromArgb(31, 183, 164, 255)
            : Device.IsConnected
                ? Color.FromArgb(26, 96, 205, 255)
                : Color.FromArgb(13, 255, 255, 255);
        var foreground = hid
            ? Color.FromArgb(183, 164, 255)
            : Device.IsConnected ? Theme.Accent : Color.FromArgb(118, 118, 126);

        using (var path = Theme.Rounded(rect, (int)(9 * scale)))
        using (var brush = new SolidBrush(background))
        {
            g.FillPath(brush, path);
        }

        using var pen = new Pen(foreground, Math.Max(1.2f, 1.4f * scale));
        var cx = rect.Left + rect.Width / 2;
        var cy = rect.Top + rect.Height / 2;
        var s = rect.Width * 0.28f;

        switch (Device.Kind)
        {
            case DeviceKind.Speaker:
                g.DrawRectangle(pen, cx - s, cy - s * 0.8f, s * 1.3f, s * 1.6f);
                g.DrawLines(pen, [new PointF(cx + s * 0.3f, cy - s * 0.5f), new PointF(cx + s, cy - s), new PointF(cx + s, cy + s)]);
                break;

            case DeviceKind.Mouse:
                g.DrawRoundedRectangle(pen, cx - s * 0.55f, cy - s, s * 1.1f, s * 2, s * 0.5f);
                g.DrawLine(pen, cx, cy - s, cx, cy - s * 0.2f);
                break;

            case DeviceKind.Keyboard:
                g.DrawRectangle(pen, cx - s, cy - s * 0.55f, s * 2, s * 1.1f);
                g.DrawLine(pen, cx - s * 0.5f, cy - s * 0.1f, cx + s * 0.5f, cy - s * 0.1f);
                break;

            case DeviceKind.Controller:
                g.DrawRectangle(pen, cx - s, cy - s * 0.6f, s * 2, s * 1.2f);
                g.DrawEllipse(pen, cx - s * 0.6f, cy - s * 0.2f, s * 0.4f, s * 0.4f);
                g.DrawEllipse(pen, cx + s * 0.2f, cy - s * 0.2f, s * 0.4f, s * 0.4f);
                break;

            default: // 耳机 / 其他：耳机画弧线和耳罩，其他画个圆
                if (Device.Kind == DeviceKind.Other)
                {
                    g.DrawEllipse(pen, cx - s * 0.55f, cy - s * 0.55f, s * 1.1f, s * 1.1f);
                    g.DrawLine(pen, cx - s * 0.2f, cy, cx + s * 0.2f, cy);
                }
                else
                {
                    g.DrawArc(pen, cx - s, cy - s, s * 2, s * 2, 180, 180);
                    g.DrawRectangle(pen, cx - s, cy - s * 0.05f, s * 0.42f, s * 0.75f);
                    g.DrawRectangle(pen, cx + s * 0.58f, cy - s * 0.05f, s * 0.42f, s * 0.75f);
                }
                break;
        }
    }
}

internal static class GraphicsExtensions
{
    public static void DrawRoundedRectangle(this Graphics g, Pen pen, float x, float y, float w, float h, float r)
    {
        using var path = new GraphicsPath();
        var d = r * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        g.DrawPath(pen, path);
    }
}

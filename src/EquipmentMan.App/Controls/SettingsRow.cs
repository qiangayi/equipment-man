using System.ComponentModel;
using System.Drawing.Drawing2D;
using EquipmentMan.Core;

namespace EquipmentMan.App.Controls;

/// <summary>设置里的设备行：复选框 + 名称 + 状态，自绘。</summary>
internal sealed class SettingsRow : Control
{
    private bool _hover;
    private bool _checked;
    private bool _selected;

    public SettingsRow()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Height = 46;
        Cursor = Cursors.Hand;
    }

    public event EventHandler? Changed;

    public DeviceSnapshot Device { get; private set; } = new("", "", DeviceKind.Other, false, null);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string DisplayName { get; set; } = string.Empty;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
            {
                return;
            }

            _checked = value;
            Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value)
            {
                return;
            }

            _selected = value;
            Invalidate();
        }
    }

    public string Hint => Device.Transport == Transport.Hid
        ? "2.4G"
        : Device.IsConnected ? "已连接" : "未连接";

    public void SetDevice(DeviceSnapshot device, string displayName, bool isChecked)
    {
        Device = device;
        DisplayName = displayName;
        _checked = isChecked;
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
        if (e.Button == MouseButtons.Left)
        {
            Checked = !Checked;
        }

        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface2);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var background = _selected
            ? Color.FromArgb(26, 96, 205, 255)
            : _hover ? Theme.Surface3 : Color.Transparent;

        using (var path = Theme.Rounded(rect, 8))
        using (var brush = new SolidBrush(background))
        {
            g.FillPath(brush, path);
        }

        var scale = DeviceDpi / 96f;
        var boxSize = (int)(18 * scale);
        var box = new Rectangle((int)(12 * scale), (Height - boxSize) / 2, boxSize, boxSize);

        using (var path = Theme.Rounded(box, (int)(5 * scale)))
        {
            if (_checked)
            {
                using var fill = new SolidBrush(Theme.Accent);
                g.FillPath(fill, path);
                var tickFont = new Font("Segoe UI", 10f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
                TextRenderer.DrawText(g, "✓", tickFont, box, Color.FromArgb(6, 34, 46),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                tickFont.Dispose();
            }
            else
            {
                using var pen = new Pen(Color.FromArgb(88, 88, 96), Math.Max(1.2f, 1.5f * scale));
                g.DrawPath(pen, path);
            }
        }

        var nameFont = new Font("Microsoft YaHei UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
        var originalFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel);
        var hintFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);

        var hintWidth = (int)(70 * scale);
        var textLeft = box.Right + (int)(12 * scale);
        var textWidth = Width - textLeft - hintWidth - (int)(16 * scale);

        // 改过名时把原名放在下面一行，避免用户认不出是哪个设备。
        if (!string.Equals(DisplayName, Device.Name, StringComparison.Ordinal))
        {
            var aliasRect = new Rectangle(textLeft, (int)(5 * scale), textWidth, (int)(20 * scale));
            TextRenderer.DrawText(g, DisplayName, nameFont, aliasRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            var originalRect = new Rectangle(textLeft, (int)(24 * scale), textWidth, (int)(16 * scale));
            TextRenderer.DrawText(g, $"原名 {Device.Name}", originalFont, originalRect, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        else
        {
            var textRect = new Rectangle(textLeft, 0, textWidth, Height);
            TextRenderer.DrawText(g, DisplayName, nameFont, textRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        var hintRect = new Rectangle(Width - hintWidth - (int)(14 * scale), 0, hintWidth, Height);
        TextRenderer.DrawText(g, Hint, hintFont, hintRect, Theme.TextMuted,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        nameFont.Dispose();
        originalFont.Dispose();
        hintFont.Dispose();
    }
}

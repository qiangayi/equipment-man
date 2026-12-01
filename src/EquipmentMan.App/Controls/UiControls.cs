using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace EquipmentMan.App.Controls;

internal enum ButtonKind
{
    Primary,
    Outline,
    Ghost,
}

/// <summary>圆角按钮：三套配色，自绘 hover / 按下。</summary>
internal sealed class RoundedButton : Button
{
    private bool _hover;
    private bool _down;

    public RoundedButton()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonKind Kind { get; set; } = ButtonKind.Outline;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 7;

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _down = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _down = true;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _down = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.Rounded(rect, Radius);

        var (fill, border, text) = Palette();

        using (var brush = new SolidBrush(fill))
        {
            g.FillPath(brush, path);
        }

        if (border.A > 0)
        {
            using var pen = new Pen(border);
            g.DrawPath(pen, path);
        }

        TextRenderer.DrawText(
            g, Text, Font, rect, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private (Color Fill, Color Border, Color Text) Palette() => Kind switch
    {
        ButtonKind.Primary => (
            _down ? Color.FromArgb(60, 160, 200, 255)
                  : _hover ? Color.FromArgb(72, 150, 220, 255)
                  : Color.FromArgb(52, 96, 205, 255),
            Color.FromArgb(90, 96, 205, 255),
            Color.FromArgb(198, 236, 255)),
        ButtonKind.Ghost => (
            _hover ? Color.FromArgb(22, 255, 255, 255) : Color.Transparent,
            Color.Transparent,
            _hover ? Theme.Text : Theme.TextMuted),
        _ => (
            _hover ? Color.FromArgb(34, 255, 255, 255) : Color.Transparent,
            Color.FromArgb(46, 255, 255, 255),
            Theme.Text),
    };
}

/// <summary>只画字形的小按钮（刷新 / 设置 / 关闭）。</summary>
internal sealed class GlyphButton : Control
{
    private bool _hover;

    public GlyphButton()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe MDL2 Assets", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        Size = new Size(28, 28);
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (_hover)
        {
            using var path = Theme.Rounded(rect, 8);
            using var brush = new SolidBrush(Color.FromArgb(28, 255, 255, 255));
            g.FillPath(brush, path);
        }

        TextRenderer.DrawText(
            g, Text, Font, rect, _hover ? Theme.Text : Theme.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Win11 风格胶囊开关。</summary>
internal sealed class ToggleSwitch : Control
{
    private bool _checked;

    public ToggleSwitch()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Size = new Size(36, 20);
        Cursor = Cursors.Hand;
    }

    public event EventHandler? CheckedChanged;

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
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnClick(EventArgs e)
    {
        Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.Rounded(rect, Height / 2);
        using var track = new SolidBrush(_checked ? Color.FromArgb(217, 96, 205, 255) : Color.FromArgb(58, 58, 66));
        g.FillPath(track, path);

        var size = Height - 6;
        var x = _checked ? Width - size - 3 : 3;
        using var knob = new SolidBrush(_checked ? Color.FromArgb(4, 35, 47) : Color.FromArgb(213, 213, 218));
        g.FillEllipse(knob, x, 3, size, size);
    }
}

/// <summary>自绘滑杆，支持点击与拖动。</summary>
internal sealed class Slider : Control
{
    private int _value = 20;
    private bool _dragging;

    public Slider()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Height = 18;
        Cursor = Cursors.Hand;
    }

    public event EventHandler? ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum { get; set; } = 1;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum { get; set; } = 100;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent { get; set; } = Theme.Accent;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, Minimum, Maximum);
            if (_value == clamped)
            {
                return;
            }

            _value = clamped;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _dragging = true;
        SetFromX(e.X);
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            SetFromX(e.X);
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _dragging = false;
        base.OnMouseUp(e);
    }

    private void SetFromX(int x)
    {
        var usable = Math.Max(1, Width - 13);
        var ratio = Math.Clamp((x - 6.5) / usable, 0, 1);
        Value = Minimum + (int)Math.Round(ratio * (Maximum - Minimum));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var midY = Height / 2;
        var trackRect = new Rectangle(0, midY - 2, Width - 1, 4);
        using var trackPath = Theme.Rounded(trackRect, 2);
        using var trackBrush = new SolidBrush(Color.FromArgb(26, 255, 255, 255));
        g.FillPath(trackBrush, trackPath);

        var ratio = (Value - Minimum) / (double)Math.Max(1, Maximum - Minimum);
        var filled = (int)Math.Round(ratio * (Width - 1));
        if (filled > 0)
        {
            using var fillPath = Theme.Rounded(new Rectangle(0, midY - 2, Math.Max(4, filled), 4), 2);
            using var fillBrush = new SolidBrush(Accent);
            g.FillPath(fillBrush, fillPath);
        }

        var knobX = (int)Math.Round(ratio * (Width - 13));
        using var knob = new SolidBrush(Color.FromArgb(234, 249, 255));
        g.FillEllipse(knob, knobX, midY - 6, 13, 13);
    }
}

/// <summary>圆角卡片容器。</summary>
internal sealed class Card : Panel
{
    public Card()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface2;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 10;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.Rounded(rect, Radius);
        using var fill = new SolidBrush(BackColor);
        g.FillPath(fill, path);
        using var pen = new Pen(Color.FromArgb(18, 255, 255, 255));
        g.DrawPath(pen, path);
    }
}

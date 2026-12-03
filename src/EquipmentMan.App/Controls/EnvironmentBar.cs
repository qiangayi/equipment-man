using System.Drawing.Drawing2D;
using EquipmentMan.Core;

namespace EquipmentMan.App.Controls;

/// <summary>连续分段的环境切换条：一个圆角容器里并排若干段，选中段高亮。</summary>
internal sealed class EnvironmentBar : Control
{
    private readonly List<(string Id, string Name)> _environments = [];
    private readonly List<Rectangle> _segments = [];
    private string _activeId = string.Empty;
    private int _hoverIndex = -1;

    public EnvironmentBar()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Height = 34;
        Cursor = Cursors.Hand;
    }

    public event EventHandler<string>? EnvironmentSelected;

    public void SetEnvironments(IReadOnlyList<EnvironmentProfile> environments, string activeId)
    {
        _environments.Clear();
        foreach (var environment in environments)
        {
            _environments.Add((environment.Id, environment.Name));
        }

        _activeId = activeId;
        RecalculateWidth();
        Invalidate();
    }

    private static readonly Font BarFont = new("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel);

    private void RecalculateWidth()
    {
        var scale = DeviceDpi / 96f;
        var total = (int)(6 * scale);
        foreach (var (_, name) in _environments)
        {
            total += TextRenderer.MeasureText(name, BarFont, Size.Empty, TextFormatFlags.NoPadding).Width
                     + (int)(28 * scale);
        }

        var available = Parent?.ClientSize.Width - 24 ?? total;
        Width = Math.Max((int)(60 * scale), Math.Min(total, available));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var index = _segments.FindIndex(rect => rect.Contains(e.Location));
        if (index != _hoverIndex)
        {
            _hoverIndex = index;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        var index = _segments.FindIndex(rect => rect.Contains(e.Location));
        if (index >= 0 && index < _environments.Count && _environments[index].Id != _activeId)
        {
            _activeId = _environments[index].Id;
            Invalidate();
            EnvironmentSelected?.Invoke(this, _environments[index].Id);
        }

        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var scale = DeviceDpi / 96f;
        var container = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.Rounded(container, 10))
        using (var fill = new SolidBrush(Color.FromArgb(38, 38, 42)))
        {
            g.FillPath(fill, path);
            using var pen = new Pen(Color.FromArgb(20, 255, 255, 255));
            g.DrawPath(pen, path);
        }

        _segments.Clear();
        var font = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
        var x = (int)(3 * scale);

        foreach (var (id, name) in _environments)
        {
            var textWidth = TextRenderer.MeasureText(g, name, font, Size.Empty, TextFormatFlags.NoPadding).Width;
            var width = textWidth + (int)(28 * scale);
            var rect = new Rectangle(x, (int)(3 * scale), width, Height - (int)(6 * scale));

            if (id == _activeId)
            {
                using var active = Theme.Rounded(rect, 8);
                using var fill = new SolidBrush(Color.FromArgb(40, 96, 205, 255));
                g.FillPath(fill, active);
                TextRenderer.DrawText(g, name, font, rect, Color.FromArgb(207, 238, 255),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else
            {
                var color = _hoverIndex == _segments.Count ? Color.FromArgb(242, 242, 244) : Color.FromArgb(201, 201, 207);
                TextRenderer.DrawText(g, name, font, rect, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            _segments.Add(rect);
            x += width;
        }

        font.Dispose();
    }
}

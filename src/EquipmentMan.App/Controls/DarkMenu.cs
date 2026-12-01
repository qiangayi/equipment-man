using System.Drawing;

namespace EquipmentMan.App.Controls;

/// <summary>深色右键菜单，和主界面配色一致，字号也比系统默认大一号。</summary>
internal static class DarkMenu
{
    public static ContextMenuStrip Create() => new()
    {
        Font = new Font("Microsoft YaHei UI", 10.5f),
        BackColor = Theme.Surface2,
        ForeColor = Theme.Text,
        ShowImageMargin = false,
        Padding = new Padding(2, 5, 2, 5),
        Renderer = new ToolStripProfessionalRenderer(new DarkColors()) { RoundedEdges = false },
    };

    public static ToolStripMenuItem Item(string text, EventHandler? onClick)
    {
        var item = new ToolStripMenuItem(text)
        {
            ForeColor = Theme.Text,
            Padding = new Padding(0, 5, 0, 5),
        };

        if (onClick is not null)
        {
            item.Click += onClick;
        }

        return item;
    }

    public static ToolStripSeparator Separator() => new()
    {
        ForeColor = Color.FromArgb(60, 60, 66),
    };

    private sealed class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Surface2;

        public override Color ImageMarginGradientBegin => Theme.Surface2;

        public override Color ImageMarginGradientMiddle => Theme.Surface2;

        public override Color ImageMarginGradientEnd => Theme.Surface2;

        public override Color MenuBorder => Color.FromArgb(56, 56, 62);

        public override Color MenuItemBorder => Color.FromArgb(70, 96, 205, 255);

        public override Color MenuItemSelected => Color.FromArgb(46, 96, 205, 255);

        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(46, 96, 205, 255);

        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(46, 96, 205, 255);

        public override Color SeparatorDark => Color.FromArgb(52, 52, 58);

        public override Color SeparatorLight => Color.FromArgb(52, 52, 58);
    }
}

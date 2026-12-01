using EquipmentMan.App.Controls;
using EquipmentMan.Core;

namespace EquipmentMan.App;

/// <summary>设置窗口：设备勾选与排序、改名、告警阈值、自启与提醒。</summary>
internal sealed class SettingsForm : Form
{
    private readonly FlowLayoutPanel _rows = new();
    private readonly List<SettingsRow> _items = [];
    private readonly ToggleSwitch _autoStart = new();
    private readonly ToggleSwitch _notify = new();
    private readonly Slider _warning = new();
    private readonly Slider _critical = new();
    private readonly Label _warningValue = new();
    private readonly Label _criticalValue = new();
    private readonly Slider _offset = new();
    private readonly Label _offsetValue = new();
    private SettingsRow? _selected;

    private SettingsForm()
    {
        Text = "设备面板 · 设置";
        Icon = AppIcon.Create();
        Theme.UseDarkTitleBar(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 784);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft YaHei UI", 9.5f);

        var hint = new Label
        {
            Text = "勾选要显示的设备，可调顺序、可重命名。",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Bounds = new Rectangle(16, 12, 408, 22),
            BackColor = Theme.Surface,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        };

        var listCard = new Card { Bounds = new Rectangle(16, 42, 408, 320) };
        _rows.Dock = DockStyle.Fill;
        _rows.FlowDirection = FlowDirection.TopDown;
        _rows.WrapContents = false;
        _rows.AutoScroll = true;
        _rows.Padding = new Padding(8, 8, 4, 8);
        _rows.BackColor = Theme.Surface2;
        listCard.Controls.Add(_rows);
        Theme.UseDarkScrollbars(_rows);

        var up = MakeButton("上移", 16, 376, 90);
        var down = MakeButton("下移", 112, 376, 90);
        var rename = MakeButton("重命名", 208, 376, 90);
        up.Click += (_, _) => MoveItem(-1);
        down.Click += (_, _) => MoveItem(1);
        rename.Click += (_, _) => Rename();

        var batteryLabel = MakeSectionLabel("电量提醒", 420);
        var batteryCard = new Card { Bounds = new Rectangle(16, 442, 408, 106) };
        BuildSliderRow(batteryCard, "偏低", _warning, _warningValue, 8, Theme.Accent);
        BuildSliderRow(batteryCard, "告急", _critical, _criticalValue, 56, Theme.Critical);

        var generalLabel = MakeSectionLabel("通用", 564);
        var generalCard = new Card { Bounds = new Rectangle(16, 586, 408, 134) };
        BuildToggleRow(generalCard, "开机自动启动", _autoStart, 0);
        BuildToggleRow(generalCard, "低电量时弹提醒", _notify, 38);
        BuildOffsetRow(generalCard);

        var ok = MakeButton("保存", 248, 740, 84);
        var cancel = MakeButton("取消", 340, 740, 84);
        ok.Kind = ButtonKind.Primary;
        ok.Click += (_, _) => Save();
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.AddRange(
        [
            hint, listCard, up, down, rename, batteryLabel, batteryCard,
            generalLabel, generalCard, ok, cancel,
        ]);
    }

    public List<string> SelectedAddresses { get; private set; } = [];

    public bool StartWithWindows { get; private set; }

    public bool NotifyOnLowBattery { get; private set; } = true;

    public int WarningThreshold { get; private set; } = 20;

    public int CriticalThreshold { get; private set; } = 10;

    public int MaxSlots { get; private set; } = 4;

    public int StripOffset { get; private set; } = 56;

    public Dictionary<string, string> DeviceNames { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public static SettingsForm Create(IReadOnlyList<DeviceSnapshot> devices, AppSettings settings)
    {
        var form = new SettingsForm();

        var ordered = new List<DeviceSnapshot>();
        foreach (var address in settings.VisibleAddresses)
        {
            var match = devices.FirstOrDefault(d => string.Equals(d.Address, address, StringComparison.OrdinalIgnoreCase));
            if (match is not null && !ordered.Contains(match))
            {
                ordered.Add(match);
            }
        }

        foreach (var device in devices)
        {
            if (!ordered.Contains(device))
            {
                ordered.Add(device);
            }
        }

        foreach (var device in ordered)
        {
            var selected = settings.VisibleAddresses.Contains(device.Address, StringComparer.OrdinalIgnoreCase);
            var row = new SettingsRow { Width = 372, Margin = new Padding(0, 0, 0, 4) };
            row.SetDevice(device, settings.DisplayName(device.Address, device.Name), selected);
            row.Click += (_, _) => form.Select(row);
            form._items.Add(row);
            form._rows.Controls.Add(row);
        }

        form._rows.HandleCreated += (_, _) => Theme.ApplyScrollbarTheme(form._rows);
        form._rows.Resize += (_, _) => Theme.ApplyScrollbarTheme(form._rows);

        form._autoStart.Checked = settings.StartWithWindows;
        form._notify.Checked = settings.NotifyOnLowBattery;
        form._offset.Value = Math.Clamp(settings.StripOffset, 0, 600);
        form._offsetValue.Text = $"{form._offset.Value} px";
        form._warning.Value = Math.Clamp(settings.WarningThreshold, 5, 60);
        form._critical.Value = Math.Clamp(settings.CriticalThreshold, 1, 45);
        form.UpdateSliderLabels();
        return form;
    }

    private void Select(SettingsRow? row)
    {
        _selected = row;
        foreach (var item in _items)
        {
            item.Selected = ReferenceEquals(item, row);
        }
    }

    private static Label MakeSectionLabel(string text, int y) => new()
    {
        Text = text,
        ForeColor = Theme.TextMuted,
        AutoSize = false,
        Bounds = new Rectangle(16, y, 408, 18),
        BackColor = Theme.Surface,
        Font = new Font("Microsoft YaHei UI", 9f),
    };

    private static RoundedButton MakeButton(string text, int x, int y, int width) => new()
    {
        Text = text,
        Bounds = new Rectangle(x, y, width, 32),
    };

    private void BuildSliderRow(Card card, string title, Slider slider, Label value, int top, Color accent)
    {
        card.Controls.Add(new Label
        {
            Text = title,
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(14, top),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        });

        value.ForeColor = Theme.Text;
        value.AutoSize = true;
        value.BackColor = Theme.Surface2;
        value.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        value.Location = new Point(352, top);

        slider.Minimum = 1;
        slider.Maximum = title == "偏低" ? 60 : 45;
        slider.Accent = accent;
        slider.Bounds = new Rectangle(14, top + 26, 380, 18);
        slider.ValueChanged += (_, _) => UpdateSliderLabels();

        card.Controls.Add(value);
        card.Controls.Add(slider);
    }

    private void BuildToggleRow(Card card, string title, ToggleSwitch toggle, int top)
    {
        card.Controls.Add(new Label
        {
            Text = title,
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(14, top + 10),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        });

        toggle.Location = new Point(352, top + 6);
        card.Controls.Add(toggle);
    }

    private void BuildOffsetRow(Card card)
    {
        card.Controls.Add(new Label
        {
            Text = "任务栏条左侧偏移",
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(14, 78),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        });

        _offsetValue.ForeColor = Theme.Text;
        _offsetValue.AutoSize = true;
        _offsetValue.BackColor = Theme.Surface2;
        _offsetValue.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        _offsetValue.Location = new Point(338, 78);

        _offset.Minimum = 0;
        _offset.Maximum = 600;
        _offset.Bounds = new Rectangle(14, 104, 380, 18);
        _offset.ValueChanged += (_, _) => _offsetValue.Text = $"{_offset.Value} px";

        card.Controls.Add(_offsetValue);
        card.Controls.Add(_offset);
    }

    private void UpdateSliderLabels()
    {
        _warningValue.Text = $"{_warning.Value}%";
        _criticalValue.Text = $"{_critical.Value}%";
    }

    private void Rename()
    {
        if (_selected is null)
        {
            return;
        }

        using var dialog = new Form
        {
            Text = "重命名设备",
            Icon = Icon,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(340, 130),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Font,
        };

        var box = new TextBox
        {
            Text = _selected.DisplayName,
            Bounds = new Rectangle(16, 22, 308, 28),
            BackColor = Theme.Surface2,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        };

        var ok = new RoundedButton { Text = "确定", Bounds = new Rectangle(156, 76, 80, 32), Kind = ButtonKind.Primary };
        ok.DialogResult = DialogResult.OK;
        var cancel = new RoundedButton { Text = "取消", Bounds = new Rectangle(244, 76, 80, 32) };
        cancel.DialogResult = DialogResult.Cancel;

        dialog.Controls.AddRange([box, ok, cancel]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var trimmed = box.Text.Trim();
        _selected.DisplayName = trimmed.Length == 0 ? _selected.Device.Name : trimmed;
        _selected.Invalidate();
    }

    private void MoveItem(int delta)
    {
        if (_selected is null)
        {
            return;
        }

        var index = _items.IndexOf(_selected);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= _items.Count)
        {
            return;
        }

        (_items[index], _items[target]) = (_items[target], _items[index]);

        _rows.SuspendLayout();
        _rows.Controls.Clear();
        foreach (var item in _items)
        {
            _rows.Controls.Add(item);
        }

        _rows.ResumeLayout();
        Select(_selected);
    }

    private void Save()
    {
        SelectedAddresses = [];
        DeviceNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in _items)
        {
            if (item.Checked)
            {
                SelectedAddresses.Add(item.Device.Address);
            }

            if (!string.Equals(item.DisplayName, item.Device.Name, StringComparison.Ordinal))
            {
                DeviceNames[item.Device.Address] = item.DisplayName;
            }
        }

        StartWithWindows = _autoStart.Checked;
        NotifyOnLowBattery = _notify.Checked;

        var thresholds = AlertThresholds.Normalize(_warning.Value, _critical.Value);
        WarningThreshold = thresholds.Warning;
        CriticalThreshold = thresholds.Critical;
        MaxSlots = SelectedAddresses.Count == 0 ? 4 : Math.Clamp(SelectedAddresses.Count, 1, 4);
        StripOffset = _offset.Value;

        DialogResult = DialogResult.OK;
    }
}

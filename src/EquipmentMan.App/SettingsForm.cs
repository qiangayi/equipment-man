using System.Drawing.Drawing2D;
using EquipmentMan.App.Controls;
using EquipmentMan.Core;

namespace EquipmentMan.App;

/// <summary>设置窗口：设备勾选与排序、改名、告警阈值、槽位上限、自启与提醒。</summary>
internal sealed class SettingsForm : Form
{
    private readonly CheckedListBox _list = new();
    private readonly ToggleSwitch _autoStart = new();
    private readonly ToggleSwitch _notify = new();
    private readonly Slider _warning = new();
    private readonly Slider _critical = new();
    private readonly Label _warningValue = new();
    private readonly Label _criticalValue = new();

    private SettingsForm()
    {
        Text = "设备面板 · 设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(420, 630);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft YaHei UI", 9f);

        var hint = new Label
        {
            Text = "勾选要显示的设备，可调顺序、可重命名。",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Bounds = new Rectangle(16, 12, 388, 20),
            BackColor = Theme.Surface,
        };

        var listCard = new Card { Bounds = new Rectangle(16, 40, 388, 252) };
        _list.Bounds = new Rectangle(8, 8, 372, 236);
        _list.CheckOnClick = true;
        _list.BackColor = Theme.Surface2;
        _list.ForeColor = Theme.Text;
        _list.BorderStyle = BorderStyle.None;
        _list.ItemHeight = 30;
        _list.Font = new Font("Microsoft YaHei UI", 9f);
        listCard.Controls.Add(_list);

        var up = MakeButton("上移", 16, 300, 82);
        var down = MakeButton("下移", 104, 300, 82);
        var rename = MakeButton("重命名", 192, 300, 82);
        up.Click += (_, _) => MoveItem(-1);
        down.Click += (_, _) => MoveItem(1);
        rename.Click += (_, _) => Rename();

        var batteryLabel = MakeSectionLabel("电量提醒", 344);
        var batteryCard = new Card { Bounds = new Rectangle(16, 366, 388, 102) };
        BuildSliderRow(batteryCard, "偏低", _warning, _warningValue, 10, Theme.Accent);
        BuildSliderRow(batteryCard, "告急", _critical, _criticalValue, 56, Theme.Critical);

        var generalLabel = MakeSectionLabel("通用", 484);
        var generalCard = new Card { Bounds = new Rectangle(16, 506, 388, 72) };
        BuildToggleRow(generalCard, "开机自动启动", _autoStart, 0);
        BuildToggleRow(generalCard, "低电量时弹提醒", _notify, 36);

        var ok = MakeButton("保存", 232, 592, 80);
        var cancel = MakeButton("取消", 324, 592, 80);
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
            var item = new Item(device) { Name = settings.DisplayName(device.Address, device.Name) };
            form._list.Items.Add(item, selected);
        }

        form._autoStart.Checked = settings.StartWithWindows;
        form._notify.Checked = settings.NotifyOnLowBattery;
        form._warning.Value = Math.Clamp(settings.WarningThreshold, 5, 60);
        form._critical.Value = Math.Clamp(settings.CriticalThreshold, 1, 45);
        form.UpdateSliderLabels();
        return form;
    }

    private static Label MakeSectionLabel(string text, int y) => new()
    {
        Text = text,
        ForeColor = Theme.TextMuted,
        AutoSize = false,
        Bounds = new Rectangle(16, y, 388, 16),
        BackColor = Theme.Surface,
        Font = new Font("Microsoft YaHei UI", 8f),
    };

    private static RoundedButton MakeButton(string text, int x, int y, int width) => new()
    {
        Text = text,
        Bounds = new Rectangle(x, y, width, 30),
    };

    private void BuildSliderRow(Card card, string title, Slider slider, Label value, int top, Color accent)
    {
        var label = new Label
        {
            Text = title,
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(12, top),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9f),
        };

        value.ForeColor = Theme.Text;
        value.AutoSize = true;
        value.BackColor = Theme.Surface2;
        value.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
        value.Location = new Point(340, top);

        slider.Minimum = 1;
        slider.Maximum = title == "偏低" ? 60 : 45;
        slider.Accent = accent;
        slider.Bounds = new Rectangle(12, top + 24, 364, 18);
        slider.ValueChanged += (_, _) => UpdateSliderLabels();

        card.Controls.Add(label);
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
            Location = new Point(12, top + 12),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9f),
        });

        toggle.Location = new Point(336, top + 8);
        card.Controls.Add(toggle);
    }

    private void UpdateSliderLabels()
    {
        _warningValue.Text = $"{_warning.Value}%";
        _criticalValue.Text = $"{_critical.Value}%";
    }

    private void Rename()
    {
        if (_list.SelectedItem is not Item item)
        {
            return;
        }

        using var dialog = new Form
        {
            Text = "重命名设备",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(320, 118),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Font,
        };

        var box = new TextBox
        {
            Text = item.Name,
            Bounds = new Rectangle(16, 20, 288, 26),
            BackColor = Theme.Surface2,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };

        var ok = new RoundedButton { Text = "确定", Bounds = new Rectangle(140, 68, 76, 30), Kind = ButtonKind.Primary };
        ok.DialogResult = DialogResult.OK;
        var cancel = new RoundedButton { Text = "取消", Bounds = new Rectangle(228, 68, 76, 30) };
        cancel.DialogResult = DialogResult.Cancel;

        dialog.Controls.AddRange([box, ok, cancel]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var trimmed = box.Text.Trim();
        item.Name = trimmed.Length == 0 ? item.Device.Name : trimmed;

        // OwnerDraw 的列表不会自动刷新文字，重建并保住勾选状态。
        var index = _list.SelectedIndex;
        var states = new List<(Item Item, bool Checked)>();
        for (var i = 0; i < _list.Items.Count; i++)
        {
            if (_list.Items[i] is Item existing)
            {
                states.Add((existing, _list.GetItemChecked(i)));
            }
        }

        _list.Items.Clear();
        foreach (var (existing, isChecked) in states)
        {
            var added = _list.Items.Add(existing, isChecked);
            _list.SetItemChecked(added, isChecked);
        }

        if (index >= 0 && index < _list.Items.Count)
        {
            _list.SelectedIndex = index;
        }
    }

    private void MoveItem(int delta)
    {
        var index = _list.SelectedIndex;
        var target = index + delta;
        if (index < 0 || target < 0 || target >= _list.Items.Count)
        {
            return;
        }

        var checkedState = _list.GetItemChecked(index);
        var item = _list.Items[index];

        _list.Items.RemoveAt(index);
        _list.Items.Insert(target, item);
        _list.SetItemChecked(target, checkedState);
        _list.SelectedIndex = target;
    }

    private void Save()
    {
        SelectedAddresses = [];
        DeviceNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < _list.Items.Count; i++)
        {
            if (_list.Items[i] is not Item item)
            {
                continue;
            }

            if (_list.GetItemChecked(i))
            {
                SelectedAddresses.Add(item.Device.Address);
            }

            if (!string.Equals(item.Name, item.Device.Name, StringComparison.Ordinal))
            {
                DeviceNames[item.Device.Address] = item.Name;
            }
        }

        StartWithWindows = _autoStart.Checked;
        NotifyOnLowBattery = _notify.Checked;

        var thresholds = AlertThresholds.Normalize(_warning.Value, _critical.Value);
        WarningThreshold = thresholds.Warning;
        CriticalThreshold = thresholds.Critical;
        MaxSlots = SelectedAddresses.Count == 0 ? 4 : Math.Clamp(SelectedAddresses.Count, 1, 4);

        DialogResult = DialogResult.OK;
    }

    private sealed class Item(DeviceSnapshot device)
    {
        public DeviceSnapshot Device { get; } = device;

        public string Name { get; set; } = device.Name;

        public string Hint => Device.Transport == Transport.Hid ? "2.4G" : Device.IsConnected ? "已连接" : "未连接";

        public override string ToString() => Hint.Length > 0 ? $"{Name}   ·   {Hint}" : Name;
    }
}

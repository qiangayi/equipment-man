using EquipmentMan.Core;

namespace EquipmentMan.App;

/// <summary>设置窗口：勾选任务栏显示哪些设备、调整顺序，以及告警阈值和槽位上限。</summary>
internal sealed class SettingsForm : Form
{
    private readonly CheckedListBox _list = new();
    private readonly CheckBox _autoStart = new();
    private readonly CheckBox _notify = new();
    private readonly NumericUpDown _warning = new();
    private readonly NumericUpDown _critical = new();
    private readonly NumericUpDown _maxSlots = new();

    private SettingsForm()
    {
        Text = "设备面板 · 设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(420, 520);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft YaHei UI", 9f);

        var hint = new Label
        {
            Text = "勾选要显示的设备，可调顺序、可重命名。",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Bounds = new Rectangle(16, 12, 388, 40),
        };

        _list.Bounds = new Rectangle(16, 54, 388, 240);
        _list.CheckOnClick = true;
        _list.BackColor = Color.FromArgb(40, 40, 40);
        _list.ForeColor = Theme.Text;
        _list.BorderStyle = BorderStyle.None;

        var up = MakeButton("上移", 16, 302, 82);
        var down = MakeButton("下移", 104, 302, 82);
        var rename = MakeButton("重命名", 192, 302, 82);
        up.Click += (_, _) => MoveItem(-1);
        down.Click += (_, _) => MoveItem(1);
        rename.Click += (_, _) => Rename();

        var warningLabel = MakeLabel("低电量提醒（%）", 16, 350);
        ConfigureNumber(_warning, 5, 60, 12, 344);
        var criticalLabel = MakeLabel("告急（%）", 150, 350);
        ConfigureNumber(_critical, 1, 45, 146, 344);
        var slotsLabel = MakeLabel("任务栏槽位", 284, 350);
        ConfigureNumber(_maxSlots, 1, 4, 284, 344);

        _autoStart.Text = "开机自动启动";
        _autoStart.ForeColor = Theme.Text;
        _autoStart.AutoSize = true;
        _autoStart.Location = new Point(16, 392);

        _notify.Text = "低电量时弹提醒";
        _notify.ForeColor = Theme.Text;
        _notify.AutoSize = true;
        _notify.Location = new Point(16, 420);

        var ok = MakeButton("保存", 232, 470, 80);
        var cancel = MakeButton("取消", 324, 470, 80);
        ok.Click += (_, _) => Save();
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.AddRange([hint, _list, up, down, rename, warningLabel, _warning, criticalLabel, _critical, slotsLabel, _maxSlots, _autoStart, _notify, ok, cancel]);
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
        form._maxSlots.Value = Math.Clamp(settings.MaxSlots, 1, 4);
        return form;
    }

    private static Label MakeLabel(string text, int x, int y) => new()
    {
        Text = text,
        ForeColor = Theme.TextMuted,
        AutoSize = true,
        Location = new Point(x, y),
    };

    private static void ConfigureNumber(NumericUpDown control, int min, int max, int x, int y)
    {
        control.Minimum = min;
        control.Maximum = max;
        control.Value = Math.Clamp(control.Value, min, max);
        control.Bounds = new Rectangle(x, y + 22, 100, 26);
        control.BackColor = Color.FromArgb(40, 40, 40);
        control.ForeColor = Theme.Text;
        control.BorderStyle = BorderStyle.FixedSingle;
    }

    private static Button MakeButton(string text, int x, int y, int width)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Slot,
            ForeColor = Theme.Text,
            Bounds = new Rectangle(x, y, width, 30),
            Cursor = Cursors.Hand,
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(70, 70, 70);
        return button;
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
            BackColor = Color.FromArgb(40, 40, 40),
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };

        var ok = MakeButton("确定", 140, 68, 76);
        ok.DialogResult = DialogResult.OK;
        var cancel = MakeButton("取消", 228, 68, 76);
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

        // CheckedListBox 不会自动刷新文字，重建一遍并保住勾选与选中项。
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

        var thresholds = AlertThresholds.Normalize((int)_warning.Value, (int)_critical.Value);
        WarningThreshold = thresholds.Warning;
        CriticalThreshold = thresholds.Critical;
        MaxSlots = (int)_maxSlots.Value;

        DialogResult = DialogResult.OK;
    }

    private sealed class Item(DeviceSnapshot device)
    {
        public DeviceSnapshot Device { get; } = device;

        public string Name { get; set; } = device.Name;

        public override string ToString() =>
            Device.IsConnected ? $"{Name}（已连接）" : Name;
    }
}

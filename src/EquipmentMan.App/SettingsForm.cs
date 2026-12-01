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
            Text = "勾选要显示在任务栏的设备，用「上移 / 下移」调整顺序。",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Bounds = new Rectangle(16, 12, 388, 40),
        };

        _list.Bounds = new Rectangle(16, 54, 388, 240);
        _list.CheckOnClick = true;
        _list.BackColor = Color.FromArgb(40, 40, 40);
        _list.ForeColor = Theme.Text;
        _list.BorderStyle = BorderStyle.None;

        var up = MakeButton("上移", 16, 302, 88);
        var down = MakeButton("下移", 112, 302, 88);
        up.Click += (_, _) => MoveItem(-1);
        down.Click += (_, _) => MoveItem(1);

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

        Controls.AddRange([hint, _list, up, down, warningLabel, _warning, criticalLabel, _critical, slotsLabel, _maxSlots, _autoStart, _notify, ok, cancel]);
    }

    public List<string> SelectedAddresses { get; private set; } = [];

    public bool StartWithWindows { get; private set; }

    public bool NotifyOnLowBattery { get; private set; } = true;

    public int WarningThreshold { get; private set; } = 20;

    public int CriticalThreshold { get; private set; } = 10;

    public int MaxSlots { get; private set; } = 4;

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
            form._list.Items.Add(new Item(device), selected);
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
        for (var i = 0; i < _list.Items.Count; i++)
        {
            if (_list.GetItemChecked(i) && _list.Items[i] is Item item)
            {
                SelectedAddresses.Add(item.Device.Address);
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

        public override string ToString() =>
            Device.IsConnected ? $"{Device.Name}（已连接）" : Device.Name;
    }
}

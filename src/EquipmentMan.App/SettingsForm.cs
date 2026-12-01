using EquipmentMan.Core;

namespace EquipmentMan.App;

/// <summary>设置窗口：勾选要显示在任务栏的已配对设备，并调整顺序。</summary>
internal sealed class SettingsForm : Form
{
    private readonly CheckedListBox _list = new();
    private readonly CheckBox _autoStart = new();

    private SettingsForm()
    {
        Text = "设备面板 · 设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(420, 480);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft YaHei UI", 9f);

        var hint = new Label
        {
            Text = "勾选要显示在任务栏的设备（最多 4 个），用「上移 / 下移」调整顺序。",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Bounds = new Rectangle(16, 12, 388, 44),
        };

        _list.Bounds = new Rectangle(16, 62, 388, 288);
        _list.CheckOnClick = true;
        _list.BackColor = Color.FromArgb(40, 40, 40);
        _list.ForeColor = Theme.Text;
        _list.BorderStyle = BorderStyle.None;

        var up = MakeButton("上移", 16, 366, 88);
        var down = MakeButton("下移", 112, 366, 88);
        up.Click += (_, _) => MoveItem(-1);
        down.Click += (_, _) => MoveItem(1);

        _autoStart.Text = "开机自动启动";
        _autoStart.ForeColor = Theme.Text;
        _autoStart.AutoSize = true;
        _autoStart.Location = new Point(16, 410);

        var ok = MakeButton("保存", 232, 440, 80);
        var cancel = MakeButton("取消", 324, 440, 80);
        ok.Click += (_, _) => Save();
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;

        Controls.AddRange([hint, _list, up, down, _autoStart, ok, cancel]);
    }

    public List<string> SelectedAddresses { get; private set; } = [];

    public bool StartWithWindows { get; private set; }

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
        return form;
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
        DialogResult = DialogResult.OK;
    }

    private sealed class Item(DeviceSnapshot device)
    {
        public DeviceSnapshot Device { get; } = device;

        public override string ToString() =>
            Device.IsConnected ? $"{Device.Name}（已连接）" : Device.Name;
    }
}

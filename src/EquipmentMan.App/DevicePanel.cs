using EquipmentMan.Core;
using EquipmentMan.Windows;

namespace EquipmentMan.App;

/// <summary>点任务栏条弹出的面板：设备列表 + 连接/断开。</summary>
internal sealed class DevicePanel : Form
{
    private readonly BluetoothDeviceService _service;
    private readonly FlowLayoutPanel _list;
    private readonly Label _empty;
    private IReadOnlyList<DeviceSnapshot> _devices = [];

    public DevicePanel(BluetoothDeviceService service, Action openSettings)
    {
        _service = service;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Surface;
        Size = new Size(380, 440);
        DoubleBuffered = true;
        Padding = new Padding(1);

        var header = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Surface };

        var title = new Label
        {
            Text = "蓝牙设备",
            ForeColor = Theme.Text,
            Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(16, 13),
        };

        var settingsButton = new Button
        {
            Text = "设置",
            FlatStyle = FlatStyle.Flat,
            ForeColor = Theme.Text,
            BackColor = Theme.Slot,
            Size = new Size(58, 26),
            Location = new Point(304, 10),
            Cursor = Cursors.Hand,
        };
        settingsButton.FlatAppearance.BorderSize = 0;
        settingsButton.Click += (_, _) =>
        {
            Hide();
            openSettings();
        };

        header.Controls.Add(title);
        header.Controls.Add(settingsButton);

        _empty = new Label
        {
            Text = "还没有已配对的设备",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Fill,
            Visible = false,
        };

        _list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(12, 0, 12, 12),
            BackColor = Theme.Surface,
        };
        _list.Resize += (_, _) => ResizeRows();

        Controls.Add(_list);
        Controls.Add(_empty);
        Controls.Add(header);

        Deactivate += (_, _) => Hide();
    }

    public void SetDevices(IReadOnlyList<DeviceSnapshot> devices)
    {
        // 每 5 秒一次的轮询如果内容没变就不要再重建行，
        // 否则「正在连接…」这类临时状态和按钮禁用都会被抹掉。
        if (DeviceList.IsSame(_devices, devices))
        {
            return;
        }

        _devices = devices;
        Rebuild();
    }

    public void ShowNear(Rectangle anchor)
    {
        var screen = Screen.FromRectangle(anchor).WorkingArea;
        var x = Math.Clamp(anchor.Left, screen.Left + 8, screen.Right - Width - 8);
        var y = Math.Clamp(anchor.Top - Height - 8, screen.Top + 8, screen.Bottom - Height - 8);
        Location = new Point(x, y);
        Show();
        BringToFront();
        Activate();
    }

    private void Rebuild()
    {
        _list.SuspendLayout();
        foreach (var control in _list.Controls.Cast<Control>().ToArray())
        {
            control.Dispose();
        }

        _list.Controls.Clear();

        foreach (var device in _devices)
        {
            _list.Controls.Add(BuildRow(device));
        }

        _empty.Visible = _devices.Count == 0;
        _list.Visible = _devices.Count > 0;
        _list.ResumeLayout();
        ResizeRows();
    }

    private void ResizeRows()
    {
        var width = _list.ClientSize.Width - _list.Padding.Horizontal - 2;
        foreach (Control control in _list.Controls)
        {
            control.Width = Math.Max(200, width);
        }
    }

    private Control BuildRow(DeviceSnapshot device)
    {
        var row = new Panel
        {
            Height = 66,
            Width = 320,
            BackColor = Theme.Slot,
            Margin = new Padding(0, 0, 0, 8),
        };

        var name = new Label
        {
            Text = device.Name,
            ForeColor = Theme.Text,
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
            AutoEllipsis = true,
            Bounds = new Rectangle(12, 10, 220, 22),
        };

        var status = new Label
        {
            Text = device.Transport == Transport.Hid
                ? (device.BatteryPercent is { } percent ? $"2.4G · {percent}%" : "2.4G · 未读到电量")
                : device.IsConnected ? $"已连接 · {device.BatteryText}" : "未连接",
            ForeColor = device.IsConnected ? Theme.BatteryColor(device.BatteryPercent) : Theme.TextMuted,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            AutoEllipsis = true,
            Bounds = new Rectangle(12, 34, 220, 20),
        };

        var action = new Button
        {
            Text = device.IsConnected ? "断开" : "连接",
            FlatStyle = FlatStyle.Flat,
            BackColor = device.IsConnected ? Theme.SlotOffline : Theme.Slot,
            ForeColor = Theme.Text,
            Size = new Size(66, 30),
            Location = new Point(row.Width - 78, 18),
            Cursor = Cursors.Hand,
        };
        action.FlatAppearance.BorderColor = Color.FromArgb(70, 70, 70);
        action.FlatAppearance.BorderSize = 1;

        // 2.4G 设备只读电量，没有连接/断开这回事。
        if (!device.CanControl)
        {
            action.Visible = false;
        }

        row.Resize += (_, _) =>
        {
            action.Left = row.Width - 78;
            name.Width = row.Width - 100;
            status.Width = row.Width - 100;
        };

        action.Click += async (_, _) =>
        {
            action.Enabled = false;
            action.Text = "…";
            var current = _devices.FirstOrDefault(d => d.Address == device.Address) ?? device;
            status.Text = current.IsConnected ? "正在断开…" : "正在连接…";
            status.ForeColor = Theme.TextMuted;

            var result = current.IsConnected
                ? await _service.DisconnectAsync(current)
                : await _service.ConnectAsync(current);

            status.Text = result.Message;
            status.ForeColor = result.Success ? Theme.Good : Theme.Critical;
            await _service.RefreshAsync();
            action.Enabled = true;
        };

        row.Controls.Add(name);
        row.Controls.Add(status);
        row.Controls.Add(action);
        return row;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Color.FromArgb(60, 60, 60));
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

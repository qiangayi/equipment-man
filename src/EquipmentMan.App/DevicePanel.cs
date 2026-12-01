using System.Drawing.Drawing2D;
using EquipmentMan.App.Controls;
using EquipmentMan.Core;
using EquipmentMan.Windows;

namespace EquipmentMan.App;

/// <summary>点任务栏条弹出的面板：设备列表 + 连接/断开，全部自绘。</summary>
internal sealed class DevicePanel : Form
{
    private const int HeaderHeight = 46;
    private const int FooterHeight = 30;

    private readonly BluetoothDeviceService _service;
    private readonly FlowLayoutPanel _list;
    private readonly Label _footerLeft;
    private IReadOnlyList<DeviceSnapshot> _devices = [];
    private bool _busy;

    public event Action<string, bool>? BusyChanged;

    public DevicePanel(BluetoothDeviceService service, Action openSettings)
    {
        _service = service;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Surface;
        ClientSize = new Size(380, 492);
        DoubleBuffered = true;

        var header = new Panel { Dock = DockStyle.Top, Height = HeaderHeight, BackColor = Theme.Surface };
        header.Controls.Add(new Label
        {
            Text = "蓝牙设备",
            ForeColor = Theme.Text,
            Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(16, 15),
        });

        var refresh = new GlyphButton { Text = "\uE72C", Location = new Point(300, 10) };
        refresh.Click += async (_, _) => await RefreshNowAsync();

        var settings = new GlyphButton { Text = "\uE713", Location = new Point(332, 10) };
        settings.Click += (_, _) =>
        {
            Hide();
            openSettings();
        };

        header.Controls.Add(refresh);
        header.Controls.Add(settings);

        _list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(12, 0, 12, 6),
            BackColor = Theme.Surface,
        };
        _list.Resize += (_, _) => ResizeRows();
        Theme.UseDarkScrollbars(_list);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = FooterHeight, BackColor = Theme.Surface };
        _footerLeft = new Label
        {
            ForeColor = Theme.TextMuted,
            Font = new Font("Microsoft YaHei UI", 12f, GraphicsUnit.Pixel),
            AutoSize = true,
            Location = new Point(16, 8),
        };
        var footerRight = new Label
        {
            Text = "左键条带打开",
            ForeColor = Theme.TextMuted,
            Font = new Font("Microsoft YaHei UI", 12f, GraphicsUnit.Pixel),
            AutoSize = true,
            Location = new Point(262, 8),
        };
        footer.Controls.Add(_footerLeft);
        footer.Controls.Add(footerRight);

        Controls.Add(_list);
        Controls.Add(footer);
        Controls.Add(header);

        Deactivate += (_, _) => Hide();
    }

    public void SetDevices(IReadOnlyList<DeviceSnapshot> devices)
    {
        // 轮询内容没变就不重建，避免打断进行中的操作。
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
            var row = new DeviceRow { Width = RowWidth(), Margin = new Padding(0, 0, 0, 6) };
            row.SetDevice(device);
            row.ActionInvoked += (_, _) => _ = RunActionAsync(device);
            _list.Controls.Add(row);
        }

        _footerLeft.Text = _devices.Count > 0 ? $"共 {_devices.Count} 台设备" : "还没有已配对的设备";
        _list.ResumeLayout();
        ResizeRows();
        Theme.UseDarkScrollbars(_list);
        Theme.ApplyScrollbarTheme(_list);
    }

    private int RowWidth() => Math.Max(240, _list.ClientSize.Width - _list.Padding.Horizontal - 2);

    private void ResizeRows()
    {
        var width = RowWidth();
        foreach (Control control in _list.Controls)
        {
            control.Width = width;
        }
    }

    private async Task FollowUpRefreshAsync()
    {
        await Task.Delay(1500);
        await _service.RefreshAsync();
    }

    private async Task RefreshNowAsync()
    {
        _footerLeft.Text = "正在刷新…";
        await _service.RefreshAsync();
        _footerLeft.Text = "已刷新";
    }

    private async Task RunActionAsync(DeviceSnapshot device)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        BusyChanged?.Invoke(device.Address, true);

        try
        {
            var current = _devices.FirstOrDefault(d => d.Address == device.Address) ?? device;
            _footerLeft.Text = current.IsConnected ? "正在断开…" : "正在连接…";

            var result = current.IsConnected
                ? await _service.DisconnectAsync(current)
                : await _service.ConnectAsync(current);

            _footerLeft.Text = result.Message;
            await _service.RefreshAsync();

            // 系统属性有时比链路状态慢一拍，补一次延迟刷新。
            _ = FollowUpRefreshAsync();
        }
        finally
        {
            BusyChanged?.Invoke(device.Address, false);
            _busy = false;
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        using var path = Theme.Rounded(new Rectangle(0, 0, Width, Height), 14);
        Region = new Region(path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 14);
        using var pen = new Pen(Color.FromArgb(26, 255, 255, 255));
        e.Graphics.DrawPath(pen, path);
    }
}

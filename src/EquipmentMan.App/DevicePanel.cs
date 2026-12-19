using System.Drawing.Drawing2D;
using EquipmentMan.App.Controls;
using EquipmentMan.Core;
using EquipmentMan.Windows;

namespace EquipmentMan.App;

/// <summary>点任务栏条弹出的面板：环境切换 + 设备列表 + 连接/断开，全部自绘。</summary>
internal sealed class DevicePanel : Form
{
    private const int HeaderHeight = 48;
    private const int EnvHeight = 42;
    private const int StatusHeight = 26;

    private readonly BluetoothDeviceService _service;
    private readonly FlowLayoutPanel _list;
    private readonly EnvironmentBar _envBar;
    private readonly Label _status;
    private IReadOnlyList<DeviceSnapshot> _devices = [];
    private Rectangle _anchor;
    private bool _busy;

    public DevicePanel(BluetoothDeviceService service, Action openSettings)
    {
        _service = service;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Surface;
        ClientSize = new Size(380, 480);
        DoubleBuffered = true;

        var header = new Panel { Dock = DockStyle.Top, Height = HeaderHeight, BackColor = Theme.Surface };
        header.Controls.Add(new Label
        {
            Text = "蓝牙设备",
            ForeColor = Theme.Text,
            Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(16, 16),
        });

        var refresh = new GlyphButton { Text = "\uE72C", Location = new Point(300, 12) };
        refresh.Click += async (_, _) => await RefreshNowAsync();

        var settings = new GlyphButton { Text = "\uE713", Location = new Point(332, 12) };
        settings.Click += (_, _) =>
        {
            Hide();
            openSettings();
        };

        header.Controls.Add(refresh);
        header.Controls.Add(settings);

        var envHost = new Panel { Dock = DockStyle.Top, Height = EnvHeight, BackColor = Theme.Surface };
        _envBar = new EnvironmentBar { Location = new Point(12, 4) };
        _envBar.EnvironmentSelected += (_, id) => EnvironmentSelected?.Invoke(this, id);
        envHost.Controls.Add(_envBar);

        _list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(12, 2, 12, 6),
            BackColor = Theme.Surface,
        };
        _list.Resize += (_, _) => ResizeRows();
        Theme.UseDarkScrollbars(_list);

        var statusHost = new Panel { Dock = DockStyle.Bottom, Height = StatusHeight, BackColor = Theme.Surface };
        _status = new Label
        {
            ForeColor = Theme.TextMuted,
            Font = new Font("Microsoft YaHei UI", 12f, GraphicsUnit.Pixel),
            AutoSize = true,
            Location = new Point(16, 5),
        };
        statusHost.Controls.Add(_status);

        Controls.Add(_list);
        Controls.Add(statusHost);
        Controls.Add(envHost);
        Controls.Add(header);

        Deactivate += (_, _) => Hide();
    }

    public event Action<string, bool>? BusyChanged;

    public event EventHandler<string>? EnvironmentSelected;

    public void SetEnvironments(IReadOnlyList<EnvironmentProfile> environments, string activeId)
    {
        _envBar.SetEnvironments(environments, activeId);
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
        FitHeight();
    }

    /// <summary>按设备数量调整弹窗高度，环境里设备少时不留一大块空白。</summary>
    private void FitHeight()
    {
        var rows = _devices.Count;
        var listHeight = rows == 0 ? 56 : rows * 66 + 8;
        ClientSize = new Size(ClientSize.Width, Math.Clamp(HeaderHeight + EnvHeight + listHeight + StatusHeight + 4, 190, 520));

        if (Visible)
        {
            PositionNearAnchor();
        }
    }

    public void ShowNear(Rectangle anchor)
    {
        _anchor = anchor;
        PositionNearAnchor();
        Show();
        BringToFront();
        Activate();
    }

    /// <summary>始终让弹窗贴在条带上方，高度变化（切换环境后设备数不同）时重新贴一次。</summary>
    private void PositionNearAnchor()
    {
        if (_anchor == Rectangle.Empty)
        {
            return;
        }

        var screen = Screen.FromRectangle(_anchor).WorkingArea;
        var x = Math.Clamp(_anchor.Left, screen.Left + 8, screen.Right - Width - 8);
        var y = Math.Clamp(_anchor.Top - Height - 8, screen.Top + 8, screen.Bottom - Height - 8);
        Location = new Point(x, y);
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

        _list.ResumeLayout();
        ResizeRows();
        Theme.ApplyScrollbarTheme(_list);

        const string emptyHint = "这个环境还没有勾选设备，请到设置里选择";
        if (_devices.Count == 0)
        {
            _status.Text = emptyHint;
        }
        else if (_status.Text == emptyHint)
        {
            _status.Text = string.Empty;
        }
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

    private async Task RefreshNowAsync()
    {
        _status.Text = "正在刷新…";
        await _service.RefreshAsync();
        _status.Text = "已刷新";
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
            _status.Text = current.IsConnected ? "正在断开…" : "正在连接…";

            var result = current.IsConnected
                ? await _service.DisconnectAsync(current)
                : await _service.ConnectAsync(current);

            _status.Text = result.Message;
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

    private async Task FollowUpRefreshAsync()
    {
        await Task.Delay(1500);
        await _service.RefreshAsync();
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

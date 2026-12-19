using System.Drawing.Drawing2D;
using EquipmentMan.App.Controls;
using EquipmentMan.Core;
using EquipmentMan.Windows;
using Microsoft.Win32;

namespace EquipmentMan.App;

/// <summary>托盘 + 任务栏条的宿主，负责把设备服务和界面串起来。</summary>
internal sealed class TrayContext : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "EquipmentMan";

    private readonly BluetoothDeviceService _service;
    private readonly LogitechBatteryService _logitech = new();
    private readonly BleBatteryService _bleBattery = new();
    private readonly System.Threading.Timer _bleTimer;
    private readonly Dictionary<string, IReadOnlyList<BatteryComponent>> _components = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Threading.Timer _hidTimer;
    private readonly EventWaitHandle _activate;
    private readonly SettingsStore _store;
    private readonly AppSettings _settings;
    private TaskbarStrip _strip;
    private readonly TaskbarWatcher _taskbarWatcher;
    private bool _exiting;
    private readonly NotifyIcon _tray;
    private readonly SynchronizationContext _ui;

    private DevicePanel? _panel;
    private readonly HashSet<string> _connecting = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer _recheck;
    private readonly bool _demoBusy;
    private bool _demoBusyStarted;
    private IReadOnlyList<DeviceSnapshot> _all = [];
    private IReadOnlyList<DeviceSnapshot> _display = [];
    private IReadOnlyList<DeviceSnapshot> _bluetooth = [];
    private IReadOnlyList<DeviceSnapshot> _hid = [];
    private readonly Dictionary<string, int> _notified = new(StringComparer.OrdinalIgnoreCase);
    private bool _pendingSettings;
    private bool _pendingPanel;

    public TrayContext(BluetoothDeviceService service, SettingsStore store, AppSettings settings, EventWaitHandle activate)
    {
        _service = service;
        _store = store;
        _settings = settings;
        SettingsStore.Normalize(_settings);
        _activate = activate;
        _ui = new WindowsFormsSynchronizationContext();

        var args = Environment.GetCommandLineArgs();
        _demoBusy = args.Contains("--demo-busy", StringComparer.OrdinalIgnoreCase);
        _pendingSettings = args.Contains("--settings", StringComparer.OrdinalIgnoreCase);
        _pendingPanel = args.Contains("--panel", StringComparer.OrdinalIgnoreCase);

        _strip = CreateStrip();
        _strip.Show();

        _taskbarWatcher = new TaskbarWatcher(TaskbarWatcher.RegisterWindowMessage("TaskbarCreated"), OnTaskbarCreated);
        _recheck = new System.Windows.Forms.Timer { Interval = 4000 };
        _recheck.Tick += (_, _) => EnsureStripAlive();
        _recheck.Start();

        _tray = new NotifyIcon
        {
            Icon = AppIcon.Create(),
            Text = "设备面板 · 蓝牙",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenPanel();
            }
        };

        _service.DevicesChanged += OnDevicesChanged;
        _service.Start();

        // 开机自启的注册表项可能因为程序位置变化而失效，启动时按配置校正一次。
        if (_settings.StartWithWindows)
        {
            ApplyStartWithWindows(true);
        }

        // 2.4G 设备走 HID++，一次查询要遍历接收器的多个槽位，放后台线程每 30 秒跑一次。
        _hidTimer = new System.Threading.Timer(_ => RefreshHid(), null, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(30));

        _bleTimer = new System.Threading.Timer(_ => RefreshBleComponents(), null, TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(30));

        new Thread(WatchActivation) { IsBackground = true, Name = "ActivationWatcher" }.Start();

        // 开发辅助：--exit-after=秒数，用来验证退出路径（也方便 CI 冒烟）。
        var exitArg = args.FirstOrDefault(a => a.StartsWith("--exit-after=", StringComparison.OrdinalIgnoreCase));
        if (exitArg is not null && int.TryParse(exitArg.Split('=')[1], out var exitSeconds))
        {
            var exitTimer = new System.Windows.Forms.Timer { Interval = Math.Max(1, exitSeconds) * 1000 };
            exitTimer.Tick += (_, _) =>
            {
                exitTimer.Stop();
                exitTimer.Dispose();
                ExitApp();
            };
            exitTimer.Start();
        }
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = DarkMenu.Create();
        menu.Items.Add(DarkMenu.Item("打开面板", (_, _) => OpenPanel()));
        menu.Items.Add(DarkMenu.Item("设置", (_, _) => OpenSettings()));
        menu.Items.Add(DarkMenu.Separator());
        menu.Items.Add(DarkMenu.Item("退出", (_, _) => ExitApp()));
        return menu;
    }

    private TaskbarStrip CreateStrip()
    {
        var strip = new TaskbarStrip(OpenPanel, OpenSettings, ExitApp);
        strip.SetAnchorOffset(_settings.StripOffset);
        return strip;
    }

    /// <summary>Explorer 重建任务栏时，挂在任务栏上的条带窗口会跟着被销毁，需要重新创建。</summary>
    private void OnTaskbarCreated()
    {
        if (_exiting)
        {
            return;
        }

        try
        {
            _ui.Post(_ =>
            {
                // 等 Explorer 把任务栏准备好一点再操作。
                var delay = new System.Windows.Forms.Timer { Interval = 900 };
                delay.Tick += (_, _) =>
                {
                    delay.Stop();
                    delay.Dispose();

                    // 托盘图标重新注册一次，Explorer 重启后它有时会丢。
                    _tray.Visible = false;
                    _tray.Visible = true;
                    EnsureStripAlive();
                };
                delay.Start();
            }, null);
        }
        catch
        {
            // 忽略。
        }
    }

    private void EnsureStripAlive()
    {
        if (_exiting)
        {
            return;
        }

        try
        {
            // 句柄还在就不动它：任务栏暂时没准备好时，条带自己的定时器会去重挂。
            if (!_strip.IsDisposed && _strip.IsHandleCreated)
            {
                return;
            }

            AppLog.Info("任务栏条丢失，重新创建并挂载");
            _strip.Dispose();
            _strip = CreateStrip();
            _strip.Show();
            _strip.SetDevices(VisibleDevices());

            // 托盘图标也顺手重新注册一次（NotifyIcon 在 Explorer 重启后可能丢失图标）。
            _tray.Visible = false;
            _tray.Visible = true;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"重建任务栏条失败: {ex.Message}");
        }
    }

    private void OnDevicesChanged(object? sender, IReadOnlyList<DeviceSnapshot> devices)
    {
        _bluetooth = devices;
        if (!_strip.IsDisposed && _strip.IsHandleCreated)
        {
            _strip.BeginInvoke(ApplyDevices);
        }
    }

    private void ApplyDevices()
    {
        // _all 保留系统原名（设置页要显示），_display 套上自定义名称给条带/面板/托盘用。
        _all = _bluetooth.Concat(_hid).ToList();

        if (_demoBusy && !_demoBusyStarted && _all.Count > 0)
        {
            // 开发辅助：把第一台设备标成"连接中"20 秒，方便看闪烁效果。
            _demoBusyStarted = true;
            var target = _settings.ActiveEnvironment.Devices
                .FirstOrDefault(address => _all.Any(d => string.Equals(d.Address, address, StringComparison.OrdinalIgnoreCase)))
                ?? _all[0].Address;
            _connecting.Add(target);
            var demo = new System.Windows.Forms.Timer { Interval = 20000 };
            demo.Tick += (_, _) =>
            {
                demo.Stop();
                demo.Dispose();
                _connecting.Remove(target);
                ApplyDevices();
            };
            demo.Start();
        }
        _display = _all
            .Select(device => device with
            {
                Name = _settings.DisplayName(device.Address, device.Name),
                Busy = _connecting.Contains(device.Address),
                Components = _components.TryGetValue(device.Address, out var parts) ? parts : [],
            })
            .ToList();

        if (_settings.ActiveEnvironment.Devices.Count == 0)
        {
            SeedDefaultSelection();
        }

        _strip.SetDevices(VisibleDevices());
        _panel?.SetDevices(VisibleDevices());
        UpdateTrayText();
        NotifyLowBattery();


        if (_pendingSettings)
        {
            _pendingSettings = false;
            BeginInvoke(OpenSettings);
        }
        else if (_pendingPanel)
        {
            _pendingPanel = false;
            BeginInvoke(OpenPanel);
        }
    }

    private void BeginInvoke(Action action) => _strip.BeginInvoke(action);

    /// <summary>第二个实例通过命名事件唤醒这里，把面板顶出来。</summary>
    private void WatchActivation()
    {
        while (true)
        {
            try
            {
                _activate.WaitOne();
                _ui.Post(_ => OpenPanel(), null);
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch
            {
                return;
            }
        }
    }

    /// <summary>托盘提示显示在线设备的电量，最多三台；NotifyIcon.Text 有 63 字符上限。</summary>
    private void UpdateTrayText()
    {
        try
        {
            var connected = _display.Where(d => d.IsConnected).Take(3).Select(d => $"{d.Name} {d.BatteryText}").ToList();
            var text = connected.Count > 0 ? string.Join(" · ", connected) : "设备面板 · 蓝牙";
            _tray.Text = text.Length > 60 ? text[..60] : text;
        }
        catch
        {
            // 托盘提示写不进去不影响功能。
        }
    }

    private void RefreshBleComponents()
    {
        try
        {
            var targets = _all.Where(d => d.IsLowEnergy && d.IsConnected).Select(d => d.Address).ToList();
            if (targets.Count == 0)
            {
                if (_components.Count > 0)
                {
                    _components.Clear();
                    _ui.Post(_ => ApplyDevices(), null);
                }

                return;
            }

            var changed = false;
            foreach (var address in targets)
            {
                var parts = _bleBattery.ReadAsync(address).GetAwaiter().GetResult();
                if (parts.Count > 1)
                {
                    _components[address] = parts;
                    changed = true;
                }
                else if (_components.Remove(address))
                {
                    changed = true;
                }
            }

            foreach (var stale in _components.Keys.Where(k => !targets.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList())
            {
                _components.Remove(stale);
                changed = true;
            }

            if (changed)
            {
                _ui.Post(_ => ApplyDevices(), null);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"BLE 分部件电量刷新失败: {ex.Message}");
        }
    }

    private void RefreshHid()
    {
        try
        {
            var devices = _logitech.Read();
            _ui.Post(_ =>
            {
                _hid = devices;
                if (_strip.IsHandleCreated)
                {
                    ApplyDevices();
                }
            }, null);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"2.4G 设备刷新失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 电量跌破告警线才提醒一次；回升或充电后重新武装，避免每次轮询都弹。
    /// </summary>
    private void NotifyLowBattery()
    {
        if (!_settings.NotifyOnLowBattery)
        {
            return;
        }

        var thresholds = new AlertThresholds(_settings.WarningThreshold, _settings.CriticalThreshold);

        foreach (var device in _display.Where(d => d.IsConnected && d.BatteryPercent is not null))
        {
            var percent = device.BatteryPercent!.Value;
            var bucket = thresholds.Bucket(percent);

            _notified.TryGetValue(device.Address, out var previous);
            if (bucket > previous)
            {
                _tray.ShowBalloonTip(
                    6000,
                    $"{device.Name} 电量{(bucket == 2 ? "告急" : "偏低")}",
                    $"剩余 {percent}%",
                    bucket == 2 ? ToolTipIcon.Error : ToolTipIcon.Warning);
            }

            _notified[device.Address] = bucket;
        }
    }

    /// <summary>首次运行：默认把当前已连接的设备放上任务栏。</summary>
    private void SeedDefaultSelection()
    {
        var connected = _all.Where(d => d.IsConnected).Take(_settings.MaxSlots).Select(d => d.Address).ToList();
        if (connected.Count == 0)
        {
            return;
        }

        _settings.ActiveEnvironment.Devices = connected;
        _store.Save(_settings);
    }

    private IReadOnlyList<DeviceSnapshot> VisibleDevices()
    {
        var map = _display.ToDictionary(d => d.Address, StringComparer.OrdinalIgnoreCase);
        var result = new List<DeviceSnapshot>();
        foreach (var address in _settings.ActiveEnvironment.Devices)
        {
            if (result.Count >= _settings.MaxSlots)
            {
                break;
            }

            if (map.TryGetValue(address, out var device))
            {
                result.Add(device);
            }
        }

        return result;
    }

    /// <summary>切换环境：只改任务栏显示哪些设备，不碰连接状态。</summary>
    public void SwitchEnvironment(string id)
    {
        if (_settings.Environments.All(environment => environment.Id != id))
        {
            return;
        }

        _settings.ActiveEnvironmentId = id;
        _store.Save(_settings);
        ApplyDevices();
    }

    private void OnBusyChanged(string address, bool busy)
    {
        if (busy)
        {
            _connecting.Add(address);
        }
        else
        {
            _connecting.Remove(address);
        }

        ApplyDevices();
    }

    private void OpenPanel()
    {
        if (_panel is null)
        {
            _panel = new DevicePanel(_service, OpenSettings);
            _panel.BusyChanged += OnBusyChanged;
            _panel.EnvironmentSelected += (_, id) => SwitchEnvironment(id);
        }

        _panel.SetEnvironments(_settings.Environments, _settings.ActiveEnvironmentId);
        _panel.SetDevices(VisibleDevices());

        var anchor = _strip.RectangleToScreen(_strip.ClientRectangle);
        _panel.ShowNear(anchor);
    }

    private void OpenSettings()
    {
        _panel?.Hide();

        using var form = SettingsForm.Create(_all, _settings);
        if (form.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        _settings.Environments = form.Environments;
        _settings.ActiveEnvironmentId = form.ActiveEnvironmentId;
        _settings.StartWithWindows = form.StartWithWindows;
        _settings.WarningThreshold = form.WarningThreshold;
        _settings.CriticalThreshold = form.CriticalThreshold;
        _settings.NotifyOnLowBattery = form.NotifyOnLowBattery;
        _settings.DeviceNames = form.DeviceNames;
        _settings.StripOffset = form.StripOffset;
        _store.Save(_settings);
        ApplyStartWithWindows(form.StartWithWindows);
        _strip.SetAnchorOffset(form.StripOffset);
        ApplyDevices();
    }

    private static void ApplyStartWithWindows(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                key.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
            }
            else
            {
                key.DeleteValue(RunValue, throwOnMissingValue: false);
            }
        }
        catch
        {
            // 写注册表失败不影响主流程。
        }
    }

    private void ExitApp()
    {
        _tray.Visible = false;
        ExitThread();
    }

    protected override void ExitThreadCore()
    {
        _exiting = true;
        _recheck.Dispose();
        _taskbarWatcher.Dispose();
        _hidTimer.Dispose();
        _bleTimer.Dispose();

        // 这里绝对不能同步等待异步释放：DisposeAsync 会捕获 UI 同步上下文，
        // 而 UI 线程正被 GetResult 阻塞，await 永远回不来，进程就挂住了。
        _service.Stop();

        _tray.Visible = false;
        _tray.Dispose();
        _panel?.Dispose();
        _strip.Dispose();
        base.ExitThreadCore();
    }
}

internal static class AppIcon
{
    public static Icon Create()
    {
        // 优先用 exe 自带的图标（app.ico），失败再退回手绘，保证托盘不空白。
        try
        {
            if (Environment.ProcessPath is { } path)
            {
                var icon = Icon.ExtractAssociatedIcon(path);
                if (icon is not null)
                {
                    return icon;
                }
            }
        }
        catch
        {
            // 落到手绘分支。
        }

        using var bitmap = new Bitmap(64, 64);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var background = new SolidBrush(Color.FromArgb(30, 30, 30));
        g.FillEllipse(background, 2, 2, 60, 60);

        using var ring = new Pen(Color.FromArgb(96, 205, 255), 5f);
        g.DrawArc(ring, 10, 10, 44, 44, -60, 300);

        using var font = new Font("Segoe UI", 22f, FontStyle.Bold, GraphicsUnit.Pixel);
        g.DrawString("B", font, Brushes.White, 22, 18);

        return Icon.FromHandle(bitmap.GetHicon());
    }
}

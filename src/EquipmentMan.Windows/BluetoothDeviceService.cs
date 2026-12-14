using System.Text.RegularExpressions;
using EquipmentMan.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace EquipmentMan.Windows;

/// <summary>
/// 已配对蓝牙设备的枚举、电量读取与连接/断开。
/// 电量取 DEVPKEY_Bluetooth_Battery（Windows 设置页显示的同一份数据），
/// 只有已连接设备才有真实值，离线一律返回 null。
/// </summary>
public sealed class BluetoothDeviceService : IAsyncDisposable
{
    private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    private const string NodeQuery = "System.Devices.DeviceInstanceId:~<\"BTH\"";

    private static readonly string[] EndpointProperties =
    [
        "System.Devices.Aep.IsConnected",
        "System.Devices.Aep.DeviceAddress",
        "System.Devices.Aep.Category",
    ];

    private readonly CancellationTokenSource _cts = new();
    private readonly Lock _gate = new();
    private IReadOnlyList<DeviceSnapshot> _devices = [];
    private Task? _loop;

    public event EventHandler<IReadOnlyList<DeviceSnapshot>>? DevicesChanged;

    public IReadOnlyList<DeviceSnapshot> Devices
    {
        get
        {
            lock (_gate)
            {
                return _devices;
            }
        }
    }

    public void Start() => _loop ??= Task.Run(() => LoopAsync(_cts.Token));

    private async Task LoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                // 蓝牙服务偶尔会抽风，这一轮跳过即可，但留个痕迹方便排障。
                AppLog.Warn($"设备刷新失败: {ex.Message}");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task RefreshAsync()
    {
        var classicEndpoints = await DeviceInformation.FindAllAsync(
            BluetoothDevice.GetDeviceSelectorFromPairingState(true),
            EndpointProperties,
            DeviceInformationKind.AssociationEndpoint);

        // BLE 设备单独枚举：只有它们才可能暴露多个电池服务。
        var lowEnergyEndpoints = await DeviceInformation.FindAllAsync(
            BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),
            EndpointProperties,
            DeviceInformationKind.AssociationEndpoint);

        var nodes = await DeviceInformation.FindAllAsync(NodeQuery, [BatteryKey], DeviceInformationKind.Device);

        var battery = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in nodes)
        {
            var address = Last12(node.Id);
            if (address.Length == 0 || !node.Properties.TryGetValue(BatteryKey, out var raw))
            {
                continue;
            }

            var level = raw switch
            {
                byte b when b <= 100 => (int?)b,
                int i when i is >= 0 and <= 100 => i,
                _ => null,
            };

            if (level is { } value)
            {
                battery[address] = value;
            }
        }

        // 同一台设备可能同时有经典和 BLE 两个端点，按地址合并：
        // 优先保留已连接的，其次是经典（音频）那条。
        var map = new Dictionary<string, DeviceSnapshot>(StringComparer.OrdinalIgnoreCase);

        void Collect(IEnumerable<DeviceInformation> endpoints, bool lowEnergy)
        {
            foreach (var endpoint in endpoints)
            {
                var address = ResolveAddress(endpoint);
                if (address.Length != 12)
                {
                    continue;
                }

                var connected = endpoint.Properties.TryGetValue("System.Devices.Aep.IsConnected", out var rawConnected)
                    && rawConnected is true;
                var category = endpoint.Properties.TryGetValue("System.Devices.Aep.Category", out var rawCategory)
                    ? rawCategory as string ?? string.Empty
                    : string.Empty;

                int? level = connected && battery.TryGetValue(address, out var value) ? value : null;

                var snapshot = new DeviceSnapshot(address, endpoint.Name, InferKind(category, endpoint.Name), connected, level)
                {
                    IsLowEnergy = lowEnergy,
                };

                if (!map.TryGetValue(address, out var existing))
                {
                    map[address] = snapshot;
                    continue;
                }

                if (!existing.IsConnected && snapshot.IsConnected)
                {
                    map[address] = snapshot;
                }
                else if (existing.IsConnected == snapshot.IsConnected && existing.IsLowEnergy && !lowEnergy)
                {
                    map[address] = snapshot;
                }
            }
        }

        Collect(classicEndpoints, lowEnergy: false);
        Collect(lowEnergyEndpoints, lowEnergy: true);

        var list = map.Values.ToList();
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));

        lock (_gate)
        {
            _devices = list;
        }

        DevicesChanged?.Invoke(this, list);
    }

    public async Task<OperationResult> ConnectAsync(DeviceSnapshot device)
    {
        var result = await Task.Run(() => Switch(device.Address, connect: true));
        if (!result.Success)
        {
            return result;
        }

        // 服务开关返回成功只代表"驱动已启用"，不代表设备真的连上了。
        // 耳机没开机时同样返回 0，必须再等链路状态。
        var connected = await WaitForConnectionAsync(device.Address, TimeSpan.FromSeconds(8));
        var final = connected
            ? OperationResult.Ok("已连接")
            : OperationResult.Fail("未连接上，设备可能已关机或不在范围内");
        AppLog.Info($"连接 {device.Address} 最终结果: {final.Message}");
        return final;
    }

    private static async Task<bool> WaitForConnectionAsync(string address, TimeSpan timeout)
    {
        if (!ulong.TryParse(address, System.Globalization.NumberStyles.HexNumber, null, out var parsed))
        {
            return false;
        }

        var radio = BthNative.OpenRadio();
        if (radio == 0)
        {
            return false;
        }

        try
        {
            var deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
            while (Environment.TickCount64 < deadline)
            {
                if (BthNative.TryFindDevice(radio, parsed, out var info) && info.Connected != 0)
                {
                    return true;
                }

                await Task.Delay(500);
            }

            return false;
        }
        finally
        {
            BthNative.CloseHandle(radio);
        }
    }

    public Task<OperationResult> DisconnectAsync(DeviceSnapshot device) =>
        Task.Run(() => Switch(device.Address, connect: false));

    private static bool WaitConnected(nint radio, ulong parsed, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (BthNative.TryFindDevice(radio, parsed, out var info) && info.Connected != 0)
            {
                return true;
            }

            Thread.Sleep(300);
        }

        return false;
    }

    private static OperationResult Switch(string address, bool connect)
    {
        if (!ulong.TryParse(address, System.Globalization.NumberStyles.HexNumber, null, out var parsed))
        {
            return OperationResult.Fail("设备地址无效");
        }

        var radio = BthNative.OpenRadio();
        if (radio == 0)
        {
            AppLog.Error("没有找到蓝牙适配器");
            return OperationResult.Fail("没有找到蓝牙适配器");
        }

        var action = connect ? "连接" : "断开";
        AppLog.Info($"{action} {address} 开始");

        try
        {
            if (!BthNative.TryFindDevice(radio, parsed, out var info))
            {
                return OperationResult.Fail("系统里找不到这个已配对设备");
            }

            // 已经处于目标状态就什么都别做：反复关闭再开启会卸载并重装驱动，
            // 蓝牙音频端点会被删掉重建，Windows 的"音频增强"等端点配置随之回到默认。
            if (connect && info.Connected != 0)
            {
                return OperationResult.Ok("已连接");
            }

            if (!connect && info.Connected == 0)
            {
                return OperationResult.Ok("已断开");
            }

            var (_, services) = BthNative.EnumerateServices(radio, ref info);

            // 轻量连接：A2DP 服务还装着的时候，先只切换 AVRCP 把链路拉起来，
            // 尽量不碰 A2DP 驱动，从而保留音频端点上的配置。成功就不走全量重启。
            if (connect && services.Contains(BthNative.A2dpSink) && services.Contains(BthNative.Avrcp))
            {
                var avrcp = BthNative.Avrcp;
                BthNative.BluetoothSetServiceState(radio, ref info, ref avrcp, BthNative.ServiceDisable);
                Thread.Sleep(300);
                avrcp = BthNative.Avrcp;
                BthNative.BluetoothSetServiceState(radio, ref info, ref avrcp, BthNative.ServiceEnable);

                if (WaitConnected(radio, parsed, 6000))
                {
                    AppLog.Info($"连接 {address}: 轻量路径成功（未重启 A2DP）");
                    return OperationResult.Ok("已连接");
                }

                AppLog.Info($"连接 {address}: 轻量路径未连通，改走全量重启");
            }

            var failed = 0;
            foreach (var item in services)
            {
                var service = item;
                var rc = BthNative.BluetoothSetServiceState(radio, ref info, ref service, BthNative.ServiceDisable);
                if (rc != 0)
                {
                    failed++;
                }
            }

            if (!connect)
            {
                var result = failed == 0
                    ? OperationResult.Ok("已断开")
                    : OperationResult.Fail($"断开时有 {failed} 个服务返回错误");
                AppLog.Info($"断开 {address} 结束: {result.Message}");
                return result;
            }

            Thread.Sleep(300);

            Guid[] targets = [BthNative.A2dpSink, BthNative.Avrcp, BthNative.Handsfree];
            foreach (var target in targets)
            {
                var service = target;
                var rc = BthNative.BluetoothSetServiceState(radio, ref info, ref service, BthNative.ServiceEnable);
                if (rc != 0)
                {
                    failed++;
                }
            }

            var connectResult = failed == 0
                ? OperationResult.Ok("已发起连接")
                : OperationResult.Fail($"连接时有 {failed} 个服务返回错误");
            AppLog.Info($"连接 {address} 结束: {connectResult.Message}");
            return connectResult;
        }
        catch (Exception ex)
        {
            AppLog.Error($"连接/断开 {address} 异常", ex);
            return OperationResult.Fail(ex.Message);
        }
        finally
        {
            BthNative.CloseHandle(radio);
        }
    }

    private static DeviceKind InferKind(string category, string name)
    {
        string[] controllerHints = ["controller", "手柄", "gamepad", "xbox", "dualsense", "dualshock"];
        if (controllerHints.Any(hint => name.Contains(hint, StringComparison.OrdinalIgnoreCase)))
        {
            return DeviceKind.Controller;
        }

        string[] keyboardHints = ["keyboard", "键盘"];
        if (keyboardHints.Any(hint => name.Contains(hint, StringComparison.OrdinalIgnoreCase)))
        {
            return DeviceKind.Keyboard;
        }

        string[] mouseHints = ["mouse", "鼠标"];
        if (mouseHints.Any(hint => name.Contains(hint, StringComparison.OrdinalIgnoreCase)))
        {
            return DeviceKind.Mouse;
        }

        string[] speakerHints = ["speaker", "音箱", "soundbar", "xb", "srs", "charge"];
        if (speakerHints.Any(hint => name.Contains(hint, StringComparison.OrdinalIgnoreCase)))
        {
            return DeviceKind.Speaker;
        }

        string[] headphoneHints =
            ["headphone", "headset", "earbud", "earphone", "buds", "airpods", "freeclip", "耳机", "耳塞"];
        if (headphoneHints.Any(hint => name.Contains(hint, StringComparison.OrdinalIgnoreCase)))
        {
            return DeviceKind.Headphones;
        }

        if (category.Contains("Phone", StringComparison.OrdinalIgnoreCase))
        {
            return DeviceKind.Phone;
        }

        // 品类只报了 Audio 时按耳机处理，其余保持未知。
        return category.Contains("Audio", StringComparison.OrdinalIgnoreCase)
            ? DeviceKind.Headphones
            : DeviceKind.Other;
    }

    private static string ResolveAddress(DeviceInformation endpoint)
    {
        if (endpoint.Properties.TryGetValue("System.Devices.Aep.DeviceAddress", out var raw)
            && raw is string text)
        {
            var hex = new string(text.Where(Uri.IsHexDigit).ToArray());
            if (hex.Length == 12)
            {
                return hex.ToUpperInvariant();
            }
        }

        return Last12(endpoint.Id);
    }

    private static string Last12(string value)
    {
        var matches = Regex.Matches(value.ToUpperInvariant(), "[0-9A-F]{12}");
        return matches.Count > 0 ? matches[^1].Value : string.Empty;
    }

    /// <summary>只发取消信号，不等待循环结束——退出路径上不能阻塞 UI 线程。</summary>
    public void Stop()
    {
        try
        {
            _cts.Cancel();
        }
        catch
        {
            // 已释放或已取消，忽略。
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        if (_loop is not null)
        {
            try
            {
                await _loop;
            }
            catch
            {
                // 忽略退出时的取消异常。
            }
        }

        _cts.Dispose();
    }
}

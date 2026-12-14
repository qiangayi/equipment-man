using System.Security.Principal;
using System.Text;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Storage.Streams;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace EquipmentMan.Probe;

internal static class Program
{
    private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    private static readonly string[] EndpointProperties =
    [
        "System.Devices.Aep.IsConnected",
        "System.Devices.Aep.DeviceAddress",
        "System.Devices.Aep.Category",
        "System.Devices.Aep.Bluetooth.Le.Appearance",
    ];

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var command = args.Length > 0 ? args[0].ToLowerInvariant() : "scan";

        return command switch
        {
            "scan" => await ScanAsync(),
            "services" => ListServices(args),
            "connect" => SwitchService(args, connect: true),
            "disconnect" => SwitchService(args, connect: false),
            "gatt" => await GattAsync(args),
            "adv" => await AdvAsync(args),
            "appconnect" => await AppConnectAsync(args),
            _ => Usage(),
        };
    }

    private static int Usage()
    {
        Console.WriteLine("用法:");
        Console.WriteLine("  EquipmentMan.Probe scan                  列出已配对设备、连接状态与电量");
        Console.WriteLine("  EquipmentMan.Probe services <地址>       列出该设备已安装的蓝牙服务");
        Console.WriteLine("  EquipmentMan.Probe connect <地址>        连接（先全关服务，再开 A2DP/AVRCP/HFP）");
        Console.WriteLine("  EquipmentMan.Probe disconnect <地址>     断开（关闭全部已装服务）");
        return 1;
    }

    private static async Task<int> ScanAsync()
    {
        Console.WriteLine($"提权状态: {(IsElevated() ? "管理员" : "普通用户")}");
        Console.WriteLine();

        var endpoints = await DeviceInformation.FindAllAsync(
            BluetoothDevice.GetDeviceSelectorFromPairingState(true),
            EndpointProperties,
            DeviceInformationKind.AssociationEndpoint);

        var nodes = await DeviceInformation.FindAllAsync(
            "System.Devices.DeviceInstanceId:~<\"BTH\"",
            [BatteryKey],
            DeviceInformationKind.Device);

        var battery = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in nodes)
        {
            var address = Last12(node.Id);
            if (address.Length == 0)
            {
                continue;
            }

            int? level = null;
            if (node.Properties.TryGetValue(BatteryKey, out var raw))
            {
                level = raw switch
                {
                    byte b when b <= 100 => b,
                    int i when i is >= 0 and <= 100 => i,
                    _ => null,
                };
            }

            if (level is not null || !battery.ContainsKey(address))
            {
                battery[address] = level;
            }
        }

        Console.WriteLine($"已配对端点: {endpoints.Count}，蓝牙设备节点: {nodes.Count}");
        Console.WriteLine();
        Console.WriteLine($"{"设备",-28} {"地址",-14} {"连接",-6} {"电量",-6} 分类");
        Console.WriteLine(new string('-', 78));

        foreach (var endpoint in endpoints)
        {
            var address = ResolveAddress(endpoint);
            var connected = endpoint.Properties.TryGetValue("System.Devices.Aep.IsConnected", out var c) && c is true;
            var category = endpoint.Properties.TryGetValue("System.Devices.Aep.Category", out var cat) ? cat as string ?? "" : "";
            var level = address.Length > 0 && battery.TryGetValue(address, out var b) ? b : null;

            Console.WriteLine($"{Trim(endpoint.Name, 26),-28} {FormatAddress(address),-14} {(connected ? "是" : "否"),-6} {(level is null ? "—" : level + "%"),-6} {category}");
        }

        Console.WriteLine();
        Console.WriteLine("提示: 电量来自 DEVPKEY_Bluetooth_Battery，只有连接中的设备才有真实值。");
        return 0;
    }

    private static async Task<int> AppConnectAsync(string[] args)
    {
        if (!TryParseAddress(args, out var address))
        {
            return 1;
        }

        var logDir = Path.Combine(Path.GetTempPath(), "equipmentman-probe-logs");
        EquipmentMan.Core.AppLog.Init(logDir);
        Console.WriteLine($"log: {logDir}");

        var service = new EquipmentMan.Windows.BluetoothDeviceService();
        var snapshot = new EquipmentMan.Core.DeviceSnapshot(
            address.ToString("X12"), "probe", EquipmentMan.Core.DeviceKind.Other, false, null);

        var result = await service.ConnectAsync(snapshot);
        Console.WriteLine($"ConnectAsync: success={result.Success} message={result.Message}");
        return result.Success ? 0 : 2;
    }

    private static async Task<int> AdvAsync(string[] args)
    {
        var seconds = args.Length > 1 && int.TryParse(args[1], out var parsed) ? parsed : 10;
        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };

        watcher.Received += (_, e) =>
        {
            var advertisement = e.Advertisement;
            var payload = new List<string>();

            foreach (var data in advertisement.ManufacturerData)
            {
                var bytes = new byte[data.Data.Length];
                using var reader = DataReader.FromBuffer(data.Data);
                reader.ReadBytes(bytes);
                payload.Add($"MFG[0x{data.CompanyId:X4}]={Convert.ToHexString(bytes)}");
            }

            foreach (var section in advertisement.DataSections)
            {
                var bytes = new byte[section.Data.Length];
                using var reader = DataReader.FromBuffer(section.Data);
                reader.ReadBytes(bytes);
                payload.Add($"SEC[{section.DataType:X2}]={Convert.ToHexString(bytes)}");
            }

            Console.WriteLine($"{e.BluetoothAddress:X12} rssi={e.RawSignalStrengthInDBm,4} name=\"{advertisement.LocalName}\" {string.Join(" ", payload)}");
        };

        watcher.Start();
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        watcher.Stop();
        return 0;
    }

    private static async Task<int> GattAsync(string[] args)
    {
        if (!TryParseAddress(args, out var address))
        {
            return 1;
        }

        var device = await BluetoothLEDevice.FromBluetoothAddressAsync(address);
        if (device is null)
        {
            Console.WriteLine("无法打开这个 BLE 设备（可能不是 LE 设备）");
            return 2;
        }

        Console.WriteLine($"设备: {device.Name}  连接: {device.ConnectionStatus}");
        var services = await device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
        Console.WriteLine($"服务枚举: {services.Status}，共 {services.Services.Count} 个");

        var batteries = 0;
        foreach (var service in services.Services)
        {
            Console.WriteLine($"  [{service.Uuid}] {GattServiceName(service.Uuid)}");
            var characteristics = await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
            if (characteristics.Status != GattCommunicationStatus.Success)
            {
                Console.WriteLine($"      读取特征失败: {characteristics.Status}");
                continue;
            }

            foreach (var characteristic in characteristics.Characteristics)
            {
                if (characteristic.Uuid == GattCharacteristicUuids.BatteryLevel)
                {
                    batteries++;
                    var value = await characteristic.ReadValueAsync(BluetoothCacheMode.Uncached);
                    var text = value.Status == GattCommunicationStatus.Success && value.Value.Length > 0
                        ? $"{value.Value.ToArray()[0]}%"
                        : value.Status.ToString();
                    Console.WriteLine($"      ★ 电量特征 {characteristic.Uuid} = {text}");
                }
                else
                {
                    var props = characteristic.CharacteristicProperties;
                    var flags = string.Join(",", new[]
                    {
                        props.HasFlag(GattCharacteristicProperties.Read) ? "R" : null,
                        props.HasFlag(GattCharacteristicProperties.Write) ? "W" : null,
                        props.HasFlag(GattCharacteristicProperties.WriteWithoutResponse) ? "WNR" : null,
                        props.HasFlag(GattCharacteristicProperties.Notify) ? "N" : null,
                        props.HasFlag(GattCharacteristicProperties.Indicate) ? "I" : null,
                    }.Where(x => x is not null));
                    Console.WriteLine($"      {characteristic.Uuid} [{flags}]");

                    if (props.HasFlag(GattCharacteristicProperties.Read))
                    {
                        try
                        {
                            var value = await characteristic.ReadValueAsync(BluetoothCacheMode.Uncached);
                            var hex = value.Status == GattCommunicationStatus.Success
                                ? Convert.ToHexString(value.Value.ToArray())
                                : value.Status.ToString();
                            Console.WriteLine($"        value = {hex}");
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"        read failed: {ex.Message}");
                        }
                    }
                }
            }
        }

        Console.WriteLine($"共发现 {batteries} 个电量特征（>1 说明可能支持分部件电量）");
        return 0;
    }

    private static string GattServiceName(Guid uuid) => uuid.ToString().ToUpperInvariant() switch
    {
        "0000180F-0000-1000-8000-00805F9B34FB" => "Battery Service",
        "00001800-0000-1000-8000-00805F9B34FB" => "Generic Access",
        "00001801-0000-1000-8000-00805F9B34FB" => "Generic Attribute",
        "0000180A-0000-1000-8000-00805F9B34FB" => "Device Information",
        _ => "",
    };

    private static int ListServices(string[] args)
    {
        if (!TryParseAddress(args, out var address))
        {
            return 1;
        }

        var radio = BthInterop.OpenRadio();
        if (radio == 0)
        {
            Console.WriteLine("没有找到蓝牙电台。");
            return 2;
        }

        try
        {
            if (!BthInterop.TryFindDevice(radio, address, out var info))
            {
                Console.WriteLine($"没有找到已配对设备 {FormatAddress(address)}");
                return 3;
            }

            Console.WriteLine($"设备: {info.Name}  地址: {FormatAddress(address)}  已连接: {(info.Connected != 0 ? "是" : "否")}");

            var (status, services) = BthInterop.EnumerateServices(radio, ref info);
            Console.WriteLine($"枚举状态: {BthInterop.Describe(status)}，共 {services.Length} 个服务");

            foreach (var service in services)
            {
                Console.WriteLine($"  {service}  {ServiceName(service)}");
            }

            return 0;
        }
        finally
        {
            BthInterop.CloseHandle(radio);
        }
    }

    private static int SwitchService(string[] args, bool connect)
    {
        if (!TryParseAddress(args, out var address))
        {
            return 1;
        }

        Console.WriteLine($"提权状态: {(IsElevated() ? "管理员" : "普通用户")}");

        var radio = BthInterop.OpenRadio();
        if (radio == 0)
        {
            Console.WriteLine("没有找到蓝牙电台。");
            return 2;
        }

        try
        {
            if (!BthInterop.TryFindDevice(radio, address, out var info))
            {
                Console.WriteLine($"没有找到已配对设备 {FormatAddress(address)}");
                return 3;
            }

            Console.WriteLine($"设备: {info.Name}  地址: {FormatAddress(address)}  当前连接: {(info.Connected != 0 ? "是" : "否")}");
            Console.WriteLine();

            var (status, services) = BthInterop.EnumerateServices(radio, ref info);
            Console.WriteLine($"已安装服务 {services.Length} 个（枚举状态 {BthInterop.Describe(status)}）");

            foreach (var item in services)
            {
                var service = item;
                var rc = BthInterop.BluetoothSetServiceState(radio, ref info, ref service, BthInterop.ServiceDisable);
                Console.WriteLine($"  关闭 {service}  {ServiceName(service),-12} → {BthInterop.Describe(rc)}");
            }

            if (!connect)
            {
                Console.WriteLine();
                Console.WriteLine("已完成断开（关闭全部服务）。");
                return 0;
            }

            Thread.Sleep(300);

            Guid[] targets = [BthInterop.A2dpSink, BthInterop.Avrcp, BthInterop.Handsfree];
            foreach (var target in targets)
            {
                var service = target;
                var rc = BthInterop.BluetoothSetServiceState(radio, ref info, ref service, BthInterop.ServiceEnable);
                Console.WriteLine($"  启用 {target}  {ServiceName(target),-12} → {BthInterop.Describe(rc)}");
            }

            Console.WriteLine();
            Console.WriteLine("已发起连接。等待 3 秒后复查状态……");
            Thread.Sleep(3000);

            if (BthInterop.TryFindDevice(radio, address, out var after))
            {
                Console.WriteLine($"复查: 连接状态 = {(after.Connected != 0 ? "已连接" : "未连接")}");
            }

            return 0;
        }
        finally
        {
            BthInterop.CloseHandle(radio);
        }
    }

    private static bool TryParseAddress(string[] args, out ulong address)
    {
        address = 0;
        if (args.Length < 2)
        {
            Console.WriteLine("缺少设备地址参数，例如: 54:D9:C6:C6:08:C4 或 54D9C6C608C4");
            return false;
        }

        var hex = new string(args[1].Where(Uri.IsHexDigit).ToArray());
        if (hex.Length != 12)
        {
            Console.WriteLine($"地址格式不对: {args[1]}");
            return false;
        }

        return ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out address);
    }

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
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

    private static string FormatAddress(ulong address) => FormatAddress(address.ToString("X12"));

    private static string FormatAddress(string address) =>
        address.Length == 12 ? string.Join(':', Enumerable.Range(0, 6).Select(i => address.Substring(i * 2, 2))) : "—";

    private static string Trim(string value, int max) =>
        value.Length <= max ? value : value[..(max - 1)] + "…";

    private static string ServiceName(Guid service) => service.ToString().ToUpperInvariant() switch
    {
        "0000110B-0000-1000-8000-00805F9B34FB" => "A2DP Sink",
        "0000110A-0000-1000-8000-00805F9B34FB" => "A2DP Source",
        "0000110E-0000-1000-8000-00805F9B34FB" => "AVRCP",
        "0000111E-0000-1000-8000-00805F9B34FB" => "Handsfree",
        "0000111F-0000-1000-8000-00805F9B34FB" => "HFP AG",
        "00001108-0000-1000-8000-00805F9B34FB" => "Headset",
        "00001112-0000-1000-8000-00805F9B34FB" => "HSP AG",
        "00001203-0000-1000-8000-00805F9B34FB" => "Generic Audio",
        _ => "",
    };
}

using System.Runtime.InteropServices.WindowsRuntime;
using EquipmentMan.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;

namespace EquipmentMan.Windows;

/// <summary>
/// BLE 设备的多个电池服务。标准 Battery Service 一个实例代表一块电池，
/// 少数设备（部分 TWS / 手柄）会暴露多个实例，这里全部读出来当作“部件”。
/// </summary>
public sealed class BleBatteryService
{
    public async Task<IReadOnlyList<BatteryComponent>> ReadAsync(string address)
    {
        if (!ulong.TryParse(address, System.Globalization.NumberStyles.HexNumber, null, out var parsed))
        {
            return [];
        }

        BluetoothLEDevice? device = null;
        try
        {
            device = await BluetoothLEDevice.FromBluetoothAddressAsync(parsed);
            if (device is null || device.ConnectionStatus != BluetoothConnectionStatus.Connected)
            {
                return [];
            }

            var services = await device.GetGattServicesAsync(BluetoothCacheMode.Cached);
            if (services.Status != GattCommunicationStatus.Success)
            {
                return [];
            }

            var values = new List<int>();
            foreach (var service in services.Services)
            {
                if (service.Uuid != GattServiceUuids.Battery)
                {
                    continue;
                }

                var characteristics = await service.GetCharacteristicsForUuidAsync(
                    GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Cached);
                if (characteristics.Status != GattCommunicationStatus.Success)
                {
                    continue;
                }

                foreach (var characteristic in characteristics.Characteristics)
                {
                    var read = await characteristic.ReadValueAsync(BluetoothCacheMode.Uncached);
                    if (read.Status == GattCommunicationStatus.Success && read.Value.Length > 0)
                    {
                        values.Add(read.Value.ToArray()[0]);
                    }
                }
            }

            if (values.Count <= 1)
            {
                return [];
            }

            var components = new List<BatteryComponent>();
            for (var i = 0; i < values.Count; i++)
            {
                components.Add(new BatteryComponent(Label(i, values.Count), values[i]));
            }

            return components;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"BLE 分部件电量读取失败({address}): {ex.Message}");
            return [];
        }
        finally
        {
            device?.Dispose();
        }
    }

    /// <summary>
    /// 没有厂商协议时无法确定哪一块是左耳、哪一块是盒，先按序号标注，
    /// 等接入具体型号协议后再换成“左耳 / 右耳 / 充电盒”。
    /// </summary>
    private static string Label(int index, int total) => total switch
    {
        2 => index == 0 ? "部件 1" : "部件 2",
        3 => index switch { 0 => "部件 1", 1 => "部件 2", _ => "充电盒" },
        _ => $"部件 {index + 1}",
    };
}

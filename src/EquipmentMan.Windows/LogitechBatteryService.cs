using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using EquipmentMan.Core;
using static EquipmentMan.Windows.HidNative;

namespace EquipmentMan.Windows;

/// <summary>
/// 罗技 2.4G（HID++）设备电量。只读，不改变设备任何状态。
/// 协议参考 BrimDeck（Apache-2.0）的 LogitechReader：HID++ 2.0 用长报文 0x11，
/// 老设备的 HID++ 1.0 用短报文 0x10 读寄存器 0x0D / 0x07。
/// 设备离线、睡眠或接收器不存在时返回空列表，绝不阻塞或抛异常。
/// </summary>
public sealed class LogitechBatteryService
{
    private const byte ShortReport = 0x10;
    private const byte LongReport = 0x11;
    private const byte SoftwareId = 0x0E;

    private const int UnityBattery = 0x1004;
    private const int BatteryStatus = 0x1000;
    private const int BatteryVoltage = 0x1001;

    private static readonly Guid HidInterfaceGuid = new("4D1E55B2-F16F-11CF-88CB-001111000030");

    public IReadOnlyList<DeviceSnapshot> Read()
    {
        var result = new List<DeviceSnapshot>();
        try
        {
            foreach (var group in EnumerateGroups())
            {
                using var longHandle = HidHandle.Open(group.Long.Path);
                if (longHandle is null)
                {
                    continue;
                }

                using var shortHandle = group.Short is { } shortInfo ? HidHandle.Open(shortInfo.Path) : null;

                foreach (var index in group.Indices)
                {
                    var device = ReadSlot(longHandle, shortHandle, group, index);
                    if (device is not null)
                    {
                        result.Add(device);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"罗技 HID++ 读取失败: {ex.Message}");
        }

        return result;
    }

    private static DeviceSnapshot? ReadSlot(HidHandle longHandle, HidHandle? shortHandle, HidGroup group, byte index)
    {
        // HID++ 2.0：先用 IRoot 的 getProtocolVersion 当 ping。
        try
        {
            var version = Request(longHandle, shortHandle, index, 0x00, 1, [0x00, 0x00, 0x5A], 400);
            if (version is { Length: >= 2 } && version[0] >= 2)
            {
                var level = ReadModern(longHandle, shortHandle, index);
                if (level is { } percent)
                {
                    return new DeviceSnapshot($"logitech:{group.Product:X4}:{index}", $"罗技设备 #{index}", DeviceKind.Mouse, true, percent)
                    {
                        Transport = Transport.Hid,
                        CanControl = false,
                    };
                }
            }
        }
        catch (TimeoutException)
        {
            // 该槽位没有设备，接着试下一个。
        }
        catch (HidppErrorException error) when (error.Code == 0x01)
        {
            // HID++ 1.0 设备：读寄存器。寄存器只能用短报文集合发。
            if (shortHandle is not null && ReadLegacy(shortHandle, longHandle, index) is { } legacy)
            {
                return new DeviceSnapshot($"logitech:{group.Product:X4}:{index}", $"罗技设备 #{index}", DeviceKind.Mouse, true, legacy)
                {
                    Transport = Transport.Hid,
                    CanControl = false,
                };
            }
        }
        catch (HidppErrorException)
        {
            // 0x09 之类：该槽位没有设备或设备不在线，属于正常情况。
        }

        return null;
    }

    private static int? ReadModern(HidHandle longHandle, HidHandle? shortHandle, byte index)
    {
        var unified = FeatureIndex(longHandle, shortHandle, index, UnityBattery);
        if (unified is { } feature)
        {
            var status = Request(longHandle, shortHandle, index, feature, 1, [], 400);
            if (status is { Length: >= 3 })
            {
                var percent = status[0];
                return percent is > 0 and <= 100 ? percent : null;
            }
        }

        var statusFeature = FeatureIndex(longHandle, shortHandle, index, BatteryStatus);
        if (statusFeature is { } statusIndex)
        {
            var reply = Request(longHandle, shortHandle, index, statusIndex, 0, [], 400);
            if (reply is { Length: >= 3 })
            {
                return reply[2] == 3 ? 100 : reply[0] is > 0 and <= 100 ? reply[0] : null;
            }
        }

        var voltageFeature = FeatureIndex(longHandle, shortHandle, index, BatteryVoltage);
        if (voltageFeature is { } voltageIndex)
        {
            var reply = Request(longHandle, shortHandle, index, voltageIndex, 0, [], 400);
            if (reply is { Length: >= 2 })
            {
                return VoltageToPercent(reply[0] << 8 | reply[1]);
            }
        }

        return null;
    }

    private static int? ReadLegacy(HidHandle shortHandle, HidHandle longHandle, byte index)
    {
        try
        {
            var mileage = Register(shortHandle, longHandle, index, 0x0D);
            if (mileage is { Length: >= 1 } && mileage[0] is > 0 and <= 100)
            {
                return mileage[0];
            }
        }
        catch (TimeoutException)
        {
            // 继续试 0x07。
        }

        try
        {
            var level = Register(shortHandle, longHandle, index, 0x07);
            if (level is { Length: >= 1 })
            {
                return level[0] switch
                {
                    1 => 5,
                    2 => 10,
                    3 => 20,
                    4 => 35,
                    5 => 50,
                    6 => 75,
                    7 => 100,
                    _ => null,
                };
            }
        }
        catch (TimeoutException)
        {
            // 两条路都不通就是读不到。
        }

        return null;
    }

    private static byte? FeatureIndex(HidHandle longHandle, HidHandle? shortHandle, byte index, int feature)
    {
        try
        {
            var reply = Request(longHandle, shortHandle, index, 0x00, 0, [(byte)(feature >> 8), (byte)feature], 400);
            return reply is { Length: >= 1 } && reply[0] != 0 ? reply[0] : null;
        }
        catch (TimeoutException)
        {
            return null;
        }
        catch (HidppErrorException)
        {
            return null;
        }
    }

    private static byte[] Register(HidHandle shortHandle, HidHandle longHandle, byte index, byte register)
    {
        var frame = new byte[] { ShortReport, index, 0x81, register, 0x00, 0x00, 0x00 };
        shortHandle.Write(frame);

        var deadline = Environment.TickCount64 + 400;
        while (Environment.TickCount64 < deadline)
        {
            foreach (var handle in new[] { shortHandle, longHandle })
            {
                var report = handle.Read(150);
                if (report is null || report.Length < 6 || report[1] != index)
                {
                    continue;
                }

                if (report[2] == 0x81 && report[3] == register)
                {
                    return report[4..];
                }

                if (report[2] == 0x8F && report[4] == register)
                {
                    throw new HidppErrorException(report[5]);
                }
            }
        }

        throw new TimeoutException();
    }

    private static byte[]? Request(
        HidHandle longHandle, HidHandle? shortHandle, byte index, byte feature, int function, byte[] parameters, int timeoutMs)
    {
        var frame = new byte[20];
        frame[0] = LongReport;
        frame[1] = index;
        frame[2] = feature;
        frame[3] = (byte)((function << 4) | SoftwareId);
        Array.Copy(parameters, 0, frame, 4, Math.Min(parameters.Length, 16));

        longHandle.Write(frame);

        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            foreach (var handle in new[] { longHandle, shortHandle })
            {
                if (handle is null)
                {
                    continue;
                }

                var report = handle.Read(150);
                if (report is null || report.Length < 5 || report[1] != index)
                {
                    continue;
                }

                if (report[2] == 0xFF && report[3] == feature)
                {
                    throw new HidppErrorException(report[5]);
                }

                if (report[2] == 0x8F && report[3] == feature)
                {
                    throw new HidppErrorException(report[5]);
                }

                if (report[2] == feature && report[3] == frame[3])
                {
                    return report[4..];
                }
            }
        }

        throw new TimeoutException();
    }

    // 电压到百分比的曲线，取自 BrimDeck（Lightspeed 鼠标的 0x1001）。
    private static readonly (int Millivolts, int Percent)[] Curve =
    [
        (4186, 100), (4067, 90), (3989, 80), (3922, 70), (3859, 60), (3811, 50),
        (3778, 40), (3751, 30), (3717, 20), (3671, 10), (3646, 5), (3579, 2), (3500, 0),
    ];

    private static int VoltageToPercent(int millivolts)
    {
        if (millivolts >= Curve[0].Millivolts)
        {
            return 100;
        }

        for (var i = 1; i < Curve.Length; i++)
        {
            var (high, highPercent) = Curve[i - 1];
            var (low, lowPercent) = Curve[i];
            if (millivolts >= low)
            {
                return (int)Math.Round(lowPercent + (highPercent - lowPercent) * (millivolts - low) / (double)(high - low));
            }
        }

        return 0;
    }

    // ----- HID 枚举 -----

    private sealed record HidCollection(
        string Path, ushort Vendor, ushort Product, ushort UsagePage, ushort Usage, int InputLength, int OutputLength, string Name);

    private sealed record HidGroup(string Key, ushort Product, HidCollection Long, HidCollection? Short, IReadOnlyList<byte> Indices);

    private static List<HidGroup> EnumerateGroups()
    {
        var collections = new List<HidCollection>();
        var guid = HidInterfaceGuid;
        var set = SetupDiGetClassDevs(ref guid, null, 0, 0x02 | 0x10);
        if (set == 0)
        {
            return [];
        }

        try
        {
            for (uint index = 0; ; index++)
            {
                var data = new SpDeviceInterfaceData { Size = Marshal.SizeOf<SpDeviceInterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(set, 0, ref guid, index, ref data))
                {
                    break;
                }

                var required = 0;
                SetupDiGetDeviceInterfaceDetail(set, ref data, 0, 0, ref required, 0);
                if (required <= 0)
                {
                    continue;
                }

                var buffer = Marshal.AllocHGlobal(required);
                try
                {
                    Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, ref required, 0))
                    {
                        continue;
                    }

                    var path = Marshal.PtrToStringUni(buffer + 4) ?? string.Empty;
                    var info = Describe(path);
                    if (info is not null)
                    {
                        collections.Add(info);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }

        var groups = new List<HidGroup>();
        foreach (var group in collections.Where(c => c.Vendor == 0x046D && c.UsagePage == 0xFF00).GroupBy(c => GroupKey(c.Path)))
        {
            var longInfo = group.FirstOrDefault(c => c.OutputLength >= 20 && c.Usage == 0x0002);
            if (longInfo is null)
            {
                continue;
            }

            var shortInfo = group.FirstOrDefault(c => c.OutputLength == 7 && c.Usage == 0x0001);
            var receiver = longInfo.Product is >= 0xC500 and <= 0xC5FF
                           || longInfo.Name.Contains("receiver", StringComparison.OrdinalIgnoreCase);

            groups.Add(new HidGroup(group.Key, longInfo.Product, longInfo, shortInfo,
                receiver ? [1, 2, 3, 4, 5, 6] : [0xFF]));
        }

        return groups;
    }

    private static HidCollection? Describe(string path)
    {
        using var handle = HidHandle.Open(path);
        if (handle is null)
        {
            return null;
        }

        var attributes = new HidAttributes { Size = Marshal.SizeOf<HidAttributes>() };
        if (!HidD_GetAttributes(handle.Raw, ref attributes) || attributes.VendorId != 0x046D)
        {
            return null;
        }

        var product = new byte[254];
        HidD_GetProductString(handle.Raw, product, product.Length);
        var name = Encoding.Unicode.GetString(product).TrimEnd('\0');

        var caps = new HidpCaps { Reserved = new ushort[17] };
        if (!HidD_GetPreparsedData(handle.Raw, out var preparsed))
        {
            return null;
        }

        HidP_GetCaps(preparsed, ref caps);
        HidD_FreePreparsedData(preparsed);

        return new HidCollection(path, attributes.VendorId, attributes.ProductId, caps.UsagePage, caps.Usage,
            caps.InputReportByteLength, caps.OutputReportByteLength, name);
    }

    private static string GroupKey(string path)
    {
        var parts = path.Split('#');
        if (parts.Length < 3)
        {
            return path;
        }

        var instance = parts[2];
        var cut = instance.LastIndexOf('&');
        var iface = Regex.Replace(parts[1], "&col[0-9a-f]+$", string.Empty, RegexOptions.IgnoreCase);
        return iface + "#" + (cut > 0 ? instance[..cut] : instance);
    }
}

using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using static EquipmentMan.HidProbe.HidNative;

namespace EquipmentMan.HidProbe;

internal sealed record HidCollection(
    string Path, ushort Vendor, ushort Product, ushort UsagePage, ushort Usage,
    int InputLength, int OutputLength, string Name, string Group);

internal static partial class Program
{
    private const int ErrorIoPending = 997;
    private const uint WaitObject0 = 0;
    private const uint FileFlagOverlapped = 0x40000000;
    private const byte LongReport = 0x11;
    private const byte SoftwareId = 0x0E;

    private static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        var collections = Enumerate();
        foreach (var collection in collections.Where(c => c.Vendor == 0x046D))
        {
            Console.WriteLine($"PID={collection.Product:X4} page={collection.UsagePage:X4} usage={collection.Usage:X4} " +
                              $"in={collection.InputLength} out={collection.OutputLength} \"{collection.Name}\"");
        }

        var groups = collections
            .Where(c => c.Vendor == 0x046D && c.UsagePage == 0xFF00)
            .GroupBy(c => c.Group);

        foreach (var group in groups)
        {
            var longInfo = group.FirstOrDefault(c => c.OutputLength >= 20 && c.Usage == 0x0002)
                           ?? group.FirstOrDefault(c => c.OutputLength >= 20);
            if (longInfo is null)
            {
                continue;
            }

            var shortInfo = group.FirstOrDefault(c => c.OutputLength == 7 && c.Usage == 0x0001);
            Console.WriteLine($"== 组 {group.Key}: long={longInfo.Path} short={shortInfo?.Path ?? "无"}");

            using var longHandle = DeviceHandle.Open(longInfo.Path);
            using var shortHandle = shortInfo is null ? null : DeviceHandle.Open(shortInfo.Path);
            if (longHandle is null)
            {
                Console.WriteLine("   打不开长报文集合");
                continue;
            }

            var receiver = longInfo.Product is >= 0xC500 and <= 0xC5FF
                           || longInfo.Name.Contains("receiver", StringComparison.OrdinalIgnoreCase);
            var indices = receiver ? new byte[] { 0xFF, 1, 2 } : [0xFF];

            foreach (var index in indices)
            {
                Ping(longHandle.Handle, shortHandle?.Handle ?? 0, index);
            }
        }
    }

    private static void Ping(nint longHandle, nint shortHandle, byte index)
    {
        // IRoot(0x0000) 功能 1：getProtocolVersion，BrimDeck 用它当 ping。
        var frame = new byte[20];
        frame[0] = LongReport;
        frame[1] = index;
        frame[2] = 0x00;
        frame[3] = (byte)((1 << 4) | SoftwareId);
        frame[4] = 0x00;
        frame[5] = 0x00;
        frame[6] = 0x5A;

        if (!Write(longHandle, frame))
        {
            Console.WriteLine($"   dev={index:X2} 写入失败 {Marshal.GetLastWin32Error()}");
            return;
        }

        var deadline = Environment.TickCount64 + 1500;
        while (Environment.TickCount64 < deadline)
        {
            foreach (var handle in new[] { longHandle, shortHandle })
            {
                if (handle == 0)
                {
                    continue;
                }

                var report = Read(handle, 250);
                if (report is null)
                {
                    continue;
                }

                Console.WriteLine($"   dev={index:X2} raw: {Convert.ToHexString(report)}");
                if (report.Length >= 6 && report[1] == index && report[2] == 0x00)
                {
                    Console.WriteLine($"   dev={index:X2} 协议版本 {report[4]}.{report[5]}  ✓");
                    return;
                }
            }
        }

        Console.WriteLine($"   dev={index:X2} 无响应，改试 HID++ 1.0 寄存器");
        foreach (var register in new byte[] { 0x0D, 0x07 })
        {
            RegisterProbe(shortHandle == 0 ? longHandle : shortHandle, longHandle, index, register);
        }
    }

    /// <summary>HID++ 1.0 寄存器读：[0x10, dev, 0x81, register, 0, 0, 0]。</summary>
    private static void RegisterProbe(nint writeHandle, nint readHandle, byte index, byte register)
    {
        var frame = new byte[] { 0x10, index, 0x81, register, 0x00, 0x00, 0x00 };
        if (!Write(writeHandle, frame))
        {
            Console.WriteLine($"     reg{register:X2}: 写入失败 {Marshal.GetLastWin32Error()}");
            return;
        }

        var deadline = Environment.TickCount64 + 800;
        while (Environment.TickCount64 < deadline)
        {
            foreach (var handle in new[] { readHandle, writeHandle })
            {
                var report = Read(handle, 250);
                if (report is null)
                {
                    continue;
                }

                Console.WriteLine($"     reg{register:X2} raw: {Convert.ToHexString(report)}");
                if (report.Length >= 6 && report[1] == index && report[2] == 0x81 && report[3] == register)
                {
                    return;
                }

                if (report.Length >= 6 && report[2] == 0x8F && report[3] == 0x81)
                {
                    Console.WriteLine($"     reg{register:X2}: 错误 0x{report[5]:X2}");
                    return;
                }
            }
        }

        Console.WriteLine($"     reg{register:X2}: 无响应");
    }

    private static List<HidCollection> Enumerate()
    {
        var result = new List<HidCollection>();
        var guid = HidInterfaceGuid;
        var set = SetupDiGetClassDevs(ref guid, null, 0, DigcfPresent | DigcfDeviceInterface);
        if (set == 0)
        {
            return result;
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
                        result.Add(info);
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

        return result;
    }

    private static HidCollection? Describe(string path)
    {
        using var handle = DeviceHandle.Open(path);
        if (handle is null)
        {
            return null;
        }

        var attributes = new HidAttributes { Size = Marshal.SizeOf<HidAttributes>() };
        HidD_GetAttributes(handle.Handle, ref attributes);

        var product = new byte[254];
        HidD_GetProductString(handle.Handle, product, product.Length);
        var productName = Encoding.Unicode.GetString(product).TrimEnd('\0');

        var caps = new HidpCaps { Reserved = new ushort[17] };
        if (!HidD_GetPreparsedData(handle.Handle, out var preparsed))
        {
            return null;
        }

        HidP_GetCaps(preparsed, ref caps);
        HidD_FreePreparsedData(preparsed);

        return new HidCollection(path, attributes.VendorId, attributes.ProductId, caps.UsagePage, caps.Usage,
            caps.InputReportByteLength, caps.OutputReportByteLength, productName, GroupKey(path));
    }

    /// <summary>同一物理接口下的多个集合共享 instance id 前缀，用它们分组。</summary>
    private static string GroupKey(string path)
    {
        var parts = path.Split('#');
        if (parts.Length < 3)
        {
            return path;
        }

        var instance = parts[2];
        var cut = instance.LastIndexOf('&');
        var prefix = cut > 0 ? instance[..cut] : instance;
        var iface = Regex.Replace(parts[1], "&col[0-9a-f]+$", string.Empty, RegexOptions.IgnoreCase);
        return iface + "#" + prefix;
    }

    private static bool Write(nint handle, byte[] payload)
    {
        var overlapped = new NativeOverlapped();
        return WriteFile(handle, payload, payload.Length, out _, ref overlapped) ||
               Marshal.GetLastWin32Error() == ErrorIoPending;
    }

    private static byte[]? Read(nint handle, int timeoutMs)
    {
        var buffer = new byte[64];
        var eventHandle = CreateEvent(0, true, false, null);
        if (eventHandle == 0)
        {
            return null;
        }

        try
        {
            var overlapped = new NativeOverlapped { EventHandle = eventHandle };
            if (ReadFile(handle, buffer, buffer.Length, out var read, ref overlapped))
            {
                return buffer[..read];
            }

            if (Marshal.GetLastWin32Error() != ErrorIoPending)
            {
                return null;
            }

            if (WaitForSingleObject(eventHandle, (uint)timeoutMs) != WaitObject0)
            {
                CancelIo(handle);
                return null;
            }

            return GetOverlappedResult(handle, ref overlapped, out read, false) ? buffer[..read] : null;
        }
        finally
        {
            CloseHandle(eventHandle);
        }
    }

    private sealed class DeviceHandle : IDisposable
    {
        private DeviceHandle(nint handle) => Handle = handle;

        public nint Handle { get; }

        public static DeviceHandle? Open(string path)
        {
            var handle = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite, 0, OpenExisting, FileFlagOverlapped, 0);
            return handle == -1 ? null : new DeviceHandle(handle);
        }

        public void Dispose() => CloseHandle(Handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeOverlapped
    {
        public nint Internal;
        public nint InternalHigh;
        public int Offset;
        public int OffsetHigh;
        public nint EventHandle;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(
        nint file, byte[] buffer, int bytesToRead, out int bytesRead, ref NativeOverlapped overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(
        nint file, byte[] buffer, int bytesToWrite, out int bytesWritten, ref NativeOverlapped overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetOverlappedResult(
        nint file, ref NativeOverlapped overlapped, out int bytesTransferred, bool wait);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(nint handle, uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CancelIo(nint file);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateEvent(nint attributes, bool manualReset, bool initialState, string? name);
}

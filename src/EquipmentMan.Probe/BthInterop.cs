using System.Runtime.InteropServices;

namespace EquipmentMan.Probe;

/// <summary>
/// bluetoothapis（bthprops.cpl）的原生互操作。
/// WinRT 没有公开的连接/断开接口，经典蓝牙只能靠开关远端服务来拉起或释放链路。
/// </summary>
internal static class BthInterop
{
    public const uint ServiceDisable = 0;
    public const uint ServiceEnable = 1;

    public static readonly Guid A2dpSink = new("0000110B-0000-1000-8000-00805F9B34FB");
    public static readonly Guid Avrcp = new("0000110E-0000-1000-8000-00805F9B34FB");
    public static readonly Guid Handsfree = new("0000111E-0000-1000-8000-00805F9B34FB");

    [StructLayout(LayoutKind.Sequential)]
    public struct SystemTime
    {
        public ushort Year, Month, DayOfWeek, Day, Hour, Minute, Second, Milliseconds;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BluetoothAddress
    {
        public ulong Value;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct BluetoothDeviceInfo
    {
        public uint Size;
        public BluetoothAddress Address;
        public uint ClassOfDevice;
        public int Connected;
        public int Remembered;
        public int Authenticated;
        public SystemTime LastSeen;
        public SystemTime LastUsed;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string Name;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BluetoothFindRadioParams
    {
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BluetoothDeviceSearchParams
    {
        public uint Size;
        public int ReturnAuthenticated;
        public int ReturnRemembered;
        public int ReturnUnknown;
        public int ReturnConnected;
        public int IssueInquiry;
        public byte TimeoutMultiplier;
        public nint Radio;
    }

    [DllImport("bthprops.cpl", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern nint BluetoothFindFirstRadio(ref BluetoothFindRadioParams p, out nint radio);

    [DllImport("bthprops.cpl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool BluetoothFindRadioClose(nint find);

    [DllImport("bthprops.cpl", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern nint BluetoothFindFirstDevice(ref BluetoothDeviceSearchParams p, ref BluetoothDeviceInfo info);

    [DllImport("bthprops.cpl", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool BluetoothFindNextDevice(nint find, ref BluetoothDeviceInfo info);

    [DllImport("bthprops.cpl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool BluetoothFindDeviceClose(nint find);

    [DllImport("bthprops.cpl", SetLastError = true)]
    public static extern uint BluetoothEnumerateInstalledServices(
        nint radio, ref BluetoothDeviceInfo info, ref uint count, [Out] Guid[]? services);

    [DllImport("bthprops.cpl", SetLastError = true)]
    public static extern uint BluetoothSetServiceState(
        nint radio, ref BluetoothDeviceInfo info, ref Guid service, uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(nint handle);

    public static BluetoothDeviceInfo EmptyDeviceInfo() => new()
    {
        Size = (uint)Marshal.SizeOf<BluetoothDeviceInfo>(),
        Name = string.Empty,
    };

    /// <summary>打开第一个可用的蓝牙电台，返回句柄；调用方负责 CloseHandle。</summary>
    public static nint OpenRadio()
    {
        var p = new BluetoothFindRadioParams { Size = (uint)Marshal.SizeOf<BluetoothFindRadioParams>() };
        var find = BluetoothFindFirstRadio(ref p, out var radio);
        if (find == 0)
        {
            return 0;
        }

        BluetoothFindRadioClose(find);
        return radio;
    }

    /// <summary>在已配对设备里按地址查找。</summary>
    public static bool TryFindDevice(nint radio, ulong address, out BluetoothDeviceInfo info)
    {
        var search = new BluetoothDeviceSearchParams
        {
            Size = (uint)Marshal.SizeOf<BluetoothDeviceSearchParams>(),
            ReturnAuthenticated = 1,
            ReturnRemembered = 1,
            ReturnConnected = 1,
            Radio = radio,
        };

        info = EmptyDeviceInfo();
        var find = BluetoothFindFirstDevice(ref search, ref info);
        if (find == 0)
        {
            return false;
        }

        try
        {
            do
            {
                if (info.Address.Value == address)
                {
                    return true;
                }
            }
            while (BluetoothFindNextDevice(find, ref info));
        }
        finally
        {
            BluetoothFindDeviceClose(find);
        }

        return false;
    }

    public static (uint Status, Guid[] Services) EnumerateServices(nint radio, ref BluetoothDeviceInfo info)
    {
        uint count = 0;
        BluetoothEnumerateInstalledServices(radio, ref info, ref count, null);
        if (count == 0)
        {
            return (0, []);
        }

        var services = new Guid[count];
        var status = BluetoothEnumerateInstalledServices(radio, ref info, ref count, services);
        return (status, services);
    }

    public static string Describe(uint code) => code switch
    {
        0 => "0 (成功)",
        5 => "5 (拒绝访问 —— 需要提权)",
        87 => "87 (参数错误)",
        234 => "234 (缓冲区不足)",
        1060 => "1060 (服务不存在)",
        1168 => "1168 (找不到设备)",
        0x80070057 => "0x80070057 (E_INVALIDARG —— 已处于目标状态)",
        0x80070490 => "0x80070490 (找不到元素)",
        _ => $"0x{code:X8}",
    };
}

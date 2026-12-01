using System.Runtime.InteropServices;

namespace EquipmentMan.Windows;

internal sealed class HidppErrorException(int code) : Exception($"HID++ 错误 0x{code:X2}")
{
    public int Code { get; } = code;
}

/// <summary>一个 HID 集合的句柄，读写都带超时，避免设备睡死时卡住线程。</summary>
internal sealed class HidHandle : IDisposable
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileFlagOverlapped = 0x40000000;
    private const int ErrorIoPending = 997;

    private HidHandle(nint handle) => Raw = handle;

    public nint Raw { get; }

    public static HidHandle? Open(string path)
    {
        var handle = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite, 0, OpenExisting, FileFlagOverlapped, 0);
        return handle == -1 ? null : new HidHandle(handle);
    }

    public void Write(byte[] payload)
    {
        var overlapped = new NativeOverlapped();
        WriteFile(Raw, payload, payload.Length, out _, ref overlapped);
    }

    public byte[]? Read(int timeoutMs)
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
            if (ReadFile(Raw, buffer, buffer.Length, out var read, ref overlapped))
            {
                return buffer[..read];
            }

            if (Marshal.GetLastWin32Error() != ErrorIoPending)
            {
                return null;
            }

            if (WaitForSingleObject(eventHandle, (uint)timeoutMs) != 0)
            {
                CancelIo(Raw);
                return null;
            }

            return GetOverlappedResult(Raw, ref overlapped, out read, false) ? buffer[..read] : null;
        }
        finally
        {
            CloseHandle(eventHandle);
        }
    }

    public void Dispose() => CloseHandle(Raw);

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

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateFile(
        string fileName, uint desiredAccess, uint shareMode, nint securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, nint templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint handle);
}

internal static class HidNative
{
    public const uint DigcfPresent = 0x00000002;
    public const uint DigcfDeviceInterface = 0x00000010;

    public static readonly Guid HidInterfaceGuid = new("4D1E55B2-F16F-11CF-88CB-001111000030");

    [StructLayout(LayoutKind.Sequential)]
    public struct SpDeviceInterfaceData
    {
        public int Size;
        public Guid InterfaceClassGuid;
        public int Flags;
        public nint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HidAttributes
    {
        public int Size;
        public ushort VendorId;
        public ushort ProductId;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HidpCaps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;

        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint SetupDiGetClassDevs(ref Guid classGuid, string? enumerator, nint hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetupDiEnumDeviceInterfaces(
        nint deviceInfoSet, nint deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex,
        ref SpDeviceInterfaceData deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(
        nint deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData, nint deviceInterfaceDetailData,
        int deviceInterfaceDetailDataSize, ref int requiredSize, nint deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetupDiDestroyDeviceInfoList(nint deviceInfoSet);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool HidD_GetAttributes(nint device, ref HidAttributes attributes);

    [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool HidD_GetProductString(nint device, byte[] buffer, int bufferLength);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool HidD_GetPreparsedData(nint device, out nint preparsedData);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool HidD_FreePreparsedData(nint preparsedData);

    [DllImport("hid.dll")]
    public static extern int HidP_GetCaps(nint preparsedData, ref HidpCaps capabilities);
}

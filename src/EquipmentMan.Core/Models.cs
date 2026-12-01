namespace EquipmentMan.Core;

/// <summary>设备的粗略分类，只用于选图标和排序，不参与业务判断。</summary>
public enum DeviceKind
{
    Headphones,
    Speaker,
    Mouse,
    Keyboard,
    Controller,
    Phone,
    Other,
}

/// <summary>设备从哪条链路来：经典蓝牙，还是 2.4G 接收器（HID++）。</summary>
public enum Transport
{
    Bluetooth,
    Hid,
}

/// <summary>某一时刻的设备快照。离线设备也在这份列表里，BatteryPercent 为 null。</summary>
public sealed record DeviceSnapshot(
    string Address,
    string Name,
    DeviceKind Kind,
    bool IsConnected,
    int? BatteryPercent)
{
    public Transport Transport { get; init; } = Transport.Bluetooth;

    /// <summary>能否连接/断开。2.4G 设备只读电量，不能控制。</summary>
    public bool CanControl { get; init; } = true;

    /// <summary>正在连接或断开，界面据此显示连接中的动画。</summary>
    public bool Busy { get; init; }

    public string BatteryText => BatteryPercent is { } value ? $"{value}%" : "—";
}

public sealed record OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message = "完成") => new(true, message);

    public static OperationResult Fail(string message) => new(false, message);
}

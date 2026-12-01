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

/// <summary>设备里的一个可单独读数的电池部件（左右耳、充电盒等）。</summary>
public sealed record BatteryComponent(string Label, int? Percent);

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

    /// <summary>是否走 BLE（只有 BLE 才可能读到多个电池服务）。</summary>
    public bool IsLowEnergy { get; init; }

    /// <summary>分部件电量，例如左耳 / 右耳 / 充电盒。空表示只有整机电量。</summary>
    public IReadOnlyList<BatteryComponent> Components { get; init; } = [];

    public bool HasComponents => Components.Count > 1;

    public string BatteryText => BatteryPercent is { } value ? $"{value}%" : "—";
}

public sealed record OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message = "完成") => new(true, message);

    public static OperationResult Fail(string message) => new(false, message);
}

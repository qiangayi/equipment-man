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

/// <summary>某一时刻的设备快照。离线设备也在这份列表里，BatteryPercent 为 null。</summary>
public sealed record DeviceSnapshot(
    string Address,
    string Name,
    DeviceKind Kind,
    bool IsConnected,
    int? BatteryPercent)
{
    public string BatteryText => BatteryPercent is { } value ? $"{value}%" : "—";
}

public sealed record OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message = "完成") => new(true, message);

    public static OperationResult Fail(string message) => new(false, message);
}

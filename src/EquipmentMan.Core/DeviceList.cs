namespace EquipmentMan.Core;

public static class DeviceList
{
    /// <summary>
    /// 两次轮询拿到的列表是否完全一致。
    /// 界面靠它决定要不要重建行——否则每 5 秒重建一次，正在进行的操作会被打断。
    /// </summary>
    public static bool IsSame(IReadOnlyList<DeviceSnapshot> left, IReadOnlyList<DeviceSnapshot> right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (!left[i].Equals(right[i]))
            {
                return false;
            }
        }

        return true;
    }
}

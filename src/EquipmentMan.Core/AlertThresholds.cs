namespace EquipmentMan.Core;

/// <summary>告警阈值。告急必须严格低于提醒，否则两档没有意义。</summary>
public readonly record struct AlertThresholds(int Warning, int Critical)
{
    public static AlertThresholds Default { get; } = new(20, 10);

    /// <summary>把用户输入的阈值收敛到合法范围（1..100），并保证告急 &lt; 提醒。</summary>
    public static AlertThresholds Normalize(int warning, int critical)
    {
        var w = Math.Clamp(warning, 2, 100);
        var c = Math.Clamp(critical, 1, 99);
        if (c >= w)
        {
            c = Math.Max(1, w - 1);
        }

        return new AlertThresholds(w, c);
    }

    /// <summary>电量落在哪一档：0 正常，1 偏低，2 告急。</summary>
    public int Bucket(int percent)
    {
        if (percent <= Critical)
        {
            return 2;
        }

        return percent <= Warning ? 1 : 0;
    }
}

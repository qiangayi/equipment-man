using System.Text.Json;

namespace EquipmentMan.Core;

/// <summary>界面与行为配置。绿色版优先写在程序目录，目录不可写时回退到 LocalAppData。</summary>
public sealed class AppSettings
{
    public List<string> VisibleAddresses { get; set; } = [];

    public int WarningThreshold { get; set; } = 20;

    public int CriticalThreshold { get; set; } = 10;

    public bool NotifyOnLowBattery { get; set; } = true;

    public int MaxSlots { get; set; } = 4;

    public bool StartWithWindows { get; set; }

    /// <summary>任务栏条距离任务栏左端的偏移（96 DPI 像素）。0 紧贴左端。</summary>
    public int StripOffset { get; set; } = 56;

    /// <summary>设备地址 → 自定义名称。空则用系统名称。</summary>
    public Dictionary<string, string> DeviceNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>取设备显示名：优先自定义名称。</summary>
    public string DisplayName(string address, string fallback)
    {
        if (DeviceNames.TryGetValue(address, out var custom) && !string.IsNullOrWhiteSpace(custom))
        {
            return custom.Trim();
        }

        return fallback;
    }
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    public SettingsStore(string baseDirectory)
    {
        Directory = ResolveDirectory(baseDirectory);
        FilePath = Path.Combine(Directory, "settings.json");
    }

    public string Directory { get; }

    public string FilePath { get; }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // 配置写不进去不该让程序崩，下次启动用默认值就好。
        }
    }

    private static string ResolveDirectory(string baseDirectory)
    {
        try
        {
            System.IO.Directory.CreateDirectory(baseDirectory);
            var probe = Path.Combine(baseDirectory, ".write-probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return baseDirectory;
        }
        catch
        {
            var fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EquipmentMan");
            System.IO.Directory.CreateDirectory(fallback);
            return fallback;
        }
    }
}

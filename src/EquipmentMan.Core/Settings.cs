using System.Text.Json;
using System.Text.Json.Serialization;

namespace EquipmentMan.Core;

/// <summary>一套环境：一个名字 + 这环境下任务栏要显示的设备（按顺序）。</summary>
public sealed class EnvironmentProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = "默认";

    public List<string> Devices { get; set; } = [];

    public EnvironmentProfile Clone() => new()
    {
        Id = Id,
        Name = Name,
        Devices = [.. Devices],
    };
}

/// <summary>界面与行为配置。绿色版优先写在程序目录，目录不可写时回退到 LocalAppData。</summary>
public sealed class AppSettings
{
    /// <summary>旧版本的字段，仅用于迁移，新代码不要再读写。</summary>
    public List<string> VisibleAddresses { get; set; } = [];

    public int WarningThreshold { get; set; } = 20;

    public int CriticalThreshold { get; set; } = 10;

    public bool NotifyOnLowBattery { get; set; } = true;

    public int MaxSlots { get; set; } = 4;

    public bool StartWithWindows { get; set; }

    /// <summary>任务栏条距离任务栏左端的偏移（96 DPI 像素）。0 紧贴左端。</summary>
    public int StripOffset { get; set; } = 56;

    /// <summary>环境列表，最多 4 个。</summary>
    public List<EnvironmentProfile> Environments { get; set; } = [];

    public string ActiveEnvironmentId { get; set; } = string.Empty;

    /// <summary>当前环境；配置损坏时退回第一个。</summary>
    [JsonIgnore]
    public EnvironmentProfile ActiveEnvironment =>
        Environments.FirstOrDefault(environment => environment.Id == ActiveEnvironmentId)
        ?? Environments.FirstOrDefault()
        ?? new EnvironmentProfile();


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
                return Defaults();
            }

            var json = File.ReadAllText(FilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            Normalize(settings);
            return settings;
        }
        catch
        {
            return Defaults();
        }
    }

    private static AppSettings Defaults()
    {
        var defaults = new AppSettings();
        Normalize(defaults);
        return defaults;
    }

    /// <summary>把旧配置迁移成环境结构，并保证至少有一个环境。</summary>
    public static void Normalize(AppSettings settings)
    {
        if (settings.Environments.Count == 0)
        {
            settings.Environments.Add(new EnvironmentProfile
            {
                Name = "默认",
                Devices = [.. settings.VisibleAddresses],
            });
        }

        if (settings.Environments.Count > 4)
        {
            settings.Environments.RemoveRange(4, settings.Environments.Count - 4);
        }

        if (!settings.Environments.Any(environment => environment.Id == settings.ActiveEnvironmentId))
        {
            settings.ActiveEnvironmentId = settings.Environments[0].Id;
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

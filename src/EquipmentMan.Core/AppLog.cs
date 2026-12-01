namespace EquipmentMan.Core;

/// <summary>极简文件日志：按天分文件，保留 7 天。绿色版排障靠它。</summary>
public static class AppLog
{
    private static readonly Lock Gate = new();
    private static string _directory = string.Empty;

    public static string Directory => _directory;

    public static void Init(string directory)
    {
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            _directory = directory;
            Cleanup();
        }
        catch
        {
            _directory = string.Empty;
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message} | {exception.GetType().Name}: {exception.Message}");

    private static void Write(string level, string message)
    {
        if (string.IsNullOrEmpty(_directory))
        {
            return;
        }

        try
        {
            var path = Path.Combine(_directory, $"app-{DateTime.Now:yyyyMMdd}.log");
            var line = $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            lock (Gate)
            {
                File.AppendAllText(path, line);
            }
        }
        catch
        {
            // 日志写不进去不能反过来影响主流程。
        }
    }

    private static void Cleanup()
    {
        try
        {
            foreach (var file in System.IO.Directory.GetFiles(_directory, "app-*.log"))
            {
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-7))
                {
                    File.Delete(file);
                }
            }
        }
        catch
        {
            // 清理失败无所谓。
        }
    }
}

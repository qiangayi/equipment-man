using EquipmentMan.Core;
using EquipmentMan.Windows;

namespace EquipmentMan.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, "EquipmentMan.SingleInstance", out var created);
        if (!created)
        {
            return;
        }

        ApplicationConfiguration.Initialize();

        var baseDirectory = AppContext.BaseDirectory;
        AppLog.Init(Path.Combine(baseDirectory, "logs"));
        AppLog.Info($"启动 v{typeof(Program).Assembly.GetName().Version}");

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            AppLog.Error("未处理异常", e.ExceptionObject as Exception);
        Application.ThreadException += (_, e) => AppLog.Error("界面线程异常", e.Exception);

        var store = new SettingsStore(baseDirectory);
        var settings = store.Load();
        var service = new BluetoothDeviceService();

        using var context = new TrayContext(service, store, settings);
        Application.Run(context);
    }
}

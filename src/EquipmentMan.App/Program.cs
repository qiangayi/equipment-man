using EquipmentMan.Core;
using EquipmentMan.Windows;

namespace EquipmentMan.App;

internal static class Program
{
    private const string MutexName = "EquipmentMan.SingleInstance";
    private const string ActivateEventName = "EquipmentMan.Activate";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, MutexName, out var created);
        if (!created)
        {
            // 已经有实例在跑：叫它把面板打开，然后自己退出，避免"双击没反应"。
            if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var existing))
            {
                existing.Set();
                existing.Dispose();
            }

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

        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        using var context = new TrayContext(service, store, settings, activate);
        Application.Run(context);
    }
}

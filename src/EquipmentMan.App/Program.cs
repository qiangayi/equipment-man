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

        var store = new SettingsStore(AppContext.BaseDirectory);
        var settings = store.Load();
        var service = new BluetoothDeviceService();

        using var context = new TrayContext(service, store, settings);
        Application.Run(context);
    }
}

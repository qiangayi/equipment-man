namespace EquipmentMan.TaskbarDemo;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var anchor = args.FirstOrDefault(a => a.StartsWith("--anchor=", StringComparison.OrdinalIgnoreCase))?.Split('=')[1] ?? "left";
        var offsetText = args.FirstOrDefault(a => a.StartsWith("--offset=", StringComparison.OrdinalIgnoreCase))?.Split('=')[1];
        var offset = int.TryParse(offsetText, out var value) ? value : 200;

        Application.Run(new StripForm(anchor, offset));
    }
}

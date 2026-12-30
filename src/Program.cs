namespace VmixSync;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "--settings") AppSettings.FilePath = args[1];
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

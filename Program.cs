using System.Diagnostics;
using SoundMinimum.Forms;
using SoundMinimum.Services;

namespace SoundMinimum;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        var basePath = AppDomain.CurrentDomain.BaseDirectory;
        var logFile = Path.Combine(basePath, "startup.log");
        var crashLog = Path.Combine(basePath, "crash.log");

        // Prevent Trace/Debug assertions in 3rd party libraries from calling FailFast
        Trace.Listeners.Clear();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            try
            {
                File.AppendAllText(crashLog, $"[THREAD_EX] {DateTime.Now}\n{e.Exception}\n\n");
            }
            catch { }
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            try
            {
                File.AppendAllText(crashLog, $"[APPDOMAIN_EX] {DateTime.Now}\n{e.ExceptionObject}\n\n");
            }
            catch { }
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            try
            {
                File.AppendAllText(crashLog, $"[TASK_EX] {DateTime.Now}\n{e.Exception}\n\n");
                e.SetObserved();
            }
            catch { }
        };

        try
        {
            File.AppendAllText(logFile, $"[START] {DateTime.Now}\n");
            ApplicationConfiguration.Initialize();
            File.AppendAllText(logFile, "[INIT] AppConfig done\n");

            var masterPath = Path.Combine(basePath, "master.json");
            var master = new MasterSettingsService(masterPath);
            Loc.LoadLanguage(basePath, master.Settings.Language, master.Settings.TooltipLanguage);
            File.AppendAllText(logFile, $"[LOC] Loc loaded ({Loc.CurrentLanguage})\n");

            var files = args.Where(File.Exists).ToArray();
            var form = new MainForm(master, files);
            File.AppendAllText(logFile, "[FORM] MainForm created\n");
            Application.Run(form);
            File.AppendAllText(logFile, "[EXIT] Clean exit\n");
        }
        catch (Exception ex)
        {
            File.WriteAllText(crashLog, ex.ToString());
            File.AppendAllText(logFile, $"[CRASH] {ex}\n");
            MessageBox.Show(ex.ToString(), "Sound Minimum Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

using System.Diagnostics;
using SoundMinimum.Forms;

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
        Application.ThreadException += (s, e) =>
        {
            try
            {
                File.AppendAllText(crashLog, $"[THREAD_EX] {DateTime.Now}\n{e.Exception}\n\n");
            }
            catch { }
        };

        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            try
            {
                File.AppendAllText(crashLog, $"[APPDOMAIN_EX] {DateTime.Now}\n{e.ExceptionObject}\n\n");
            }
            catch { }
        };

        TaskScheduler.UnobservedTaskException += (s, e) =>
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
            Loc.Load(Path.Combine(basePath, "lang.json"));
            File.AppendAllText(logFile, "[LOC] Loc loaded\n");
            var files = args.Where(a => File.Exists(a)).ToArray();
            var form = new MainForm(files);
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

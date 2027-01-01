using System.Runtime.InteropServices;

namespace axl_validator;

internal static class Program
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint processId);

    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            Localization.SetLanguage(new AppDb().GetSetting("language", ""));
            if (args.Length > 0)
            {
                // A GUI-subsystem executable can use its caller's terminal when
                // invoked interactively, but never opens a console for GUI use.
                if (OperatingSystem.IsWindows()) _ = AttachConsole(unchecked((uint)-1));
                Environment.ExitCode = CliRunner.Run(args);
                return;
            }

            ApplicationConfiguration.Initialize();

            Application.ThreadException += (_, e) =>
            {
                StartupLog.Write(e.Exception);
                MessageBox.Show(
                    Localization.Text("В приложении произошла ошибка.\n\nПодробности записаны в лог:\n", "An application error occurred.\n\nDetails were written to the log:\n") + StartupLog.LogPath,
                    "axl_validator",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                    StartupLog.Write(ex);
                else
                    StartupLog.WriteText("Unhandled exception: " + e.ExceptionObject);
            };

            Application.Run(new ClassicMainForm());
        }
        catch (Exception ex)
        {
            StartupLog.Write(ex);
            if (args.Length > 0)
            {
                Environment.ExitCode = 3;
                Console.Error.WriteLine("AXL Validator: " + ex.Message);
                return;
            }

            try
            {
                MessageBox.Show(
                    Localization.Text("Не удалось запустить AXL Validator.\n\n", "AXL Validator could not start.\n\n") +
                    Localization.Text("Ошибка: ", "Error: ") + ex.Message + "\n\n" +
                    Localization.Text("Лог сохранен здесь:\n", "Log location:\n") + StartupLog.LogPath,
                    Localization.Text("Ошибка запуска AXL Validator", "AXL Validator startup error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
            }
        }
    }
}

public static class StartupLog
{
    public static string AppDataFolder
    {
        get
        {
            var baseFolder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(baseFolder))
                throw new IOException("A private per-user application data folder is required.");

            var folder = Path.Combine(baseFolder, "axl_validator");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string LogPath
    {
        get
        {
            var folder = Path.Combine(AppDataFolder, "logs");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "startup.log");
        }
    }

    public static void Write(Exception ex)
    {
        WriteText(
            "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " +
            ex.GetType().FullName + ": " + ex.Message + Environment.NewLine +
            ex.StackTrace + Environment.NewLine);
    }

    public static void WriteText(string text)
    {
        try
        {
            File.AppendAllText(LogPath, text + Environment.NewLine);
        }
        catch
        {
        }
    }
}

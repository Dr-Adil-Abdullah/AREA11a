using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop;

/// <summary>
/// The real entry point, in front of the generated WPF one.
///
/// Why a `Main` of our own: WPF's generated `Main` calls `InitializeComponent()` (which loads
/// Theme.xaml) and `Run()` with no try/catch. If either throws - a misspelt resource key, a missing
/// SQL folder, a broken printer driver - the process closes and the console of a WinExe stays
/// empty. Wrapping both here means every possible startup failure leaves a crash file and a
/// readable box, which is the difference between "it does not start" and a fix.
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // TEST DATA must be selected before BindingWatch, RunTrail, ShopConfig or AppPaths can
        // touch a real shop/profile path. An ordinary launch never enters this block.
        if (args.Any(arg => arg.Equals("--test-data", StringComparison.OrdinalIgnoreCase)
                            || arg.StartsWith("--test-data=", StringComparison.OrdinalIgnoreCase)
                            || arg.Equals("--seed-test-data", StringComparison.OrdinalIgnoreCase)))
        {
            if (args.Any(arg => arg.Equals("--install-check", StringComparison.OrdinalIgnoreCase)
                                || arg.Equals("--enable-autostart", StringComparison.OrdinalIgnoreCase)))
            {
                Console.Error.WriteLine("TEST DATA refused: --install-check and --enable-autostart cannot be combined with it.");
                return 2;
            }

            try
            {
                string? folder = null;
                var seed = false;
                for (var index = 0; index < args.Length; index++)
                {
                    var arg = args[index];
                    if (arg.Equals("--seed-test-data", StringComparison.OrdinalIgnoreCase))
                    {
                        if (seed) throw new InvalidOperationException("--seed-test-data was supplied more than once.");
                        seed = true;
                    }
                    else if (arg.Equals("--test-data", StringComparison.OrdinalIgnoreCase))
                    {
                        if (folder is not null || ++index >= args.Length)
                            throw new InvalidOperationException("Use --test-data once, followed by one folder.");
                        folder = args[index];
                    }
                    else if (arg.StartsWith("--test-data=", StringComparison.OrdinalIgnoreCase))
                    {
                        if (folder is not null) throw new InvalidOperationException("--test-data was supplied more than once.");
                        folder = arg[(arg.IndexOf('=') + 1)..];
                    }
                    else
                    {
                        throw new InvalidOperationException("Unknown TEST DATA argument: " + arg);
                    }
                }

                TestDataRuntime.Configure(folder, seed);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("TEST DATA refused: " + exception.Message);
                return 2;
            }
        }

        // F-47: the installer asks this same program what this PC needs, before any window opens.
        // The answer is a plain-text report and an exit code: 0 = go, 2 = a line says STOP,
        // 3 = the report could not be written. See tools\install\install.ps1.
        if (args.Length > 0 && string.Equals(args[0], "--install-check", StringComparison.OrdinalIgnoreCase))
        {
            return InstallService.RunCheck(args);
        }

        // Phase 5: setup's last step runs the installed program against itself - the exe that runs
        // IS the installed copy, so its own path is the one Windows must start (no argument to get
        // wrong). The database is created and migrated here if this is a fresh PC; like every CLI
        // verb, this returns before any window, any trail or the single-instance lock.
        if (args.Length > 0 && string.Equals(args[0], "--enable-autostart", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var services = AppServices.Create();
                var exePath = Environment.ProcessPath ?? string.Empty;

                return InstallService.RunEnableAutoStart(services.Startup, exePath);
            }
            catch (Exception)
            {
                return 3;
            }
        }

        // Before the first window: WPF writes a binding fault to the debug output and carries on
        // with an empty box. Nothing on a shop PC can see that stream, so the page just "has no
        // data" - this sends every one of those lines to %TEMP%\Area11\binding-errors.txt, where
        // the owner can send it. Installed before InitializeComponent so Theme.xaml is covered too.
        BindingWatchInstall.Install();

        // A heartbeat, so "no binding-errors file" can be read (v0.34.0, D-90): on 23 Oct the owner
        // was asked to look for that file, found nothing, and that empty folder proved nothing -
        // a clean run and a run that never started look exactly the same. This file is written
        // BEFORE the first window, so its absence now means "the program never started", and its
        // last line means "this is the last thing it reached".
        // The Windows account name never travels in this file (it is sent for support).
        RunTrail.Begin(BuildInfo.Label);

        try
        {
            var app = new App();
            app.InitializeComponent();

            var code = app.Run();

            RunTrail.Step("closed - exit code " + code.ToString(System.Globalization.CultureInfo.InvariantCulture));

            return code;
        }
        catch (Exception exception)
        {
            RunTrail.Step("STOPPED before the first window: " + exception.GetType().Name + ": " + exception.Message);

            CrashReporter.Report("starting the application (before the first window)", exception,
                "The program closed while Windows was drawing its first window.");

            return 1;
        }
    }
}

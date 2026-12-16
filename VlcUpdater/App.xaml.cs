using Microsoft.UI.Xaml;
using VlcUpdater.Services;

namespace VlcUpdater;

/// <summary>Startup only. Decides: background run (no window), a notification's Skip/Remind button (no window), already open (focus it), or show MainWindow.</summary>
public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        // Stability: log an unexpected error and keep the window open instead of vanishing.
        UnhandledException += (_, e) => { CrashLog.Write(e.Exception); e.Handled = true; };
        TaskScheduler.UnobservedTaskException += (_, e) => { CrashLog.Write(e.Exception); e.SetObserved(); };
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The optional scheduled task starts us with --background-check: no window, check, maybe notify, exit.
        if (BackgroundCheck.IsBackgroundRun(Environment.GetCommandLineArgs()))
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(AppConfig.BackgroundMaxMinutes));
            try { await BackgroundRun.RunAsync(notify: true, cts.Token); }
            catch { /* offline, rate-limited, too slow ...: try again next time */ }
            finally { Environment.Exit(0); }
            return;
        }

        // A notification button: ":update", ":skip?build=..." or ":snooze?build=..." (see LaunchIntent.cs).
        // With no window open, the two quiet ones are recorded and the app leaves again.
        var intent = LaunchIntent.Parse(Environment.GetCommandLineArgs());
        if (intent.Build is not null && !SingleInstance.IsRunning())
        {
            switch (intent.Kind)
            {
                case IntentKind.Skip:
                    try { LaunchIntent.ApplySkip(intent.Build); } catch { }
                    Environment.Exit(0);
                    return;
                case IntentKind.Snooze:
                    try { LaunchIntent.ApplySnooze(intent.Build); } catch { }
                    Environment.Exit(0);
                    return;
            }
        }
        LaunchIntent.Current = intent;

        if (!SingleInstance.TryAcquire())
        {
            if (Elevation.IsElevated) SingleInstance.ExplainAlreadyOpen();
            else SingleInstance.FocusExisting();
            Environment.Exit(0);
            return;
        }

        _window = new MainWindow();
        _window.Activate();
    }
}

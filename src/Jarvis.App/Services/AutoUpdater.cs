using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Jarvis.App.Pages.Home;
using Jarvis.App.Shell;
using Jarvis.App.Theme;
using Jarvis.App.Windows;
using Jarvis.Core.Updates;
using Jarvis.Core.Watchdog;

namespace Jarvis.App.Services;

/// <summary>
/// Hält die Konsole von selbst aktuell. Wann gesucht, geladen und neu gestartet wird, entscheidet der <see cref="UpdatePlan"/>;
/// hier wird es ausgeführt. Einspielen kann nur der Wächter, deshalb beendet sich die Konsole dafür.
/// </summary>
public sealed class AutoUpdater
{
    private static readonly TimeSpan StepInterval = TimeSpan.FromSeconds(30);

    private readonly ConsoleContext _context;
    private readonly Window _console;
    private readonly UpdatePlan _plan;
    private readonly DispatcherTimer _timer = new() { Interval = StepInterval };
    private readonly Stopwatch _sinceInput = Stopwatch.StartNew();
    private ConsoleVersion? _announced;

    public AutoUpdater(ConsoleContext context, Window console)
    {
        _context = context;
        _console = console;
        // Höchstens ein Neustart je Anmeldung: Ein zweites Update könnte derselbe Wächter ohnehin nicht einspielen.
        _plan = new UpdatePlan(DateTimeOffset.Now, mayRestart: !context.IsRestart,
            UpdateInstaller.FindRejectedVersion(AppContext.BaseDirectory));
        _timer.Tick += (_, _) => _ = StepAsync();
        context.Input.AnyInput += _sinceInput.Restart;
    }

    public void Start() => _timer.Start();

    private async Task StepAsync()
    {
        if (!_context.Settings.System.CheckForUpdates) return;
        // Suchen und Laden dauern länger als ein Takt; der nächste Schritt beginnt erst danach.
        _timer.Stop();
        try
        {
            await RunAsync(NextStep());
            _timer.Start();
        }
        // Bewusst jede Ausnahme: Der Dienst meldet erwartbare Fehler selbst. Was hier ankommt, ist ein Fehler im Code
        // und ginge sonst spurlos verloren, weil niemand auf den Schritt wartet.
        catch (Exception ex)
        {
            _context.Log.Write($"Automatische Updates pausieren bis zum nächsten Start: {ex}");
        }
    }

    private UpdateStep NextStep()
    {
        var updates = _context.Updates;
        var offered = updates is { State: UpdateState.Available, CanInstall: true } ? updates.AvailableVersion : null;
        return _plan.Next(DateTimeOffset.Now, offered, updates.State == UpdateState.ReadyAfterRestart, Situation());
    }

    private UpdateSituation Situation()
    {
        var navigator = _context.Navigator;
        var sinceInput = _sinceInput.Elapsed;
        var sinceMouseOrKeyboard = SystemIdle.SinceLastInput();
        return new UpdateSituation(
            IsGameRunning: _context.Launcher.RunningGame is not null,
            IsStreaming: _context.IsStreaming(),
            IsBrowserOpen: _context.Browser.IsOpen,
            // Bei schwarzem Bildschirm nicht: Die neu gestartete Konsole wüsste nicht, dass er aus ist.
            IsHomeInFront: navigator.CurrentPage is HomePage && navigator.CurrentSheet is null
                && Foreground.IsForeground(_console) && !_context.IsScreenBlank(),
            SinceInput: sinceMouseOrKeyboard < sinceInput ? sinceMouseOrKeyboard : sinceInput);
    }

    private async Task RunAsync(UpdateStep step)
    {
        switch (step)
        {
            case UpdateStep.Check:
                await _context.Updates.CheckAsync();
                _plan.CheckFinished(DateTimeOffset.Now, isAnswered: _context.Updates.State != UpdateState.Unknown);
                AnnounceIfManual();
                break;
            case UpdateStep.Download:
                await _context.Updates.DownloadAsync();
                if (_context.Updates.State == UpdateState.ReadyAfterRestart)
                    _context.Navigator.ShowToast($"Update {_context.Updates.AvailableVersion} geladen", Icons.Download);
                break;
            case UpdateStep.Restart when WatchdogInstance.IsRunning():
                _context.Log.Write($"Konsole startet neu für Update {_context.Updates.AvailableVersion}");
                Application.Current.Shutdown();
                break;
        }
    }

    /// <summary>Nennt eine neue Version, die nicht von selbst kommt, weil die Signatur fehlt oder sie schon einmal abstürzte.</summary>
    private void AnnounceIfManual()
    {
        if (_context.Updates is not { State: UpdateState.Available, AvailableVersion: { } version } updates) return;
        if ((updates.CanInstall && !_plan.IsRejected(version)) || version == _announced) return;
        _announced = version;
        _context.Navigator.ShowToast($"Update {version} verfügbar", Icons.Download);
    }
}

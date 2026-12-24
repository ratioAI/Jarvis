using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using Jarvis.App.Input;
using Jarvis.App.Services;
using Jarvis.App.Shell;
using Jarvis.App.Theme;
using Jarvis.App.Windows;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Settings;
using Jarvis.Core.Watchdog;

namespace Jarvis.App;

/// <summary>
/// Start der Konsole. Nur eine Instanz pro Benutzer: eine zweite holt die laufende nach vorn.
/// Unbehandelte Fehler werden protokolliert und beenden das Programm, damit der Wächter neu startet.
/// </summary>
public partial class App : Application
{
    private const string InstanceMutexName = @"Local\Jarvis.Instance";
    private const string ShowEventName = @"Local\Jarvis.Show";
    private const string LogFileName = "konsole.log";

    private Mutex? _instance;
    private EventWaitHandle? _showEvent;
    private ControllerService? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains(LibraryCheckReport.Argument))
        {
            RunLibraryCheck();
            return;
        }

        _instance = new Mutex(true, InstanceMutexName, out bool first);
        if (!first)
        {
            if (EventWaitHandle.TryOpenExisting(ShowEventName, out var show)) show.Set();
            Shutdown();
            return;
        }

        bool demo = e.Args.Contains("--demo");
        bool windowed = e.Args.Contains("--fenster");
        bool isRestart = e.Args.Contains(RestartPolicy.RestartArgument);
        var paths = AppPaths.ForCurrentUser();
        paths.EnsureCreated();
        var log = new FileLog(Path.Combine(paths.LogsDirectory, LogFileName));
        DispatcherUnhandledException += (_, args) => log.Write($"Absturz: {args.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, args) => log.Write($"Absturz: {args.ExceptionObject}");

        var store = new JsonFileStore<ConsoleSettings>(paths.SettingsFile);
        var settings = store.Load();
        if (store.LastProblem is { } problem) log.Write(problem);
        LookSwitcher.Apply(settings.Display.Look);

        _controller = new ControllerService(Dispatcher, log, settings.Input);
        var context = Composition.Create(paths, settings, store, log, _controller, demo, isRestart: isRestart);
        context.RestartControllers = _controller.Restart;
        var window = new MainWindow(context, windowed);
        MainWindow = window;
        Composition.Attach(context, window);
        // Nach einem Neustart durch den Wächter soll die Konsole sofort bedienbar sein. Die Demo fasst kein Audiogerät an,
        // und die Vorschau zeichnet das Intro in eigenen Szenen.
        if (settings.Intro.IsEnabled && !isRestart && !demo) IntroPlayer.Play(context, window);
        else if (!demo) context.HomeMusic.Start();
        window.Show();
        _controller.Start();
        WatchForSecondInstance(window);
        log.Write("Konsole gestartet");
    }

    /// <summary>
    /// Schreibt die Bibliotheksprüfung und öffnet sie, ohne Fenster und vor der Einzelinstanz-Sperre: Sie liest nur
    /// und darf deshalb neben einer laufenden Konsole starten.
    /// </summary>
    private void RunLibraryCheck()
    {
        var paths = AppPaths.ForCurrentUser();
        paths.EnsureCreated();
        var log = new FileLog(Path.Combine(paths.LogsDirectory, LogFileName));
        var store = new JsonFileStore<ConsoleSettings>(paths.SettingsFile);
        var settings = store.Load();
        if (store.LastProblem is { } problem) log.Write(problem);
        try
        {
            var report = LibraryCheckReport.Write(paths, settings.Library, store.LastProblem, log);
            log.Write($"Bibliotheksprüfung geschrieben: {report}");
            Process.Start(new ProcessStartInfo(report) { UseShellExecute = true });
            Shutdown();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            log.Write($"Bibliotheksprüfung fehlgeschlagen: {ex.Message}");
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _showEvent?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }

    private void WatchForSecondInstance(Window window)
    {
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var thread = new Thread(() =>
        {
            // BringToFront statt Activate, weil die Konsole im Desktop-Modus minimiert ist.
            while (_showEvent.WaitOne()) Dispatcher.BeginInvoke(new Action(() => Foreground.BringToFront(window)));
        })
        { IsBackground = true, Name = "Zweite Instanz" };
        thread.Start();
    }
}

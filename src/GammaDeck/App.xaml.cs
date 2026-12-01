using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace GammaDeck;

public partial class App : Application
{
    private static GammaService? _gamma;
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Elevated helper mode: write the registry value and exit, nothing else.
        if (e.Args.Contains(GammaRange.HelperArg))
        {
            Shutdown(GammaRange.WriteValue() ? 0 : 1);
            return;
        }

        // A second instance would capture an already-modified ramp as "original".
        _singleInstance = new Mutex(true, @"Local\GammaDeck.SingleInstance", out bool first);
        if (!first)
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, _) => RestoreGamma();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => RestoreGamma();

        var config = AppConfig.Load();
        Loc.Apply(string.IsNullOrEmpty(config.Language) ? Loc.SystemDefault() : config.Language);

        _gamma = new GammaService();
        var window = new MainWindow(_gamma, config);
        if (!e.Args.Contains(AutoStart.MinimizedArg)) window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        RestoreGamma();
        base.OnExit(e);
    }

    private static void RestoreGamma()
    {
        try { _gamma?.RestoreAndClose(); }
        catch (Exception) { /* best effort while shutting down */ }
        try { ColorEffect.Reset(); }
        catch (Exception) { /* best effort while shutting down */ }
        try { Ddc.RestoreBlocking(); }
        catch (Exception) { /* monitor may be gone */ }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        RestoreGamma();
        e.Handled = true;
        MessageBox.Show(e.Exception.ToString(), "GammaDeck error", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }
}

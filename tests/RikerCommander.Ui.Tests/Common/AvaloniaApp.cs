using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using ReactiveUI.Avalonia.Reactive;
using Avalonia.Threading;
using RikerCommander.Configuration;
using RikerCommander.DependencyInjection;
using RikerCommander.Views;
using Splat;

namespace RikerCommander.Ui.Tests.Common;

public static class AvaloniaApp
{
    public static void RegisterDependencies()
    {
        var config = new DataAccessConfiguration
        {
            UseInMemoryDatabase = true
        };

        Bootstrapper.Register(Locator.CurrentMutable, Locator.Current, config);
    }

    public static void Stop()
    {
        var app = GetApp();
        if (app is IDisposable disposable)
        {
            Dispatcher.UIThread.Post(disposable.Dispose);
        }

        Dispatcher.UIThread.Post(() => app.Shutdown());
    }

    public static MainWindow GetMainWindow() => (MainWindow) GetApp().MainWindow;

    public static IClassicDesktopStyleApplicationLifetime GetApp() =>
        (IClassicDesktopStyleApplicationLifetime) Application.Current.ApplicationLifetime;

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<App>()
            .UsePlatformDetect()
            .UseReactiveUI(_ => { })
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
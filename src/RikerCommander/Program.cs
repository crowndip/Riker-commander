using System;
using System.Reactive;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ReactiveUI.Avalonia.Reactive;
using RikerCommander.Configuration;
using RikerCommander.DependencyInjection;
using RikerCommander.Diagnostics;
using RikerCommander.Extensions;
using CommandLine;
using Microsoft.Extensions.Logging;
using Splat;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace RikerCommander;

internal static class Program
{
    private const int TimeoutSeconds = 3;
    internal static CommandLineOptions StartupOptions { get; private set; } = new();

    [STAThread]
    public static void Main(string[] args)
    {
        DebugFileLogger.WriteSessionStart();
        SubscribeToGlobalExceptionEvents();

        var parserResult = Parser
            .Default
            .ParseArguments<CommandLineOptions>(args);

        var shouldExit = parserResult.Tag == ParserResultType.NotParsed;
        if (shouldExit)
        {
            return;
        }

        var parsed = (Parsed<CommandLineOptions>) parserResult;
        StartupOptions = parsed.Value;
        var dataAccessConfig = new DataAccessConfiguration
        {
            UseInMemoryDatabase = parsed.Value.IsIncognitoModeEnabled
        };

        var mutexName = parsed.Value.AllowMultipleInstances
            ? $"{typeof(Program).FullName}-{Guid.NewGuid():N}"
            : typeof(Program).FullName;
        using var mutex = new Mutex(false, mutexName);
        var ownsMutex = false;

        try
        {
            ownsMutex = mutex.WaitOne(TimeSpan.FromSeconds(TimeoutSeconds), true);
            if (!ownsMutex)
            {
                return;
            }

            RegisterDependencies(dataAccessConfig);
            RunBackgroundTasks();

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);
        }
        finally
        {
            if (ownsMutex)
            {
                mutex.ReleaseMutex();
            }
        }
    }

    private static void SubscribeToGlobalExceptionEvents()
    {
        RikerCommander.Extensions.TaskExtensions.ExceptionObserver = exception =>
            DebugFileLogger.WriteException(exception, "Unobserved fire-and-forget task");

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            var exception = args.ExceptionObject as Exception ??
                            new Exception($"Unhandled non-exception object: {args.ExceptionObject}");
            DebugFileLogger.WriteException(exception, "Unhandled application-domain exception", args.IsTerminating);

            TryLogCritical(exception, "Unhandled application-domain exception");
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            DebugFileLogger.WriteException(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };

        Dispatcher.UIThread.UnhandledException += (_, args) =>
        {
            args.Handled = UiExceptionGuard.Handle(args.Exception, "Unhandled UI dispatcher exception");
        };
    }

    private static void TryLogCritical(Exception exception, string context)
    {
        try
        {
            Locator.Current.GetService<ILogger>()?.LogCritical(exception, "{Context}", context);
        }
        catch (Exception loggingException)
        {
            DebugFileLogger.WriteException(loggingException, "Writing an exception through the configured logger");
        }
    }

    private static void RegisterDependencies(DataAccessConfiguration dataAccessConfig) =>
        Bootstrapper.Register(Locator.CurrentMutable, Locator.Current, dataAccessConfig);

    private static void RunBackgroundTasks() =>
        BackgroundTasksRunner.Start(Locator.Current);

    private static AppBuilder BuildAvaloniaApp()
        => AppBuilder
            .Configure<App>()
            .UsePlatformDetect()
            .LogToTrace()
            .UseReactiveUI(builder => builder.WithExceptionHandler(Observer.Create<Exception>(exception =>
            {
                if (!UiExceptionGuard.Handle(exception, "Executing a command"))
                {
                    ExceptionDispatchInfo.Capture(exception).Throw();
                }
            })));
}
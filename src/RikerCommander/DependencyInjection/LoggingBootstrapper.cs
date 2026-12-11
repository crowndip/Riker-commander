using System.IO;
using RikerCommander.Configuration;
using Serilog;
using Serilog.Extensions.Logging;
using Splat;

namespace RikerCommander.DependencyInjection;

public static class LoggingBootstrapper
{
    public static void RegisterLogging(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton(() =>
        {
            var config = resolver.GetRequiredService<LoggingConfiguration>();
            var logFilePath = GetLogFileName(config);
            var logger = new LoggerConfiguration()
                .MinimumLevel.Override("Default", config.DefaultLogLevel)
                .MinimumLevel.Override("Microsoft", config.MicrosoftLogLevel)
                .WriteTo.Console()
                .WriteTo.RollingFile(logFilePath, fileSizeLimitBytes: config.LimitBytes)
                .CreateLogger();
            var factory = new SerilogLoggerFactory(logger);

            return factory.CreateLogger("Default");
        });
    }

    private static string GetLogFileName(LoggingConfiguration config)
    {
        var localData = System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
        {
            localData = Path.GetTempPath();
        }
        var logDirectory = Path.Combine(localData, "RikerCommander", "Logs");

        if (!Directory.Exists(logDirectory))
        {
            Directory.CreateDirectory(logDirectory);
        }

        // The configured log filename must not escape the selected log directory.
        var logName = config.LogFileName;
        if (string.IsNullOrWhiteSpace(logName) || Path.IsPathRooted(logName) ||
            logName != Path.GetFileName(logName) || logName is "." or ".." ||
            logName.Contains('\\') || logName.Contains(':'))
            throw new InvalidDataException("Invalid log filename in configuration.");
        return Path.Combine(logDirectory, logName);
    }
}
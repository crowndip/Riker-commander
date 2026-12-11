using System;
using System.Threading.Tasks;

namespace RikerCommander.Diagnostics;

internal static class UiExceptionGuard
{
    public static event Action<string> RecoverableException;

    public static bool Handle(Exception exception, string context)
    {
        DebugFileLogger.WriteException(exception, context);
        if (IsFatal(exception))
        {
            return false;
        }

        try
        {
            RecoverableException?.Invoke($"{context}: {exception.Message}");
        }
        catch (Exception notificationException)
        {
            DebugFileLogger.WriteException(notificationException, "Displaying the UI error notification");
        }

        return true;
    }

    public static async Task RunAsync(Func<Task> action, string context)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            Handle(exception, context);
        }
    }

    public static bool IsFatal(Exception exception) => exception is
        OutOfMemoryException or
        StackOverflowException or
        AccessViolationException or
        AppDomainUnloadedException or
        BadImageFormatException or
        CannotUnloadAppDomainException;
}
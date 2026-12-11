using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace RikerCommander.Extensions;

public static class TaskExtensions
{
    /// <summary>
    /// Optional application-level observer for fire-and-forget failures.
    /// </summary>
    public static Action<Exception> ExceptionObserver { get; set; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Forget(this Task task)
    {
        if (task is null)
        {
            return;
        }

        ObserveAsync(task);
    }

    private static async void ObserveAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Cancellation is normal for superseded navigation and background work.
        }
        catch (Exception exception)
        {
            try
            {
                if (ExceptionObserver is null)
                {
                    Trace.WriteLine(exception);
                }
                else
                {
                    ExceptionObserver(exception);
                }
            }
            catch (Exception observerException)
            {
                Trace.WriteLine(observerException);
            }
        }
    }
}
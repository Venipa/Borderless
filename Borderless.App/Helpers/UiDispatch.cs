using AwAUI.Threading;

namespace Borderless.App.Helpers;

/// <summary>
/// Marshals work onto the AwAUI UI thread without blocking callers.
/// Work posted before the platform dispatcher is attached is queued and flushed on attach.
/// </summary>
public static class UiDispatch
{
    private static readonly object Gate = new();
    private static readonly List<Action> Pending = [];
    private static IDispatcher? _dispatcher;

    public static void Attach(IDispatcher dispatcher)
    {
        List<Action> queued;
        lock (Gate)
        {
            if (_dispatcher is not null)
            {
                return;
            }

            _dispatcher = dispatcher;
            queued = [.. Pending];
            Pending.Clear();
        }

        foreach (var action in queued)
        {
            dispatcher.Post(action);
        }
    }

    public static bool CheckAccess() => _dispatcher?.CheckAccess() ?? false;

    /// <summary>Always queues, so callers on the UI thread never re-enter.</summary>
    public static void Post(Action action)
    {
        lock (Gate)
        {
            if (_dispatcher is null)
            {
                Pending.Add(action);
                return;
            }
        }

        _dispatcher.Post(action);
    }

    public static Task InvokeAsync(Action action) =>
        InvokeAsync(() =>
        {
            action();
            return true;
        });

    public static Task<T> InvokeAsync<T>(Func<T> func)
    {
        if (CheckAccess())
        {
            return Task.FromResult(func());
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                tcs.SetResult(func());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        return tcs.Task;
    }
}

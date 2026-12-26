using Avalonia;
using WallAligner.Core;

namespace WallAligner;

internal static class Program
{
    internal static WallSession? session;
    internal static CancellationTokenSource? lifetime;
    internal static Task? session_task;
    internal static Action? on_activated;
    internal static Action<Exception?>? on_session_ended;
    internal static int pending_activation;
    internal static int session_ended;
    internal static Exception? session_error;

    [STAThread]
    public static void Main(string[] args)
    {
        lifetime = new CancellationTokenSource();
        session = new WallSession(args);
        session.activated += () =>
        {
            if (on_activated is { } callback) callback();
            else Interlocked.Exchange(ref pending_activation, 1);
        };
        session_task = Task.Run(() => run_session(session, lifetime.Token));
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    static async Task run_session(WallSession active, CancellationToken token)
    {
        Exception? failure = null;
        try
        {
            await active.start(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }
        catch (Exception error)
        {
            failure = error;
        }
        session_error = failure;
        Interlocked.Exchange(ref session_ended, 1);
        on_session_ended?.Invoke(failure);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>().UsePlatformDetect();
#if DEBUG
        builder = builder.LogToTrace();
#endif
        return builder;
    }
}

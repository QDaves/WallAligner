using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using WallAligner.Core;

namespace WallAligner;

public sealed class App : Application
{
    MainWindow? window;
    bool shutting_down;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var lifetime = Program.lifetime ?? new CancellationTokenSource();
            var session = Program.session ?? new WallSession([]);
            Program.lifetime = lifetime;
            Program.session = session;

            void show_window()
            {
                if (shutting_down) return;
                if (window is null)
                {
                    window = new MainWindow(session);
                    if (!session.launched_by_host) desktop.MainWindow = window;
                }
                if (window.WindowState == WindowState.Minimized)
                    window.WindowState = WindowState.Normal;
                if (!window.IsVisible) window.Show();
                window.Activate();
            }

            void session_ended(Exception? error)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (shutting_down) return;
                    if (session.launched_by_host)
                    {
                        shutting_down = true;
                        window?.force_close();
                        desktop.Shutdown();
                    }
                    else if (error is not null)
                    {
                        window?.show_status(error.Message);
                    }
                });
            }

            Program.on_activated = () => Dispatcher.UIThread.Post(show_window);
            Program.on_session_ended = session_ended;

            if (session.launched_by_host)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                if (Interlocked.Exchange(ref Program.pending_activation, 0) != 0)
                    show_window();
                if (Volatile.Read(ref Program.session_ended) != 0)
                    session_ended(Program.session_error);
            }
            else
            {
                desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
                show_window();
                if (Volatile.Read(ref Program.session_ended) != 0 && Program.session_error is { } error)
                    window?.show_status(error.Message);
            }

            desktop.Exit += (_, _) =>
            {
                shutting_down = true;
                Program.on_activated = null;
                Program.on_session_ended = null;
                lifetime.Cancel();
                try { Task.Run(() => session.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2)); }
                catch { }
                lifetime.Dispose();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}

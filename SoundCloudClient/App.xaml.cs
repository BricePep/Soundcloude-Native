using System;
using System.Threading;
using System.Windows;

namespace SoundCloudClient
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private const string MutexName = "SCNative_SingleInstance";
        private const string ShowEventName = "SCNative_ShowEvent";

        private Mutex? _singleInstanceMutex;
        private EventWaitHandle? _showEvent;
        private Thread? _showEventListener;

        private SplashScreen? _splash;

        private async void App_OnStartup(object sender, StartupEventArgs e)
        {
            // --- Single-instance check ---
            _singleInstanceMutex = new Mutex(true, MutexName, out bool createdNew);

            if (!createdNew)
            {
                // Another instance is already running — signal it to show itself, then exit
                try
                {
                    using var existingEvent = EventWaitHandle.OpenExisting(ShowEventName);
                    existingEvent.Set();
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                    // Event doesn't exist (shouldn't happen if first instance is running), ignore
                }

                Shutdown();
                return;
            }

            // First instance — create the named event and start a listener thread
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

            _showEventListener = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        _showEvent.WaitOne();
                    }
                    catch (AbandonedMutexException)
                    {
                        // Another process exited unexpectedly; continue waiting
                        continue;
                    }
                    catch (ObjectDisposedException)
                    {
                        // App is shutting down
                        break;
                    }

                    // Signal the first instance's main window to show from tray
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (MainWindow is MainWindow mw)
                            mw.ShowFromTray();
                    }));
                }
            })
            {
                IsBackground = true
            };
            _showEventListener.Start();

            // Глобальный обработчик непойманных исключений — предотвращает краш
            DispatcherUnhandledException += (s, args) =>
            {
                System.Diagnostics.Debug.WriteLine($"[CRASH] {args.Exception}");
                MessageBox.Show($"Ошибка: {args.Exception.Message}\n\n{args.Exception.StackTrace}", "CRASH", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                if (args.ExceptionObject is Exception ex)
                    System.Diagnostics.Debug.WriteLine($"[CRASH Domain] {ex}");
            };

            // Показываем splash screen
            _splash = new SplashScreen();
            _splash.Show();

            // Создаём главное окно (но не показываем)
            var mainWindow = new MainWindow();

            // Даём splash-анимации отыграть минимум 3.5 секунды
            await Task.Delay(3500);

            // Плавно закрываем splash
            _splash.FadeOut();

            // Ждём завершения fade-out
            await Task.Delay(400);

            // Показываем главное окно
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Clean up single-instance primitives
            _showEvent?.Dispose();
            _showEvent = null;

            if (_singleInstanceMutex != null)
            {
                try
                {
                    _singleInstanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // Mutex not owned by this thread — ignore
                }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }

            base.OnExit(e);
        }
    }
}

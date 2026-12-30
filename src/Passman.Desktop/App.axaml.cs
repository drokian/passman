using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Passman.Core;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;
using Passman.Desktop.Views;

namespace Passman.Desktop;

/// <summary>The Avalonia application: loads the theme and opens the main window.</summary>
public partial class App : Application
{
    /// <inheritdoc />
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        NativeMenu.SetMenu(this, CreateApplicationMenu());
    }

    /// <summary>
    /// The menu under the app's name in the macOS menu bar; macOS adds Hide and Quit to it. Other
    /// systems do not show it.
    /// </summary>
    /// <remarks>
    /// Without a menu of its own the app gets Avalonia's, which starts with "About Avalonia". The
    /// one item only shows the name and version, so it needs no translation and does nothing.
    /// </remarks>
    /// <returns>The menu.</returns>
    internal static NativeMenu CreateApplicationMenu() =>
        [new NativeMenuItem($"Passman {PassmanInfo.Version}") { IsEnabled = false }];

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var clipboard = new ClipboardGuard(new AvaloniaClipboardService(window));
            var viewModel = new MainWindowViewModel(
                new AvaloniaFileDialogService(window), clipboard, preferences: PreferencesStore.ForCurrentUser());
            window.DataContext = viewModel;
            desktop.MainWindow = window;

            window.Closing += async (_, e) =>
            {
                // Closing with unsaved changes asks first; the page shows the question.
                if (!viewModel.TryClose())
                {
                    e.Cancel = true;
                    return;
                }

                // A copied value is removed before the window goes. The clipboard is used
                // asynchronously, so the first close is cancelled and repeated once it is done;
                // waiting synchronously here could deadlock the UI thread.
                if (viewModel.HoldsClipboardCopy)
                {
                    e.Cancel = true;
                    await viewModel.ClearClipboardAsync();
                    window.Close();
                }
            };
            viewModel.CloseRequested += (_, _) => window.Close();

            // Automatic lock: keyboard and mouse input in the window counts as activity. The
            // tunnel route with handledEventsToo sees every input, even what a control handles.
            // Input that locks the vault (the first touch after the idle time ran out) is marked
            // handled, so controls of the locked page never act on it: their own handlers skip
            // handled events.
            void Active(object? sender, RoutedEventArgs e)
            {
                if (viewModel.RecordActivity())
                {
                    e.Handled = true;
                }
            }

            const RoutingStrategies AllInput = RoutingStrategies.Tunnel;
            window.AddHandler(InputElement.KeyDownEvent, Active, AllInput, handledEventsToo: true);
            window.AddHandler(InputElement.PointerPressedEvent, Active, AllInput, handledEventsToo: true);
            window.AddHandler(InputElement.PointerMovedEvent, Active, AllInput, handledEventsToo: true);
            window.AddHandler(InputElement.PointerWheelChangedEvent, Active, AllInput, handledEventsToo: true);

            // Checked every few seconds, so the vault locks at most that much later than set.
            DispatcherTimer.Run(
                () =>
                {
                    _ = viewModel.CheckIdle();
                    return true;
                },
                TimeSpan.FromSeconds(5));

            // Windows also says when the computer locks or goes to sleep; Linux and macOS are
            // covered by the idle time above (docs/security-design.md, section 9).
            if (OperatingSystem.IsWindows())
            {
                window.Opened += (_, _) =>
                {
                    if (OperatingSystem.IsWindows())
                    {
                        WindowsSessionWatcher.Watch(window, viewModel.LockWithComputer);
                    }
                };
            }

            // Lock an open vault when the app closes: the key is zeroed, not left to the OS.
            desktop.Exit += (_, _) => viewModel.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;
using Passman.Desktop.Views;

namespace Passman.Desktop;

/// <summary>The Avalonia application: loads the theme and opens the main window.</summary>
public partial class App : Application
{
    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var clipboard = new ClipboardGuard(new AvaloniaClipboardService(window));
            var viewModel = new MainWindowViewModel(new AvaloniaFileDialogService(window), clipboard);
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

            // Lock an open vault when the app closes: the key is zeroed, not left to the OS.
            desktop.Exit += (_, _) => viewModel.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}

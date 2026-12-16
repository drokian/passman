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
            var viewModel = new MainWindowViewModel(new AvaloniaFileDialogService(window));
            window.DataContext = viewModel;
            desktop.MainWindow = window;

            // Closing with unsaved changes asks first; the page shows the question.
            window.Closing += (_, e) => e.Cancel = !viewModel.TryClose();
            viewModel.CloseRequested += (_, _) => window.Close();

            // Lock an open vault when the app closes: the key is zeroed, not left to the OS.
            desktop.Exit += (_, _) => viewModel.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}

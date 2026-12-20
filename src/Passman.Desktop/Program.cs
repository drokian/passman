using Avalonia;
using Passman.Desktop.Services;

namespace Passman.Desktop;

/// <summary>Entry point of the desktop app.</summary>
internal static class Program
{
    /// <summary>Starts the app. Nothing that uses Avalonia may run before <see cref="BuildAvaloniaApp"/>.</summary>
    /// <param name="args">Command-line arguments.</param>
    [STAThread]
    public static void Main(string[] args)
    {
        // The language comes first: every text is looked up in it from here on.
        UiLanguage.Apply(PreferencesStore.ForCurrentUser().LoadLanguage());
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Avalonia configuration; also used by the XAML previewer in the IDE.</summary>
    /// <returns>The configured app builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}

using System.Globalization;
using System.Text;
using Passman.Core;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>The main window. For now it only shows a welcome screen.</summary>
public sealed class MainWindowViewModel : ViewModelBase
{
    /// <summary>The window title.</summary>
    public string Title { get; } = Strings.MainWindow_Title;

    /// <summary>The app version, from the VERSION file through <see cref="PassmanInfo.Version"/>.</summary>
    public string VersionText { get; } = string.Format(
        CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.About_Version), PassmanInfo.Version);
}

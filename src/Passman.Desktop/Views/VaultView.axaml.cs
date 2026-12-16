using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Views;

/// <summary>The page described in VaultView.axaml.</summary>
public partial class VaultView : UserControl
{
    /// <summary>Creates the page.</summary>
    public VaultView()
    {
        InitializeComponent();

        // Tunnel, so the shortcuts work wherever the focus is on the page.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        // Ctrl+F (Cmd+F on macOS) jumps to the search box.
        var command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        if (e.Key == Key.F && e.KeyModifiers == command)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsFocused && DataContext is VaultViewModel { IsSearching: true } page)
        {
            // Escape in the search box ends the search.
            page.SearchText = string.Empty;
            e.Handled = true;
        }
    }
}

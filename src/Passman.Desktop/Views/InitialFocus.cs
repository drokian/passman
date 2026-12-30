using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Passman.Desktop.Views;

/// <summary>
/// Puts the keyboard focus on the first field of a page or form when it appears, so the user can
/// type at once: <c>views:InitialFocus.IsEnabled="True"</c>.
/// </summary>
/// <remarks>
/// The field also gets the focus back when it is enabled again. Password fields are disabled while
/// a key is derived, which takes the focus away; after a wrong password the user can then retype
/// it without reaching for the mouse.
/// </remarks>
public static class InitialFocus
{
    /// <summary>Whether the control takes the focus when it appears or is enabled again.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsEnabled", typeof(InitialFocus));

    static InitialFocus()
    {
        IsEnabledProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            control.AttachedToVisualTree -= OnAttached;
            control.PropertyChanged -= OnPropertyChanged;
            if (change.GetNewValue<bool>())
            {
                control.AttachedToVisualTree += OnAttached;
                control.PropertyChanged += OnPropertyChanged;
            }
        });
    }

    /// <summary>Reads <see cref="IsEnabledProperty"/>.</summary>
    /// <param name="control">The control.</param>
    /// <returns>Whether the control takes the focus when it appears.</returns>
    public static bool GetIsEnabled(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(IsEnabledProperty);
    }

    /// <summary>Sets <see cref="IsEnabledProperty"/>.</summary>
    /// <param name="control">The control.</param>
    /// <param name="value">Whether the control takes the focus when it appears.</param>
    public static void SetIsEnabled(Control control, bool value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(IsEnabledProperty, value);
    }

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e) => FocusLater((Control)sender!);

    private static void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == InputElement.IsEnabledProperty && e.GetNewValue<bool>())
        {
            FocusLater((Control)sender!);
        }
    }

    // Later, because the control cannot take the focus before the layout has made it visible.
    private static void FocusLater(Control control) =>
        Dispatcher.UIThread.Post(() => control.Focus(), DispatcherPriority.Input);
}

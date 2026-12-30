using Avalonia.Data.Converters;

namespace Passman.Desktop.Views;

/// <summary>Hides or shows the text of an input field, following a "Show" choice in the view model.</summary>
/// <remarks>
/// <c>TextBox.RevealPassword</c> looks like the property for this, but Avalonia switches it off by
/// itself whenever the field loses the focus. The value then turned into dots although "Show" was
/// still ticked. <c>TextBox.PasswordChar</c> is left alone, so the view model stays in charge.
/// </remarks>
public static class SecretMask
{
    /// <summary>The character shown instead of each hidden one.</summary>
    public const char Hidden = '●';

    /// <summary>The value that makes a text box show its text as it is.</summary>
    public const char Visible = '\0';

    /// <summary>Turns "is the value visible" into the password character.</summary>
    public static IValueConverter FromIsVisible { get; } =
        new FuncValueConverter<bool, char>(isVisible => isVisible ? Visible : Hidden);
}

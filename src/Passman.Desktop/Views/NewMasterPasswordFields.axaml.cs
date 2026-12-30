using Avalonia.Controls;

namespace Passman.Desktop.Views;

/// <summary>The fields described in NewMasterPasswordFields.axaml.</summary>
public partial class NewMasterPasswordFields : UserControl
{
    /// <summary>Creates the fields.</summary>
    public NewMasterPasswordFields() => InitializeComponent();

    /// <summary>
    /// Whether the new password gets the focus when the fields appear. On when it is the first
    /// field of the page; not when the current password comes before it.
    /// </summary>
    public bool FocusFirstField
    {
        get => InitialFocus.GetIsEnabled(PasswordBox);
        set => InitialFocus.SetIsEnabled(PasswordBox, value);
    }
}

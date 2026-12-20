using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.Model;

namespace Passman.Desktop.ViewModels;

/// <summary>One custom field in the entry form: a copy, so the vault changes only when the form is saved.</summary>
/// <remarks>
/// A new field starts hidden. Forgetting to show a port number is harmless; forgetting to hide a
/// token would leave it readable on the screen and make the search look inside it.
/// </remarks>
public sealed partial class CustomFieldEditorViewModel : ViewModelBase
{
    private readonly Action<CustomFieldEditorViewModel> _remove;

    /// <summary>Starts editing a copy of <paramref name="existing"/>, or a new, hidden field when it is <see langword="null"/>.</summary>
    /// <param name="existing">The field to edit, or <see langword="null"/>.</param>
    /// <param name="remove">Called with this field when the user removes it from the form.</param>
    public CustomFieldEditorViewModel(CustomField? existing, Action<CustomFieldEditorViewModel> remove)
    {
        _remove = remove;
        _name = existing?.Name ?? string.Empty;
        _value = existing?.Value ?? string.Empty;
        _isSecret = existing?.IsSecret ?? true;
    }

    /// <summary>The field name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameMissing))]
    private string _name;

    /// <summary>The value.</summary>
    /// <remarks>A .NET string cannot be erased from memory; see docs/security-design.md, section 9.</remarks>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameMissing))]
    private string _value;

    /// <summary>Whether the value is hidden like a password, here and in the details.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValueVisible))]
    private bool _isSecret;

    /// <summary>Whether a hidden value is shown while typing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValueVisible))]
    private bool _isRevealed;

    /// <summary>Whether the value is readable in the form.</summary>
    public bool IsValueVisible => !IsSecret || IsRevealed;

    /// <summary>Whether the row was left completely empty. Such a row is not saved.</summary>
    public bool IsBlank => string.IsNullOrWhiteSpace(Name) && string.IsNullOrEmpty(Value);

    /// <summary>Whether there is a value without a name, which is not allowed: nobody could tell later what it is.</summary>
    public bool NameMissing => string.IsNullOrWhiteSpace(Name) && !IsBlank;

    /// <summary>Makes the field to store. The value is kept exactly as typed.</summary>
    /// <returns>A new field.</returns>
    public CustomField ToField() => new() { Name = Name.Trim(), Value = Value, IsSecret = IsSecret };

    // Hiding a value again must hide it at once, even if an earlier "Show" is still remembered.
    partial void OnIsSecretChanged(bool value) => IsRevealed = false;

    [RelayCommand]
    private void Remove() => _remove(this);
}

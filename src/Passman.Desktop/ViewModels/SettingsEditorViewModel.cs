using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.Model;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// The Settings form: the language and the vault's lock and clipboard times. Nothing changes
/// until <see cref="SaveCommand"/> runs, so Cancel simply drops the form.
/// </summary>
/// <remarks>
/// The times are typed as text and checked here, so a value outside its range gets a message
/// instead of being silently changed into another number.
/// </remarks>
public sealed partial class SettingsEditorViewModel : ViewModelBase
{
    private readonly Action<SettingsEditorViewModel> _save;
    private readonly Action _cancel;

    /// <summary>Starts with the values in use now.</summary>
    /// <param name="settings">
    /// The vault's settings. A stored value outside its range is shown as the default, because
    /// that is what the app uses.
    /// </param>
    /// <param name="save">Called with this form when the user saves.</param>
    /// <param name="cancel">Called when the user cancels.</param>
    public SettingsEditorViewModel(VaultSettings settings, Action<SettingsEditorViewModel> save, Action cancel)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _save = save;
        _cancel = cancel;
        Languages = LanguageOption.All();
        _selectedLanguage = Languages.First(l => l.IsCurrent);
        _autoLockMinutesText = settings.AutoLockMinutesOrDefault().ToString(CultureInfo.InvariantCulture);
        _clipboardClearSecondsText = settings.ClipboardClearSecondsOrDefault().ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The languages to choose from.</summary>
    public IReadOnlyList<LanguageOption> Languages { get; }

    /// <summary>The chosen language.</summary>
    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    /// <summary>Minutes of inactivity before the vault locks itself, as typed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoLockError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _autoLockMinutesText;

    /// <summary>Seconds before a copied value is cleared, as typed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ClipboardClearError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _clipboardClearSecondsText;

    /// <summary>The typed idle time, or <see langword="null"/> if it is not an allowed number.</summary>
    public int? AutoLockMinutes =>
        ParseWholeNumber(AutoLockMinutesText) is { } minutes && VaultSettings.IsValidAutoLockMinutes(minutes) ? minutes : null;

    /// <summary>The typed clipboard time, or <see langword="null"/> if it is not an allowed number.</summary>
    public int? ClipboardClearSeconds =>
        ParseWholeNumber(ClipboardClearSecondsText) is { } seconds && VaultSettings.IsValidClipboardClearSeconds(seconds) ? seconds : null;

    /// <summary>What is wrong with the typed idle time, or <see langword="null"/>.</summary>
    public string? AutoLockError => AutoLockMinutes is null
        ? OutOfRange(VaultSettings.MinAutoLockMinutes, VaultSettings.MaxAutoLockMinutes)
        : null;

    /// <summary>What is wrong with the typed clipboard time, or <see langword="null"/>.</summary>
    public string? ClipboardClearError => ClipboardClearSeconds is null
        ? OutOfRange(VaultSettings.MinClipboardClearSeconds, VaultSettings.MaxClipboardClearSeconds)
        : null;

    /// <summary>The allowed idle times, in words.</summary>
    public string AutoLockRange { get; } = Range(VaultSettings.MinAutoLockMinutes, VaultSettings.MaxAutoLockMinutes);

    /// <summary>The allowed clipboard times, in words.</summary>
    public string ClipboardClearRange { get; } = Range(VaultSettings.MinClipboardClearSeconds, VaultSettings.MaxClipboardClearSeconds);

    /// <summary>Copies the times into <paramref name="settings"/>. Call only when <see cref="SaveCommand"/> can run.</summary>
    /// <param name="settings">The vault's settings.</param>
    public void ApplyTo(VaultSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.AutoLockMinutes = AutoLockMinutes ?? throw new InvalidOperationException("The idle time is not valid.");
        settings.ClipboardClearSeconds = ClipboardClearSeconds ?? throw new InvalidOperationException("The clipboard time is not valid.");
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save() => _save(this);

    private bool CanSave() => AutoLockMinutes is not null && ClipboardClearSeconds is not null;

    [RelayCommand]
    private void Cancel() => _cancel();

    // Digits only, with surrounding spaces allowed: no signs, decimals or thousands separators,
    // which read differently in different languages.
    private static int? ParseWholeNumber(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static string OutOfRange(int min, int max) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Settings_OutOfRange), min, max);

    private static string Range(int min, int max) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Settings_Range), min, max);
}

using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.Passwords;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// The password generator inside the entry form: random characters or random words. Every change
/// of an option generates a new value; the form's field changes only with <see cref="UseCommand"/>.
/// </summary>
/// <remarks>
/// The value is shown in plain text, because opening the generator is a deliberate act and the
/// user has to see what they choose. The strength comes from the exact entropy, not from the
/// strength meter: here it is known how the password was made, so nothing has to be estimated
/// (docs/security-design.md, section 11).
/// </remarks>
public sealed partial class PasswordGeneratorViewModel : ViewModelBase
{
    private readonly Action<string> _use;
    private readonly Action _close;

    /// <summary>Starts with the default options and a first value.</summary>
    /// <param name="use">Called with the generated value when the user takes it.</param>
    /// <param name="close">Called when the user closes the generator without taking a value.</param>
    public PasswordGeneratorViewModel(Action<string> use, Action close)
    {
        _use = use;
        _close = close;
        Separators =
        [
            new SeparatorOption(" ", Strings.Generator_SeparatorSpace),
            new SeparatorOption("-", Strings.Generator_SeparatorHyphen),
            new SeparatorOption(".", Strings.Generator_SeparatorPeriod),
            new SeparatorOption("_", Strings.Generator_SeparatorUnderscore),
        ];
        _selectedSeparator = Separators[0];
        Generate();
    }

    /// <summary>Whether to generate words instead of characters.</summary>
    [ObservableProperty]
    private bool _isPassphrase;

    /// <summary>The number of characters, as typed.</summary>
    [ObservableProperty]
    private string _lengthText = PasswordOptions.DefaultLength.ToString(CultureInfo.InvariantCulture);

    /// <summary>Whether to use <c>a</c>–<c>z</c>.</summary>
    [ObservableProperty]
    private bool _useLowercase = true;

    /// <summary>Whether to use <c>A</c>–<c>Z</c>.</summary>
    [ObservableProperty]
    private bool _useUppercase = true;

    /// <summary>Whether to use digits.</summary>
    [ObservableProperty]
    private bool _useDigits = true;

    /// <summary>Whether to use punctuation.</summary>
    [ObservableProperty]
    private bool _useSymbols = true;

    /// <summary>Whether to leave out characters that are easy to confuse.</summary>
    [ObservableProperty]
    private bool _excludeLookAlikes;

    /// <summary>The number of words, as typed.</summary>
    [ObservableProperty]
    private string _wordCountText = PassphraseOptions.DefaultWordCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>What to put between the words.</summary>
    [ObservableProperty]
    private SeparatorOption _selectedSeparator;

    /// <summary>The separators to choose from.</summary>
    public IReadOnlyList<SeparatorOption> Separators { get; }

    /// <summary>The generated password, or <see langword="null"/> while the options are not valid.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Value))]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyPropertyChangedFor(nameof(StrengthLevel))]
    [NotifyPropertyChangedFor(nameof(StrengthText))]
    [NotifyPropertyChangedFor(nameof(Explanation))]
    [NotifyCanExecuteChangedFor(nameof(RegenerateCommand))]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    private GeneratedPassword? _result;

    /// <summary>What is wrong with the options, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private string? _optionsError;

    /// <summary>The generated text.</summary>
    /// <remarks>A .NET string cannot be erased from memory; see docs/security-design.md, section 9.</remarks>
    public string? Value => Result?.Value;

    /// <summary>Whether there is a value to use.</summary>
    public bool HasResult => Result is not null;

    /// <summary>The score from 0 (very weak) to 4 (very strong), for the meter.</summary>
    public int StrengthLevel => Result is null ? 0 : (int)PasswordStrengthEstimator.ScoreFor(Result.EntropyBits);

    /// <summary>The score in words.</summary>
    public string? StrengthText => Result is null ? null : UiText.For(PasswordStrengthEstimator.ScoreFor(Result.EntropyBits));

    /// <summary>Where the strength comes from, for example "16 random picks from 94 characters: about 105 bits.".</summary>
    public string? Explanation => Result is null
        ? null
        : string.Format(
            CultureInfo.CurrentCulture,
            CompositeFormat.Parse(IsPassphrase ? Strings.Generator_WordsExplained : Strings.Generator_CharactersExplained),
            Result.Count,
            Result.PoolSize,
            Result.EntropyBits);

    partial void OnIsPassphraseChanged(bool value) => Generate();

    partial void OnLengthTextChanged(string value) => Generate();

    partial void OnUseLowercaseChanged(bool value) => Generate();

    partial void OnUseUppercaseChanged(bool value) => Generate();

    partial void OnUseDigitsChanged(bool value) => Generate();

    partial void OnUseSymbolsChanged(bool value) => Generate();

    partial void OnExcludeLookAlikesChanged(bool value) => Generate();

    partial void OnWordCountTextChanged(string value) => Generate();

    partial void OnSelectedSeparatorChanged(SeparatorOption value) => Generate();

    [RelayCommand(CanExecute = nameof(HasResult))]
    private void Regenerate() => Generate();

    [RelayCommand(CanExecute = nameof(HasResult))]
    private void Use() => _use(Result!.Value);

    [RelayCommand]
    private void Close() => _close();

    private void Generate()
    {
        OptionsError = null;
        Result = IsPassphrase ? GenerateWords() : GenerateCharacters();
    }

    private GeneratedPassword? GenerateCharacters()
    {
        if (WholeNumber.Parse(LengthText) is not { } length
            || length is < PasswordOptions.MinimumLength or > PasswordOptions.MaximumLength)
        {
            OptionsError = OutOfRange(PasswordOptions.MinimumLength, PasswordOptions.MaximumLength);
            return null;
        }

        var sets = (UseLowercase ? CharacterSets.Lowercase : CharacterSets.None)
            | (UseUppercase ? CharacterSets.Uppercase : CharacterSets.None)
            | (UseDigits ? CharacterSets.Digits : CharacterSets.None)
            | (UseSymbols ? CharacterSets.Symbols : CharacterSets.None);
        if (sets == CharacterSets.None)
        {
            OptionsError = Strings.Generator_NoSets;
            return null;
        }

        return PasswordGenerator.Generate(new PasswordOptions { Length = length, Sets = sets, ExcludeLookAlikes = ExcludeLookAlikes });
    }

    private GeneratedPassword? GenerateWords()
    {
        if (WholeNumber.Parse(WordCountText) is not { } words
            || words is < PassphraseOptions.MinimumWordCount or > PassphraseOptions.MaximumWordCount)
        {
            OptionsError = OutOfRange(PassphraseOptions.MinimumWordCount, PassphraseOptions.MaximumWordCount);
            return null;
        }

        return PasswordGenerator.GeneratePassphrase(new PassphraseOptions { WordCount = words, Separator = SelectedSeparator.Value });
    }

    private static string OutOfRange(int min, int max) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Settings_OutOfRange), min, max);
}

/// <summary>A separator with its name, for the separator list.</summary>
/// <param name="Value">The text between the words.</param>
/// <param name="Name">Its name in the current language.</param>
public sealed record SeparatorOption(string Value, string Name)
{
    /// <summary>What a screen reader calls the list row: Avalonia uses the item's text.</summary>
    /// <returns>The name.</returns>
    public override string ToString() => Name;
}

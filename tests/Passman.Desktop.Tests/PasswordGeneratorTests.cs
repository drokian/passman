using Passman.Core.Model;
using Passman.Core.Passwords;
using Passman.Desktop.Resources;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The texts depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class PasswordGeneratorTests : IDisposable
{
    public PasswordGeneratorTests() => UiLanguage.Apply(UiLanguage.English);

    public void Dispose() => UiLanguage.Apply(UiLanguage.Default);

    private static PasswordGeneratorViewModel Generator() => new(_ => { }, () => { });

    private static EntryEditorViewModel Form(EntryKind kind = EntryKind.Login, string secret = "old secret")
    {
        var entry = new Entry
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            Title = "Mail",
            Secret = secret,
            CreatedUtc = DateTime.UnixEpoch,
            ModifiedUtc = DateTime.UnixEpoch,
        };
        return new EntryEditorViewModel(entry, _ => { }, () => { });
    }

    // ----- The generator -----

    [Fact]
    public void Starts_WithSixteenCharactersAndTheirStrength()
    {
        var generator = Generator();

        Assert.False(generator.IsPassphrase);
        Assert.Equal(PasswordOptions.DefaultLength, generator.Value!.Length);
        Assert.Equal((int)StrengthScore.VeryStrong, generator.StrengthLevel);
        Assert.Equal(Strings.Strength_VeryStrong, generator.StrengthText);
        Assert.Equal(
            "16 characters, each picked at random from 94: about 105 bits. Each extra bit doubles an attacker’s work.",
            generator.Explanation);
        Assert.Null(generator.OptionsError);
    }

    [Fact]
    public void Options_LimitTheCharacters()
    {
        var generator = Generator();
        generator.UseUppercase = false;
        generator.UseSymbols = false;
        generator.ExcludeLookAlikes = true;
        generator.LengthText = "200";

        Assert.Equal(200, generator.Value!.Length);
        Assert.All(generator.Value, c => Assert.Contains(c, "abcdefghijkmnopqrstuvwxyz23456789"));
    }

    [Theory]
    [InlineData("3")]
    [InlineData("257")]
    [InlineData("")]
    [InlineData("many")]
    public void InvalidLength_IsExplained_AndNothingCanBeUsed(string typed)
    {
        var generator = Generator();

        generator.LengthText = typed;

        Assert.Equal("Enter a whole number from 4 to 256.", generator.OptionsError);
        Assert.Null(generator.Value);
        Assert.False(generator.UseCommand.CanExecute(null));
        Assert.False(generator.RegenerateCommand.CanExecute(null));

        generator.LengthText = "4";
        Assert.Null(generator.OptionsError);
        Assert.Equal(4, generator.Value!.Length);
        Assert.Equal((int)StrengthScore.Weak, generator.StrengthLevel);
        Assert.True(generator.UseCommand.CanExecute(null));
    }

    [Fact]
    public void NoCharacterSets_IsExplained()
    {
        var generator = Generator();
        generator.UseLowercase = generator.UseUppercase = generator.UseDigits = generator.UseSymbols = false;

        Assert.Equal(Strings.Generator_NoSets, generator.OptionsError);
        Assert.False(generator.HasResult);
    }

    [Fact]
    public void Words_UseTheChosenCountAndSeparator()
    {
        var generator = Generator();
        generator.IsPassphrase = true;
        Assert.Equal(PassphraseOptions.DefaultWordCount, generator.Value!.Split(' ').Length);
        Assert.Equal(
            "6 words, each picked at random from a list of 7776: about 78 bits. Each extra bit doubles an attacker’s work.",
            generator.Explanation);

        generator.WordCountText = "4";
        generator.SelectedSeparator = generator.Separators.Single(s => s.Value == "_");
        Assert.Equal(4, generator.Value!.Split('_').Length);

        generator.WordCountText = "2";
        Assert.Equal("Enter a whole number from 3 to 20.", generator.OptionsError);
        Assert.Null(generator.Value);
    }

    [Fact]
    public void EverySeparator_IsAcceptedByTheCore()
    {
        var generator = Generator();
        generator.IsPassphrase = true;

        foreach (var separator in generator.Separators)
        {
            generator.SelectedSeparator = separator;
            Assert.Contains(separator.Value, generator.Value!, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Regenerate_MakesAnotherValue()
    {
        var generator = Generator();
        var first = generator.Value;

        generator.RegenerateCommand.Execute(null);

        Assert.NotEqual(first, generator.Value);
    }

    // ----- In the entry form -----

    [Fact]
    public void Use_PutsTheValueIntoTheField_AndClosesTheGenerator()
    {
        var form = Form();
        form.OpenGeneratorCommand.Execute(null);
        Assert.False(form.OpenGeneratorCommand.CanExecute(null));
        var value = form.Generator!.Value;
        Assert.Equal("old secret", form.Secret);

        form.Generator.UseCommand.Execute(null);

        Assert.Equal(value, form.Secret);
        Assert.Equal("old secret", form.Existing!.Secret); // the vault changes only on Save
        Assert.False(form.IsSecretRevealed);
        Assert.Null(form.Generator);
        Assert.True(form.OpenGeneratorCommand.CanExecute(null));
    }

    [Fact]
    public void Close_KeepsTheField()
    {
        var form = Form();
        form.OpenGeneratorCommand.Execute(null);

        form.Generator!.CloseCommand.Execute(null);

        Assert.Equal("old secret", form.Secret);
        Assert.Null(form.Generator);
    }

    [Fact]
    public void Notes_HaveNoGenerator()
    {
        Assert.False(Form(EntryKind.Note).OpenGeneratorCommand.CanExecute(null));
        Assert.True(Form(EntryKind.ApiKey).OpenGeneratorCommand.CanExecute(null));

        var form = Form();
        form.OpenGeneratorCommand.Execute(null);
        form.SelectedKind = form.Kinds.Single(k => k.Kind == EntryKind.Note);

        Assert.Null(form.Generator);
        Assert.False(form.CanOpenGenerator);
        Assert.Equal("old secret", form.Secret);
    }
}

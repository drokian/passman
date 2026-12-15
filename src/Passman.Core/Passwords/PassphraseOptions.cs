namespace Passman.Core.Passwords;

/// <summary>Options for <see cref="PasswordGenerator.GeneratePassphrase(PassphraseOptions)"/>.</summary>
public sealed record PassphraseOptions
{
    /// <summary>The fewest words in a passphrase.</summary>
    public const int MinimumWordCount = 3;

    /// <summary>The most words in a passphrase.</summary>
    public const int MaximumWordCount = 20;

    /// <summary>The default: 6 words, about 77.5 bits.</summary>
    public const int DefaultWordCount = 6;

    /// <summary>The longest separator allowed.</summary>
    public const int MaximumSeparatorLength = 10;

    /// <summary>Number of words, each picked at random from the word list.</summary>
    public int WordCount { get; init; } = DefaultWordCount;

    /// <summary>
    /// Text placed between the words. It must not contain letters, so words can never merge into
    /// other words. The default is a space, which no word in the list contains; four words
    /// contain <c>-</c> (for example <c>t-shirt</c>), so with <c>-</c> as the separator the
    /// phrase only looks like it has more words.
    /// </summary>
    public string Separator { get; init; } = " ";

    /// <summary>
    /// Start every word with a capital letter. This applies to all words or none, so it is
    /// predictable and adds no entropy; it only helps with sites that demand capitals.
    /// </summary>
    public bool Capitalize { get; init; }
}

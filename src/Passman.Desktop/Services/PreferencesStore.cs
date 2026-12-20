using System.Globalization;
using System.Text.Json;

namespace Passman.Desktop.Services;

/// <summary>
/// Remembers the user interface language between runs, in a small plain JSON file such as
/// <c>%APPDATA%\Passman\preferences.json</c> on Windows.
/// </summary>
/// <remarks>
/// <para>
/// The language has to be known before a vault is unlocked, so it cannot live in the vault like
/// the other settings. The file holds nothing else: no secrets, and not even the path of a vault,
/// so it tells nobody where your vault is. Settings that protect the vault (lock and clipboard
/// times) stay inside the encrypted vault, where editing a plain file cannot weaken them.
/// </para>
/// <para>
/// A missing, unreadable or damaged file only means the default language: it must never stop
/// the app from starting.
/// </para>
/// </remarks>
public sealed class PreferencesStore
{
    /// <summary>A larger file is not read: a few bytes are enough for what it holds.</summary>
    public const int MaxFileBytes = 4096;

    private const string LanguageProperty = "language";

    /// <summary>Uses the file at <paramref name="path"/>.</summary>
    /// <param name="path">The preferences file, or <see langword="null"/> to remember nothing.</param>
    public PreferencesStore(string? path) => FilePath = path;

    /// <summary>The preferences file, or <see langword="null"/> if nothing is remembered.</summary>
    public string? FilePath { get; }

    /// <summary>
    /// The preferences file of the current user, in the operating system's folder for
    /// application settings.
    /// </summary>
    /// <returns>The store; it remembers nothing if the system has no such folder.</returns>
    public static PreferencesStore ForCurrentUser()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new PreferencesStore(string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "Passman", "preferences.json"));
    }

    /// <summary>Reads the remembered language.</summary>
    /// <returns>The remembered language, or <see cref="UiLanguage.Default"/> if there is none or the file cannot be used.</returns>
    public CultureInfo LoadLanguage()
    {
        if (FilePath is null)
        {
            return UiLanguage.Default;
        }

        try
        {
            var file = new FileInfo(FilePath);
            if (!file.Exists || file.Length > MaxFileBytes)
            {
                return UiLanguage.Default;
            }

            using var document = JsonDocument.Parse(File.ReadAllBytes(FilePath));
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(LanguageProperty, out var language)
                && language.ValueKind == JsonValueKind.String
                ? UiLanguage.Find(language.GetString()) ?? UiLanguage.Default
                : UiLanguage.Default;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return UiLanguage.Default;
        }
    }

    /// <summary>
    /// Remembers <paramref name="language"/>. The file is written next to the old one and then
    /// moved over it, so a failure never leaves half a file behind.
    /// </summary>
    /// <param name="language">The language to remember.</param>
    /// <returns>Whether it was remembered.</returns>
    public bool SaveLanguage(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (FilePath is null)
        {
            return false;
        }

        var temporary = FilePath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteString(LanguageProperty, language.Name);
                writer.WriteEndObject();
            }

            File.Move(temporary, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temporary);
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing else to do: a leftover temporary file is overwritten next time.
        }
    }
}

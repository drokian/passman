using System.Reflection;

namespace Passman.Core;

/// <summary>
/// Basic information about the application.
/// </summary>
public static class PassmanInfo
{
    /// <summary>The application name.</summary>
    public const string Name = "Passman";

    /// <summary>
    /// Passman never makes a network connection. This constant makes the design
    /// principle visible in code and lets tests guard it.
    /// </summary>
    public const bool UsesNetwork = false;

    /// <summary>
    /// The application version in <c>MAJOR.MINOR.PATCH</c> form, for example <c>0.1.0</c>.
    /// </summary>
    /// <remarks>
    /// The value comes from the <c>VERSION</c> file in the repository root, which
    /// <c>Directory.Build.props</c> stamps into every assembly at build time. The SDK may
    /// append build metadata such as <c>+commit-hash</c>; it is removed here.
    /// </remarks>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var informational = typeof(PassmanInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrEmpty(informational))
        {
            return "0.0.0";
        }

        var plus = informational.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? informational : informational[..plus];
    }
}

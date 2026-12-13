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
}

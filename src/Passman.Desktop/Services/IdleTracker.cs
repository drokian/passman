namespace Passman.Desktop.Services;

/// <summary>
/// Measures how long the user has been inactive, for the automatic lock (security design, section 9).
/// </summary>
/// <remarks>
/// <para>
/// Two clocks are read, and the user counts as idle as soon as either says so:
/// </para>
/// <list type="bullet">
/// <item><description>
/// A monotonic timestamp (<see cref="TimeProvider.GetTimestamp"/>) cannot be moved by changing
/// the computer's clock, so setting the clock back does not keep the vault open. Depending on
/// the operating system, it may not advance while the computer sleeps.
/// </description></item>
/// <item><description>
/// The wall clock (<see cref="TimeProvider.GetUtcNow"/>) does advance during sleep, so a vault
/// left open before sleeping locks soon after the computer wakes up.
/// </description></item>
/// </list>
/// <para>Taking the earlier of the two answers only ever locks sooner, never later.</para>
/// </remarks>
/// <param name="time">The clocks; tests pass their own.</param>
public sealed class IdleTracker(TimeProvider time)
{
    private long _lastActivityTimestamp = time.GetTimestamp();
    private DateTimeOffset _lastActivityUtc = time.GetUtcNow();

    /// <summary>Notes that the user did something.</summary>
    public void RecordActivity()
    {
        _lastActivityTimestamp = time.GetTimestamp();
        _lastActivityUtc = time.GetUtcNow();
    }

    /// <summary>Whether the user has done nothing for at least <paramref name="period"/>.</summary>
    /// <param name="period">The idle time to check for.</param>
    /// <returns><see langword="true"/> if either clock says the period has passed.</returns>
    public bool IsIdleFor(TimeSpan period) =>
        time.GetElapsedTime(_lastActivityTimestamp) >= period
        || time.GetUtcNow() - _lastActivityUtc >= period;
}

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Controls;

namespace Passman.Desktop.Services;

/// <summary>
/// Tells when Windows locks the session, switches to another user or goes to sleep, so an open
/// vault can be locked at the same moment (security design, section 9).
/// </summary>
/// <remarks>
/// <para>
/// Windows sends these events as messages to a window that asked for them. Avalonia has no event
/// of its own for this, but lets an app look at its window's messages.
/// </para>
/// <para>
/// If Windows refuses a registration, nothing else breaks: the vault still locks after the idle
/// time, which includes the time the computer slept.
/// </para>
/// </remarks>
[SupportedOSPlatform("windows")]
internal static class WindowsSessionWatcher
{
    private const uint WmDestroy = 0x0002;
    private const uint WmPowerBroadcast = 0x0218;
    private const uint WmWtsSessionChange = 0x02B1;

    /// <summary>Calls <paramref name="onLock"/> on the UI thread whenever the computer locks or goes to sleep.</summary>
    /// <param name="window">The main window, already opened.</param>
    /// <param name="onLock">Locks the vault; may be called more than once for one event.</param>
    public static void Watch(Window window, Action onLock)
    {
        if (window.TryGetPlatformHandle()?.Handle is not { } handle || handle == 0)
        {
            return;
        }

        var session = false;
        nint power = 0;
        try
        {
            session = NativeMethods.WTSRegisterSessionNotification(handle, NativeMethods.NotifyForThisSession);

            // Computers with Modern Standby may tell only windows that registered about sleep.
            power = NativeMethods.RegisterSuspendResumeNotification(handle, NativeMethods.DeviceNotifyWindowHandle);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // An unusual Windows without these functions: the idle lock remains.
        }

        Win32Properties.AddWndProcHookCallback(window, OnMessage);

        nint OnMessage(nint hWnd, uint message, nint wParam, nint lParam, ref bool handled)
        {
            if (message == WmDestroy)
            {
                // Registrations must end before their window is gone.
                if (session)
                {
                    session = false;
                    _ = NativeMethods.WTSUnRegisterSessionNotification(handle);
                }

                if (power != 0)
                {
                    _ = NativeMethods.UnregisterSuspendResumeNotification(power);
                    power = 0;
                }
            }
            else if (MeansLock(message, wParam))
            {
                // At once, not posted for later: Windows gives an app about two seconds before
                // it sleeps, and the key should be gone from memory by then.
                onLock();
            }

            return 0; // "handled" stays false: Avalonia sees every message as usual.
        }
    }

    /// <summary>Whether a window message says that the user left this session or the computer sleeps.</summary>
    /// <param name="message">The message number.</param>
    /// <param name="wParam">Its first parameter: what happened.</param>
    /// <returns>Whether an open vault must lock.</returns>
    internal static bool MeansLock(uint message, nint wParam) => (message, (int)wParam) switch
    {
        (WmWtsSessionChange, 0x2) => true, // WTS_CONSOLE_DISCONNECT: another user was switched to
        (WmWtsSessionChange, 0x4) => true, // WTS_REMOTE_DISCONNECT: the remote desktop was closed
        (WmWtsSessionChange, 0x7) => true, // WTS_SESSION_LOCK: Win+L, or the lock screen came by itself
        (WmPowerBroadcast, 0x4) => true, // PBT_APMSUSPEND: about to sleep or hibernate
        (WmPowerBroadcast, 0x12) => true, // PBT_APMRESUMEAUTOMATIC: woke up, in case the message above was missed
        _ => false,
    };

    private static class NativeMethods
    {
        internal const uint NotifyForThisSession = 0;
        internal const uint DeviceNotifyWindowHandle = 0;

        // DllImport rather than LibraryImport, which would need unsafe code to be allowed in
        // this assembly. The error codes are not read, so SetLastError is not needed.
        [DllImport("wtsapi32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool WTSRegisterSessionNotification(nint hWnd, uint flags);

        [DllImport("wtsapi32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool WTSUnRegisterSessionNotification(nint hWnd);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern nint RegisterSuspendResumeNotification(nint recipient, uint flags);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnregisterSuspendResumeNotification(nint handle);
    }
}

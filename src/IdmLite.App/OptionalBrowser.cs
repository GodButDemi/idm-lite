using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using IdmLite.Browser;

namespace IdmLite.App;

internal enum BrowserAvailability { Available, Missing, PolicyBlocked, Unavailable }

// No browser types in the startup state machine, window fields or shutdown path.
// A failed assembly bind is final for this process. Never retry from a different path.
internal static class OptionalBrowser
{
    internal const string WindowPipe = BrowserProtocol.PipeName + ".window";
    internal static BrowserAvailability Status { get; } = Detect();
    internal static bool Available => Status == BrowserAvailability.Available;

    internal static BrowserAvailability Detect(Action? load = null)
    {
        try
        {
            if (load == null) RequireProtocol();
            else load();
            return BrowserAvailability.Available;
        }
        catch (Exception error) when (error is IOException or BadImageFormatException or
            TypeLoadException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            for (Exception? cause = error; cause != null; cause = cause.InnerException)
                if (cause.HResult is unchecked((int)0x800711C7) or unchecked((int)0x800704EC))
                    return BrowserAvailability.PolicyBlocked;
            return error is FileNotFoundException ? BrowserAvailability.Missing : BrowserAvailability.Unavailable;
        }
    }

    // Resolution can fail when the runtime compiles the method, before its first instruction.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RequireProtocol() => GC.KeepAlive(typeof(BrowserMessage));

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static Task<bool> ActivateAsync(bool openSetup) =>
        PipeClient.SendAsync(WindowPipe, new BrowserMessage { Type = "ping", OpenSetup = openSetup });
}

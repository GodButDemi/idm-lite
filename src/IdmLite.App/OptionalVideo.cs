using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security;
using IdmLite.Core;

namespace IdmLite.App;

// Use normal .NET binding only. A denied or missing component stays disabled
// for the full session. The user can keep the HTTP queue running independently.
internal static class OptionalVideo
{
    public static IVideoProvider? Provider { get; }
    public static string? Error { get; }
    public static bool Available => Provider != null;

    static OptionalVideo()
    {
        try { Provider = Create(); }
        catch (Exception ex) when (ex is IOException or TypeInitializationException or BadImageFormatException
            or TypeLoadException or UnauthorizedAccessException or SecurityException)
        {
            Error = VideoLoadError.Reason(ex);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IVideoProvider Create() => IdmLite.Video.PortableVideoProvider.Default;
}

internal static class VideoLoadError
{
    internal static string Reason(Exception error)
    {
        for (Exception? item = error; item != null; item = item.InnerException)
        {
            if (item.HResult is unchecked((int)0x800711C7) or unchecked((int)0x800704EC) or unchecked((int)0xC0E90002))
                return "Windows uygulama denetimi video bileşenini engelledi (IdmLite.Video.dll).";
        }
        return error is FileNotFoundException
            ? "Video bileşeni eksik (IdmLite.Video.dll). ZIP’in tamamını ayıklayın."
            : $"Video bileşeni yüklenemedi (IdmLite.Video.dll, 0x{error.HResult:X8}).";
    }
}

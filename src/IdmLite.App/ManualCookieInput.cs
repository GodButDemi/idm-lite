using System;
using System.Text;

namespace IdmLite.App;

// The masked desktop field is independent of the native messaging frame.
internal static class ManualCookieInput
{
    private const int MaxBytes = 8192;

    public static bool IsTooLong(string input) =>
        Encoding.UTF8.GetByteCount(input.AsSpan().Trim()) > MaxBytes;

    // Do not cut a value in the middle. The dialog asks before using this prefix.
    public static string Fit(string input)
    {
        var value = input.AsSpan().Trim();
        if (Encoding.UTF8.GetByteCount(value) <= MaxBytes) return value.ToString();
        var remaining = MaxBytes;
        var end = 0;
        while (!value.IsEmpty)
        {
            var delimiter = value.IndexOf(';');
            if (delimiter < 0) break;
            int bytes = Encoding.UTF8.GetByteCount(value[..delimiter]);
            if (bytes > remaining) break;
            end += delimiter + 1;
            remaining -= bytes + 1;
            value = value[(delimiter + 1)..];
        }
        return end == 0 ? "" : input.AsSpan().Trim()[..(end - 1)].TrimEnd().ToString();
    }
}
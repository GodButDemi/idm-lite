using System.Text;
using IdmLite.App;
using Xunit;

namespace IdmLite.Tests;

public sealed class ManualCookieInputTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("  ", "")]
    [InlineData("  sample=a=b; demo=2  ", "sample=a=b; demo=2")]
    public void PreservesManualInput(string text, string expected)
    {
        Assert.False(ManualCookieInput.IsTooLong(text));
        Assert.Equal(expected, ManualCookieInput.Fit(text));
    }

    [Fact]
    public void ExactLimitKeepsTheWholeValue()
    {
        string exact = "a=" + new string('x', 8190);
        Assert.False(ManualCookieInput.IsTooLong(exact));
        Assert.Equal(exact, ManualCookieInput.Fit(exact));
        Assert.True(ManualCookieInput.IsTooLong(exact + "; b=1"));
        Assert.Equal(exact, ManualCookieInput.Fit(exact + "; b=1"));
    }

    [Fact]
    public void ByteLimitDropsEntireOverflowingValueAndSuffix()
    {
        string first = "a=1; b=2";
        string text = "  " + first + "; c=" + new string('ü', 4092) + "; d=4 ";
        Assert.True(text.Length < 8192 && Encoding.UTF8.GetByteCount(text.Trim()) > 8192);
        Assert.True(ManualCookieInput.IsTooLong(text));
        Assert.Equal(first, ManualCookieInput.Fit(text));
    }

    [Fact]
    public void NeverSendsPartOfAnOversizedFirstValue()
    {
        string text = "a=" + new string('x', 8191);
        Assert.True(ManualCookieInput.IsTooLong(text));
        Assert.Empty(ManualCookieInput.Fit(text));
        Assert.Empty(ManualCookieInput.Fit(text + "; b=1"));
    }
}
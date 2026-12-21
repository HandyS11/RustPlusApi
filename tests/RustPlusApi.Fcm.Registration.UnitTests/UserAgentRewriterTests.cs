using RustPlusApi.Fcm.Registration.Steps.Browser;
using Xunit;

namespace RustPlusApi.Fcm.Registration.UnitTests;

/// <summary>
/// Pins the user-agent rewrite that gets Facepunch to hand over the Rust+ token: its <c>/app</c> step answers
/// with the <c>rust-plus://</c> redirect only when the user agent names Android or iOS.
/// </summary>
public class UserAgentRewriterTests
{
    [Theory]
    [InlineData(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Safari/537.36 Edg/142.0.0.0",
        "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Mobile Safari/537.36 Edg/142.0.0.0")]
    [InlineData(
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Mobile Safari/537.36")]
    [InlineData(
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Mobile Safari/537.36")]
    public void ToAndroid_DesktopChromium_BecomesAndroidChrome(string desktop, string expected) =>
        Assert.Equal(expected, UserAgentRewriter.ToAndroid(desktop));

    [Fact]
    public void ToAndroid_AlreadyMobileToken_IsNotDuplicated() =>
        Assert.Equal("Mozilla/5.0 (Linux; Android 10; K) Chrome/1 Mobile Safari/537.36",
            UserAgentRewriter.ToAndroid("Mozilla/5.0 (X11; Linux x86_64) Chrome/1 Mobile Safari/537.36"));

    [Fact]
    public void ToAndroid_NoSafariToken_ReplacesOnlyThePlatform() =>
        Assert.Equal("Mozilla/5.0 (Linux; Android 10; K) Foo/1",
            UserAgentRewriter.ToAndroid("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Foo/1"));

    [Fact]
    public void ToAndroid_NoPlatformGroup_FallsBackToAnAndroidChromeUserAgent() =>
        Assert.Equal(
            "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Mobile Safari/537.36",
            UserAgentRewriter.ToAndroid("Foo/1 Bar/2"));

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/159.0.0.0 Safari/537.36", false)]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64) Chrome/159.0.0.0 Safari/537.36", false)]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) Chrome/159.0.0.0 Safari/537.36", false)]
    [InlineData("Mozilla/5.0 (Linux; Android 14; K) Chrome/159.0.0.0 Safari/537.36", true)]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Mobile/15E148 Safari/604.1", true)]
    [InlineData("Mozilla/5.0 (iPad; CPU OS 18_0 like Mac OS X) Mobile/15E148 Safari/604.1", true)]
    [InlineData("mozilla/5.0 (linux; ANDROID 14)", true)]
    public void NamesMobileOs_DetectsAndroidAndIosCaseInsensitively(string? userAgent, bool expected) =>
        Assert.Equal(expected, UserAgentRewriter.NamesMobileOs(userAgent));
}

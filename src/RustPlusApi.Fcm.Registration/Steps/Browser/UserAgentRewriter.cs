using System.Text.RegularExpressions;

namespace RustPlusApi.Fcm.Registration.Steps.Browser;

/// <summary>
/// Rewrites a desktop browser's user agent into an Android one. Since December 2026 Facepunch's <c>/app</c> step
/// answers with the <c>rust-plus://</c> redirect, which carries the token, only when the user agent names Android
/// or iOS. Every desktop browser instead gets a page that sends it on to the Rust+ website.
/// </summary>
internal static class UserAgentRewriter
{
    /// <summary>The <c>Sec-CH-UA-Platform</c> client-hint value that matches the rewritten user agent.</summary>
    internal const string AndroidPlatformHint = "\"Android\"";

    /// <summary>The <c>Sec-CH-UA-Mobile</c> client-hint value that matches the rewritten user agent.</summary>
    internal const string MobileHint = "?1";

    /// <summary>The platform group Chrome itself reports on every Android phone (its reduced user agent).</summary>
    private const string AndroidPlatform = "(Linux; Android 10; K)";

    /// <summary>A complete Android Chrome user agent, for the unexpected user agent with no platform group.</summary>
    private const string FallbackUserAgent =
        "Mozilla/5.0 " + AndroidPlatform
                       + " AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Mobile Safari/537.36";

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex PlatformGroup = new(@"\([^)]*\)", RegexOptions.CultureInvariant, MatchTimeout);

    private static readonly Regex MobileOs = new(
        "android|iphone|ipad", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);

    private static readonly Regex MobileToken = new(@"\bMobile\b", RegexOptions.CultureInvariant, MatchTimeout);

    private static readonly Regex SafariToken = new(@"\bSafari/", RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>Whether <paramref name="userAgent"/> names Android or iOS (iPhone, iPad), case-insensitively: the
    /// user agents Facepunch hands the token to.</summary>
    /// <param name="userAgent">The user agent to inspect; <see langword="null"/> and empty name nothing.</param>
    internal static bool NamesMobileOs(string? userAgent) =>
        !string.IsNullOrEmpty(userAgent) && MobileOs.IsMatch(userAgent);

    /// <summary>Replaces the first parenthesised platform group with Android Chrome's, and adds the <c>Mobile</c>
    /// token before <c>Safari/</c> when it is missing, as a phone's Chrome sends it. A user agent with no platform
    /// group is replaced by a complete Android Chrome one.</summary>
    /// <param name="userAgent">The user agent to rewrite.</param>
    internal static string ToAndroid(string userAgent)
    {
        if (!PlatformGroup.IsMatch(userAgent))
        {
            return FallbackUserAgent;
        }

        var rewritten = PlatformGroup.Replace(userAgent, AndroidPlatform, 1);
        return MobileToken.IsMatch(rewritten) ? rewritten : SafariToken.Replace(rewritten, "Mobile Safari/", 1);
    }
}

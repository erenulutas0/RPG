using System;

namespace Cryptforge.Core
{
    // Where the published privacy policy lives (docs/59 section 7). Google Play asks every app for one, on the store page
    // and inside the app, whether it collects anything or not. PublishedUrl stays empty until the owner has put the page
    // online; until then the pause overlay shows no link, and Tools/Check-Release.ps1 says it is missing. Plain C# only:
    // that script compiles this file to read the address the build carries.
    public static class PrivacyPolicy
    {
        public const string PublishedUrl = "";

        // A test's address in place of the published one; null reads PublishedUrl.
        internal static string UrlOverride;

        public static string Url => UrlOverride ?? PublishedUrl;
        public static bool IsPublished => Problem(Url) == null;

        // Null when the address may stand in the store form and in the game; otherwise why not. Play takes an https page
        // anyone can open, never a PDF; a {{PLACEHOLDER}} of docs/store is an address nobody filled in.
        public static string Problem(string url)
        {
            if (string.IsNullOrEmpty(url))
                return "no address yet";
            if (url.IndexOf("{{", StringComparison.Ordinal) >= 0)
                return "a placeholder of docs/store, not an address";
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri address) || address.Scheme != "https" || address.Host.IndexOf('.') < 0)
                return "not an https address";
            if (address.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return "a PDF, which Google Play refuses";
            return null;
        }
    }
}

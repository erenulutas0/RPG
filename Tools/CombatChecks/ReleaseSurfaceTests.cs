using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // What a release build may touch, read from the sources (docs/59 section 7): the development folder behind its one gate,
    // and nothing that sends data off the phone. docs/store/closed-test-forms.md answers Google Play's forms from exactly
    // this, so a change that fails here changes those answers too: update both, never the test alone.
    public sealed class ReleaseSurfaceTests
    {
        private static readonly Regex GatedReader = new Regex(
            @"private static (?:bool Exists|string ReadFirstLine)\(string fileName\)\s*\{\s*if \(!IsDevelopmentBuild\)\s*return (?:false|null);",
            RegexOptions.CultureInvariant);
        private static readonly Regex FileAccessCall = new Regex(@"\bFile\.\w+\(", RegexOptions.CultureInvariant);
        private static readonly Regex Network = new Regex(
            @"UnityWebRequest|\bWWW\b|System\.Net|HttpClient|TcpClient|UdpClient|\bSocket\b|WebSocket|UnityEngine\.Networking|" +
            @"UnityEngine\.(?:Advertisements|Purchasing|Analytics)|deviceUniqueIdentifier|RequestAdvertisingIdentifier|" +
            @"new AndroidJava|Input\.location|\bMicrophone\b|WebCamTexture",
            RegexOptions.CultureInvariant);

        // Every script the player's build compiles, its comments blanked.
        private static List<(string Path, string Code)> Scripts()
        {
            string root = LocalisationChecks.Root();
            return Directory.GetFiles(Path.Combine(root, LocalisationChecks.ScriptsPath), "*.cs", SearchOption.AllDirectories)
                .Select(file => (Path: file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/'), File: file))
                .Where(file => !file.Path.Contains("/Scripts/Editor/"))
                .Select(file => (file.Path, LocalisationChecks.WithoutComments(File.ReadAllText(file.File))))
                .ToList();
        }

        private static string[] Using(IEnumerable<(string Path, string Code)> scripts, Regex what) =>
            scripts.Where(script => what.IsMatch(script.Code)).Select(script => Path.GetFileName(script.Path))
                .OrderBy(name => name, StringComparer.Ordinal).ToArray();

        // DevelopmentStart opens files in two methods, and both leave at once outside the Editor and a development build.
        [Test]
        public void TheDevelopmentFolderIsReadThroughTwoGatedMethodsOnly()
        {
            string code = Scripts().Single(script => script.Path.EndsWith("/Core/DevelopmentStart.cs")).Code;
            MatchCollection gated = GatedReader.Matches(code);
            Assert.That(gated.Count, Is.EqualTo(2), "Exists and ReadFirstLine, each gated on its first line.");
            Assert.That(FileAccessCall.Matches(code).Count, Is.EqualTo(3), "Exists' one call and ReadFirstLine's two.");
            Assert.That(FileAccessCall.Match(code).Index, Is.GreaterThan(gated[0].Index), "No file is touched before the gates.");
            Assert.That(code, Does.Contain("IsDevelopmentBuild => DevelopmentBuildOverride ?? (Application.isEditor || Debug.isDebugBuild);"));
            Assert.That(Regex.Matches(code, @"const string \w+FileName = ""[a-z0-9-]+\.txt"";").Count, Is.GreaterThan(20));
        }

        // The one other reader is the render probe, whose flag is looked for in a development build only.
        [Test]
        public void NoOtherScriptReadsTheDevelopmentFolder()
        {
            List<(string Path, string Code)> scripts = Scripts();
            var folder = new Regex(@"DevelopmentStart\.FolderName|""development/|\bDevelopmentStart\.\w+Path\b(?!\()", RegexOptions.CultureInvariant);
            CollectionAssert.AreEqual(new[] { "ArenaDevelopmentEntry.cs", "RenderStatsProbe.cs" }, Using(scripts, folder));
            Assert.That(scripts.Single(script => script.Path.EndsWith("/ArenaDevelopmentEntry.cs")).Code, Does.Not.Match(FileAccessCall));
            string probe = scripts.Single(script => script.Path.EndsWith("/RenderStatsProbe.cs")).Code;
            Assert.That(probe, Does.Match(@"developmentBuild && !batchMode && File\.Exists\(FlagPath\)"));
            Assert.That(probe, Does.Contain("IsRequested(Debug.isDebugBuild, Application.isBatchMode)"));
            Assert.That(FileAccessCall.Matches(probe).Count, Is.EqualTo(1));
        }

        // "No data collected" holds while no script can send any and no package is there to do it for them. The privacy
        // policy's page is opened by the phone's browser, and by the pause overlay alone.
        [Test]
        public void NothingInTheGameSendsDataOffThePhone()
        {
            List<(string Path, string Code)> scripts = Scripts();
            Assert.That(scripts.Count, Is.GreaterThan(200));
            Assert.That(Using(scripts, Network), Is.Empty);
            CollectionAssert.AreEqual(new[] { "PauseView.cs" }, Using(scripts, new Regex(@"\bOpenURL\(")));
            string manifest = File.ReadAllText(Path.Combine(LocalisationChecks.Root(), "Packages/manifest.json"));
            CollectionAssert.AreEquivalent(
                new[] { "com.unity.test-framework", "com.unity.ugui", "com.unity.modules.audio", "com.unity.modules.imgui" },
                Regex.Matches(manifest, @"""(com\.[\w.\-]+)""\s*:").Select(match => match.Groups[1].Value));
        }

        [TestCase("https://example.com/privacy", true)]
        [TestCase("https://example.com/privacy/tr/", true)]
        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("{{POLICY_URL}}", false)]
        [TestCase("https://{{POLICY_URL}}", false)]
        [TestCase("http://example.com/privacy", false)]
        [TestCase("example.com/privacy", false)]
        [TestCase("https://localhost/privacy", false)]
        [TestCase("https://example.com/privacy.PDF", false)]
        public void ThePolicysAddressIsAnHttpsPageOrNothing(string url, bool published)
        {
            Assert.That(PrivacyPolicy.Problem(url) == null, Is.EqualTo(published), PrivacyPolicy.Problem(url));
        }

        // Empty until the owner publishes the page, or a page that may be published: never something in between.
        [Test]
        public void TheCommittedAddressIsEmptyOrPublishable()
        {
            Assert.That(PrivacyPolicy.PublishedUrl.Length == 0 || PrivacyPolicy.IsPublished, Is.True,
                PrivacyPolicy.PublishedUrl + ": " + PrivacyPolicy.Problem(PrivacyPolicy.PublishedUrl));
            try
            {
                PrivacyPolicy.UrlOverride = "https://example.com/privacy";
                Assert.That((PrivacyPolicy.IsPublished, PrivacyPolicy.Url), Is.EqualTo((true, "https://example.com/privacy")));
                PrivacyPolicy.UrlOverride = string.Empty;
                Assert.That(PrivacyPolicy.IsPublished, Is.False);
            }
            finally
            {
                PrivacyPolicy.UrlOverride = null;
            }
        }
    }
}

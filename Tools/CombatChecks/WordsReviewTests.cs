using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/81 (task 36): the words' mechanical checks, beside LocalisationChecks (placeholders, tags, ends, missing and
    // unused keys). Each holds today and keeps holding: a Turkish suffix never glued to a placeholder, no plural after a
    // number, and the numbers a text states equal to the rule constants they name.
    public sealed class WordsReviewTests
    {
        private static LocTable Table() => LocalisationChecks.LoadTable(LocalisationChecks.Root());

        // "{0}'de" or "{0}de" reads right for some numbers only (3'te, 4'te, 6'da): the suffix follows how the number is said.
        [Test]
        public void NoTurkishSuffixIsGluedToAPlaceholder()
        {
            // A lone "x" after a count is a multiplier ("{1}x"), not a suffix.
            var glued = new Regex(@"\}(['’]|(?!x\b)[a-zçğıöşü])", RegexOptions.CultureInvariant);
            List<string> found = Table().Entries.Where(e => glued.IsMatch(e.Turkish)).Select(e => e.Key + ": " + e.Turkish).ToList();
            Assert.That(found, Is.Empty, string.Join("\n", found));
        }

        // Turkish takes the singular after a number: "3 düşman", never "3 düşmanlar".
        [Test]
        public void NoTurkishPluralAfterANumber()
        {
            // The plural with its case ending too ("{0} düşmanlara", "3 rakiplerden"; task 38), and after a number written out.
            // A number's placeholder only: "{weapon} vuruşları" (the weapon's strikes) is right.
            var plural = new Regex(@"(\d|\{(\d[^}]*|count|amount|value|n|gold|seconds)\}|\b(iki|üç|dört|beş|altı|yedi|sekiz|dokuz|on)\b)\s+\p{L}*(lar|ler)\p{L}*\b", RegexOptions.CultureInvariant);
            List<string> found = Table().Entries.Where(e => plural.IsMatch(e.Turkish)).Select(e => e.Key + ": " + e.Turkish).ToList();
            Assert.That(found, Is.Empty, string.Join("\n", found));
        }

        // Task 38: the plural check catches the forms a Turkish line would really use.
        [Test]
        public void ThePluralCheckCatchesCaseEndingsAndWrittenNumbers()
        {
            var plural = new Regex(@"(\d|\{(\d[^}]*|count|amount|value|n|gold|seconds)\}|\b(iki|üç|dört|beş|altı|yedi|sekiz|dokuz|on)\b)\s+\p{L}*(lar|ler)\p{L}*\b", RegexOptions.CultureInvariant);
            foreach (string wrong in new[] { "{0} düşmanlara vurur", "3 rakiplerden biri", "üç düşmanlar", "{1} elitler", "{amount} düşmanlar" })
                Assert.That(plural.IsMatch(wrong), Is.True, wrong);
            foreach (string right in new[] { "{0} düşmana vurur", "3 rakipten biri", "üç düşman", "Düşmanlar {0} hasar alır", "{weapon} vuruşları" })
                Assert.That(plural.IsMatch(right), Is.False, right);
        }

        private static string Percent(float share) => ((int)Math.Round(share * 100f)).ToString(CultureInfo.InvariantCulture);

        // The numbers a text writes out, against the constants they name: a rule changed and its line forgotten fails here.
        [Test]
        public void TheNumbersATextStatesAreTheRules()
        {
            LocTable table = Table();
            var expected = new (string Key, string English, string Turkish, string Rule)[]
            {
                ("prototype.altar_instruction", "+" + Percent(AltarRule.DifficultyCost) + "%", "+%" + Percent(AltarRule.DifficultyCost), "AltarRule.DifficultyCost"),
                ("anvil.strike.max", "+" + AnvilTable.MaxLevel, "+" + AnvilTable.MaxLevel, "AnvilTable.MaxLevel"),
                ("weapon_searing_lance.description", "+" + Percent(SearingLanceRule.EliteShare - 1f) + "% damage to elites",
                    "Elitlere +%" + Percent(SearingLanceRule.EliteShare - 1f), "SearingLanceRule.EliteShare"),
                ("upgrade_pulse.description", "Every " + PulseRule.Every + "th", "Her " + PulseRule.Every + ".", "PulseRule.Every"),
                ("hero_beaconkeeper.unlock_hint", ((int)HeroUnlock.SwiftEliteSeconds).ToString(CultureInfo.InvariantCulture) + "s",
                    ((int)HeroUnlock.SwiftEliteSeconds).ToString(CultureInfo.InvariantCulture) + " sn", "HeroUnlock.SwiftEliteSeconds"),
            };
            var wrong = new List<string>();
            foreach (var row in expected)
            {
                Assert.That(table.TryGet(row.Key, out LocEntry entry), Is.True, row.Key);
                if (entry.English.IndexOf(row.English, StringComparison.Ordinal) < 0)
                    wrong.Add($"{row.Key} (en) lacks \"{row.English}\" from {row.Rule}: {entry.English}");
                if (entry.Turkish.IndexOf(row.Turkish, StringComparison.Ordinal) < 0)
                    wrong.Add($"{row.Key} (tr) lacks \"{row.Turkish}\" from {row.Rule}: {entry.Turkish}");
            }
            Assert.That(HeroUnlock.SwiftElitesNeeded, Is.EqualTo(1), "hero_beaconkeeper.unlock_hint says the floor's elite (elitini)");
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }
    }
}

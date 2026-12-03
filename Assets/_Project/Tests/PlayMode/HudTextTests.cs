using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cryptforge.Localisation;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine.Profiling;

namespace Cryptforge.Tests
{
    // HudText makes the HUD's whole-number lines - the gold line on every coin, the experience line on every experience
    // drop picked up, the hero's health line on every blow - as string.Format makes them, with the line as its one
    // allocation where string.Format boxes every number and makes a string of each first. Every format and number reads
    // the same either way, and fails the same way: the project's own lines, and every kind of format or number HudText
    // leaves to string.Format, in several cultures (the owner plays in Turkish).
    public sealed class HudTextTests
    {
        private static readonly string[] Formats =
        {
            "Gold {0}  ({1} at risk)", "Level {0}  |  XP {1} / {2}", "Lv {0} -> {1}", "Danger +{0}%", "{0}:{1:00}",
            "{0}", "{1}{0}", "{2} {1} {0}", "{0}{0}{2}", "", "no placeholders", "{00}", "{01}x", "{0:00}", "{0:D3}",
            "{0,4}|", "{0 }", "{ 0}", "{{0}}", "{{", "}}", "a}b", "{", "}", "{0", "{x}", "{}", "{3}", "{10}", "{123}",
            "ç{1}ğı{0}ş",
        };
        private static readonly int[] Values = { 0, 1, 9, 10, 99, 100, 1000, 12345, int.MaxValue, -1, -42, int.MinValue };
        private static readonly int[] FewValues = { 0, 7, 4500, -3 };
        private static readonly string[] Cultures = { "", "tr-TR", "en-US", "ar-SA", "fa-IR" };
        private static readonly string ExperienceLine = "Level {0}  |  XP {1} / {2}";
        // The hero's health line (PrototypeTextDefinition.HealthFormat in English and Turkish), formats HudText makes and
        // formats it hands to string.Format, names and amounts of every kind.
        private static readonly string HealthLine = "{0}  |  {1:0} / {2:0} HP";
        private static readonly string TurkishHealthLine = "{0}  |  {1:0} / {2:0} Can";
        private static readonly string HeroName = "Vanguard";
        private static readonly string[] HealthFormats =
        {
            HealthLine, TurkishHealthLine, "{0}", "{1:0}", "{2:0}{1:0}{0}", "", "plain", "{0}{0}{1:0}{1:0}{2:0}",
            "ç{1:0}ğı{0}ş", "{0}  |  {1} / {2} HP", "{1:00}", "{1:0.0}", "{1:D3}", "{1,4:0}", "{0:0}", "{ 1:0}", "{1:0 }",
            "{3}", "{3:0}", "{{0}}", "{", "}", "{0", "{1:0", "{1:0}}", "a}b",
        };
        private static readonly string[] Names = { HeroName, "", null, "Ilya {0} Kest" };
        private static readonly float[] Amounts =
        {
            0f, -0f, float.Epsilon, 1e-30f, .04999999f, .1f, .4999999f, .49999997f, .5f, .5000001f, .9999999f, 1f, 2.4999998f,
            2.5f, 2.5000002f, 3.4999998f, 9.9999995f, 89.5f, 99.99999f, 100f, 123.456f, 4567.5f, 99999.95f, 450000.5f,
            999999.5f, 999999.94f, 1e6f, 1.5e7f, -.3f, -1f, -2.5f, float.NaN, float.PositiveInfinity, float.NegativeInfinity,
        };
        private static readonly float[] FewAmounts = { 0f, 110f, 86.5f, -4f };
        // Everything a measured call makes ends up here, so no call is idle.
        private static string _sink;

        [Test]
        public void EveryLineReadsAsStringFormatReadsIt()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            var compared = new List<string>();
            try
            {
                foreach (string name in Cultures)
                {
                    CultureInfo culture;
                    try
                    {
                        culture = CultureInfo.GetCultureInfo(name);
                    }
                    catch (CultureNotFoundException)
                    {
                        continue;
                    }
                    Thread.CurrentThread.CurrentCulture = culture;
                    compared.Add(name.Length == 0 ? "invariant" : name);
                    foreach (string format in Formats)
                    {
                        foreach (int a in Values)
                        {
                            foreach (int b in Values)
                                Same(Outcome(() => HudText.Format(format, a, b)), Outcome(() => string.Format(format, a, b)),
                                    format, a, b);
                            foreach (int b in FewValues)
                                foreach (int c in FewValues)
                                    Same(Outcome(() => HudText.Format(format, a, b, c)),
                                        Outcome(() => string.Format(format, a, b, c)), format, a, b, c);
                        }
                    }
                    Same(Outcome(() => HudText.Format(null, 1, 2)), Outcome(() => string.Format(null, 1, 2)), null, 1, 2);
                    Same(Outcome(() => HudText.Format(null, 1, 2, 3)), Outcome(() => string.Format(null, 1, 2, 3)), null, 1,
                        2, 3);
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
            TestContext.Out.WriteLine("Cultures compared: " + string.Join(", ", compared));
            Assert.That(compared, Does.Contain("tr-TR"), "The owner's culture is among those compared.");
        }

        [Test]
        public void CountsReadAsToStringReadsThem()
        {
            for (int value = -5; value < 250; value++)
                Assert.That(HudText.Count(value), Is.EqualTo(value.ToString()));
            Assert.That(HudText.Count(int.MaxValue), Is.EqualTo(int.MaxValue.ToString()));
            Assert.That(HudText.Count(int.MinValue), Is.EqualTo(int.MinValue.ToString()));
            Assert.That(HudText.Count(7), Is.SameAs(HudText.Count(7)), "A small count is made once.");
        }

        // GC.Alloc samples on this thread while the call runs, as Unity's AllocatingGCMemoryConstraint counts them. The
        // format is a static field, not a literal in the measured lambda: Mono allocates a string for every literal it
        // compiles in, and the first call compiles it - which the warm call before each count takes care of too.
        [Test]
        public void TheLineIsItsOnlyAllocation()
        {
            Action line = () => _sink = HudText.Format(ExperienceLine, 12, 3456, 4000);
            Action count = () => _sink = HudText.Count(42);
            Action format = () => _sink = string.Format(ExperienceLine, 12, 3456, 4000);
            line();
            count();
            format();
            int lineAllocations = Allocations(line);
            int countAllocations = Allocations(count);
            int formatAllocations = Allocations(format);
            TestContext.Out.WriteLine("GC allocations (GC.Alloc samples) for the experience line: HudText " + lineAllocations +
                                      ", string.Format " + formatAllocations + "; a cached count: " + countAllocations);
            Assert.That(HudText.Format(ExperienceLine, 12, 3456, 4000), Is.EqualTo("Level 12  |  XP 3456 / 4000"));
            Assert.That(lineAllocations, Is.EqualTo(1), "The line is HudText's only allocation.");
            Assert.That(countAllocations, Is.Zero, "A cached count allocates nothing.");
            Assert.That(formatAllocations, Is.GreaterThan(lineAllocations), "string.Format boxes the numbers besides.");
        }

        // The hero's health line, a name and two amounts shown whole (RunHud's hero line, made once a frame on a blow):
        // the same text, or the same exception, as string.Format with the language's numbers - in English and Turkish,
        // and in every culture above - for every format and amount, and for every amount near a half up to a thousand
        // (the custom format "0" takes a float to seven significant digits before it rounds, so 2.4999998 shows 3) and a
        // spread of others up to a million and past it.
        [Test]
        public void TheHealthLineReadsAsStringFormatReadsIt()
        {
            var providers = new List<IFormatProvider>
                { Loc.NumbersFor(Language.English), Loc.NumbersFor(Language.Turkish) };
            var compared = new List<string> { "English numbers", "Turkish numbers" };
            foreach (string name in Cultures)
            {
                try
                {
                    providers.Add(CultureInfo.GetCultureInfo(name));
                    compared.Add(name.Length == 0 ? "invariant" : name);
                }
                catch (CultureNotFoundException)
                {
                }
            }
            int lines = 0;
            foreach (IFormatProvider provider in providers)
            {
                foreach (string format in HealthFormats)
                    foreach (string name in Names)
                        foreach (float a in Amounts)
                            foreach (float b in FewAmounts)
                            {
                                SameLine(Outcome(() => HudText.Format(provider, format, name, a, b)),
                                    Outcome(() => string.Format(provider, format, name, a, b)), provider, format, a, b);
                                lines++;
                            }
                // Every amount as the second too, on the two real lines.
                foreach (string format in new[] { HealthLine, TurkishHealthLine })
                    foreach (float a in Amounts)
                        foreach (float b in FewAmounts)
                        {
                            SameLine(Outcome(() => HudText.Format(provider, format, HeroName, b, a)),
                                Outcome(() => string.Format(provider, format, HeroName, b, a)), provider, format, b, a);
                            lines++;
                        }
                SameLine(Outcome(() => HudText.Format(provider, null, HeroName, 1f, 2f)),
                    Outcome(() => string.Format(provider, null, HeroName, 1f, 2f)), provider, null, 1f, 2f);
            }
            var random = new Random(2026);
            var amounts = new List<float>();
            for (int whole = 0; whole <= 1000; whole++)
            {
                float half = whole + .5f;
                float below = half, above = half;
                for (int step = 0; step < 6; step++)
                {
                    amounts.Add(below);
                    amounts.Add(above);
                    below = Next(below, -1);
                    above = Next(above, 1);
                }
            }
            for (int i = 0; i < 4000; i++)
            {
                amounts.Add((float)(random.NextDouble() * 1000));
                amounts.Add((float)Math.Pow(10, random.NextDouble() * 7 - 1));
            }
            foreach (IFormatProvider provider in new[] { providers[0], providers[1] })
                foreach (string format in new[] { HealthLine, TurkishHealthLine })
                    foreach (float amount in amounts)
                    {
                        string made = HudText.Format(provider, format, HeroName, amount, 110f);
                        string expected = string.Format(provider, format, HeroName, amount, 110f);
                        if (made != expected)
                            SameLine("text: " + made, "text: " + expected, provider, format, amount, 110f);
                        lines++;
                    }
            TestContext.Out.WriteLine("Health lines compared: " + lines + " in " + string.Join(", ", compared));
            Assert.That(HudText.Format(Loc.NumbersFor(Language.Turkish), TurkishHealthLine, "Öncü", 2.4999998f, 110f),
                Is.EqualTo("Öncü  |  3 / 110 Can"), "Seven digits first, then whole: 2.4999998 shows 3.");
        }

        // The hero's line is its one allocation, where string.Format boxes both amounts besides.
        [Test]
        public void TheHealthLineIsItsOnlyAllocation()
        {
            IFormatProvider provider = Loc.NumbersFor(Language.English);
            Action line = () => _sink = HudText.Format(provider, HealthLine, HeroName, 87.25f, 110f);
            Action format = () => _sink = string.Format(provider, HealthLine, HeroName, 87.25f, 110f);
            line();
            format();
            int lineAllocations = Allocations(line);
            int formatAllocations = Allocations(format);
            TestContext.Out.WriteLine("GC allocations (GC.Alloc samples) for the hero's line: HudText " + lineAllocations +
                                      ", string.Format " + formatAllocations);
            Assert.That(HudText.Format(provider, HealthLine, HeroName, 87.25f, 110f), Is.EqualTo("Vanguard  |  87 / 110 HP"));
            Assert.That(lineAllocations, Is.EqualTo(1), "The line is HudText's only allocation.");
            Assert.That(formatAllocations, Is.GreaterThan(lineAllocations), "string.Format boxes the amounts besides.");
        }

        // The next float up (direction 1) or down (-1) from a positive one.
        private static float Next(float value, int direction) =>
            BitConverter.ToSingle(BitConverter.GetBytes(BitConverter.ToInt32(BitConverter.GetBytes(value), 0) + direction), 0);

        private static void SameLine(string made, string expected, IFormatProvider provider, string format, float a, float b)
        {
            if (made != expected)
                Assert.Fail("Format \"" + format + "\" with " + a.ToString("R", CultureInfo.InvariantCulture) + ", " +
                            b.ToString("R", CultureInfo.InvariantCulture) + " in " + provider + ": HudText " + made +
                            ", string.Format " + expected);
        }

        // The message is made only for a difference: tens of thousands of comparisons pass.
        private static void Same(string made, string expected, string format, params int[] args)
        {
            if (made != expected)
                Assert.Fail("Format \"" + format + "\" with " + string.Join(", ", args) + " in culture \"" +
                            CultureInfo.CurrentCulture.Name + "\": HudText " + made + ", string.Format " + expected);
        }

        private static string Outcome(Func<string> make)
        {
            try
            {
                return "text: " + make();
            }
            catch (Exception exception)
            {
                return "throws " + exception.GetType().Name;
            }
        }

        // Disabling the recorder flushes what it held, so only the call's own samples are read back.
        private static int Allocations(Action action)
        {
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            try
            {
                action();
            }
            finally
            {
                recorder.enabled = false;
                recorder.CollectFromAllThreads();
            }
            return recorder.sampleBlockCount;
        }
    }
}

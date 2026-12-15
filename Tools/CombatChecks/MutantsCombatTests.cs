using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Combat/'s rules: the rule a surviving mutant broke, stated as a test (Tools/Mutants' run of 2026-12-15).
    public sealed class MutantsCombatTests
    {
        // MyrrRule.cs:184: a root snare's Crept is the distance it walked - its speed times the time while it is short of the
        // hero, and never more than the way to the hero.
        [Test]
        public void ASnaresCreptIsTheWayItWalked()
        {
            var snare = new RootSnare(1f, 2f);
            snare.Down(10f, 10f);
            snare.Creep(10f, 30f, 0.5f);
            Assert.That(snare.Crept, Is.EqualTo(1f).Within(1e-4f), "2 a second for half a second");
            snare.Creep(10f, 30f, 1f);
            Assert.That(snare.Crept, Is.EqualTo(3f).Within(1e-4f));
            snare.Creep(10f, 11f, 10f);
            Assert.That(snare.Crept, Is.EqualTo(3f + (13f - 11f)).Within(1e-4f), "it stops at the hero");
        }
    }
}

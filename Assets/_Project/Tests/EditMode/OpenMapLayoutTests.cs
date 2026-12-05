using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B2: the owner's three Outworks layouts (docs/research/2026-12-05_dokumhane_dis_avlulari_gri_kutu_TR.md)
    // imported verbatim (OpenMapLayouts) and docs/65 4.3's validator, adapted (OpenMapValidator), on each: what it reads,
    // rule by rule, is in docs/65's "B1-B2 as built". On the owner's originals every rule held but V10, the followers' walk
    // to the chest's pocket (13.6-16.0 by the owner's 0.25 measure, 16.3-17.9 at the walkers' 0.6 margin); the lead took the
    // minimal fix (OpenMapLayoutFixes: R4 one column wider, five cells a layout, in the doc's grids too), and every rule now
    // holds on the game's layouts.
    public sealed class OpenMapLayoutTests
    {
        private const string DesignPath = "docs/research/2026-12-05_dokumhane_dis_avlulari_gri_kutu_TR.md";

        // The doc's three code blocks, character for character, are the layouts' rows.
        [Test]
        public void TheGridsAreTheDocsVerbatim()
        {
            string text = File.ReadAllText(Path.Combine(LocalisationChecks.Root(), DesignPath), Encoding.UTF8).Replace("\r\n", "\n");
            MatchCollection blocks = Regex.Matches(text, "```text\n(.*?)```", RegexOptions.Singleline);
            Assert.That(blocks.Count, Is.EqualTo(OpenMapLayouts.All.Count));
            for (int b = 0; b < blocks.Count; b++)
            {
                string[] rows = blocks[b].Groups[1].Value.TrimEnd('\n').Split('\n');
                OpenMapLayout layout = OpenMapLayouts.All[b];
                Assert.That(layout.Rows.Length, Is.EqualTo(rows.Length), layout.Key);
                for (int y = 0; y < rows.Length; y++)
                    Assert.That(layout.Rows[y], Is.EqualTo(rows[y]), layout.Key + " row " + (y + 1));
            }
        }

        [Test]
        public void EveryLayoutBuildsAndItsTablesAgreeWithItsGrid()
        {
            string[] keys = { "A", "B", "C" };
            int[] stops = { 5, 4, 4 };
            for (int i = 0; i < OpenMapLayouts.All.Count; i++)
            {
                OpenMapLayout layout = OpenMapLayouts.All[i];
                Assert.That(layout.Key, Is.EqualTo(keys[i]));
                Assert.That(OpenMapLayouts.ByKey(layout.Key), Is.SameAs(layout));
                Assert.That(layout.Rows.Length, Is.EqualTo(OpenMap.DefaultRows));
                Assert.That(layout.Columns, Is.EqualTo(OpenMap.DefaultColumns));
                OpenMap map = layout.Build();
                Assert.That(map.RampCount, Is.EqualTo(layout.Ramps.Length), "Each table ramp is one ramp of the map.");
                Assert.That(map.SiteCount(OpenMapSiteKind.KeeperStop), Is.EqualTo(stops[i]));
                for (int k = 1; k <= stops[i]; k++)
                    Assert.That(map.SiteIndex(OpenMapSiteKind.KeeperStop, k), Is.GreaterThanOrEqualTo(0), "K" + k);
                Assert.That(map.SiteCount(OpenMapSiteKind.Landmark), Is.EqualTo(3), "The tower's, the crane's and the bellows' bases.");
                foreach (OpenMapSite site in map.Sites)
                {
                    if (site.Kind == OpenMapSiteKind.Landmark)
                    {
                        Assert.That(OpenMap.KindOf(map.Cell(site.Column, site.Row)), Is.EqualTo(OpenMapCell.Solid));
                        continue;
                    }
                    // An object hides its ground: the cell is floor at the table's level, and a walker stands within a
                    // unit of its centre with a spawn's margin.
                    byte cell = map.Cell(site.Column, site.Row);
                    Assert.That(OpenMap.KindOf(cell), Is.EqualTo(OpenMapCell.Floor), site.ToString());
                    Assert.That(OpenMap.LevelOf(cell), Is.EqualTo(site.Level), site.ToString());
                    Assert.That(float.IsNaN(site.X), Is.False, site + " has a stand");
                    Assert.That(map.Contains(site.X, site.Y, OpenMap.SpawnMargin), Is.True, site.ToString());
                    float dx = site.X - map.CentreX(site.Column), dy = site.Y - map.CentreY(site.Row);
                    Assert.That(dx * dx + dy * dy, Is.LessThanOrEqualTo(1f), site.ToString());
                    Assert.That(OpenMap.IsMouth(cell), Is.EqualTo(site.Kind == OpenMapSiteKind.Mouth));
                }
                // The pad carries the hero 7 units east to its landing, on its own level.
                Assert.That(map.Pads.Count, Is.EqualTo(1));
                OpenMapPad pad = map.Pads[0];
                Assert.That(pad.DirectionX, Is.EqualTo(1f));
                Assert.That(pad.Carry, Is.EqualTo(7f));
                Assert.That(map.Sites[pad.Landing].X - map.Sites[pad.Launch].X, Is.EqualTo(7f).Within(.2f));
                Assert.That(map.Sites[pad.Landing].Level, Is.EqualTo(map.Sites[pad.Launch].Level));
                // The lip's cells: level 1 with the drop's bit.
                OpenMapLayoutLip lip = layout.Lips[0];
                for (int x = lip.X0; x <= lip.X1; x++)
                {
                    byte cell = map.Cell(layout.ColumnOf(x), layout.RowOf(lip.Y));
                    Assert.That(OpenMap.IsLip(cell) && OpenMap.LevelOf(cell) == lip.From, Is.True);
                }
            }
        }

        // A table that disagrees with its grid does not build: the import is the owner's design as written or nothing.
        [Test]
        public void ATableThatDisagreesWithItsGridDoesNotBuild()
        {
            OpenMapLayout a = OpenMapLayouts.CraneWay;
            var moved = new List<OpenMapLayoutObject>(a.Objects);
            int s = moved.FindIndex(o => o.Label == "S");
            moved[s] = new OpenMapLayoutObject("S", 19, 4, 2);
            Assert.Throws<InvalidOperationException>(() => new OpenMapLayout("A?", "moved", a.Rows, moved.ToArray(), a.Ramps, a.Lips, a.Pads).Build());
            var levelled = new List<OpenMapLayoutObject>(a.Objects);
            int c3 = levelled.FindIndex(o => o.Label == "C3");
            levelled[c3] = new OpenMapLayoutObject("C3", 18, 17, 1);
            OpenMap built = new OpenMapLayout("A?", "levelled", a.Rows, levelled.ToArray(), a.Ramps, a.Lips, a.Pads).Build();
            Assert.That(OpenMap.LevelOf(built.Cell(17, a.RowOf(17))), Is.EqualTo(1), "The table's level is the ground's under the object.");
            var ramps = (OpenMapLayoutRamp[])a.Ramps.Clone();
            ramps[0] = new OpenMapLayoutRamp("R1", 3, 7, 19, 22, 0, 1);
            Assert.Throws<InvalidOperationException>(() => new OpenMapLayout("A?", "ramp", a.Rows, a.Objects, ramps, a.Lips, a.Pads).Build(), "R1 joins levels 1 and 2.");
            Assert.Throws<InvalidOperationException>(() => new OpenMapLayout("A?", "no lip", a.Rows, a.Objects, a.Ramps, new OpenMapLayoutLip[0], a.Pads).Build(), "A v in no lip's row.");
        }

        // docs/65 4.3, adapted, on the game's three layouts: the owner's with V10's widening (OpenMapLayoutFixes), every rule
        // held.
        [Test]
        public void TheValidatorsReadingOnTheGamesLayouts()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMapValidation v = OpenMapValidator.Validate(layout);
                TestContext.Out.WriteLine(v.Report());
                foreach (OpenMapRuleResult rule in v.Rules)
                    Assert.That(rule.Passed, Is.True, layout.Key + " " + rule);
                // V10: the followers' walk to the chest's pocket, inside docs/65's 9-16 at the walkers' 0.6 margin since the
                // widening (17.91 / 16.71 / 16.30 on the owner's originals: TheWideningIsFiveCellsAndOnlyTheOriginalsFailV10).
                Assert.That(v.ChestWalk, Is.InRange(OpenMapValidator.FollowerWalkLow, OpenMapValidator.FollowerWalkHigh), layout.Key);
                Assert.That(v.ChestWalkOwner, Is.InRange(OpenMapValidator.FollowerWalkLow, OpenMapValidator.FollowerWalkHigh), layout.Key);
                // The import reads the doc's measures again to their second decimal (the chest's walk the lead's re-measure by
                // the owner's method on the widened grid, the rest the owner's own).
                Assert.That(v.EntryToStairOwner, Is.EqualTo(layout.Measures.EntryToStair).Within(OpenMapValidator.ParityTolerance), layout.Key);
                Assert.That(v.ChestWalkOwner, Is.EqualTo(layout.Measures.ChestWalk).Within(OpenMapValidator.ParityTolerance), layout.Key);
                Assert.That(v.EntryToStair, Is.GreaterThan(v.EntryToStairOwner), "The walkers' wider margin walks farther.");
                Assert.That(v.TakeOffWindow, Is.EqualTo(.2f).Within(.02f), "docs/65 row 4's 0.2 units of take-off.");
            }
        }

        // docs/65 V11: each layout's map and its two fixed fields, pinned. A change here is a change of the game's ground
        // (or of the navigation's arithmetic) and needs a reason in docs/65. Last changed by V10's widening (docs/65 4.4,
        // the lead's call); B2's pins of the owner's originals stand in TheWideningIsFiveCellsAndOnlyTheOriginalsFailV10.
        [Test]
        public void TheMapsAndTheirFieldsArePinned()
        {
            var pinned = new Dictionary<string, (uint Cells, uint Entry, uint Stair)>
            {
                ["A"] = (0x06e88838u, 0xa6cb00cbu, 0x47f2f0c6u),
                ["B"] = (0x559629f6u, 0x6f7a7d09u, 0x890f455cu),
                ["C"] = (0x7b68e840u, 0xde99928du, 0xa034608cu),
            };
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                OpenMapField entry = map.Nav.SiteField(map.SiteIndex(OpenMapSiteKind.Entry, 1));
                OpenMapField stair = map.Nav.SiteField(map.SiteIndex(OpenMapSiteKind.Stair, 1));
                Assert.That(map.Checksum(), Is.EqualTo(pinned[layout.Key].Cells), layout.Key + " cells");
                Assert.That(entry.Checksum(), Is.EqualTo(pinned[layout.Key].Entry), layout.Key + " E's field");
                Assert.That(stair.Checksum(), Is.EqualTo(pinned[layout.Key].Stair), layout.Key + " S's field");
            }
        }

        // docs/65 4.4's V10 widening, the lead's call (OpenMapLayoutFixes): the game's layouts are the owner's but for five
        // cells each - lava turned ramp, R4 one column wider - and on the owner's originals the validator still reads B2's
        // finding: every rule but V10 (the followers' walk 17.91 / 16.71 / 16.30), the owner's own measures read again to
        // their second decimal. The widening keeps the walk from E to S, the jump and the Keeper's loop as they were.
        [Test]
        public void TheWideningIsFiveCellsAndOnlyTheOriginalsFailV10()
        {
            float[] originalWalk = { 17.91f, 16.71f, 16.30f };
            // B2's pins of the owner's grids (the cells, E's field, S's field): the originals are rebuilt to the bit.
            uint[,] b2Pins =
            {
                { 0x7c31438du, 0x2161db53u, 0x4c904436u },
                { 0xa766f043u, 0x887ea529u, 0xf0a5b539u },
                { 0xc8bab92du, 0xa0247580u, 0x72e87ec0u },
            };
            for (int i = 0; i < OpenMapLayouts.All.Count; i++)
            {
                OpenMapLayout game = OpenMapLayouts.All[i], original = OpenMapLayoutFixes.Originals[i];
                OpenMap owners = original.Build();
                Assert.That(owners.Checksum(), Is.EqualTo(b2Pins[i, 0]), original.Key + " cells");
                Assert.That(owners.Nav.SiteField(owners.SiteIndex(OpenMapSiteKind.Entry, 1)).Checksum(), Is.EqualTo(b2Pins[i, 1]));
                Assert.That(owners.Nav.SiteField(owners.SiteIndex(OpenMapSiteKind.Stair, 1)).Checksum(), Is.EqualTo(b2Pins[i, 2]));
                int changed = 0;
                for (int y = 0; y < game.Rows.Length; y++)
                    for (int x = 0; x < game.Columns; x++)
                        if (original.Rows[y][x] != game.Rows[y][x])
                        {
                            changed++;
                            Assert.That(original.Rows[y][x], Is.EqualTo('L'), "Only lava changed.");
                            Assert.That(game.Rows[y][x], Is.EqualTo('R'), "It became the ramp.");
                            Assert.That(x + 1, Is.EqualTo(OpenMapLayoutFixes.Column));
                        }
                Assert.That(changed, Is.EqualTo(OpenMapLayoutFixes.Edits(game).Count));
                Assert.That(changed, Is.EqualTo(5));
                Assert.That(game.Build().RampCount, Is.EqualTo(original.Ramps.Length), "R4 is still one ramp.");
                OpenMapValidation before = OpenMapValidator.Validate(original), after = OpenMapValidator.Validate(game);
                TestContext.Out.WriteLine(before.Report());
                foreach (OpenMapRuleResult rule in before.Rules)
                    Assert.That(rule.Passed, Is.EqualTo(rule.Id != "V10"), original.Key + " " + rule);
                Assert.That(before.ChestWalk, Is.EqualTo(originalWalk[i]).Within(.01f), original.Key + ": B2's reading.");
                Assert.That(before["P"].Passed, Is.True, "The owner's own measures, the chest's walk too, on the owner's grid.");
                Assert.That(after.ChestWalk, Is.InRange(OpenMapValidator.FollowerWalkLow, OpenMapValidator.FollowerWalkHigh));
                Assert.That(after.ChestWalk, Is.EqualTo(before.ChestWalk - 2f).Within(.02f), "Two units shorter: a cell less each way.");
                Assert.That(after.ChestWalkOwner, Is.EqualTo(before.ChestWalkOwner - 2f).Within(.02f));
                Assert.That(after.EntryToStair, Is.EqualTo(before.EntryToStair).Within(1e-3f), "The spine is untouched.");
                Assert.That(after.KeeperLoop, Is.EqualTo(before.KeeperLoop).Within(1e-3f));
                Assert.That(after.ShortestJump, Is.EqualTo(before.ShortestJump).Within(1e-3f));
            }
        }

        // The site fields are built once a layout and kept; PrepareSiteFields builds them all at load.
        [Test]
        public void TheSiteFieldsAreBuiltOnceALayout()
        {
            OpenMap map = OpenMapLayouts.BrokenSpine.Build();
            map.Nav.PrepareSiteFields();
            for (int s = 0; s < map.Sites.Count; s++)
            {
                if (map.Sites[s].Kind == OpenMapSiteKind.Landmark)
                    continue;
                OpenMapField field = map.Nav.SiteField(s);
                Assert.That(map.Nav.SiteField(s), Is.SameAs(field));
                Assert.That(field[map.EntryNode(map.Sites[s].X, map.Sites[s].Y)], Is.EqualTo(0));
            }
        }
    }
}

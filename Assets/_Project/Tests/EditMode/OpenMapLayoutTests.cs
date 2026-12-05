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
    // rule by rule, is in docs/65's "B1-B2 as built". Every rule holds on every layout but V10, the followers' walk to the
    // chest's pocket, which the owner's 0.25 measure puts at 13.6-16.0 and the walkers' 0.6 margin at 16.3-17.9: reported,
    // not edited, with a minimal fix proposed apart.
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

        // docs/65 4.3, adapted, on the owner's three layouts.
        [Test]
        public void TheValidatorsReadingOnTheOwnersLayouts()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMapValidation v = OpenMapValidator.Validate(layout);
                TestContext.Out.WriteLine(v.Report());
                foreach (OpenMapRuleResult rule in v.Rules)
                {
                    if (rule.Id == "V10")
                        continue;
                    Assert.That(rule.Passed, Is.True, layout.Key + " " + rule);
                }
                // V10: the followers' walk to the chest's pocket. Inside docs/65's 9-16 by the owner's 0.25 measure, outside it
                // by the walkers' 0.6 (docs/65 "B1-B2 as built"; the proposed fix is OpenMapLayoutFixes).
                Assert.That(v["V10"].Passed, Is.False, layout.Key + ": V10 has its proposed fix; when the grid takes it, this reading flips.");
                Assert.That(v.ChestWalk, Is.GreaterThan(OpenMapValidator.FollowerWalkHigh), layout.Key);
                Assert.That(v.ChestWalkOwner, Is.InRange(OpenMapValidator.FollowerWalkLow, OpenMapValidator.FollowerWalkHigh), layout.Key);
                // The import reads the owner's own measures again to their second decimal.
                Assert.That(v.EntryToStairOwner, Is.EqualTo(layout.Measures.EntryToStair).Within(OpenMapValidator.ParityTolerance), layout.Key);
                Assert.That(v.ChestWalkOwner, Is.EqualTo(layout.Measures.ChestWalk).Within(OpenMapValidator.ParityTolerance), layout.Key);
                Assert.That(v.EntryToStair, Is.GreaterThan(v.EntryToStairOwner), "The walkers' wider margin walks farther.");
                Assert.That(v.TakeOffWindow, Is.EqualTo(.2f).Within(.02f), "docs/65 row 4's 0.2 units of take-off.");
            }
        }

        // docs/65 V11: each layout's map and its two fixed fields, pinned. A change here is a change of the game's ground
        // (or of the navigation's arithmetic) and needs a reason in docs/65.
        [Test]
        public void TheMapsAndTheirFieldsArePinned()
        {
            var pinned = new Dictionary<string, (uint Cells, uint Entry, uint Stair)>
            {
                ["A"] = (0x7c31438du, 0x2161db53u, 0x4c904436u),
                ["B"] = (0xa766f043u, 0x887ea529u, 0xf0a5b539u),
                ["C"] = (0xc8bab92du, 0xa0247580u, 0x72e87ec0u),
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

        // PROPOSED, not applied (OpenMapLayoutFixes): ramp R4 one column wider over the lava block between the chest's lip
        // and the ramp brings V10 inside 9-16 at the walkers' margin, five cells a layout, and every other rule still holds -
        // with the same walk from E to S, the same jump and the same Keeper's loop.
        [Test]
        public void TheProposedFixPassesEveryRule()
        {
            for (int i = 0; i < OpenMapLayouts.All.Count; i++)
            {
                OpenMapLayout owner = OpenMapLayouts.All[i], fixedLayout = OpenMapLayoutFixes.All[i];
                int changed = 0;
                for (int y = 0; y < owner.Rows.Length; y++)
                    for (int x = 0; x < owner.Columns; x++)
                        if (owner.Rows[y][x] != fixedLayout.Rows[y][x])
                        {
                            changed++;
                            Assert.That(owner.Rows[y][x], Is.EqualTo('L'), "Only lava changes.");
                            Assert.That(fixedLayout.Rows[y][x], Is.EqualTo('R'), "It becomes the ramp.");
                            Assert.That(x + 1, Is.EqualTo(OpenMapLayoutFixes.Column));
                        }
                Assert.That(changed, Is.EqualTo(OpenMapLayoutFixes.Edits(owner).Count));
                Assert.That(changed, Is.EqualTo(5));
                Assert.That(fixedLayout.Build().RampCount, Is.EqualTo(owner.Ramps.Length), "R4 is still one ramp.");
                OpenMapValidation before = OpenMapValidator.Validate(owner), after = OpenMapValidator.Validate(fixedLayout);
                TestContext.Out.WriteLine(after.Report());
                foreach (OpenMapRuleResult rule in after.Rules)
                    Assert.That(rule.Passed, Is.True, fixedLayout.Key + " " + rule);
                Assert.That(after["P"], Is.Null, "Not the owner's measures: nothing to read again.");
                Assert.That(after.ChestWalk, Is.InRange(OpenMapValidator.FollowerWalkLow, OpenMapValidator.FollowerWalkHigh));
                Assert.That(after.ChestWalk, Is.LessThan(before.ChestWalk - 1.5f), "About two units shorter.");
                Assert.That(after.EntryToStair, Is.EqualTo(before.EntryToStair).Within(1e-3f), "The spine is untouched.");
                Assert.That(after.KeeperLoop, Is.EqualTo(before.KeeperLoop).Within(1e-3f));
                Assert.That(after.ShortestJump, Is.EqualTo(before.ShortestJump).Within(1e-3f));
                Assert.That(OpenMapLayouts.All[i].Rows[OpenMapLayouts.All[i].Lips[0].Y - 1][OpenMapLayoutFixes.Column - 1], Is.EqualTo('L'),
                    "The owner's grid itself is not edited.");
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

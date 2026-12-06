using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step C1 on demand (2026-12-06): the Choir of Gears as the pure map has it (ChoirOfGearsLayout.Build), with the
    // bell's strips and the validator's readings, for Tools/OpenMap/draw_open_map.py to draw beside the owner's drawing
    // (docs/research/images/2026-12-06_choir_grid.png). Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~ChoirOfGearsDrawing"
    //   python Tools/OpenMap/draw_open_map.py TestResults/openmap docs/research/images
    //
    // Writes TestResults/openmap/choir.txt and choir-validation.md (OPENMAP_OUT overrides the folder).
    [Explicit("docs/66 C1's drawing of the Choir of Gears: run it by name.")]
    public sealed class ChoirOfGearsDrawing
    {
        public const string Picture = "2026-12-06_choir_grid.png";

        [Test]
        public void TheChoirDrawn()
        {
            string folder = OpenMapBenchmark.OutFolder();
            ChoirValidation v = ChoirOfGearsValidator.Validate();
            string report = "# The Choir of Gears' validator (docs/66 C1)\n\n" + v.Report();
            File.WriteAllText(Path.Combine(folder, "choir.txt"), Dump(v));
            File.WriteAllText(Path.Combine(folder, "choir-validation.md"), report);
            TestContext.Out.WriteLine(report);
            string levers = Levers();
            File.WriteAllText(Path.Combine(folder, "choir-levers.md"), levers);
            TestContext.Out.WriteLine(levers);
            TestContext.Out.WriteLine("Draw with: python Tools/OpenMap/draw_open_map.py " + folder);
        }

        // R4 across the bell's sweeps (docs/66 C1 as built's lever table): the warning, the wave's speed and the shadow's
        // half-width at each end and at the default (the warning's middle C1's 1.5 s: M2's default is the sweep's top, 2.0);
        // the pay and the period do not enter the walk.
        public static string Levers()
        {
            var text = new StringBuilder("| Warning s | Wave u/s | Shadow half-width | Strip cells / nodes | Worst walk | Past the warning's walk | Past the race with the front | Past either, any shelter |\n|---|---|---|---|---|---|---|---|\n");
            string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
            foreach (float warning in new[] { 1.2f, 1.5f, 2f })
                foreach (float speed in new[] { 9f, BellRule.WaveSpeed, 16f })
                    foreach (float half in new[] { 1f, BellRule.ShadowHalfWidth, 2f })
                    {
                        ChoirValidation w = ChoirOfGearsValidator.Validate(new BellLevers { WarningSeconds = warning, WaveSpeed = speed, ShadowHalfWidth = half });
                        text.Append("| ").Append(F(warning)).Append(" | ").Append(F(speed)).Append(" | ").Append(F(half)).Append(" | ")
                            .Append(w.StripCells[0]).Append(" / ").Append(w.StripNodes[0]).Append(" | ").Append(F(w.WorstToShade)).Append(" | ")
                            .Append(w.PastWarning.Count).Append(" (").Append(F(w.WarningReach)).Append(") | ")
                            .Append(w.PastFront.Count).Append(" (").Append(F(w.FrontReach)).Append(") | ")
                            .Append(w.ShelterPastWarning.Count).Append(" / ").Append(w.ShelterPastFront.Count).Append(" |\n");
                    }
            return text.ToString();
        }

        // The pure map in draw_open_map.py's format (OpenMapDrawing.Dump's lines: the size, the cells north first, the
        // heights, the sites) and the Choir's overlays: the strips' cells, the cells past the warning's walk and past the
        // race with the front, the pillars' ring, the front's last reach, the dais, the labels, the legend and the notes.
        public static string Dump(ChoirValidation v)
        {
            OpenMap map = v.Map;
            BellHall hall = v.Hall;
            var text = new StringBuilder();
            string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
            text.Append("layout ").Append(ChoirOfGearsLayout.Key).Append(' ').Append(ChoirOfGearsLayout.Name).Append('\n');
            text.Append("target ").Append(Picture).Append('\n');
            text.Append("heading THE CHOIR OF GEARS - THE PURE MAP AND THE BELL (docs/66 C1)\n");
            text.Append("size ").Append(map.Columns).Append(' ').Append(map.Rows).Append(' ').Append(F(map.OriginX)).Append(' ').Append(F(map.OriginY)).Append('\n');
            for (int row = map.Rows - 1; row >= 0; row--)
            {
                text.Append("cells ");
                for (int column = 0; column < map.Columns; column++)
                    text.Append(map.Cell(column, row).ToString("x2", CultureInfo.InvariantCulture));
                text.Append('\n');
            }
            for (int row = map.Rows - 1; row >= 0; row--)
            {
                text.Append("heights ");
                for (int column = 0; column < map.Columns; column++)
                {
                    if (column > 0)
                        text.Append(' ');
                    text.Append(F(map.Level(map.CentreX(column), map.CentreY(row))));
                }
                text.Append('\n');
            }
            foreach (OpenMapSite site in map.Sites)
                text.Append("site ").Append(site.Kind).Append(' ').Append(site.Ordinal).Append(' ').Append(site.Column).Append(' ')
                    .Append(site.Row).Append(' ').Append(site.Level).Append(' ').Append(F(site.X)).Append(' ').Append(F(site.Y)).Append('\n');
            // The strips: every walkable cell of the hall whose centre lies in a shadow.
            var strips = new List<int>();
            var pastFront = new HashSet<int>(v.PastFront);
            for (int cell = 0; cell < v.ToShade.Length; cell++)
            {
                int column = cell % map.Columns, row = cell / map.Columns;
                if (!OpenMap.IsWalkable(map.Cell(column, row)))
                    continue;
                float x = map.CentreX(column), y = map.CentreY(row);
                if (hall.Contains(x, y) && hall.Shadow(x, y) >= 0)
                    strips.Add(cell);
            }
            Cells(text, "tint 70 80 200 150", strips, map);
            var warningOnly = new List<int>();
            foreach (int cell in v.PastWarning)
                if (!pastFront.Contains(cell))
                    warningOnly.Add(cell);
            Cells(text, "tint 230 150 60 90", warningOnly, map);
            Cells(text, "tint 235 60 60 150", v.PastFront, map);

            float cx = hall.CentreX, cy = hall.CentreY;
            text.Append("circle 236 232 245 ").Append(F(cx)).Append(' ').Append(F(cy)).Append(' ').Append(F(hall.EndRadius)).Append('\n');
            text.Append("circle 201 208 232 ").Append(F(cx)).Append(' ').Append(F(cy)).Append(' ').Append(F(hall.PillarRadius(0))).Append('\n');
            text.Append("circle 200 160 70 ").Append(F(cx)).Append(' ').Append(F(cy)).Append(' ').Append(F(ChoirOfGearsLayout.DaisRadius)).Append('\n');
            text.Append("label ").Append(F(cx)).Append(' ').Append(F(cy)).Append(" BELL\n");
            for (int k = 0; k < hall.PillarCount; k++)
                text.Append("label ").Append(F(hall.PillarX(k))).Append(' ').Append(F(hall.PillarY(k))).Append(" P").Append(k + 1).Append('\n');
            // The altars' rings (AltarRule's radius) and the room chest's ring (ChestRule.SpotFor, round the map's middle row),
            // which the dais covers (docs/66 M0: M1 adds a chest spot).
            foreach (OpenMapSite site in map.Sites)
                if (site.Kind == OpenMapSiteKind.Altar)
                    text.Append("circle 240 205 90 ").Append(F(site.X)).Append(' ').Append(F(site.Y)).Append(' ').Append(F(AltarRule.Radius)).Append('\n');
            text.Append("circle 120 230 140 0 ").Append(F(map.OriginY + map.Rows / 2f)).Append(" 1.8\n");

            text.Append("legend box 70 80 200 Pillar's shadow (the strip): safe\n");
            text.Append("legend box 230 150 60 Past the warning's walk (").Append(F(v.WarningReach)).Append(")\n");
            text.Append("legend box 235 60 60 Past the race with the front (").Append(F(v.FrontReach)).Append(")\n");
            text.Append("legend line 236 232 245 The front's last reach, r = ").Append(F(hall.EndRadius)).Append('\n');
            text.Append("legend line 201 208 232 The pillars' ring, r = ").Append(F(hall.PillarRadius(0))).Append('\n');
            text.Append("legend line 200 160 70 The bell's dais, r = ").Append(F(ChoirOfGearsLayout.DaisRadius)).Append('\n');
            text.Append("legend line 240 205 90 Altar ring, r = ").Append(F(AltarRule.Radius)).Append('\n');
            text.Append("legend line 120 230 140 The room chest's ring (on the dais), r = 1.8\n");
            BellLevers l = v.Levers;
            text.Append("note The bell: every ").Append(F(l.PeriodSeconds)).Append(" s, a ").Append(F(l.WarningSeconds))
                .Append(" s warning, the front at ").Append(F(l.WaveSpeed)).Append(" u/s\n");
            text.Append("note Pay: hero ").Append(F(l.HeroShare * 100f)).Append(" %, enemy ").Append(F(l.EnemyShare * 100f))
                .Append(" % of max; shadow half-width ").Append(F(l.ShadowHalfWidth)).Append('\n');
            text.Append("note Hall cells ").Append(v.HallCells).Append("; walk to the shade, worst ").Append(F(v.WorstToShade)).Append('\n');
            text.Append("note   past ").Append(F(v.WarningReach)).Append(": ").Append(v.PastWarning.Count).Append(" cells; past ")
                .Append(F(v.FrontReach)).Append(": ").Append(v.PastFront.Count).Append('\n');
            text.Append("note Markers (docs/66 M0): E entry, G gate, F Forge,\n");
            text.Append("note   D1-D4 chapels (the round), Y1-Y2 altars,\n");
            text.Append("note   H1-H8 openings, T the dais, B the furnace\n");
            text.Append("note Floor 1's route E-D1-D2-F-D3-D4-G: ").Append(F(v.Route)).Append('\n');
            foreach (OpenMapRuleResult rule in v.Rules)
                text.Append("rule ").Append(rule.Id).Append(' ').Append(rule.Passed ? "pass" : "FAIL").Append('\n');
            return text.ToString();
        }

        private static void Cells(StringBuilder text, string head, List<int> cells, OpenMap map)
        {
            if (cells.Count == 0)
                return;
            text.Append(head);
            foreach (int cell in cells)
                text.Append(' ').Append(cell % map.Columns).Append(' ').Append(cell / map.Columns);
            text.Append('\n');
        }
    }
}

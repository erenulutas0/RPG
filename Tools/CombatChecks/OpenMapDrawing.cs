using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B2 on demand (2026-12-05): each of the owner's layouts as the pure map has it (OpenMapLayout.Build), with
    // the validator's walks, for Tools/OpenMap/draw_open_map.py to draw beside the owner's plans
    // (docs/research/images/2026-12-05_openmap_*.png), and the validator's report - the game's layouts, with V10's widened
    // cells outlined against the owner's originals. Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~OpenMapDrawing"
    //   python Tools/OpenMap/draw_open_map.py TestResults/openmap docs/research/images
    //
    // Writes TestResults/openmap/<key>.txt and validation.md (OPENMAP_OUT overrides the folder).
    [Explicit("docs/65 B2's drawings of the layouts: run them by name.")]
    public sealed class OpenMapDrawing
    {
        [Test]
        public void TheLayoutsDrawn()
        {
            string folder = OpenMapBenchmark.OutFolder();
            var report = new StringBuilder("# The open map's validator on the owner's three layouts (docs/65 B2)\n\n");
            // The game's layouts (OpenMapLayouts: the owner's with docs/65 4.4's V10 widening, the lead's call), then the
            // owner's originals (OpenMapLayoutFixes.Originals) as <key>-original, against which the drawing outlines the
            // widened cells.
            var layouts = new List<OpenMapLayout>(OpenMapLayouts.All);
            layouts.AddRange(OpenMapLayoutFixes.Originals);
            foreach (OpenMapLayout layout in layouts)
            {
                OpenMapValidation v = OpenMapValidator.Validate(layout);
                report.Append(v.Report()).Append('\n');
                File.WriteAllText(Path.Combine(folder, layout.Key + ".txt"), Dump(v));
            }
            File.WriteAllText(Path.Combine(folder, "validation.md"), report.ToString());
            TestContext.Out.WriteLine(report.ToString());
            TestContext.Out.WriteLine("Draw with: python Tools/OpenMap/draw_open_map.py " + folder);
        }

        // The pure map as Tools/OpenMap/draw_open_map.py reads it: the size and origin, one line of hex bytes a row (north
        // first), the sites, the ramps' heights, the walks and the jump, in floor units.
        public static string Dump(OpenMapValidation v)
        {
            OpenMap map = v.Map;
            var text = new StringBuilder();
            string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
            text.Append("layout ").Append(v.Layout.Key).Append(' ').Append(v.Layout.Name).Append('\n');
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
            foreach (OpenMapPad pad in map.Pads)
                text.Append("pad ").Append(F(map.Sites[pad.Launch].X)).Append(' ').Append(F(map.Sites[pad.Launch].Y)).Append(' ')
                    .Append(F(map.Sites[pad.Landing].X)).Append(' ').Append(F(map.Sites[pad.Landing].Y)).Append('\n');
            void Path(string name, List<float> points)
            {
                text.Append("path ").Append(name);
                foreach (float p in points)
                    text.Append(' ').Append(F(p));
                text.Append('\n');
            }
            Path("entry-stair", v.EntryToStairPath);
            Path("chest-walk", v.ChestWalkPath);
            Path("keeper", v.KeeperPath);
            text.Append("jump ").Append(F(v.TakeOffX)).Append(' ').Append(F(v.TakeOffY)).Append(' ').Append(F(v.LandX)).Append(' ').Append(F(v.LandY)).Append('\n');
            text.Append("ring ").Append(F(OutworksRule.AnvilRadius)).Append('\n');
            text.Append("measure entry-stair ").Append(F(v.EntryToStair)).Append(" owner ").Append(F(v.EntryToStairOwner)).Append('\n');
            text.Append("measure chest-walk ").Append(F(v.ChestWalk)).Append(" owner ").Append(F(v.ChestWalkOwner)).Append('\n');
            text.Append("measure keeper-loop ").Append(F(v.KeeperLoop)).Append(" owner ").Append(F(v.KeeperLoopOwner)).Append('\n');
            foreach (OpenMapRuleResult rule in v.Rules)
                text.Append("rule ").Append(rule.Id).Append(' ').Append(rule.Passed ? "pass" : "FAIL").Append('\n');
            return text.ToString();
        }
    }
}

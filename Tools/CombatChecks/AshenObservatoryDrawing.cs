using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step O1 on demand (2026-12-06): the Ashen Observatory as the pure map has it (AshenObservatoryLayout), with
    // the ash tide's two reaches and the validator's walks, for Tools/OpenMap/draw_observatory_map.py to draw beside the owner's
    // drawing (docs/research/images/2026-12-06_observatory_grid.png), and the validator's report. Explicit, so a plain
    // `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~AshenObservatoryDrawing"
    //   python Tools/OpenMap/draw_observatory_map.py TestResults/openmap docs/research/images
    //
    // Writes TestResults/openmap/observatory.txt and observatory-validation.md (OPENMAP_OUT overrides the folder).
    [Explicit("docs/66 O1's drawing of the Observatory: run it by name.")]
    public sealed class AshenObservatoryDrawing
    {
        public const string Png = "2026-12-06_observatory_grid.png";

        [Test]
        public void TheObservatoryDrawn()
        {
            string folder = OpenMapBenchmark.OutFolder();
            ObservatoryValidation v = AshenObservatoryValidator.Validate();
            string report = "# The Ashen Observatory's validator (docs/66 O1)\n\n" + v.Report();
            File.WriteAllText(Path.Combine(folder, "observatory.txt"), Dump(v));
            File.WriteAllText(Path.Combine(folder, "observatory-validation.md"), report);
            TestContext.Out.WriteLine(report);
            TestContext.Out.WriteLine("Draw with: python Tools/OpenMap/draw_observatory_map.py " + folder);
        }

        // The pure map in OpenMapDrawing.Dump's lines (size, cells, heights, sites - each with its name - paths, rules), and
        // the drawing's own for this map: its output file, title and legend, the tide's two reaches as ash bands, the
        // named dress and the sites' rings.
        public static string Dump(ObservatoryValidation v)
        {
            OpenMap map = v.Map;
            AshTide tide = v.Tide;
            var text = new StringBuilder();
            string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
            text.Append("layout ").Append(AshenObservatoryLayout.Key).Append(' ').Append(AshenObservatoryLayout.Name).Append('\n');
            text.Append("png ").Append(Png).Append('\n');
            text.Append("title THE ASHEN OBSERVATORY - THE PURE MAP AND ITS ASH TIDE (docs/66 O1)\n");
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
                    .Append(site.Row).Append(' ').Append(site.Level).Append(' ').Append(F(site.X)).Append(' ').Append(F(site.Y)).Append(' ')
                    .Append(AshenObservatoryLayout.NameOf(site).Replace(' ', '_')).Append('\n');
            // The rings: a hall's, the entry's (its first hall), the Forge's and the gate's (FoundryMap.RoomSiteRadius), an
            // altar's (AltarRule.Radius), and the room chest's four spots (ChestRule.SpotFor round the map's middle, their
            // pickup reach).
            foreach (OpenMapSite site in map.Sites)
            {
                float ring = site.Kind == AshenObservatoryLayout.HallKind || site.Kind == AshenObservatoryLayout.ForgeKind ||
                             site.Kind == AshenObservatoryLayout.GateKind || site.Kind == AshenObservatoryLayout.EntryKind
                    ? FoundryMap.RoomSiteRadius
                    : site.Kind == AshenObservatoryLayout.AltarKind ? AltarRule.Radius : 0f;
                if (ring > 0f)
                    text.Append("circle ").Append(F(site.X)).Append(' ').Append(F(site.Y)).Append(' ').Append(F(ring)).Append('\n');
            }
            var framing = new ArenaGeometry(map.OriginY, map.OriginY + map.Rows, map.Columns / 2f);
            for (int room = 0; room < 4; room++)
            {
                ChestRule.SpotFor(room, framing, out float cx, out float cy);
                text.Append("circle ").Append(F(cx)).Append(' ').Append(F(cy)).Append(' ').Append(F(ChestRule.PickupRadius)).Append('\n');
            }
            text.Append("ring 0\n");
            // The ash: a tide's reach, then the last minute's band, each from the basin's south wall to its line.
            text.Append("ash ").Append(F(tide.BasinSouthY)).Append(' ').Append(F(tide.NormalStopY)).Append(" tide\n");
            text.Append("ash ").Append(F(tide.NormalStopY)).Append(' ').Append(F(tide.BandStopY)).Append(" band\n");
            // The named dress by a word or two, at each feature's centre (the posts and the porch unnamed, the dome once), a
            // telescope's below it and the hearth's clear of the Forge's badge.
            var named = new HashSet<string>();
            foreach (ObservatoryFeature feature in AshenObservatoryLayout.Features)
            {
                if (feature.Name == "stair post" || feature.Name == "dome porch" || (feature.Name == "dome" && !named.Add(feature.Name)))
                    continue;
                float x = (feature.X0 + feature.X1) / 2f - .5f + map.OriginX, y = map.Rows + .5f - (feature.Y0 + feature.Y1) / 2f + map.OriginY;
                string name = feature.Name == "forge hearth" ? "hearth" : feature.Name == "north wall" ? "north wall" : feature.Name.Split(' ')[0];
                if (name == "telescope")
                    y -= 1.6f;
                if (name == "hearth")
                    y += 2f;
                text.Append("label ").Append(F(x)).Append(' ').Append(F(y)).Append(' ').Append(name).Append('\n');
            }
            void Path(string name, List<float> points)
            {
                text.Append("path ").Append(name);
                foreach (float p in points)
                    text.Append(' ').Append(F(p));
                text.Append('\n');
            }
            Path("entry-stair", v.EntryToGatePath);
            Path("escape-tide", v.NormalEscapePath);
            Path("escape-band", v.BandEscapePath);
            text.Append("legend line 120 230 235 E to the gate, walked at the 0.6 margin\n");
            text.Append("legend line 250 150 90 The worst walk out of a tide's ash\n");
            text.Append("legend line 240 90 200 The worst walk out of the last minute's\n");
            text.Append("legend box 174 175 194 A tide's ash (dashed: its line)\n");
            text.Append("legend box 140 149 162 The last minute's band\n");
            text.Append("legend line 240 205 90 Rings: rooms 1.6, altars 1.2, the chest 0.75\n");
            text.Append("validator Validator (docs/66 O1)\n");
            text.Append("note A tide: to y ").Append(F(tide.NormalStopY)).Append(", the worst walk out ").Append(F(v.NormalEscapeSeconds)).Append(" s\n");
            text.Append("note Last minute: to y ").Append(F(tide.BandStopY)).Append(", the worst ").Append(F(v.BandEscapeSeconds)).Append(" s\n");
            text.Append("note E to the gate ").Append(F(v.EntryToGate)).Append(" units walked\n");
            foreach (OpenMapRuleResult rule in v.Rules)
                text.Append("rule ").Append(rule.Id).Append(' ').Append(rule.Passed ? "pass" : "FAIL").Append('\n');
            return text.ToString();
        }
    }
}

using System;
using System.Collections.Generic;

namespace Cryptforge.Art
{
    // docs/65 section 4.4's V10 widening - TAKEN at the lead's call (2026-12-05), one commit, so the owner may still refuse
    // it. By the walkers' real margin of 0.6 the followers' walk from the chest's ledge to its pocket was 17.91 / 16.71 /
    // 16.30 (A / B / C) on the owner's grids against docs/65 4.3's 9-16 and the design's own 10-16: the walk rounds the
    // two-cell lava block that parts the lip and the pocket from the ramp R4. R4 is now one column wider to the west, over
    // the block's east column, five cells a layout:
    //
    //   (9; y - 1) ... (9; y + 3)   L -> R    R4 is x 9...14, the owner's 10...14
    //
    // where y is the lip's row (38 in A, 42 in B, 46 in C). The lip, its gap, the pocket and the chest are the owner's; the
    // block's west column (x = 8) still parts them from the ramp, so no ledge appears. OpenMapLayouts and the design doc's
    // three grids carry the widening (the doc says so in Turkish); this class is its record: the five cells (Edits) and the
    // owner's original layouts rebuilt from them with the owner's own measures (Original, Originals), so the validator still
    // reads B2's finding on the owner's grids (OpenMapLayoutTests.TheWideningIsFiveCellsAndOnlyTheOriginalsFailV10) and the
    // drawing outlines the five cells (Tools/CombatChecks' OpenMapDrawing). To refuse it: revert the widening's commit.
    public static class OpenMapLayoutFixes
    {
        // The lava block's column the widening turned to ramp, in the owner's x.
        public const int Column = 9;

        // The owner's own measure of the followers' walk (the chest's) on the original grids, the design doc's before the
        // widening: (5; 37.6) to (5; 40) in A and the like, at the owner's 0.25 margin.
        private static readonly Dictionary<string, float> OwnersChestWalk = new Dictionary<string, float>
        {
            ["A"] = 15.97f,
            ["B"] = 14.49f,
            ["C"] = 13.64f,
        };

        // The widened cells on a layout of OpenMapLayouts: the owner's (x; y), the owner's glyph and the game's.
        public static IReadOnlyList<(int X, int Y, char Owner, char Game)> Edits(OpenMapLayout layout)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));
            OpenMapLayoutLip lip = layout.Lips[0];
            var edits = new List<(int, int, char, char)>();
            for (int y = lip.Y - 1; y <= lip.Y + 3; y++)
                edits.Add((Column, y, 'L', 'R'));
            return edits;
        }

        // The owner's original layout behind one of OpenMapLayouts: the five cells back to lava, R4 back to x 10...14, and
        // the owner's own chest walk among its measures - the design doc's grid before the widening, verbatim.
        public static OpenMapLayout Original(OpenMapLayout layout)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));
            var rows = (string[])layout.Rows.Clone();
            foreach ((int x, int y, char ownerGlyph, char gameGlyph) in Edits(layout))
            {
                char[] row = rows[y - 1].ToCharArray();
                if (row[x - 1] != gameGlyph)
                    throw new InvalidOperationException(layout.Key + ": the widening put '" + gameGlyph + "' at (" + x + "; " + y + ").");
                row[x - 1] = ownerGlyph;
                rows[y - 1] = new string(row);
            }
            OpenMapLayoutLip lip = layout.Lips[0];
            var ramps = (OpenMapLayoutRamp[])layout.Ramps.Clone();
            int widened = Array.FindIndex(ramps, r => r.X0 == Column && r.Y0 == lip.Y - 1);
            if (widened < 0)
                throw new InvalidOperationException(layout.Key + ": no ramp starts at x = " + Column + " beside the lip.");
            OpenMapLayoutRamp r4 = ramps[widened];
            ramps[widened] = new OpenMapLayoutRamp(r4.Label, Column + 1, r4.X1, r4.Y0, r4.Y1, r4.Low, r4.High);
            OpenMapLayoutMeasures game = layout.Measures;
            var measures = new OpenMapLayoutMeasures
            {
                FromTheOwner = true,
                EntryToStair = game.EntryToStair,
                TakeOffX = game.TakeOffX,
                TakeOffY = game.TakeOffY,
                LandingX = game.LandingX,
                LandingY = game.LandingY,
                Jump = game.Jump,
                ChestWalk = OwnersChestWalk[layout.Key],
                ChestToPad = game.ChestToPad,
                PadLandingToStair = game.PadLandingToStair,
                KeeperLegs = (float[])game.KeeperLegs.Clone(),
                AnvilExit = game.AnvilExit,
            };
            return new OpenMapLayout(layout.Key + "-original", layout.Name + " (the owner's original)", rows, layout.Objects,
                ramps, layout.Lips, layout.Pads, measures);
        }

        // The owner's three originals, in OpenMapLayouts.All's order.
        public static IReadOnlyList<OpenMapLayout> Originals { get; } =
            new[] { Original(OpenMapLayouts.CraneWay), Original(OpenMapLayouts.BrokenSpine), Original(OpenMapLayouts.CrossScaffold) };
    }
}

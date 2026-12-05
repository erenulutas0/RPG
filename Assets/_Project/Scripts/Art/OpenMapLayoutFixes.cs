using System;
using System.Collections.Generic;

namespace Cryptforge.Art
{
    // PROPOSED - NOT THE OWNER'S DESIGN, NOT APPLIED. docs/65 section 4.4's V10: by the walkers' real margin of 0.6 the
    // followers' walk from the chest's ledge to its pocket is 17.91 / 16.71 / 16.30 (A / B / C) against docs/65 4.3's 9-16
    // and the design's own 10-16. The walk goes round the two-cell lava block that parts the lip and the pocket from the
    // ramp R4, down the ramp's west edge; the minimal fix widens R4 one column west over the block's east column (x = 9),
    // five cells a layout, so the walk rounds a one-cell block:
    //
    //   (9; y - 1) ... (9; y + 3)   L -> R    R4 is x 9...14 in place of 10...14
    //
    // where y is the lip's row (38 in A, 42 in B, 46 in C). The lip, its gap, the pocket and the chest are the owner's as
    // authored; the block's west column (x = 8) still parts them from the ramp, so no ledge appears and every other rule
    // holds (OpenMapLayoutTests.TheProposedFixPassesEveryRule). Narrowing the block from the west instead buys 0.4 only:
    // the walk's diagonals lengthen as much as its straight legs shorten. The owner's grids in OpenMapLayouts and in the
    // design doc stay as they are until the owner takes or refuses this; the game reads nothing here.
    public static class OpenMapLayoutFixes
    {
        // The lava block's column the fix turns to ramp, in the owner's x.
        public const int Column = 9;

        public static readonly OpenMapLayout CraneWay = Widened(OpenMapLayouts.CraneWay);
        public static readonly OpenMapLayout BrokenSpine = Widened(OpenMapLayouts.BrokenSpine);
        public static readonly OpenMapLayout CrossScaffold = Widened(OpenMapLayouts.CrossScaffold);

        public static IReadOnlyList<OpenMapLayout> All { get; } = new[] { CraneWay, BrokenSpine, CrossScaffold };

        // The fix's cells on a layout: the owner's (x; y), the glyph there and the glyph proposed.
        public static IReadOnlyList<(int X, int Y, char Was, char Becomes)> Edits(OpenMapLayout layout)
        {
            OpenMapLayoutLip lip = layout.Lips[0];
            var edits = new List<(int, int, char, char)>();
            for (int y = lip.Y - 1; y <= lip.Y + 3; y++)
                edits.Add((Column, y, 'L', 'R'));
            return edits;
        }

        private static OpenMapLayout Widened(OpenMapLayout layout)
        {
            var rows = (string[])layout.Rows.Clone();
            foreach ((int x, int y, char was, char becomes) in Edits(layout))
            {
                char[] row = rows[y - 1].ToCharArray();
                if (row[x - 1] != was)
                    throw new InvalidOperationException(layout.Key + ": the fix expects '" + was + "' at (" + x + "; " + y + ").");
                row[x - 1] = becomes;
                rows[y - 1] = new string(row);
            }
            // R4: the ramp whose west edge the block's east column touches.
            OpenMapLayoutLip lip = layout.Lips[0];
            var ramps = (OpenMapLayoutRamp[])layout.Ramps.Clone();
            int widened = Array.FindIndex(ramps, r => r.X0 == Column + 1 && r.Y0 == lip.Y - 1);
            if (widened < 0)
                throw new InvalidOperationException(layout.Key + ": no ramp starts at x = " + (Column + 1) + " beside the lip.");
            OpenMapLayoutRamp r4 = ramps[widened];
            ramps[widened] = new OpenMapLayoutRamp(r4.Label, Column, r4.X1, r4.Y0, r4.Y1, r4.Low, r4.High);
            // The jump's ends stay the owner's; the owner's walks were measured on the owner's grid, not on this one.
            OpenMapLayoutMeasures owner = layout.Measures;
            var measures = new OpenMapLayoutMeasures
            {
                FromTheOwner = false,
                TakeOffX = owner.TakeOffX,
                TakeOffY = owner.TakeOffY,
                LandingX = owner.LandingX,
                LandingY = owner.LandingY,
                Jump = owner.Jump,
                EntryToStair = float.NaN,
                ChestWalk = float.NaN,
                ChestToPad = float.NaN,
                PadLandingToStair = float.NaN,
                KeeperLegs = new float[0],
                AnvilExit = owner.AnvilExit,
            };
            return new OpenMapLayout(layout.Key + "-fix", layout.Name + " (proposed fix)", rows, layout.Objects, ramps,
                layout.Lips, layout.Pads, measures);
        }
    }
}

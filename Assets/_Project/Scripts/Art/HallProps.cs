using System;
using System.Collections.Generic;

namespace Cryptforge.Art
{
    // An object that stands on an enclosed floor in place of plain solid cells: the point its footprint is centred on (floor
    // units, the map's), the level it stands on, and the footprint. Its picture's pivot is that point.
    public readonly struct HallProp
    {
        public readonly string Name;
        public readonly float X;
        public readonly float Y;
        public readonly int Level;
        public readonly float Width;
        public readonly float Depth;
        // The bell's dais is a disc across its width; a gate is let into a wall and stands on no cell of its own.
        public readonly bool Round;
        // Whether somebody can stand behind it, half hidden: it thins while the hero does (HallPropsView).
        public readonly bool Thins;

        public HallProp(string name, float x, float y, int level, float width, float depth, bool round = false, bool thins = false)
        {
            Name = name;
            X = x;
            Y = y;
            Level = level;
            Width = width;
            Depth = depth;
            Round = round;
            Thins = thins;
        }

        // Whether a point of the floor lies on the footprint.
        public bool Covers(float x, float y)
        {
            float dx = x - X, dy = y - Y;
            return Round ? dx * dx + dy * dy <= Width * Width * .25f
                : Math.Abs(dx) <= Width * .5f && Math.Abs(dy) <= Depth * .5f;
        }
    }

    // The objects of the two enclosed floors (docs/66 section 11), each where the map's layout has its solid cells, so the walk
    // and the picture agree; and the flat inlay let into each floor. Pure: the pictures are HallPropSet's, by name.
    public static class HallProps
    {
        public const string Bell = "choir-bell", Pillar = "choir-pillar", ChoirForge = "choir-forge", ChoirGate = "choir-gate";
        public const string Dome = "observatory-dome", TelescopeWest = "observatory-telescope_west",
            TelescopeEast = "observatory-telescope_east", Armillary = "observatory-armillary", Hearth = "observatory-forge";

        private static readonly HallProp[] None = new HallProp[0];

        public static IReadOnlyList<HallProp> For(string key, OpenMap map)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            return key == NewFloorStart.Choir ? Choir(map) : key == NewFloorStart.Observatory ? Observatory() : None;
        }

        // The floor's inlay: the point it is centred on and its size, floor units, at its level.
        public static HallProp InlayOf(string key, OpenMap map) => key == NewFloorStart.Choir
            ? new HallProp("choir-inlay", ChoirOfGearsLayout.FloorX(map, 0), ChoirOfGearsLayout.FloorY(map, 0), 0, 16f, 16f)
            // The middle terrace's open floor, between the stairs up to it and the next terrace's wall.
            : new HallProp("observatory-inlay", 0f, 29f, 1, 20f, 12f);

        private static HallProp[] Choir(OpenMap map)
        {
            float bellX = ChoirOfGearsLayout.FloorX(map, 0), bellY = ChoirOfGearsLayout.FloorY(map, 0);
            var props = new List<HallProp>
            {
                new HallProp(Bell, bellX, bellY, 0, 2f * ChoirOfGearsLayout.DaisRadius, 2f * ChoirOfGearsLayout.DaisRadius, true),
                // The furnace's block, four by four cells in the south-west corner (ChoirOfGearsLayout: i -17..-14, j -16..-13).
                new HallProp(ChoirForge, bellX - 15.5f, bellY - 14.5f, 0, 4f, 4f, false, true),
                // Let into the alcove's back wall (j 24's north edge), its foot a little proud of it.
                new HallProp(ChoirGate, bellX, bellY + 24.5f + .3f, 0, 7f, 0f)
            };
            for (int k = 0; k < ChoirOfGearsLayout.PillarCount; k++)
                props.Add(new HallProp(Pillar, ChoirOfGearsLayout.FloorX(map, ChoirOfGearsLayout.PillarOffsetI(k)),
                    ChoirOfGearsLayout.FloorY(map, ChoirOfGearsLayout.PillarOffsetJ(k)), 0,
                    ChoirOfGearsLayout.PillarSide, ChoirOfGearsLayout.PillarSide, false, true));
            return props.ToArray();
        }

        private static HallProp[] Observatory() => new[]
        {
            // The dome's body and its porch, against the north wall.
            Feature(Dome, 2, 16, 27, 9, 14),
            Feature(TelescopeWest, 2, 3, 4, 11, 12, true),
            Feature(TelescopeEast, 2, 39, 40, 11, 12, true),
            Feature(Armillary, 1, 13, 14, 28, 29, true),
            Feature(Armillary, 1, 34, 35, 25, 26, true),
            Feature(Hearth, 1, 1, 4, 25, 30, true)
        };

        // A block of the Observatory's cells in the layout's own coordinates (AshenObservatoryLayout.Features: x 1..42 from the
        // west, y 1..56 from the north).
        private static HallProp Feature(string name, int level, int x0, int x1, int y0, int y1, bool thins = false)
        {
            float west = x0 - 1 - AshenObservatoryLayout.Columns * .5f, east = x1 - AshenObservatoryLayout.Columns * .5f;
            float north = AshenObservatoryLayout.Rows - y0 + 1, south = AshenObservatoryLayout.Rows - y1;
            return new HallProp(name, (west + east) * .5f, (south + north) * .5f, level, east - west, north - south, false, thins);
        }

        // For each solid cell an object stands on, the level it stands on; -1 for every other cell. HallSurface draws floor
        // there and the object's picture stands on it.
        public static int[] CoveredLevels(OpenMap map, IReadOnlyList<HallProp> props)
        {
            var levels = new int[map.Columns * map.Rows];
            for (int r = 0; r < map.Rows; r++)
                for (int c = 0; c < map.Columns; c++)
                {
                    int i = r * map.Columns + c;
                    levels[i] = -1;
                    if (OpenMap.KindOf(map.Cell(c, r)) != OpenMapCell.Solid)
                        continue;
                    foreach (HallProp prop in props)
                        if (prop.Covers(map.CentreX(c), map.CentreY(r)))
                            levels[i] = prop.Level;
                }
            return levels;
        }
    }

    // How far the Choir's bell stands from rest, in frames: -2 and 2 its full swings west and east. It rocks through the
    // toll's warning, further and further, rings at a full swing and dies away.
    public static class BellSwing
    {
        public const int Full = 2;
        public const float SwingSeconds = .9f;
        // How long after a toll it has died away.
        public const float RestSeconds = 3.2f;
        private const double Damping = 1.25;

        // warning: how far through its warning the toll is, 0 to 1, or negative outside one; toToll: seconds to it;
        // sinceToll: seconds since the last one, infinity before the first.
        public static int FrameAt(float warning, float toToll, float sinceToll)
        {
            double reach;
            if (warning >= 0f)
                // Counted back from the toll, so it always meets it at the full swing.
                reach = (.6 + 1.9 * Math.Min(1f, warning)) * Math.Cos(Math.Max(0f, toToll) * 2.0 * Math.PI / SwingSeconds);
            else if (sinceToll < RestSeconds)
                reach = 2.5 * Math.Exp(-sinceToll / Damping) * Math.Cos(sinceToll * 2.0 * Math.PI / SwingSeconds);
            else
                return 0;
            return Math.Max(-Full, Math.Min(Full, (int)Math.Round(reach)));
        }
    }
}

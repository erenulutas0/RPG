using System.Collections.Generic;
using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // docs/66 step C1: the Choir of Gears as an open map (OpenMap's authored format, OpenMapLayout), pure. The owner's
    // approved drawing is docs/research/images/2026-12-06_carklar_korosu_plan.webp (left the hall from above, right the view
    // in play), drawn on the lead's template docs/research/images/2026-12-06_yeni_haritalar_sablon.png (its middle panel, 5
    // units a grid square), whose numbers this grid takes; the research is docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md
    // sections 3.1, 7 and 8. Nothing in the game reads it yet (M1 does, behind development/new-floor.txt).
    //
    // The hall. One level, no ramp, no lava, no lip: every walkable cell is floor at level 0, everything else solid. On
    // cell offsets (i, j) from the bell's cell, i east and j north (the bell's centre is that cell's centre, floor (0, 30.5)):
    // - the octagon: |i| <= 21, |j| <= 21, |i| + |j| <= 30 - 43 units across the flats (the template's 42), flats facing the
    //   four winds, the diagonal walls 17 units long against the flats' 19 (a regular octagon's 17.8);
    // - the bell's dais, solid (as the court's pit): the cells whose centre lies within 5.5 of the bell's (T marks it);
    // - eight pillars, 3 x 3 cells solid, centred at (12, 5) and its seven turns and mirrors - a 5-12-13 triangle, so all
    //   eight stand exactly 13 from the bell, at 22.6 degrees off each axis (44.8 and 45.2 apart); the drawing's "about
    //   2.6 square" is three cells on the one-unit grid;
    // - four chapels joined to the hall by wide openings: west and east 7 x 9 cells (i 23...29, j -4...4) behind a
    //   one-cell wall with a 5-cell door (j -2...2); north-west and north-east square rooms turned 45 degrees against the
    //   diagonal walls (i + j in -5...5 and j - i in 33...43 for the west one, 61 cells), behind a two-cell wall with a door
    //   five units wide (|i + j| <= 3);
    // - the Forge in the south-west: its furnace a 4 x 4 block in the corner (i -17...-14, j -16...-13, B marks it), the
    //   Forge's site in front of its inner corner (F);
    // - the gate in the north: an alcove 9 x 3 (i -4...4, j 22...24) with the gate in its back wall (G), the alcove its
    //   apron;
    // - the entry in the south: a passage 7 wide and 8 long (i -3...3, j -29...-22), E at its mouth on the hall;
    // - eight enemy openings, the drawing's barred arches: a one-cell notch in the wall at each end of the four diagonal
    //   walls (H1-H8, counter-clockwise from the south-west), each an edge mouth.
    // The map is 61 x 56 cells (3,416, under docs/65's 42 x 96 budget of 4,032; 1,721 walkable), wider than OpenMap's
    // former 42 columns (OpenMap.MaxColumns).
    //
    // The markers, in docs/66 M0's format for a floor's sites (OpenMapSites; docs/66 "C1 as built" lists them):
    // - E the entry, where the floor starts and its first hall is fought: the passage's mouth on the hall, so the first
    //   hall faces the hall as the court's does (the court's floor starts at its origin, in the court), the passage
    //   south of it the way in;
    // - D1-D4 the halls' districts, the four chapels in the round's order, clockwise round the bell from the west: D1
    //   west, D2 north-west, D3 north-east, D4 east (floor 1: halls 2 and 3 at D1 and D2, the Captain's post at D3, its
    //   copy at D4);
    // - F the Forge; G the gate, the boss's spot and the landing left from;
    // - Y1, Y2 the two altars (the court has two): Y1 south-east and Y2 north-west, the court's own pair turned to this
    //   hall, each in an open lane between pillars and out of every shadow;
    // - H1-H8 the enemy openings (edge mouths: OpenMap's horde ring);
    // - T (the format's tower base) the bell's dais, the hazard at the centre; B (the bellows) the Forge's furnace.
    // The room chest's ring (ChestRule.SpotFor: 1.8 units round the map's middle, floor (0, 28)) lies inside the bell's
    // dais: M1 adds a chest spot to the sites (docs/66 M0).
    public static class ChoirOfGearsLayout
    {
        public const string Key = "choir";
        public const string Name = "The Choir of Gears";
        // The bell's cell on the map (column, row): the map's middle column, 30 rows up from its south edge.
        public const int BellColumn = 30;
        public const int BellRow = 30;
        // The octagon in cell offsets: |i| <= HallReach, |j| <= HallReach, |i| + |j| <= HallDiagonal.
        public const int HallReach = 21;
        public const int HallDiagonal = 30;
        // The octagon the bell's wave fills (BellHall): its flats this far from the bell's centre, the cells' outer edges.
        public const float Apothem = HallReach + .5f;
        public const float DaisRadius = 5.5f;
        // The pillars' centres in cell offsets, counter-clockwise from east-north-east, and their side in cells.
        public const int PillarRing = 13;
        public const int PillarSide = 3;
        private static readonly int[] PillarI = { 12, 5, -5, -12, -12, -5, 5, 12 };
        private static readonly int[] PillarJ = { 5, 12, 12, 5, -5, -12, -12, -5 };
        public static int PillarCount => PillarI.Length;
        public static int PillarOffsetI(int pillar) => PillarI[pillar];
        public static int PillarOffsetJ(int pillar) => PillarJ[pillar];

        // The grid, owner's coordinates as the format has them: x 1...61 west to east, y 1...56 north to south (y = 26 - j).
        public static readonly OpenMapLayout Layout = new OpenMapLayout(Key, Name,
            new[]
            {
                "#############################################################", //  1
                "###########.##############....G....##############.###########", //  2
                "##########...#############.........#############...##########", //  3
                "#########.....############.........############.....#########", //  4
                "########.......#####H...................H#####.......########", //  5
                "#######.........####.....................####.........#######", //  6
                "######.....D.....##.......................##.....D.....######", //  7
                "#######.........##.........................##.........#######", //  8
                "########.............................................########", //  9
                "#########...........................................#########", // 10
                "##########.........................................##########", // 11
                "###########.#...................................#.###########", // 12
                "#############...........###.......###...........#############", // 13
                "############............###.......###............############", // 14
                "###########........Y....###.......###.............###########", // 15
                "#########H.........................................H#########", // 16
                "#########...........................................#########", // 17
                "#########...........................................#########", // 18
                "#########...........................................#########", // 19
                "#########........###.....................###........#########", // 20
                "#########........###........#####........###........#########", // 21
                "#.......#........###.......#######.......###........#.......#", // 22
                "#.......#.................#########.................#.......#", // 23
                "#........................###########........................#", // 24
                "#........................###########........................#", // 25
                "#...D....................###########....................D...#", // 26
                "#........................###########........................#", // 27
                "#........................###########........................#", // 28
                "#.......#.................#########.................#.......#", // 29
                "#.......#........###.......#######.......###........#.......#", // 30
                "#########........###........#####........###........#########", // 31
                "#########........###.....................###........#########", // 32
                "#########...........................................#########", // 33
                "#########...........................................#########", // 34
                "#########...........................................#########", // 35
                "#########H.........................................H#########", // 36
                "###########.............###.......###....Y........###########", // 37
                "############......F.....###.......###............############", // 38
                "#################.......###.......###...........#############", // 39
                "#################..............................##############", // 40
                "#################.............................###############", // 41
                "#################............................################", // 42
                "#################...........................#################", // 43
                "##################.........................##################", // 44
                "###################.......................###################", // 45
                "####################.....................####################", // 46
                "####################H...................H####################", // 47
                "###########################...E...###########################", // 48
                "###########################.......###########################", // 49
                "###########################.......###########################", // 50
                "###########################.......###########################", // 51
                "###########################.......###########################", // 52
                "###########################.......###########################", // 53
                "###########################.......###########################", // 54
                "###########################.......###########################", // 55
                "#############################################################", // 56
            },
            new[]
            {
                O("E", 31, 48), O("G", 31, 2), O("D1", 5, 26), O("D2", 12, 7), O("D3", 50, 7), O("D4", 57, 26),
                O("F", 19, 38), O("Y1", 42, 37), O("Y2", 20, 15), O("H1", 21, 47), O("H2", 41, 47), O("H3", 52, 36),
                O("H4", 52, 16), O("H5", 41, 5), O("H6", 21, 5), O("H7", 10, 16), O("H8", 10, 36),
                new OpenMapLayoutObject("T", 31, 26, -1), new OpenMapLayoutObject("B", 16, 40, -1),
            },
            null, null, null);

        // A run's map (each run builds its own: the map carries its hero's field).
        public static OpenMap Build() => Layout.Build();

        // The floor point at a cell offset's centre.
        public static float FloorX(OpenMap map, int i) => map.CentreX(BellColumn + i);
        public static float FloorY(OpenMap map, int j) => map.CentreY(BellRow + j);

        // The hall the bell rings in on this map: the bell's centre, the octagon, the eight pillars (BellRule).
        public static BellHall Hall(OpenMap map, float shadowHalfWidth = BellRule.ShadowHalfWidth)
        {
            var x = new List<float>(PillarI.Length);
            var y = new List<float>(PillarI.Length);
            for (int k = 0; k < PillarI.Length; k++)
            {
                x.Add(FloorX(map, PillarI[k]));
                y.Add(FloorY(map, PillarJ[k]));
            }
            return new BellHall(FloorX(map, 0), FloorY(map, 0), Apothem, x, y, shadowHalfWidth);
        }

        // A walkable object on the floor's one level.
        private static OpenMapLayoutObject O(string label, int x, int y) => new OpenMapLayoutObject(label, x, y, 0);
    }
}

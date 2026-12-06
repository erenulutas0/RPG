using Cryptforge.Art;

namespace Cryptforge.Tests
{
    // docs/66 step M0's test floor: a small enclosed hall on an open map's grid, about the court's area (40 x 40 cells of
    // one unit), whose markers place a whole floor's rooms - the format the new floors' maps (docs/66 C1, O1) author their
    // sites in (OpenMapSites; docs/66 "M0 as built"). Not a design: a walled hall, four 3 x 3 pillars, two edge mouths for
    // the horde, the chest's ring round the hall's middle left clear (ChestRule.SpotFor), and:
    //   E  (20; 37) the entry, south centre;
    //   D1 (4; 20) west, D2 (7; 6) north-west, D3 (34; 6) north-east, D4 (37; 20) east - the halls' round in that order;
    //   F  (6; 34) the Forge, south-west;
    //   G  (20; 2) the gate, in a recess of the north wall (its escort steps south where the recess is too narrow);
    //   Y1 (34; 34) and Y2 (20; 14) two altars.
    // Owner coordinates as OpenMapLayout's: x 1..40 west to east, y 1..40 north to south, row 1 the north.
    internal static class FloorSitesTestLayout
    {
        public static readonly OpenMapLayout Hall = new OpenMapLayout("M0", "Site Test Hall",
            new[]
            {
                "########################################",
                "#################..G...#################",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#.....D..........................D.....#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#.........###..............###.........#",
                "#.........###..............###.........#",
                "#.........###..............###.........#",
                "#..................Y...................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#..D................................D..#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#.........###..............###.........#",
                "#.........###..............###.........#",
                "H.........###..............###.........H",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#....F...........................Y.....#",
                "#......................................#",
                "#......................................#",
                "#..................E...................#",
                "#......................................#",
                "#......................................#",
                "########################################",
            },
            new[]
            {
                new OpenMapLayoutObject("E", 20, 37, 0),
                new OpenMapLayoutObject("G", 20, 2, 0),
                new OpenMapLayoutObject("F", 6, 34, 0),
                new OpenMapLayoutObject("D1", 4, 20, 0),
                new OpenMapLayoutObject("D2", 7, 6, 0),
                new OpenMapLayoutObject("D3", 34, 6, 0),
                new OpenMapLayoutObject("D4", 37, 20, 0),
                new OpenMapLayoutObject("Y1", 34, 34, 0),
                new OpenMapLayoutObject("Y2", 20, 14, 0),
                new OpenMapLayoutObject("H1", 1, 30, 0),
                new OpenMapLayoutObject("H2", 40, 30, 0),
            },
            null, null, null);
    }
}

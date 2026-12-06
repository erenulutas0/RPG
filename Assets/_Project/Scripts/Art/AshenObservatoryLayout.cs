namespace Cryptforge.Art
{
    // A named piece of solid dress on the Observatory (the dome, the Forge's hearth, a telescope, an armillary, a stair's
    // post): the outer bounds of its # cells in the owner's coordinates (x 1..42 west to east, y 1..48 north to south, as
    // OpenMapLayoutRamp's), for the greybox and the art to dress; the map itself knows only solid cells.
    public readonly struct ObservatoryFeature
    {
        public readonly string Name;
        public readonly int X0;
        public readonly int X1;
        public readonly int Y0;
        public readonly int Y1;

        public ObservatoryFeature(string name, int x0, int x1, int y0, int y1)
        {
            Name = name;
            X0 = x0;
            X1 = x1;
            Y0 = y0;
            Y1 = y1;
        }

        public bool Holds(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    }

    // docs/66 step O1: the Ashen Observatory as a pure open map (docs/65 4.1's authored format, OpenMapLayout), from the
    // owner's approved drawing (docs/research/images/2026-12-06_kul_gozlemevi_plan.webp) on the lead's template
    // (..._yeni_haritalar_sablon.png, its right panel). Nothing in the game reads it: it is not one of OpenMapLayouts.All,
    // so no seed draws it, and no scene builds it until M1. Its floor rule is AshTideRule (Scripts/Combat).
    //
    // The hall. One rectangle 42 wide (x -21..21) and 40 deep (floor y 8..48), the map's edges its walls, and an entry
    // passage 6 wide and 8 long below its south wall (y 0..8, x -3..3). docs/66 asks about 44 wide: OpenMap's cap is 42
    // columns (docs/65 2.2), so the hall is 42 - one unit less each side - and no shared code changed; the template's
    // z is floor y - 28. Three full-width terraces rise north, each a level (OpenMap.LevelLift) above the one below:
    //   the ash basin, level 0, 11 deep (y 8..19);
    //   the middle terrace, level 1, 17 deep (y 19..36);
    //   the north terrace, level 2, 12 deep (y 36..48).
    // A terrace meets the next along a straight retaining wall - a ledge, a wall to every walker, its high side up the
    // screen, so it hides nothing (docs/65 2.2's height rule) - opened by three stairways, west, centre and east (x -17..-11,
    // -3..3, 11..17): ramps 6 wide and 3 deep rising straight north, cut into the terrace above with a solid post each side
    // (the drawing's posts and balustrades). Cut into the upper terrace, not built out into the lower, the stairs leave the
    // basin a plain rectangle: no bay between two stairs where the last minute's tide could trap a hero
    // (AshenObservatoryValidator's dead-end rule). No lip: there is no jump on this floor.
    //
    // The dress, solid (Features): the dome in the north centre against the north wall (12 wide, 6 deep with its porch),
    // its door on the porch's south face; the Forge's hearth against the west wall of the middle terrace; two armillaries
    // on the middle terrace (the template's two brass pieces there); two telescopes in the north terrace's corners (the
    // drawing's). None stands within 3 units of a stairway's top or foot.
    //
    // The sites, in the existing markers (docs/66 M0 defines how a floor authors its sites; the lead maps these):
    //   E  the entry, in the passage (Entry 1);
    //   S  the gate, before the dome's door (Stair 1) - the open map's stair is its way to the boss;
    //   A1 the Forge, before its hearth on the middle terrace's west side (Anvil 1);
    //   W1-W4 the hall districts: W1 and W2 on the middle terrace (west, east), W3 and W4 on the north terrace either side
    //      of the dome (HallWave 1-4);
    //   C1, C2 the two altars, on the drawing's two brass floor discs on the north terrace (Chest 1-2); docs/research's
    //      section 8 left the altars to the greybox, so this placement is a proposal;
    //   H1-H4 the enemy openings in the side walls (Mouth 1-4): two a side on the middle and north terraces, none in the
    //      basin, as the template's arrows - the horde never walks in from under the ash.
    // Every hall, the Forge and the gate stand out of the tide's farthest reach, the last minute's band at its sweep's top
    // included (the validator's rule T1).
    public static class AshenObservatoryLayout
    {
        public const string Key = "O";
        public const string Name = "Ashen Observatory";

        // The grid: 42 x 48 cells, the hall's rows 8-47, the passage's 0-7.
        public const int Columns = 42;
        public const int Rows = 48;
        public const int EntryRows = 8;
        // Floor y of the hall's south wall (the basin's south edge), the two breaks and the north wall.
        public const float BasinSouthY = 8f;
        public const float FirstBreakY = 19f;
        public const float SecondBreakY = 36f;
        public const float NorthY = 48f;
        // The stairways: 6 wide (docs/66: about 5-6), 3 deep, at these west edges (floor x), at both breaks.
        public const int StairWidth = 6;
        public const int StairDepth = 3;
        public static readonly float[] StairWestX = { -17f, -3f, 11f };

        // The site markers (see above): kind and ordinal on a built map.
        public const OpenMapSiteKind EntryKind = OpenMapSiteKind.Entry;
        public const OpenMapSiteKind GateKind = OpenMapSiteKind.Stair;
        public const OpenMapSiteKind ForgeKind = OpenMapSiteKind.Anvil;
        public const OpenMapSiteKind HallKind = OpenMapSiteKind.HallWave;
        public const OpenMapSiteKind AltarKind = OpenMapSiteKind.Chest;
        public const OpenMapSiteKind MouthKind = OpenMapSiteKind.Mouth;
        public const int HallCount = 4;
        public const int AltarCount = 2;
        public const int MouthCount = 4;

        public static int Entry(OpenMap map) => map.SiteIndex(EntryKind, 1);
        public static int Gate(OpenMap map) => map.SiteIndex(GateKind, 1);
        public static int Forge(OpenMap map) => map.SiteIndex(ForgeKind, 1);
        // k from 1.
        public static int Hall(OpenMap map, int k) => map.SiteIndex(HallKind, k);
        public static int Altar(OpenMap map, int k) => map.SiteIndex(AltarKind, k);
        public static int Mouth(OpenMap map, int k) => map.SiteIndex(MouthKind, k);

        // A site's name as docs/66 and the drawing call it.
        public static string NameOf(OpenMapSite site)
        {
            switch (site.Kind)
            {
                case EntryKind: return "Entry";
                case GateKind: return "Gate";
                case ForgeKind: return "Forge";
                case HallKind: return "Hall " + site.Ordinal;
                case AltarKind: return "Altar " + site.Ordinal;
                case MouthKind: return "H" + site.Ordinal;
                default: return site.ToString();
            }
        }

        // The layout: 48 rows of 42, row 1 north (the owner's y = 1 is floor y 47..48); . 1 2 the levels, R a stairway, #
        // solid, and the site markers above.
        public static readonly OpenMapLayout Layout = new OpenMapLayout(Key, Name,
            new[]
            {
                "222222222222222############222222222222222",
                "222222222222222############222222222222222",
                "22##22222222222############22222222222##22",
                "22##22222222222############22222222222##22",
                "2222222222222222##########2222222222222222",
                "H22222C22222222222######22222222222C222222",
                "22222222222W22222222S222222222W22222222222",
                "22222222222222222222222222222222222222222H",
                "222222222222222222222222222222222222222222",
                "222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222",
                "222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222",
                "222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222",
                "111111111111111111111111111111111111111111",
                "H11111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "11111111111W111111111111111111111111111111",
                "####11111111111111111111111111111##1111111",
                "####11111111111111111111111111111##1111111",
                "####11111111111111111111111111111111111111",
                "####1A111111##1111111111111111111111111111",
                "####11111111##1111111111111111W11111111111",
                "####1111111111111111111111111111111111111H",
                "111111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111",
                "111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111",
                "111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "..........................................",
                "##################......##################",
                "##################......##################",
                "##################......##################",
                "##################......##################",
                "##################..E...##################",
                "##################......##################",
                "##################......##################",
                "##################......##################",
            },
            new[]
            {
                O("E", 21, 45, 0), O("S", 21, 7, 2), O("A1", 6, 20, 1),
                O("W1", 12, 16, 1), O("W2", 31, 21, 1), O("W3", 12, 7, 2), O("W4", 31, 7, 2),
                O("C1", 7, 6, 2), O("C2", 36, 6, 2),
                O("H1", 1, 14, 1), O("H2", 1, 6, 2), O("H3", 42, 22, 1), O("H4", 42, 8, 2),
            },
            new[]
            {
                // The first break, basin to middle terrace; the second, middle to north: west, centre, east.
                new OpenMapLayoutRamp("R1", 5, 10, 27, 29, 0, 1),
                new OpenMapLayoutRamp("R2", 19, 24, 27, 29, 0, 1),
                new OpenMapLayoutRamp("R3", 33, 38, 27, 29, 0, 1),
                new OpenMapLayoutRamp("R4", 5, 10, 10, 12, 1, 2),
                new OpenMapLayoutRamp("R5", 19, 24, 10, 12, 1, 2),
                new OpenMapLayoutRamp("R6", 33, 38, 10, 12, 1, 2),
            },
            new OpenMapLayoutLip[0],
            new OpenMapLayoutPad[0]);

        // The solid dress by name (owner coordinates), every # of the hall but the passage's sides.
        public static readonly ObservatoryFeature[] Features =
        {
            new ObservatoryFeature("dome", 16, 27, 1, 4),
            new ObservatoryFeature("dome", 17, 26, 5, 5),
            new ObservatoryFeature("dome porch", 19, 24, 6, 6),
            new ObservatoryFeature("forge hearth", 1, 4, 17, 22),
            new ObservatoryFeature("armillary west", 13, 14, 20, 21),
            new ObservatoryFeature("armillary east", 34, 35, 17, 18),
            new ObservatoryFeature("telescope north-west", 3, 4, 3, 4),
            new ObservatoryFeature("telescope north-east", 39, 40, 3, 4),
            new ObservatoryFeature("stair post", 4, 4, 27, 29),
            new ObservatoryFeature("stair post", 11, 11, 27, 29),
            new ObservatoryFeature("stair post", 18, 18, 27, 29),
            new ObservatoryFeature("stair post", 25, 25, 27, 29),
            new ObservatoryFeature("stair post", 32, 32, 27, 29),
            new ObservatoryFeature("stair post", 39, 39, 27, 29),
            new ObservatoryFeature("stair post", 4, 4, 10, 12),
            new ObservatoryFeature("stair post", 11, 11, 10, 12),
            new ObservatoryFeature("stair post", 18, 18, 10, 12),
            new ObservatoryFeature("stair post", 25, 25, 10, 12),
            new ObservatoryFeature("stair post", 32, 32, 10, 12),
            new ObservatoryFeature("stair post", 39, 39, 10, 12),
        };

        // The feature a # cell of the hall belongs to (owner coordinates), null for none (the passage's sides).
        public static string FeatureAt(int x, int y)
        {
            foreach (ObservatoryFeature feature in Features)
                if (feature.Holds(x, y))
                    return feature.Name;
            return null;
        }

        private static OpenMapLayoutObject O(string label, int x, int y, int level) => new OpenMapLayoutObject(label, x, y, level);
    }
}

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
    // The hall. One rectangle 42 wide (x -21..21) and 40 deep (floor y 8..48), with an entry passage 6 wide and 8 long
    // below its south wall (y 0..8, x -3..3) and 8 rows of solid north of its north wall (y 48..56: the wall, and the
    // dome's body standing mostly behind it, as the drawing has it). The grid is so 42 x 56 and the hall's centre is the
    // map's middle row (y 28, the template's origin: the template's z is floor y - 28), where a room's chest stands
    // (ChestRule.SpotFor, 1.8 round (0, OriginY + Rows / 2)) - on the middle terrace, 3.2 north of the last minute's band.
    // docs/66 asks about 44 wide: OpenMap's cap is 42 columns (docs/65 2.2), so the hall is one unit less each side.
    // Three full-width terraces rise north, each a level (OpenMap.LevelLift) above the one below:
    //   the ash basin, level 0, 11 deep (y 8..19);
    //   the middle terrace, level 1, 17 deep (y 19..36);
    //   the north terrace, level 2, 12 deep (y 36..48).
    // A terrace meets the next along a straight retaining wall - a ledge, a wall to every walker, its high side up the
    // screen, so it hides nothing (docs/65 2.2's height rule) - opened by three stairways, west, centre and east (x -17..-11,
    // -3..3, 11..17): ramps 6 wide and 3 deep rising straight north, cut into the terrace above with a solid post each side
    // (the drawing's posts and balustrades). Cut into the upper terrace, not built out into the lower, the stairs leave the
    // basin a plain rectangle: no bay beside a stairway where the last minute's tide could trap a hero
    // (AshenObservatoryValidator's dead-end rule). No lip: there is no jump on this floor.
    //
    // The dress, solid (Features): the dome in the north centre against the north wall (12 wide, 6 deep with its porch),
    // its door on the porch's south face; the Forge's hearth against the west wall of the middle terrace; two armillaries
    // on the middle terrace (the template's two brass pieces there); two telescopes in the north terrace's corners (the
    // drawing's). None stands within 3 units of a stairway's top or foot, nor at the ash's farthest line.
    //
    // The sites, in docs/66 M0's markers (OpenMapSites reads them), in the floor's route as it climbs:
    //   E  the entry and the first hall, on the basin's dry strip at the centre stairway's foot (y 18.3): out of every
    //      tide but the last minute's, so the first hall is never fought under the ash whatever its length;
    //   D1, D2 the halls 2 and 3, on the middle terrace east and west; D3, D4 the Captain's post and its copy, on the north
    //      terrace west and east of the dome;
    //   F  the Forge, before its hearth on the middle terrace's west side, beside D2 and the west stairway up to D3;
    //   G  the gate, before the dome's door: the boss's spot and the landing after its fall, the north terrace's floor
    //      round it and south of it the escort's apron;
    //   Y1, Y2 the two altars, on the drawing's two brass floor discs on the north terrace (the research's section 8 left
    //      the altars to the greybox, so this placement is a proposal);
    //   H1-H4 the enemy openings in the side walls (Mouth 1-4): two a side on the middle and north terraces, none in the
    //      basin, as the template's arrows - the horde never walks in from under the ash.
    // Every hall, the Forge and the gate stand out of the tide's farthest reach, the last minute's band at its sweep's top
    // included (the validator's rule T1).
    public static class AshenObservatoryLayout
    {
        public const string Key = "O";
        public const string Name = "Ashen Observatory";

        // The grid: 42 x 56 cells, the passage's rows 0-7, the hall's 8-47, the north wall's 48-55.
        public const int Columns = 42;
        public const int Rows = 56;
        public const int EntryRows = 8;
        public const int NorthRows = 8;
        // Floor y of the hall's south wall (the basin's south edge), the two breaks, the north wall and the hall's centre.
        public const float BasinSouthY = 8f;
        public const float FirstBreakY = 19f;
        public const float SecondBreakY = 36f;
        public const float NorthY = 48f;
        public const float CentreY = 28f;
        // The stairways: 6 wide (docs/66: about 5-6), 3 deep, at these west edges (floor x), at both breaks.
        public const int StairWidth = 6;
        public const int StairDepth = 3;
        public static readonly float[] StairWestX = { -17f, -3f, 11f };

        // The site markers (see above): kind and ordinal on a built map.
        public const OpenMapSiteKind EntryKind = OpenMapSiteKind.Entry;
        public const OpenMapSiteKind GateKind = OpenMapSiteKind.Gate;
        public const OpenMapSiteKind ForgeKind = OpenMapSiteKind.Forge;
        public const OpenMapSiteKind HallKind = OpenMapSiteKind.HallDistrict;
        public const OpenMapSiteKind AltarKind = OpenMapSiteKind.Altar;
        public const OpenMapSiteKind MouthKind = OpenMapSiteKind.Mouth;
        public const int HallCount = 4;
        public const int AltarCount = 2;
        public const int MouthCount = 4;

        public static int Entry(OpenMap map) => map.SiteIndex(EntryKind, 1);
        public static int Gate(OpenMap map) => map.SiteIndex(GateKind, 1);
        public static int Forge(OpenMap map) => map.SiteIndex(ForgeKind, 1);
        // k from 1: Hall(map, k) is Dk, Altar(map, k) is Yk.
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
                case HallKind: return "Hall D" + site.Ordinal;
                case AltarKind: return "Altar Y" + site.Ordinal;
                case MouthKind: return "H" + site.Ordinal;
                default: return site.ToString();
            }
        }

        // The layout: 56 rows of 42, row 1 north (the owner's y = 1 is floor y 55..56); . 1 2 the levels, R a stairway, #
        // solid, and the site markers above.
        public static readonly OpenMapLayout Layout = new OpenMapLayout(Key, Name,
            new[]
            {
                "##########################################",
                "##########################################",
                "##########################################",
                "##########################################",
                "##########################################",
                "##########################################",
                "##########################################",
                "##########################################",
                "222222222222222############222222222222222",
                "222222222222222############222222222222222",
                "22##22222222222############22222222222##22",
                "22##22222222222############22222222222##22",
                "2222222222222222##########2222222222222222",
                "H22222Y22222222222######22222222222Y222222",
                "22222222222D22222222G222222222D22222222222",
                "22222222222222222222222222222222222222222H",
                "222222222222222222222222222222222222222222",
                "222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222",
                "222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222",
                "222#RRRRRR#222222#RRRRRR#222222#RRRRRR#222",
                "111111111111111111111111111111111111111111",
                "H11111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "11111111111D111111111111111111111111111111",
                "####11111111111111111111111111111##1111111",
                "####11111111111111111111111111111##1111111",
                "####11111111111111111111111111111111111111",
                "####1F111111##1111111111111111111111111111",
                "####11111111##1111111111111111D11111111111",
                "####1111111111111111111111111111111111111H",
                "111111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "111111111111111111111111111111111111111111",
                "111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111",
                "111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111",
                "111#RRRRRR#111111#RRRRRR#111111#RRRRRR#111",
                "....................E.....................",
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
                "##################......##################",
                "##################......##################",
                "##################......##################",
                "##################......##################",
            },
            new[]
            {
                O("E", 21, 38, 0),
                O("D1", 31, 29, 1), O("D2", 12, 24, 1), O("D3", 12, 15, 2), O("D4", 31, 15, 2),
                O("F", 6, 28, 1), O("G", 21, 15, 2), O("Y1", 7, 14, 2), O("Y2", 36, 14, 2),
                O("H1", 1, 22, 1), O("H2", 1, 14, 2), O("H3", 42, 30, 1), O("H4", 42, 16, 2),
            },
            new[]
            {
                // The first break, basin to middle terrace; the second, middle to north: west, centre, east.
                new OpenMapLayoutRamp("R1", 5, 10, 35, 37, 0, 1),
                new OpenMapLayoutRamp("R2", 19, 24, 35, 37, 0, 1),
                new OpenMapLayoutRamp("R3", 33, 38, 35, 37, 0, 1),
                new OpenMapLayoutRamp("R4", 5, 10, 18, 20, 1, 2),
                new OpenMapLayoutRamp("R5", 19, 24, 18, 20, 1, 2),
                new OpenMapLayoutRamp("R6", 33, 38, 18, 20, 1, 2),
            },
            new OpenMapLayoutLip[0],
            new OpenMapLayoutPad[0]);

        // The solid dress by name (owner coordinates), every # of the hall and the north wall but the passage's sides.
        public static readonly ObservatoryFeature[] Features =
        {
            new ObservatoryFeature("dome", 16, 27, 9, 12),
            new ObservatoryFeature("dome", 17, 26, 13, 13),
            new ObservatoryFeature("dome porch", 19, 24, 14, 14),
            new ObservatoryFeature("north wall", 1, 42, 1, 8),
            new ObservatoryFeature("forge hearth", 1, 4, 25, 30),
            new ObservatoryFeature("armillary west", 13, 14, 28, 29),
            new ObservatoryFeature("armillary east", 34, 35, 25, 26),
            new ObservatoryFeature("telescope north-west", 3, 4, 11, 12),
            new ObservatoryFeature("telescope north-east", 39, 40, 11, 12),
            new ObservatoryFeature("stair post", 4, 4, 35, 37),
            new ObservatoryFeature("stair post", 11, 11, 35, 37),
            new ObservatoryFeature("stair post", 18, 18, 35, 37),
            new ObservatoryFeature("stair post", 25, 25, 35, 37),
            new ObservatoryFeature("stair post", 32, 32, 35, 37),
            new ObservatoryFeature("stair post", 39, 39, 35, 37),
            new ObservatoryFeature("stair post", 4, 4, 18, 20),
            new ObservatoryFeature("stair post", 11, 11, 18, 20),
            new ObservatoryFeature("stair post", 18, 18, 18, 20),
            new ObservatoryFeature("stair post", 25, 25, 18, 20),
            new ObservatoryFeature("stair post", 32, 32, 18, 20),
            new ObservatoryFeature("stair post", 39, 39, 18, 20),
        };

        // The feature a # cell north of the passage belongs to (owner coordinates), null for none (the passage's sides).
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

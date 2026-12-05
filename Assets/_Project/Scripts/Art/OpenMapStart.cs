using System;

namespace Cryptforge.Art
{
    // docs/65 step B4a: which open map a development run plays and where its hero starts. development/open-map.txt
    // (DevelopmentStart.OpenMapSwitch) names the layout: "A", "B" or "C" - one letter, either case, the line trimmed - picks
    // the owner's layout of that key (OpenMapLayouts); any other text means A, the first playtest's ("İlk oynanış testi
    // için A", the owner's level design). No file, or an empty one, is no open map. Pure, so the scene and the tests read
    // one rule; each run builds its own map (OpenMap keeps its hero's field, one run's).
    public static class OpenMapStart
    {
        // The layout any other text names: A, Crane Way.
        public const string DefaultKey = "A";

        // The layout key a switch's first line names, or null for no line (no file, or nothing in it).
        public static string KeyFromSwitch(string line)
        {
            if (line == null)
                return null;
            string text = line.Trim();
            if (text.Length == 1)
            {
                char key = char.ToUpperInvariant(text[0]);
                if (key == 'A' || key == 'B' || key == 'C')
                    return key.ToString();
            }
            return DefaultKey;
        }

        // The owner's layout of a key; A's for a key no layout has.
        public static OpenMapLayout Layout(string key) =>
            (key != null ? OpenMapLayouts.ByKey(key) : null) ?? OpenMapLayouts.ByKey(DefaultKey);

        // A run's own map, built fresh from its layout.
        public static OpenMap Build(string key) => Layout(key).Build();

        // Where the hero starts: the stand of the layout's entry (the owner's E, (18; 81) on all three: floor (-0.5, 3.5)).
        public static void Entry(OpenMap map, out float x, out float y)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            int entry = map.SiteIndex(OpenMapSiteKind.Entry, 1);
            if (entry < 0)
                throw new InvalidOperationException(map.Name + " has no entry.");
            OpenMapSite site = map.Sites[entry];
            if (float.IsNaN(site.X) || float.IsNaN(site.Y))
                throw new InvalidOperationException(map.Name + "'s entry has no stand.");
            x = site.X;
            y = site.Y;
        }
    }
}

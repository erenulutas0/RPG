using System.Collections.Generic;

namespace Cryptforge.UI
{
    // The licences the settings page scrolls (Resources/Localisation/Licences.txt): blocks of "== name" and the text under it.
    // The texts are their owners' and are shown as written, in both languages; lines that begin with "# " before the first
    // block are the file's own notes. Pure.
    public static class CreditsText
    {
        public const string Resource = "Localisation/Licences";
        private const string Heading = "== ";

        public static List<KeyValuePair<string, string>> Blocks(string file)
        {
            var blocks = new List<KeyValuePair<string, string>>();
            string name = null;
            var lines = new List<string>();
            foreach (string line in (file ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
            {
                if (line.StartsWith(Heading, System.StringComparison.Ordinal))
                {
                    Close();
                    name = line.Substring(Heading.Length).Trim();
                }
                else if (name != null)
                {
                    lines.Add(line);
                }
            }
            Close();
            return blocks;

            void Close()
            {
                if (name != null)
                    blocks.Add(new KeyValuePair<string, string>(name, string.Join("\n", lines).Trim()));
                lines.Clear();
            }
        }
    }
}

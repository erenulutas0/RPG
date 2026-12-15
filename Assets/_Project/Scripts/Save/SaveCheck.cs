using System;
using System.Globalization;
using System.Text;

namespace Cryptforge.Save
{
    // docs/73 task 33: a small save file's own check. Seal appends ,"check":"<16 hex>" as the JSON object's last field, the
    // FNV-1a 64 of the text before it (with its closing brace); Holds tells a copy that carries a check that does not match
    // - one byte changed on the disk - so its store skips it and reads the backup, instead of reading a changed key as a
    // missing field or a changed digit as a number never written. A text with no check (an older build's) holds, as it
    // always did; an older build reads a sealed file as before, the key unknown to it and skipped.
    public static class SaveCheck
    {
        private const string Key = ",\"check\":\"";
        private const int Digits = 16;

        public static string Seal(string json)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));
            string body = json.TrimEnd();
            if (body.Length < 2 || body[body.Length - 1] != '}')
                throw new ArgumentException("A save is one JSON object.", nameof(json));
            return body.Substring(0, body.Length - 1) + Key + Hash(body) + "\"}";
        }

        // False only for a text that carries a check that does not match its body.
        public static bool Holds(string text)
        {
            if (text == null)
                return false;
            string t = text.TrimEnd();
            int at = t.LastIndexOf(Key, StringComparison.Ordinal);
            if (at < 0)
                return true;
            int digits = at + Key.Length;
            if (t.Length != digits + Digits + 2 || t[t.Length - 2] != '"' || t[t.Length - 1] != '}')
                return false;
            string body = t.Substring(0, at) + "}";
            return string.Equals(t.Substring(digits, Digits), Hash(body), StringComparison.Ordinal);
        }

        private static string Hash(string body)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(body))
            {
                hash ^= b;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }
    }
}

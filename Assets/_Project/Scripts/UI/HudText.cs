using System;

namespace Cryptforge.UI
{
    // The HUD's whole-number lines, made as string.Format makes them with one allocation, the line itself: string.Format
    // boxes every number and makes a string of each before it makes the line, seven allocations for the experience line,
    // which is made again for every experience drop picked up. Only a format of plain text and plain placeholders ("{0}",
    // "{1}", "{2}") over numbers from zero up is made here, as the gold and experience lines are; anything else - any
    // other placeholder (an alignment, a format string, a leading zero), an escaped or a stray brace, a placeholder past
    // the arguments, a negative number, no format at all - is handed to string.Format, so the text, or the exception, is
    // always string.Format's (HudTextTests). The hero's health line, a name and two amounts shown whole, is made the same
    // way. The main thread's alone: one buffer serves every call.
    internal static class HudText
    {
        // Small counts - a cooldown's seconds - each made once, so a countdown makes no string as it ticks.
        private const int CachedCounts = 100;
        private static readonly string[] Counts = new string[CachedCounts];
        private static char[] _buffer = new char[64];

        internal static string Format(string format, int arg0, int arg1) =>
            TryFormat(format, 2, arg0, arg1, 0, out string text) ? text : string.Format(format, arg0, arg1);

        internal static string Format(string format, int arg0, int arg1, int arg2) =>
            TryFormat(format, 3, arg0, arg1, arg2, out string text) ? text : string.Format(format, arg0, arg1, arg2);

        // A line of a name and two amounts shown whole - the hero's health line, "{0}  |  {1:0} / {2:0} HP", made again
        // for every blow the hero takes - as string.Format(provider, format, name, first, second) makes it, with the line
        // as its one allocation. Only plain text, "{0}" for the name and "{1:0}" or "{2:0}" for an amount are made here,
        // and only for amounts from zero up to a million (TryWhole), whose whole numbers every culture writes as their
        // digits alone; anything else - any other placeholder, an escaped or a stray brace, a negative amount, negative
        // zero, NaN, an infinity, a million or more, no format at all - is handed to string.Format, so the text, or the
        // exception, is always string.Format's (HudTextTests).
        internal static string Format(IFormatProvider provider, string format, string arg0, float arg1, float arg2) =>
            TryWhole(arg1, out int first) && TryWhole(arg2, out int second) &&
            TryFormatNamed(format, arg0, first, second, out string text)
                ? text
                : string.Format(provider, format, arg0, arg1, arg2);

        // A float as the custom format "0" writes it, from zero up to a million: string.Format first takes a float to seven
        // significant digits, then rounds those half up to a whole number, so 2.4999998 shows 3 where rounding the float
        // itself gives 2. Below a million a float's eighth significant digit is never an exact tie, so its seven digits
        // are the float correctly rounded - the same on every runtime - and the float times ten to the digits kept after
        // the point is exact in a double. False, with nothing made, for a negative amount, negative zero (a runtime may
        // write "-0"), NaN, an infinity and a million or more.
        internal static bool TryWhole(float value, out int whole)
        {
            whole = 0;
            if (!(value >= 0f) || value >= 1e6f)
                return false;
            if (value == 0f)
                return !float.IsNegativeInfinity(1f / value);
            double exact = value;
            // Below a tenth, seven significant digits never reach five tenths.
            if (exact < .1)
                return true;
            int before = exact >= 100000 ? 6 : exact >= 10000 ? 5 : exact >= 1000 ? 4 : exact >= 100 ? 3 : exact >= 10 ? 2
                : exact >= 1 ? 1 : 0;
            long scale = TenTo[7 - before];
            long digits = (long)Math.Floor(exact * scale + .5);
            whole = (int)((digits + scale / 2) / scale);
            return true;
        }

        private static readonly long[] TenTo = { 1, 10, 100, 1000, 10000, 100000, 1000000, 10000000 };

        // "{0}" the name, "{1:0}" the first amount, "{2:0}" the second, and plain text between.
        private static bool TryFormatNamed(string format, string name, int first, int second, out string text)
        {
            text = null;
            if (format == null)
                return false;
            int length = 0;
            for (int i = 0; i < format.Length; i++)
            {
                char c = format[i];
                // A closing brace outside a placeholder is an escape ("}}") or an error: string.Format's either way.
                if (c == '}')
                    return false;
                if (c != '{')
                {
                    Put(ref length, c);
                    continue;
                }
                if (i + 2 < format.Length && format[i + 1] == '0' && format[i + 2] == '}')
                {
                    if (name != null)
                        for (int n = 0; n < name.Length; n++)
                            Put(ref length, name[n]);
                    i += 2;
                    continue;
                }
                if (i + 4 < format.Length && (format[i + 1] == '1' || format[i + 1] == '2') && format[i + 2] == ':' &&
                    format[i + 3] == '0' && format[i + 4] == '}')
                {
                    PutNumber(ref length, format[i + 1] == '1' ? first : second);
                    i += 4;
                    continue;
                }
                return false;
            }
            text = new string(_buffer, 0, length);
            return true;
        }

        // value.ToString(): from zero to 99 the same string every time.
        internal static string Count(int value)
        {
            if (value < 0 || value >= CachedCounts)
                return value.ToString();
            return Counts[value] ??= value.ToString();
        }

        private static bool TryFormat(string format, int count, int arg0, int arg1, int arg2, out string text)
        {
            text = null;
            if (format == null || arg0 < 0 || arg1 < 0 || arg2 < 0)
                return false;
            int length = 0;
            for (int i = 0; i < format.Length; i++)
            {
                char c = format[i];
                // A closing brace outside a placeholder is an escape ("}}") or an error: string.Format's either way.
                if (c == '}')
                    return false;
                if (c != '{')
                {
                    Put(ref length, c);
                    continue;
                }
                // "{", one digit naming an argument, "}": anything else in a placeholder - more digits, a leading zero,
                // spaces, an alignment, a format string - is string.Format's.
                if (i + 2 >= format.Length || format[i + 2] != '}')
                    return false;
                int index = format[i + 1] - '0';
                if (index < 0 || index >= count)
                    return false;
                PutNumber(ref length, index == 0 ? arg0 : index == 1 ? arg1 : arg2);
                i += 2;
            }
            text = new string(_buffer, 0, length);
            return true;
        }

        private static void Put(ref int length, char c)
        {
            if (length == _buffer.Length)
                Array.Resize(ref _buffer, _buffer.Length * 2);
            _buffer[length++] = c;
        }

        // A number from zero up as int.ToString() writes it in every culture: its digits alone.
        private static void PutNumber(ref int length, int value)
        {
            int digits = 1;
            for (int rest = value / 10; rest > 0; rest /= 10)
                digits++;
            if (length + digits > _buffer.Length)
                Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, length + digits));
            for (int at = length + digits - 1; at >= length; at--)
            {
                _buffer[at] = (char)('0' + value % 10);
                value /= 10;
            }
            length += digits;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Cryptforge.Tests
{
    // docs/75 section 10: two object graphs walked side by side, every instance field compared - numbers to their bits,
    // collections in their enumeration order (a dictionary's or a set's entries, a list's items up to its count), shared
    // definitions by reference - and the paths that differ listed. The explicit restore's diagnostic: a climb cut at a gate
    // against a fresh run built at that floor and restored, so a field the restore misses shows by name.
    internal static class GraphDiff
    {
        public static List<string> Compare(object a, object b, int limit = 200, Func<string, bool> skip = null)
        {
            var found = new List<string>();
            var seen = new HashSet<(object, object)>(PairIdentity.Instance);
            Walk(a, b, "", found, seen, limit, skip, 0);
            return found;
        }

        private static void Walk(object a, object b, string path, List<string> found, HashSet<(object, object)> seen, int limit,
            Func<string, bool> skip, int depth)
        {
            if (found.Count >= limit || (skip != null && skip(path)))
                return;
            if (a == null || b == null)
            {
                if (a != null || b != null)
                    found.Add($"{path}: {Show(a)} | {Show(b)}");
                return;
            }
            Type type = a.GetType();
            if (type != b.GetType())
            {
                found.Add($"{path}: type {type.Name} | {b.GetType().Name}");
                return;
            }
            if (type.IsPrimitive || type.IsEnum || a is string || a is decimal)
            {
                if (!Same(a, b))
                    found.Add($"{path}: {Show(a)} | {Show(b)}");
                return;
            }
            if (ReferenceEquals(a, b) || a is MemberInfo || a is Type)
                return;
            if (!type.IsValueType && !seen.Add((a, b)))
                return;
            if (depth > 60)
                return;
            if (a is Delegate da)
            {
                Delegate[] ca = da.GetInvocationList(), cb = ((Delegate)b).GetInvocationList();
                if (ca.Length != cb.Length)
                {
                    found.Add($"{path}: {ca.Length} calls | {cb.Length}");
                    return;
                }
                for (int i = 0; i < ca.Length; i++)
                {
                    if (ca[i].Method != cb[i].Method)
                        found.Add($"{path}[{i}]: {ca[i].Method.Name} | {cb[i].Method.Name}");
                    else
                        Walk(ca[i].Target, cb[i].Target, $"{path}[{i}].target", found, seen, limit, skip, depth + 1);
                }
                return;
            }
            if (a is Array arr)
            {
                var brr = (Array)b;
                if (arr.Length != brr.Length)
                {
                    found.Add($"{path}: length {arr.Length} | {brr.Length}");
                    return;
                }
                int i = 0;
                IEnumerator eb = brr.GetEnumerator();
                foreach (object item in arr)
                {
                    eb.MoveNext();
                    Walk(item, eb.Current, $"{path}[{i++}]", found, seen, limit, skip, depth + 1);
                }
                return;
            }
            if (type.IsGenericType && IsCollection(type.GetGenericTypeDefinition()))
            {
                var la = new List<object>();
                var lb = new List<object>();
                foreach (object item in (IEnumerable)a)
                    la.Add(item);
                foreach (object item in (IEnumerable)b)
                    lb.Add(item);
                if (la.Count != lb.Count)
                {
                    found.Add($"{path}: count {la.Count} | {lb.Count}");
                    return;
                }
                for (int i = 0; i < la.Count; i++)
                    Walk(la[i], lb[i], $"{path}[{i}]", found, seen, limit, skip, depth + 1);
                return;
            }
            foreach (FieldInfo f in Fields(type))
                Walk(f.GetValue(a), f.GetValue(b), path + "." + Name(f), found, seen, limit, skip, depth + 1);
        }

        private static bool IsCollection(Type definition) =>
            definition == typeof(List<>) || definition == typeof(Dictionary<,>) || definition == typeof(HashSet<>) ||
            definition == typeof(Queue<>) || definition == typeof(Stack<>) || definition == typeof(SortedDictionary<,>) ||
            definition == typeof(System.Collections.ObjectModel.ReadOnlyCollection<>);

        private static bool Same(object a, object b)
        {
            if (a is float fa)
                return BitConverter.SingleToInt32Bits(fa) == BitConverter.SingleToInt32Bits((float)b);
            if (a is double xa)
                return BitConverter.DoubleToInt64Bits(xa) == BitConverter.DoubleToInt64Bits((double)b);
            return a.Equals(b);
        }

        private static string Show(object v) => v switch
        {
            null => "null",
            float f => f.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            double d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            string s => "\"" + (s.Length > 40 ? s.Substring(0, 40) + "..." : s) + "\"",
            _ => v.GetType().IsPrimitive || v.GetType().IsEnum ? v.ToString() : v.GetType().Name
        };

        // An auto-property's backing field by its property's name.
        private static string Name(FieldInfo f) =>
            f.Name.StartsWith("<", StringComparison.Ordinal) && f.Name.Contains(">k__BackingField")
                ? f.Name.Substring(1, f.Name.IndexOf('>') - 1)
                : f.Name;

        private static readonly Dictionary<Type, FieldInfo[]> FieldCache = new Dictionary<Type, FieldInfo[]>();

        private static FieldInfo[] Fields(Type type)
        {
            lock (FieldCache)
            {
                if (FieldCache.TryGetValue(type, out FieldInfo[] cached))
                    return cached;
                var fields = new List<FieldInfo>();
                for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                    fields.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
                FieldInfo[] array = fields.ToArray();
                FieldCache[type] = array;
                return array;
            }
        }

        private sealed class PairIdentity : IEqualityComparer<(object, object)>
        {
            public static readonly PairIdentity Instance = new PairIdentity();
            public bool Equals((object, object) x, (object, object) y) => ReferenceEquals(x.Item1, y.Item1) && ReferenceEquals(x.Item2, y.Item2);
            public int GetHashCode((object, object) p) => RuntimeHelpers.GetHashCode(p.Item1) * 31 + RuntimeHelpers.GetHashCode(p.Item2);
        }
    }
}

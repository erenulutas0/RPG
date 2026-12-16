using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Cryptforge.Tests
{
    // docs/75 (task 27): a whole object graph written to bytes and read back - every instance field of every object
    // reachable from the root, floats by their bits, shared references kept shared, a delegate as its methods and their
    // targets (so a lambda's closure is the copy's), and hashed collections hashed again for their new keys. The
    // simulation's stand-in for the scene's checkpoint: a climb cut at a gate is written with it and resumed from the copy,
    // so state a resume would miss shows as a difference. Methods, runtime types and the objects the game's static fields
    // hold are kept as the live objects (Externals): the build a resume runs in has them. That is exact within one process
    // and is why the static fields a run could change are listed apart (docs/75 section 4).
    public static class GraphSnapshot
    {
        private const byte Null = 0, Ref = 1, External = 2;

        public sealed class Written
        {
            public byte[] Bytes;
            public List<object> Externals;
        }

        public static Written Write(object root)
        {
            var ids = new Dictionary<object, int>(Identity.Instance);
            var order = new List<object>();
            var externals = new List<object>();
            var externalIds = new Dictionary<object, int>(Identity.Instance);
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);

            int Id(object o)
            {
                if (!ids.TryGetValue(o, out int id))
                {
                    id = order.Count;
                    ids[o] = id;
                    order.Add(o);
                }
                return id;
            }

            void WriteReference(object o)
            {
                if (o == null)
                {
                    w.Write(Null);
                    return;
                }
                if (IsExternal(o.GetType()) || HeldStatically(o))
                {
                    if (!externalIds.TryGetValue(o, out int e))
                    {
                        e = externals.Count;
                        externalIds[o] = e;
                        externals.Add(o);
                    }
                    w.Write(External);
                    w.Write(e);
                    return;
                }
                w.Write(Ref);
                w.Write(Id(o));
            }

            void WriteValue(Type type, object value)
            {
                if (type.IsEnum)
                    type = Enum.GetUnderlyingType(type);
                if (type == typeof(bool)) w.Write((bool)value);
                else if (type == typeof(byte)) w.Write((byte)value);
                else if (type == typeof(sbyte)) w.Write((sbyte)value);
                else if (type == typeof(short)) w.Write((short)value);
                else if (type == typeof(ushort)) w.Write((ushort)value);
                else if (type == typeof(int)) w.Write(Convert.ToInt32(value));
                else if (type == typeof(uint)) w.Write((uint)value);
                else if (type == typeof(long)) w.Write(Convert.ToInt64(value));
                else if (type == typeof(ulong)) w.Write((ulong)value);
                else if (type == typeof(char)) w.Write((char)value);
                else if (type == typeof(float)) w.Write(BitConverter.SingleToInt32Bits((float)value));
                else if (type == typeof(double)) w.Write(BitConverter.DoubleToInt64Bits((double)value));
                else if (type == typeof(decimal)) w.Write((decimal)value);
                else if (type == typeof(IntPtr) || type == typeof(UIntPtr) || type.IsPointer)
                    throw new NotSupportedException("A pointer in the graph: " + type);
                else if (Nullable.GetUnderlyingType(type) is Type underlying)
                {
                    // A boxed Nullable<T> is null or a boxed T.
                    w.Write(value != null);
                    if (value != null)
                        WriteValue(underlying, value);
                }
                else if (type.IsValueType)
                {
                    foreach (FieldInfo f in Fields(type))
                    {
                        object inner;
                        try
                        {
                            inner = f.GetValue(value);
                        }
                        catch (FieldAccessException e)
                        {
                            throw new NotSupportedException($"{type.FullName}.{f.Name} ({f.FieldType}) cannot be read: {e.Message}", e);
                        }
                        WriteValue(f.FieldType, inner);
                    }
                }
                else
                    WriteReference(value);
            }

            // The root first; then every object it reaches, in the order first reached.
            Id(root);
            for (int i = 0; i < order.Count; i++)
            {
                object o = order[i];
                Type type = o.GetType();
                w.Write(type.AssemblyQualifiedName);
                if (o is string s)
                {
                    w.Write(s);
                }
                else if (o is Delegate written)
                {
                    // A delegate is its methods and their targets: a lambda's closure or `this` is in the graph, so the copy's
                    // delegate calls into the copy, never into the run it was written from.
                    Delegate[] calls = written.GetInvocationList();
                    w.Write(calls.Length);
                    foreach (Delegate call in calls)
                    {
                        WriteReference(call.Method);
                        WriteReference(call.Target);
                    }
                }
                else if (o is Array array)
                {
                    w.Write(array.Rank);
                    for (int d = 0; d < array.Rank; d++)
                        w.Write(array.GetLength(d));
                    Type element = type.GetElementType();
                    foreach (object item in array)
                        WriteValue(element, item);
                }
                else
                {
                    foreach (FieldInfo f in Fields(type))
                    {
                        object value;
                        try
                        {
                            value = f.GetValue(o);
                        }
                        catch (FieldAccessException e)
                        {
                            throw new NotSupportedException($"{type.FullName}.{f.Name} cannot be read: {e.Message}", e);
                        }
                        WriteValue(f.FieldType, value);
                    }
                }
            }
            w.Flush();
            return new Written { Bytes = stream.ToArray(), Externals = externals };
        }

        public static object Read(Written written)
        {
            var r = new BinaryReader(new MemoryStream(written.Bytes));
            var objects = new List<object>();
            // Pending reference fix-ups: an object's field (or an array's slot) waits for an object read later.
            var fixups = new List<Action>();
            var delegates = new List<(int at, Type type, List<(object method, int target)> parts)>();

            object ReadReference(Action<object> set)
            {
                byte kind = r.ReadByte();
                switch (kind)
                {
                    case Null:
                        return null;
                    case External:
                        return written.Externals[r.ReadInt32()];
                    case Ref:
                        int id = r.ReadInt32();
                        if (id < objects.Count && objects[id] != null)
                            return objects[id];
                        fixups.Add(() => set(objects[id]));
                        return null;
                    default:
                        throw new InvalidDataException("Not a snapshot.");
                }
            }

            object ReadValue(Type type, Action<object> set)
            {
                Type t = type.IsEnum ? Enum.GetUnderlyingType(type) : type;
                object v;
                if (t == typeof(bool)) v = r.ReadBoolean();
                else if (t == typeof(byte)) v = r.ReadByte();
                else if (t == typeof(sbyte)) v = r.ReadSByte();
                else if (t == typeof(short)) v = r.ReadInt16();
                else if (t == typeof(ushort)) v = r.ReadUInt16();
                else if (t == typeof(int)) v = r.ReadInt32();
                else if (t == typeof(uint)) v = r.ReadUInt32();
                else if (t == typeof(long)) v = r.ReadInt64();
                else if (t == typeof(ulong)) v = r.ReadUInt64();
                else if (t == typeof(char)) v = r.ReadChar();
                else if (t == typeof(float)) v = BitConverter.Int32BitsToSingle(r.ReadInt32());
                else if (t == typeof(double)) v = BitConverter.Int64BitsToDouble(r.ReadInt64());
                else if (t == typeof(decimal)) v = r.ReadDecimal();
                else if (Nullable.GetUnderlyingType(t) is Type underlying)
                    return r.ReadBoolean() ? ReadValue(underlying, set) : null;
                else if (t.IsValueType)
                {
                    object boxed = Blank(t);
                    foreach (FieldInfo f in Fields(t))
                    {
                        FieldInfo field = f;
                        // A reference inside a struct that waits for a later object is patched into the boxed copy and
                        // the copy set again into its owner.
                        object inner = ReadValue(f.FieldType, x =>
                        {
                            field.SetValue(boxed, x);
                            set(boxed);
                        });
                        field.SetValue(boxed, inner);
                    }
                    v = boxed;
                }
                else
                    return ReadReference(set);
                return type.IsEnum ? Enum.ToObject(type, v) : v;
            }

            while (r.BaseStream.Position < r.BaseStream.Length)
            {
                Type type = Type.GetType(r.ReadString(), true);
                if (type == typeof(string))
                {
                    objects.Add(r.ReadString());
                    continue;
                }
                if (typeof(Delegate).IsAssignableFrom(type))
                {
                    int calls = r.ReadInt32();
                    var parts = new List<(object method, int target)>();
                    for (int c = 0; c < calls; c++)
                    {
                        object method = ReadReference(_ => { });
                        // The target: kept by id, read when every object exists.
                        byte kind = r.ReadByte();
                        int target = kind == Ref ? r.ReadInt32() : kind == External ? -2 - r.ReadInt32() : -1;
                        parts.Add((method, target));
                    }
                    int at = objects.Count;
                    objects.Add(null);
                    delegates.Add((at, type, parts));
                    continue;
                }
                if (type.IsArray)
                {
                    int rank = r.ReadInt32();
                    var lengths = new int[rank];
                    for (int d = 0; d < rank; d++)
                        lengths[d] = r.ReadInt32();
                    Type element = type.GetElementType();
                    Array array = Array.CreateInstance(element, lengths);
                    objects.Add(array);
                    var index = new int[rank];
                    int total = array.Length;
                    for (int n = 0; n < total; n++)
                    {
                        // The row-major index of the n-th element (the order foreach walked it in).
                        int rest = n;
                        for (int d = rank - 1; d >= 0; d--)
                        {
                            index[d] = rest % lengths[d];
                            rest /= lengths[d];
                        }
                        int[] at = (int[])index.Clone();
                        object item = ReadValue(element, x => array.SetValue(x, at));
                        array.SetValue(item, at);
                    }
                    continue;
                }
                object o = Blank(type);
                objects.Add(o);
                foreach (FieldInfo f in Fields(type))
                {
                    FieldInfo field = f;
                    object value = ReadValue(f.FieldType, x => field.SetValue(o, x));
                    try
                    {
                        if (value != null || !f.FieldType.IsValueType)
                            field.SetValue(o, value);
                    }
                    catch (FieldAccessException e)
                    {
                        throw new NotSupportedException($"{type.FullName}.{f.Name} cannot be set: {e.Message}", e);
                    }
                }
            }
            foreach ((int at, Type type, List<(object method, int target)> parts) in delegates)
            {
                Delegate made = null;
                foreach ((object method, int target) in parts)
                {
                    object instance = target >= 0 ? objects[target] : target <= -2 ? written.Externals[-2 - target] : null;
                    made = Delegate.Combine(made, Delegate.CreateDelegate(type, instance, (MethodInfo)method));
                }
                objects[at] = made;
            }
            foreach (Action fix in fixups)
                fix();
            // A hashed collection keeps its keys' hash codes; a key hashed by identity is a new object now, so each entry's
            // code is computed again and the buckets rebuilt - every entry kept in its slot, so the enumeration order, the
            // free list and where the next insert lands are the written collection's.
            foreach (object o in objects)
                Rehash(o);
            return objects[0];
        }

        private static void Rehash(object collection)
        {
            if (collection == null || !collection.GetType().IsGenericType)
                return;
            Type definition = collection.GetType().GetGenericTypeDefinition();
            bool dictionary = definition == typeof(Dictionary<,>);
            bool set = definition == typeof(HashSet<>);
            if (!dictionary && !set)
                return;
            Type type = collection.GetType();
            const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo bucketsField = type.GetField("_buckets", Own), entriesField = type.GetField("_entries", Own),
                countField = type.GetField("_count", Own), comparerField = type.GetField("_comparer", Own);
            if (bucketsField == null || entriesField == null || countField == null)
                throw new NotSupportedException("This runtime's " + definition.Name + " is not the one GraphSnapshot knows.");
            var buckets = (int[])bucketsField.GetValue(collection);
            var entries = (Array)entriesField.GetValue(collection);
            if (buckets == null || entries == null)
                return;
            int count = (int)countField.GetValue(collection);
            object comparer = comparerField?.GetValue(collection);
            Type entryType = entries.GetType().GetElementType();
            FieldInfo hashField = entryType.GetField(dictionary ? "hashCode" : "HashCode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo nextField = entryType.GetField(dictionary ? "next" : "Next", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo keyField = entryType.GetField(dictionary ? "key" : "Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo hashOf = comparer?.GetType().GetMethod("GetHashCode", new[] { keyField.FieldType });
            Array.Clear(buckets, 0, buckets.Length);
            for (int i = 0; i < count; i++)
            {
                object entry = entries.GetValue(i);
                // A freed slot keeps its place on the free list (next below -1); only the used ones are hashed again.
                if ((int)nextField.GetValue(entry) < -1)
                    continue;
                object key = keyField.GetValue(entry);
                int code = hashOf != null ? (int)hashOf.Invoke(comparer, new[] { key }) : key?.GetHashCode() ?? 0;
                object hash = hashField.FieldType == typeof(uint) ? (object)(uint)code : code;
                hashField.SetValue(entry, hash);
                int bucket = (int)((uint)code % (uint)buckets.Length);
                nextField.SetValue(entry, buckets[bucket] - 1);
                buckets[bucket] = i + 1;
                entries.SetValue(entry, i);
            }
        }

        // Objects by identity, never by their own Equals (netstandard 2.1 has no ReferenceEqualityComparer).
        private sealed class Identity : IEqualityComparer<object>
        {
            public static readonly Identity Instance = new Identity();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        // An object made without running a constructor, as a serializer makes it.
        private static object Blank(Type type)
        {
#if NET5_0_OR_GREATER
            return RuntimeHelpers.GetUninitializedObject(type);
#else
            return System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type);
#endif
        }

        // The objects the game's static fields hold (catalogues, shared patterns, singletons): kept as the live objects, so a
        // run's reference to one is still that one - code compares some of them by reference.
        private static HashSet<object> _statics;

        private static bool HeldStatically(object o)
        {
            if (o is string)
                return false;
            HashSet<object> statics = _statics;
            if (statics == null)
            {
                statics = new HashSet<object>(Identity.Instance);
                foreach (Type type in typeof(GraphSnapshot).Assembly.GetTypes())
                {
                    if (type.ContainsGenericParameters || type.Namespace == null || !type.Namespace.StartsWith("Cryptforge", StringComparison.Ordinal))
                        continue;
                    foreach (FieldInfo f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (f.IsLiteral || f.FieldType.IsValueType)
                            continue;
                        object value;
                        try
                        {
                            value = f.GetValue(null);
                        }
                        catch (Exception)
                        {
                            continue;
                        }
                        if (value != null && !(value is string))
                            statics.Add(value);
                    }
                }
                _statics = statics;
            }
            return statics.Contains(o);
        }

        // Kept as the live objects: what has no meaning written (code and the runtime's types).
        private static bool IsExternal(Type type) =>
            typeof(Type).IsAssignableFrom(type) || typeof(MemberInfo).IsAssignableFrom(type);

        private static readonly Dictionary<Type, FieldInfo[]> FieldCache = new Dictionary<Type, FieldInfo[]>();

        // Every instance field, the type's own and its bases', in a fixed order.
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

        // The static fields of the game's own code (Cryptforge namespaces) that are not read-only and not constants: state
        // a run could change that a checkpoint of the run itself does not carry (docs/75 section 4).
        public static List<string> MutableStatics(Assembly assembly)
        {
            var found = new List<string>();
            foreach (Type type in assembly.GetTypes())
            {
                if (type.Namespace == null || !type.Namespace.StartsWith("Cryptforge", StringComparison.Ordinal) ||
                    type.Namespace.StartsWith("Cryptforge.Tests", StringComparison.Ordinal))
                    continue;
                if (type.IsDefined(typeof(CompilerGeneratedAttribute), false))
                    continue;
                foreach (FieldInfo f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.IsLiteral || f.IsInitOnly)
                        continue;
                    // An auto-property's backing field is named for its property.
                    string name = f.Name.StartsWith("<", StringComparison.Ordinal) && f.Name.Contains(">k__BackingField")
                        ? f.Name.Substring(1, f.Name.IndexOf('>') - 1) + " (property)"
                        : f.IsDefined(typeof(CompilerGeneratedAttribute), false) ? null : f.Name;
                    if (name != null)
                        found.Add(type.FullName + "." + name);
                }
            }
            found.Sort(StringComparer.Ordinal);
            return found;
        }
    }
}

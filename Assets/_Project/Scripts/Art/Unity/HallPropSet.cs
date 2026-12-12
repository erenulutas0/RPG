using System;
using UnityEngine;

namespace Cryptforge.Art
{
    // The pictures of an enclosed floor's objects, by HallProps' names; and the inlay let into its floor. Views borrow them.
    [CreateAssetMenu(menuName = "Cryptforge/Art/Hall Props")]
    public sealed class HallPropSet : ScriptableObject
    {
        // Still is the part that never changes (null when the frames are the whole object); the frames are the object's states:
        // one, or closed and open, or the bell's five from its west swing to its east.
        [Serializable]
        public struct Entry
        {
            public string Name;
            public Sprite Still;
            public Sprite[] Frames;
        }

        [SerializeField] private Entry[] _entries;
        [SerializeField] private Texture2D _inlay;

        public Texture2D Inlay => _inlay;
        public int Count => _entries?.Length ?? 0;

        public bool TryFind(string name, out Entry entry)
        {
            if (_entries != null)
                foreach (Entry each in _entries)
                    if (each.Name == name && each.Frames != null && each.Frames.Length > 0 && each.Frames[0] != null)
                    {
                        entry = each;
                        return true;
                    }
            entry = default;
            return false;
        }
    }
}

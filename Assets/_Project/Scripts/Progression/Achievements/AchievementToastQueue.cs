using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // The notices of a run's achievements, one at a time (ArtDirection 2026-12-17 achievements-ui): in, held, out, the next no
    // sooner than Spacing after the last began, and MergeAt or more waiting go as one ("First Step +2"), so a floor's end
    // that grants five does not talk over the next floor. On the run's own time: a pause or an open choice stops it. A
    // notice held back by blocked (the boss's reveal) waits; one already up plays out. While another line speaks to the
    // player (a new player's hint, a boss's last words) it waits too, MaxWait at the most. The run's end drops what waits:
    // the result screen lists it.
    public sealed class AchievementToastQueue
    {
        public const float InSeconds = .25f;
        public const float HoldSeconds = 2.5f;
        public const float OutSeconds = .4f;
        public const float Spacing = 5f;
        public const int MergeAt = 3;
        // Past the longest hint, the walking one: it stands ten seconds, from .8 s on.
        public const float MaxWait = 15f;

        private readonly Queue<string> _waiting = new Queue<string>();
        private float _sinceBegan = float.PositiveInfinity;
        // Seconds the first in line has given way to another line.
        private float _gaveWay;

        // The notice up now, null for none; More how many others it stands for.
        public string Id { get; private set; }
        public int More { get; private set; }
        public int Waiting => _waiting.Count;

        // How far in the notice is: 0 away, 1 whole.
        public float Shown
        {
            get
            {
                if (Id == null)
                    return 0f;
                if (_sinceBegan < InSeconds)
                    return _sinceBegan / InSeconds;
                float left = InSeconds + HoldSeconds + OutSeconds - _sinceBegan;
                return left >= OutSeconds ? 1f : Math.Max(0f, left / OutSeconds);
            }
        }

        public void Add(string id)
        {
            if (!string.IsNullOrEmpty(id))
                _waiting.Enqueue(id);
        }

        // One frame; true when a new notice begins (its words are to be written).
        public bool Step(float seconds, bool blocked, bool anotherSpeaks = false)
        {
            if (!(seconds > 0f))
                return false;
            _sinceBegan += seconds;
            if (Id != null && _sinceBegan >= InSeconds + HoldSeconds + OutSeconds)
            {
                Id = null;
                More = 0;
            }
            if (blocked || _waiting.Count == 0 || _sinceBegan < Spacing)
                return false;
            if (anotherSpeaks && _gaveWay < MaxWait)
            {
                _gaveWay += seconds;
                return false;
            }
            _gaveWay = 0f;
            More = _waiting.Count >= MergeAt ? _waiting.Count - 1 : 0;
            Id = _waiting.Dequeue();
            if (More > 0)
                _waiting.Clear();
            _sinceBegan = 0f;
            return true;
        }

        public void Clear()
        {
            _waiting.Clear();
            Id = null;
            More = 0;
            _sinceBegan = float.PositiveInfinity;
            _gaveWay = 0f;
        }
    }
}

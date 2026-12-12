using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // docs/66 step C1: the Choir of Gears' floor rule, the bell (docs/66 section 2; the research,
    // docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md sections 3.1, 7 and 8). The great bell on the hall's central dais
    // tolls every PeriodSeconds after a WarningSeconds swing; at the toll a ring wave leaves the bell's centre and runs to the
    // hall's walls at WaveSpeed. A walker is struck the moment the front passes it, unless it stands in a pillar's shadow -
    // the strip radially behind a pillar, as wide as the pillar seen from the bell, from the pillar outward to the wall (the
    // drawing's indigo rays) - or outside the hall (a chapel, the gate's alcove, the entry passage: the walls stop the wave).
    // The hero pays HeroShare of its maximum health, an enemy EnemyShare of its own. The player's verb: draw the crowd into
    // the open, then step behind a pillar - the bell is the hero's scythe.
    //
    // Every number is a named constant with its sweep beside it in parentheses; BellLevers carries each one, so the simulation
    // (docs/66 M2) sweeps them without touching the rule, and the scene (M1) plays the defaults. The period, the warning and
    // the hero's pay are M2's fit (docs/66 section 8: the foundry simulation's floor 1 on the Choir, seeds 1-200, against the
    // shipped court), C1's first numbers beside them. Nothing in the game reads any of it yet. Pure: no UnityEngine; Tools/CombatChecks compiles it. The hit test is one body never inlined (Reach), in
    // doubles, so the scene and the simulation cannot part on a point at a shadow's edge (docs/21's lesson; Unity's Mono
    // reckons float products wider than .NET, docs/66 section 4).
    public static class BellRule
    {
        // ---- The clock ----------------------------------------------------------------------------------------------

        // The bell tolls this often: the toll is the wave's start. M2: the sweep's top - 12 s tolled the pilots that dodge
        // into a standstill 21 times a floor and cost the standing pilot four picks; 16 tolls 16 times (C1: 12).
        public const float PeriodSeconds = 16f; // (9-16)
        // The bell swings this long before each toll: the warning, the shadows lit (the research: no words on screen). The
        // lead's call on C1's R4 (the dais's rim out of reach at 1.5 s), M2's start, and the sweep's best: at 1.8 s or 1.5 s
        // more of every cohort is struck (C1: 1.5).
        public const float WarningSeconds = 2f; // (1.2-2.0)

        // ---- The wave -----------------------------------------------------------------------------------------------

        // The front's speed, floor units a second, from the bell's centre to the walls (on the Choir's 43-unit octagon it
        // reaches the farthest corner, 23.3 units out, 1.94 s after the toll). M2 kept it: 9 holds the sheltered pilots
        // longer (a pick fewer), 16 strikes more of every cohort.
        public const float WaveSpeed = 12f; // units a second (9-16)
        // A pillar's shadow is as wide, seen from the bell, as a pillar this many units either side of its axis: the angle
        // atan(ShadowHalfWidth / ring radius) either side of the pillar's bearing. docs/66 gives no number: this is the Choir's
        // pillar as built, three cells on the one-unit grid (the drawing's "about 2.6"), so the strip starts as wide as the
        // pillar and widens to the wall as the drawing's rays do. A lever for M2.
        public const float ShadowHalfWidth = 1.5f; // units (1.0-2.0)

        // ---- The pay ------------------------------------------------------------------------------------------------

        // The struck hero's loss, a share of its maximum health. M2: at 16 s the clumsy cohort's climb within its noise of
        // the shipped court's (0.06 eases it 3 points more, 0.08 hardens it 4.5); the careful pilot is struck about once in
        // three floors, the clumsy one about five times a floor (C1: the pit's 0.1, PitEruptionRule.HeroShare).
        public const float HeroShare = .07f; // (0.06-0.14)
        // A struck enemy's loss, a share of its own maximum: the pit's (PitEruptionRule.EnemyShare).
        public const float EnemyShare = .4f; // (0.25-0.6)
        // The floor's boss, should it fight in the hall: the pit's chip (PitEruptionRule.BossShare), not EnemyShare, which
        // would fell the Warden in three tolls. docs/66 gives no number; M1/M2 decide whether the boss meets the bell at all.
        public const float BossShare = PitEruptionRule.BossShare; // (0-0.1)

        // What a front at front units from the bell does to a walker at the floor point (x, y): not there yet (Ahead), or
        // passed - Struck in the hall outside every shadow, Sheltered in a pillar's shadow, Outside the hall. A front below
        // zero (no wave running) is Ahead everywhere. The hit test: one body for the scene and the simulation, never inlined,
        // in doubles (a float's square and products are exact in a double, so every runtime reads the same edge).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static BellReach Reach(BellHall hall, float front, float x, float y)
        {
            if (hall == null)
                throw new ArgumentNullException(nameof(hall));
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(front))
                throw new ArgumentOutOfRangeException(nameof(x));
            if (front < 0f)
                return BellReach.Ahead;
            double dx = x - (double)hall.CentreX, dy = y - (double)hall.CentreY;
            if (dx * dx + dy * dy > (double)front * front)
                return BellReach.Ahead;
            if (!hall.Inside(dx, dy))
                return BellReach.Outside;
            return hall.ShadowOf(dx, dy) >= 0 ? BellReach.Sheltered : BellReach.Struck;
        }

        // docs/71 N1: the pillar whose shadow holds a floor point inside the hall, besides the pillar skip (-1 for none: any
        // pillar), or -1 for none - out of the hall, in the open, or only in skip's shadow (Choirmaster Nine's hushed pillar,
        // ChoirmasterRule.TollReach). Additive: Reach is the floor's, untouched. One body, never inlined, in doubles.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int ShelteringPillar(BellHall hall, float x, float y, int skip = -1)
        {
            if (hall == null)
                throw new ArgumentNullException(nameof(hall));
            if (float.IsNaN(x) || float.IsNaN(y))
                throw new ArgumentOutOfRangeException(nameof(x));
            double dx = x - (double)hall.CentreX, dy = y - (double)hall.CentreY;
            if (!hall.Inside(dx, dy))
                return -1;
            return hall.ShadowBesides(dx, dy, skip);
        }

        // The health a strike takes: share of the walker's maximum. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Pay(float maximum, float share)
        {
            if (float.IsNaN(maximum) || float.IsInfinity(maximum) || maximum < 0f)
                throw new ArgumentOutOfRangeException(nameof(maximum));
            if (float.IsNaN(share) || share < 0f || share > 1f)
                throw new ArgumentOutOfRangeException(nameof(share));
            return (float)(maximum * share);
        }
    }

    // What the front does to a walker (BellRule.Reach).
    public enum BellReach : byte
    {
        // The front has not reached the walker (or no wave runs).
        Ahead,
        // Passed it in the open hall: the walker pays.
        Struck,
        // Passed it in a pillar's shadow.
        Sheltered,
        // Passed it outside the hall's octagon, where the walls stop the wave.
        Outside
    }

    // The hall the bell rings in: its centre (the bell's), the octagon of its walls - flats facing north, south, east and west
    // Apothem units from the centre - and its pillars' centres, each casting a shadow ShadowHalfWidth either side of its axis
    // as seen from the bell. Floor units, the map's axes. Immutable; one a map (ChoirOfGearsLayout.Hall builds the Choir's).
    public sealed class BellHall
    {
        // A regular octagon's diagonal walls run at |x| + |y| = Apothem * sqrt(2); its corners lie Apothem / cos(22.5 degrees)
        // out.
        private static readonly double Root2 = Math.Sqrt(2.0);

        private readonly double[] _px;
        private readonly double[] _py;
        private readonly double[] _pr;

        public float CentreX { get; }
        public float CentreY { get; }
        public float Apothem { get; }
        public float ShadowHalfWidth { get; }
        // The farthest the front runs: the octagon's corner, Apothem / cos(22.5 degrees).
        public float EndRadius { get; }
        public int PillarCount => _px.Length;

        public BellHall(float centreX, float centreY, float apothem, IList<float> pillarX, IList<float> pillarY,
            float shadowHalfWidth = BellRule.ShadowHalfWidth)
        {
            if (float.IsNaN(centreX) || float.IsNaN(centreY) || float.IsInfinity(centreX) || float.IsInfinity(centreY))
                throw new ArgumentOutOfRangeException(nameof(centreX));
            if (!(apothem > 0f) || float.IsInfinity(apothem))
                throw new ArgumentOutOfRangeException(nameof(apothem));
            if (!(shadowHalfWidth >= 0f) || float.IsInfinity(shadowHalfWidth))
                throw new ArgumentOutOfRangeException(nameof(shadowHalfWidth));
            if (pillarX == null || pillarY == null || pillarX.Count != pillarY.Count)
                throw new ArgumentException("Pillar coordinates pair up.");
            CentreX = centreX;
            CentreY = centreY;
            Apothem = apothem;
            ShadowHalfWidth = shadowHalfWidth;
            EndRadius = (float)(apothem / Math.Cos(Math.PI / 8));
            _px = new double[pillarX.Count];
            _py = new double[pillarX.Count];
            _pr = new double[pillarX.Count];
            for (int k = 0; k < _px.Length; k++)
            {
                _px[k] = pillarX[k] - (double)centreX;
                _py[k] = pillarY[k] - (double)centreY;
                _pr[k] = Math.Sqrt(_px[k] * _px[k] + _py[k] * _py[k]);
                if (!(_pr[k] > shadowHalfWidth))
                    throw new ArgumentOutOfRangeException(nameof(pillarX), "A pillar stands clear of the bell.");
            }
        }

        // A pillar's centre on the floor, and its distance from the bell.
        public float PillarX(int pillar) => (float)(CentreX + _px[pillar]);
        public float PillarY(int pillar) => (float)(CentreY + _py[pillar]);
        public float PillarRadius(int pillar) => (float)_pr[pillar];

        // Whether a floor point lies inside the hall's octagon, walls' edges included.
        public bool Contains(float x, float y) => Inside(x - (double)CentreX, y - (double)CentreY);

        // The pillar whose shadow holds a floor point, -1 for none: inside the hall or not, whatever the wave.
        public int Shadow(float x, float y) => ShadowOf(x - (double)CentreX, y - (double)CentreY);

        // The octagon, by the offset from the centre.
        internal bool Inside(double dx, double dy)
        {
            double ax = Math.Abs(dx), ay = Math.Abs(dy);
            return ax <= Apothem && ay <= Apothem && ax + ay <= Apothem * Root2;
        }

        // The shadow, by the offset from the centre: the first pillar k (in the hall's order) whose strip holds the point -
        // at least as far from the bell as the pillar's centre, and within atan(ShadowHalfWidth / R) of its bearing:
        // |p x d| * R <= (p . d) * ShadowHalfWidth with d the pillar's offset, R its length, the dot positive.
        internal int ShadowOf(double dx, double dy)
        {
            double r2 = dx * dx + dy * dy;
            for (int k = 0; k < _px.Length; k++)
            {
                if (r2 < _pr[k] * _pr[k])
                    continue;
                double along = dx * _px[k] + dy * _py[k];
                if (along <= 0.0)
                    continue;
                double across = Math.Abs(dx * _py[k] - dy * _px[k]);
                if (across * _pr[k] <= along * ShadowHalfWidth)
                    return k;
            }
            return -1;
        }

        // ShadowOf without the pillar skip (docs/71 N1's hush): the first other pillar whose strip holds the point. With skip
        // -1 it is ShadowOf's reading.
        internal int ShadowBesides(double dx, double dy, int skip)
        {
            double r2 = dx * dx + dy * dy;
            for (int k = 0; k < _px.Length; k++)
            {
                if (k == skip || r2 < _pr[k] * _pr[k])
                    continue;
                double along = dx * _px[k] + dy * _py[k];
                if (along <= 0.0)
                    continue;
                double across = Math.Abs(dx * _py[k] - dy * _px[k]);
                if (across * _pr[k] <= along * ShadowHalfWidth)
                    return k;
            }
            return -1;
        }

        // The squared distance from an offset (dx, dy) from the bell to pillar k's strip (docs/71 N1's hush): 0 inside it,
        // else the least of the walk to its inner arc (the pillar's radius, between its edges) and to its two edge rays (from
        // the bell at atan(ShadowHalfWidth / R) either side of the pillar's bearing, from the radius R outward). The edges'
        // directions without trigonometry: (R d +- w n) / sqrt(R^2 + w^2) with d the bearing and n its normal, so every
        // runtime reads the same number (Math.Sqrt is exact).
        internal double StripDistanceSquared(int k, double dx, double dy)
        {
            double r = _pr[k];
            double ux = _px[k] / r, uy = _py[k] / r;
            double along = dx * ux + dy * uy;
            double across = dx * -uy + dy * ux;
            double r2 = dx * dx + dy * dy;
            bool within = along > 0.0 && Math.Abs(across) * r <= along * ShadowHalfWidth;
            if (within && r2 >= r * r)
                return 0.0;
            double best = double.PositiveInfinity;
            if (within)
            {
                double gap = r - Math.Sqrt(r2);
                best = gap * gap;
            }
            double w = ShadowHalfWidth, norm = Math.Sqrt(r * r + w * w);
            for (int side = -1; side <= 1; side += 2)
            {
                double ex = (r * ux + side * w * -uy) / norm, ey = (r * uy + side * w * ux) / norm;
                double t = Math.Max(r, dx * ex + dy * ey);
                double qx = dx - t * ex, qy = dy - t * ey;
                best = Math.Min(best, qx * qx + qy * qy);
            }
            return best;
        }
    }

    // The bell's levers (docs/66 M2): every number of BellRule, the defaults as the scene plays them. ShadowHalfWidth is
    // the hall's (ChoirOfGearsLayout.Hall takes it); the rest the clock's (BellClock) and the pay's.
    public sealed class BellLevers
    {
        public float PeriodSeconds = BellRule.PeriodSeconds;
        public float WarningSeconds = BellRule.WarningSeconds;
        public float WaveSpeed = BellRule.WaveSpeed;
        public float ShadowHalfWidth = BellRule.ShadowHalfWidth;
        public float HeroShare = BellRule.HeroShare;
        public float EnemyShare = BellRule.EnemyShare;
        public float BossShare = BellRule.BossShare;

        public BellLevers Copy() => (BellLevers)MemberwiseClone();

        // Throws on levers no bell can ring: a time or a speed that is not positive, a warning as long as the period, a
        // share outside [0, 1].
        public void Check()
        {
            Positive(PeriodSeconds, nameof(PeriodSeconds));
            Positive(WarningSeconds, nameof(WarningSeconds));
            if (WarningSeconds >= PeriodSeconds)
                throw new ArgumentOutOfRangeException(nameof(WarningSeconds), "The warning falls inside the period.");
            Positive(WaveSpeed, nameof(WaveSpeed));
            if (!(ShadowHalfWidth >= 0f) || float.IsInfinity(ShadowHalfWidth))
                throw new ArgumentOutOfRangeException(nameof(ShadowHalfWidth));
            Share(HeroShare, nameof(HeroShare));
            Share(EnemyShare, nameof(EnemyShare));
            Share(BossShare, nameof(BossShare));
        }

        private static void Positive(float value, string name)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Positive and finite.");
        }

        private static void Share(float value, string name)
        {
            if (!(value >= 0f && value <= 1f))
                throw new ArgumentOutOfRangeException(name, "A share is in [0, 1].");
        }
    }

    // One run's bell: the clock, the front, and each walker's reading of the toll (Strikes). Seconds run from the clock's
    // start (the scene's and the simulation's choice: the floor's start or the horde's); toll n rings at n * PeriodSeconds,
    // its warning the WarningSeconds before. The front runs from the toll until it has passed the hall's EndRadius - the last
    // frame reads EndRadius itself, so no walker inside it is skipped - long before the next warning (at the sweeps' ends,
    // 9 s against 2.0 s and 23.3 / 9 = 2.6 s). One body for the scene and the simulation.
    public sealed class BellClock
    {
        private readonly float _period;
        private readonly float _warning;
        private readonly float _speed;
        private bool _waveOver = true;
        // docs/71 N1, Choirmaster Nine's conductor mode: the period's clock suspended while he conducts (Conduct), the wave
        // he rings (Ring) timed from its own toll (_waveSeconds) rather than the period's clock. Both off as the floor plays.
        private bool _conducted;
        private bool _rung;
        private float _waveSeconds;

        public BellHall Hall { get; }
        // Seconds into the current period, [0, PeriodSeconds).
        public float Seconds { get; private set; }
        // The tolls rung so far: the running wave's number, 0 before the first.
        public int Tolls { get; private set; }
        // The front's distance from the bell this frame, -1 while no wave runs.
        public float Front { get; private set; } = -1f;

        public BellClock(BellHall hall, BellLevers levers = null)
        {
            Hall = hall ?? throw new ArgumentNullException(nameof(hall));
            levers = levers ?? new BellLevers();
            levers.Check();
            _period = levers.PeriodSeconds;
            _warning = levers.WarningSeconds;
            _speed = levers.WaveSpeed;
        }

        // Whether a conductor holds the clock (docs/71 N1: Choirmaster Nine, from his reveal to his fall): the period's
        // clock stands, no warning runs, and the bell tolls only when rung (Ring).
        public bool Conducted => _conducted;

        public bool IsWarning => !_conducted && Seconds >= _period - _warning;
        public bool WaveRunning => Front >= 0f;
        // How far through the warning the clock is: 0 before it, 1 at the toll.
        public float WarningProgress => _conducted ? 0f : Math.Max(0f, Math.Min(1f, (Seconds - (_period - _warning)) / _warning));
        // Seconds to the next toll.
        public float ToToll => _period - Seconds;

        // One frame: true on the frame the bell tolls. The front this frame follows (Front).
        public bool Step(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            bool tolled = false;
            if (!_conducted)
            {
                Seconds += deltaTime;
                if (Seconds >= _period)
                {
                    Seconds -= _period;
                    if (Seconds >= _period)
                        throw new ArgumentOutOfRangeException(nameof(deltaTime), "A frame longer than the bell's period.");
                    Tolls++;
                    _waveOver = false;
                    _rung = false;
                    tolled = true;
                }
            }
            if (_waveOver)
            {
                Front = -1f;
                return tolled;
            }
            float front;
            if (_rung)
            {
                _waveSeconds += deltaTime;
                front = (float)(_waveSeconds * _speed);
            }
            else
                front = (float)(Seconds * _speed);
            if (front >= Hall.EndRadius)
            {
                front = Hall.EndRadius;
                _waveOver = true;
            }
            Front = front;
            return tolled;
        }

        // docs/71 N1: a conductor takes the clock (on) or gives it back (off). The period's clock stands while conducted and
        // runs on from where it stood; a floor's wave running as he takes it runs on, timed from its own toll.
        public void Conduct(bool on)
        {
            if (on && !_conducted && !_waveOver && !_rung)
            {
                _rung = true;
                _waveSeconds = Seconds;
            }
            _conducted = on;
        }

        // docs/71 N1: the conductor's toll now - a new toll (Tolls), the same front from the bell on the next Step and the
        // same per-walker memory (Strikes, ReadConducted). Only while conducted.
        public void Ring()
        {
            if (!_conducted)
                throw new InvalidOperationException("The bell is rung only while a conductor holds it.");
            Tolls++;
            _waveOver = false;
            _rung = true;
            _waveSeconds = 0f;
        }

        // docs/71 N1: one walker's frame of a conducted wave (Choirmaster Nine's toll): Ahead while the front has not read it
        // (or it read it already this toll), else the reading ChoirmasterRule.TollReach gives - Struck in the open, out of
        // the hall once the front passes the octagon's corner (unless outsideShelters, the floor's way), and in the hushed
        // pillar's shadow; Sheltered in another pillar's; Outside only with outsideShelters. The walker's memory is the
        // floor's (Strikes): read once a toll.
        public BellReach ReadConducted(ref int lastToll, float x, float y, int hushed, bool outsideShelters)
        {
            if (Front < 0f || lastToll == Tolls)
                return BellReach.Ahead;
            BellReach reach = ChoirmasterRule.TollReach(Hall, Front, x, y, hushed, outsideShelters);
            if (reach == BellReach.Ahead)
                return BellReach.Ahead;
            lastToll = Tolls;
            return reach;
        }

        // One walker's frame of the running wave: true when the front strikes it now. lastToll is the walker's own memory,
        // the toll whose front last reached it (0 before any): the front reaches each walker once a toll, struck or not, so a
        // walker that steps out of a shadow after the front has passed stays safe. A walker that appears mid-wave starts
        // with lastToll = Tolls.
        public bool Strikes(ref int lastToll, float x, float y)
        {
            if (Front < 0f || lastToll == Tolls)
                return false;
            BellReach reach = BellRule.Reach(Hall, Front, x, y);
            if (reach == BellReach.Ahead)
                return false;
            lastToll = Tolls;
            return reach == BellReach.Struck;
        }

        // docs/72's Husher: Strikes with one pillar's shadow out (hushed, TollHush.Pillar; -1 for none, then it is Strikes):
        // a walker the front finds only in that pillar's shadow is struck, one another pillar covers too is not.
        public bool Strikes(ref int lastToll, float x, float y, int hushed)
        {
            if (hushed < 0)
                return Strikes(ref lastToll, x, y);
            if (Front < 0f || lastToll == Tolls)
                return false;
            BellReach reach = BellRule.Reach(Hall, Front, x, y);
            if (reach == BellReach.Ahead)
                return false;
            lastToll = Tolls;
            return reach == BellReach.Struck ||
                   (reach == BellReach.Sheltered && BellRule.ShelteringPillar(Hall, x, y, hushed) < 0);
        }
    }
}

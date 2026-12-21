using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Cryptforge.Progression.Achievements
{
    // docs/73 task 50: the achievements from the game's telemetry lines (RunTelemetry's JSON Lines, docs/10; the phone's
    // events*.jsonl, a device pull, the closed test's folders). One front-end of AchievementRunFeed: each line the run's
    // moment it names, in the log's order.
    //
    // What the lines tell (and so what this front-end feeds): the floors entered (room_start) and cleared (floor_complete),
    // the run's active seconds, the altars, the chests, the Forge's choice, the skills' uses, the level-ups' cards with their
    // stacks, each spill of the pit (what it felled, whether it burnt the hero), the gate boss felled (boss_end), the walk out
    // of the Final Swarm, the gate's Extract (with the run's relic and the hero's health at the end), the evolutions taken
    // (run_end) and a death, and the gate boss's own blows on the hero (boss_end's boss_harm and boss_slam_hits: its fall is
    // then "harm read"). What they do not tell is not guessed: no hit, kill, status or cast id is in a line, and a boss_end
    // without the harm's keys (a log older than them, a hall arena's boss) leaves its fall "harm not read", so "no harm from
    // the boss" is never granted from it.
    //
    // A run killed and resumed (docs/75 sections 12-13) is one run under one run id: run_resume goes on with the run - not a
    // new run, not a second run_start - and the resumed floor is entered again, as it is played again from its start. Read
    // from a whole log (Runs, Events), the play between the checkpoint and the kill is dropped: the climb went on from the
    // checkpoint, so that play was lost, and counting it would count a floor's altars and chests twice.
    public static class AchievementTelemetry
    {
        // A line's moments the reader reads, as RunTelemetry and TelemetrySession write them.
        public const string RunStart = "run_start";
        public const string RunResume = "run_resume";
        public const string RunEnd = "run_end";
        public const string RunInterrupted = "run_interrupted";
        public const string ExtractChoice = "extract_choice";
        // boss_end's keys for a gate boss's fight (RunTelemetry, docs/76 section 3.1): the health its own blows took, and its
        // slams that landed.
        public const string BossHarm = "boss_harm";
        public const string BossSlamHits = "boss_slam_hits";
        public const long MaxSlamHits = 1000;
        // A run evolves each of its weapons once at most; a damaged run_end's count is read no further than this.
        public const long MaxEvolutions = 100;

        // One telemetry line: the envelope (session, seq, run, event, the wall clock t and the session clock st) and every
        // field's JSON token as written. A line is a flat object of strings, numbers, true, false and null (TelemetryJson);
        // anything else does not parse.
        public sealed class Line
        {
            private readonly Dictionary<string, string> _tokens;
            private readonly List<string> _keys;

            public string Session { get; }
            public long Sequence { get; }
            // Null outside a run.
            public string Run { get; }
            public string Event { get; }
            // The session's clock in seconds (st); NaN without one.
            public double SessionSeconds { get; }

            private Line(Dictionary<string, string> tokens, List<string> keys, string session, long sequence, string run, string name,
                double sessionSeconds)
            {
                _tokens = tokens;
                _keys = keys;
                Session = session;
                Sequence = sequence;
                Run = run;
                Event = name;
                SessionSeconds = sessionSeconds;
            }

            // Every key in the line's order, the envelope's included.
            public IReadOnlyList<string> Keys => _keys;

            // A key's JSON token as written ("\"floor_ember_halls\"", "2", "1.500", "true", "null"); null for no such key.
            public string Token(string key) => _tokens.TryGetValue(key, out string token) ? token : null;

            public bool Has(string key) => _tokens.ContainsKey(key);

            // A string field; null for a missing key, JSON null or a value that is not a string.
            public string Text(string key)
            {
                string token = Token(key);
                return token != null && token.Length >= 2 && token[0] == '"' ? Unquote(token) : null;
            }

            // A number field; NaN for a missing key, JSON null or a value that is not a number.
            public double Number(string key)
            {
                string token = Token(key);
                return token != null && token.Length > 0 && (token[0] == '-' || (token[0] >= '0' && token[0] <= '9')) &&
                       double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                    ? value
                    : double.NaN;
            }

            public long Integer(string key, long fallback)
            {
                double value = Number(key);
                return double.IsNaN(value) || value < long.MinValue || value > long.MaxValue ? fallback : (long)value;
            }

            public bool Flag(string key) => Token(key) == "true";

            // A line as TelemetryJson writes it; false for a line cut short, one that is not a flat object, or one without
            // its envelope (a session, a sequence of 1 or more and an event name).
            public static bool TryParse(string text, out Line line)
            {
                line = null;
                if (text == null)
                    return false;
                var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
                var keys = new List<string>();
                int i = 0;
                SkipSpace(text, ref i);
                if (i >= text.Length || text[i] != '{')
                    return false;
                i++;
                SkipSpace(text, ref i);
                if (i < text.Length && text[i] == '}')
                {
                    i++;
                }
                else
                {
                    while (true)
                    {
                        SkipSpace(text, ref i);
                        int keyStart = i;
                        if (!SkipString(text, ref i))
                            return false;
                        string key = Unquote(text.Substring(keyStart, i - keyStart));
                        SkipSpace(text, ref i);
                        if (i >= text.Length || text[i] != ':')
                            return false;
                        i++;
                        SkipSpace(text, ref i);
                        int valueStart = i;
                        if (!SkipValue(text, ref i) || tokens.ContainsKey(key))
                            return false;
                        tokens[key] = text.Substring(valueStart, i - valueStart);
                        keys.Add(key);
                        SkipSpace(text, ref i);
                        if (i < text.Length && text[i] == ',')
                        {
                            i++;
                            continue;
                        }
                        if (i < text.Length && text[i] == '}')
                        {
                            i++;
                            break;
                        }
                        return false;
                    }
                }
                SkipSpace(text, ref i);
                if (i != text.Length)
                    return false;

                var probe = new Line(tokens, keys, null, 0, null, null, double.NaN);
                string session = probe.Text("session");
                string name = probe.Text("event");
                long sequence = probe.Integer("seq", 0);
                if (string.IsNullOrEmpty(session) || string.IsNullOrEmpty(name) || sequence < 1)
                    return false;
                string run = probe.Text("run");
                line = new Line(tokens, keys, session, sequence, string.IsNullOrEmpty(run) ? null : run, name, probe.Number("st"));
                return true;
            }

            private static void SkipSpace(string text, ref int i)
            {
                while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\r' || text[i] == '\n'))
                    i++;
            }

            private static bool SkipString(string text, ref int i)
            {
                if (i >= text.Length || text[i] != '"')
                    return false;
                for (i++; i < text.Length; i++)
                {
                    if (text[i] == '\\')
                    {
                        i++;
                        continue;
                    }
                    if (text[i] == '"')
                    {
                        i++;
                        return true;
                    }
                }
                return false;
            }

            // A string, a number, true, false or null; an object or an array is not a telemetry field.
            private static bool SkipValue(string text, ref int i)
            {
                if (i >= text.Length)
                    return false;
                char c = text[i];
                if (c == '"')
                    return SkipString(text, ref i);
                foreach (string word in Words)
                {
                    if (string.CompareOrdinal(text, i, word, 0, word.Length) == 0)
                    {
                        i += word.Length;
                        return true;
                    }
                }
                int start = i;
                while (i < text.Length && (text[i] == '-' || text[i] == '+' || text[i] == '.' || text[i] == 'e' || text[i] == 'E' ||
                                           (text[i] >= '0' && text[i] <= '9')))
                    i++;
                return i > start && double.TryParse(text.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out _);
            }

            private static readonly string[] Words = { "true", "false", "null" };

            // A JSON string token's text (RFC 8259's escapes).
            private static string Unquote(string token)
            {
                if (token.IndexOf('\\') < 0)
                    return token.Substring(1, token.Length - 2);
                var builder = new StringBuilder(token.Length);
                for (int i = 1; i < token.Length - 1; i++)
                {
                    char c = token[i];
                    if (c != '\\' || i + 1 >= token.Length - 1)
                    {
                        builder.Append(c);
                        continue;
                    }
                    char e = token[++i];
                    switch (e)
                    {
                        case 'b':
                            builder.Append('\b');
                            break;
                        case 'f':
                            builder.Append('\f');
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        case 'u' when i + 4 < token.Length - 1 &&
                                      int.TryParse(token.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code):
                            builder.Append((char)code);
                            i += 4;
                            break;
                        default:
                            builder.Append(e);
                            break;
                    }
                }
                return builder.ToString();
            }
        }

        // Line by line, as the lines are written (the phone) or read (a log): the current run's lines become its moments; a
        // line of no run or of another run is passed over. run_start begins a run; run_resume goes on with the run it names
        // (the one being read, or, read alone as the phone does after a kill, a new feed under its id) and enters its floor
        // again at the next room_start.
        public sealed class Reader
        {
            private readonly Action<AchievementEvent> _sink;
            private AchievementRunFeed _feed;
            // The run's active seconds from its floors cleared (floor_complete's active_sec, which restarts at each).
            private double _alive;
            // The run's game time in ms: the session's clock (st) from the part's first line, after the parts before it. It is
            // not the run's active seconds: choices, pauses and time in the background run on in it. No trigger fed from the
            // telemetry has a window today; one that does needs active seconds here first.
            private long _partBase;
            private double _partStart = double.NaN;
            private long _lastMs;
            private bool _enterAgain;

            public Reader(Action<AchievementEvent> sink)
            {
                _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            }

            public void Read(Line line)
            {
                if (line == null)
                    throw new ArgumentNullException(nameof(line));
                if (line.Event == RunStart && line.Run != null)
                {
                    _feed = new AchievementRunFeed(line.Run, line.Text("hero_id"), line.Text("relic_id") != null, _sink);
                    _alive = 0;
                    _partBase = 0;
                    _lastMs = 0;
                    _partStart = line.SessionSeconds;
                    _enterAgain = false;
                    _feed.Started(0);
                    return;
                }
                if (line.Event == RunResume && line.Run != null)
                {
                    if (_feed == null || _feed.RunId != line.Run)
                    {
                        // The run's start is not in what was read (the phone after a kill, or its part rotated away): the
                        // relic it carried is not known, so its extracts are read as without one, and what it did before is not
                        // known, so the feed is partial: no run-wide "none of X" is granted from it.
                        _feed = new AchievementRunFeed(line.Run, line.Text("hero_id"), false, _sink, partial: true);
                        _alive = 0;
                        _lastMs = 0;
                    }
                    _partBase = _lastMs;
                    _partStart = line.SessionSeconds;
                    _enterAgain = true;
                    return;
                }
                if (_feed == null || line.Run != _feed.RunId)
                    return;

                long ms = Ms(line);
                switch (line.Event)
                {
                    case "room_start":
                        Enter(line, ms);
                        break;
                    case "altar_taken":
                        _feed.TookAltar(ms);
                        break;
                    case "chest_opened":
                        _feed.OpenedChest(ms);
                        break;
                    case "forge_selected":
                        _feed.UsedForge(ms);
                        break;
                    case "ability_used":
                        _feed.Cast(line.Text("ability_id"), ms);
                        break;
                    case "upgrade_selected":
                        _feed.Picked(line.Text("upgrade_id"), line.Integer("stacks", 0), ms);
                        break;
                    case "pit_eruption":
                        _feed.Erupted((int)line.Integer("enemies_killed", 0), line.Flag("hero_burnt"), ms);
                        break;
                    case "boss_end":
                        BossEnd(line, ms);
                        break;
                    case "swarm_exit":
                        _feed.WalkedOut(line.Number("seconds"), ms);
                        break;
                    case "floor_complete":
                        if ((int)line.Integer("floor_index", _feed.Floor) != _feed.Floor)
                            Enter(line, ms);
                        double floorSeconds = line.Number("active_sec");
                        if (!double.IsNaN(floorSeconds) && floorSeconds > 0)
                            _alive += floorSeconds;
                        _feed.Survived(_alive, ms);
                        _feed.ClearedFloor(ms);
                        break;
                    case RunInterrupted:
                        // The part's end; the run may go on in a later launch (run_resume).
                        _feed.Survived(Math.Max(_alive, Seconds(line)), ms);
                        break;
                    case RunEnd:
                        _feed.Survived(Math.Max(_alive, Seconds(line)), ms);
                        string result = line.Text("result");
                        if (result == "extracted")
                        {
                            double health = line.Number("hero_hp"), maximum = line.Number("hero_max_hp");
                            _feed.Extracted(!double.IsNaN(health) && maximum > 0 && health < maximum * .25, ms);
                        }
                        for (long i = Evolutions(line); i > 0; i--)
                            _feed.Evolved(ms);
                        _feed.Ended(result == "defeat", ms);
                        _feed = null;
                        break;
                }
            }

            // A gate boss's fight (docs/76 section 3.1): since boss_end carries boss_harm and boss_slam_hits, its own blows on
            // the hero are read - hurt or not, each of its slams that landed - and its fall says the harm was read. A line
            // without them (a hall arena's boss, a log older than the keys) feeds the fall alone, the harm not read.
            private void BossEnd(Line line, long ms)
            {
                string boss = line.Text("enemy_id");
                double harm = line.Number(BossHarm);
                bool harmRead = !double.IsNaN(harm) && line.Has(BossSlamHits);
                if (harmRead)
                {
                    if (harm > 0)
                        _feed.HurtByBoss(ms);
                    // A fight's slams number in the tens; a damaged count is read no further than MaxSlamHits.
                    for (long i = Math.Min(line.Integer(BossSlamHits, 0), MaxSlamHits); i > 0; i--)
                        _feed.Slammed(boss, ms);
                }
                if (line.Text("result") == "defeated")
                    _feed.FelledBoss(boss, harmRead, ms);
            }

            private void Enter(Line line, long ms)
            {
                int floor = (int)line.Integer("floor_index", 0);
                if (floor < 1 || (floor == _feed.Floor && !_enterAgain))
                    return;
                _enterAgain = false;
                _feed.EnteredFloor(floor, line.Text("floor_id"), ms);
            }

            // A count past a long's range is damaged too, and reads as none (Integer).
            private static long Evolutions(Line line) => Math.Min(line.Integer("evolutions", 0), MaxEvolutions);

            private static double Seconds(Line line)
            {
                double seconds = line.Number("active_sec");
                return double.IsNaN(seconds) ? 0 : seconds;
            }

            private long Ms(Line line)
            {
                if (!double.IsNaN(line.SessionSeconds) && !double.IsNaN(_partStart) && line.SessionSeconds >= _partStart)
                    _lastMs = Math.Max(_lastMs, _partBase + (long)Math.Round((line.SessionSeconds - _partStart) * 1000));
                return _lastMs;
            }
        }

        // The engine's events of a log's lines (any order, any files; a line read twice, its session and seq, is read once;
        // a line that does not parse is skipped), run after run in the order they began.
        public static List<AchievementEvent> Events(IEnumerable<string> lines)
        {
            var parsed = new List<Line>();
            foreach (string text in lines)
            {
                if (Line.TryParse(text, out Line line))
                    parsed.Add(line);
            }
            var events = new List<AchievementEvent>();
            var reader = new Reader(events.Add);
            foreach (List<Line> run in Runs(parsed))
            {
                foreach (Line line in run)
                    reader.Read(line);
            }
            return events;
        }

        // The log's runs, in the order they began, each as one climb: its own session's lines (its id is
        // "<session>-<ordinal>", TelemetrySession.BeginRun), then each resumed part - a later session's lines under its id
        // from that session's first run_resume on - in the order they began (docs/75 section 13). Its own session is first
        // whatever the wall clock says: the phone's clock may have gone back before the resume. A later session's line
        // under the id with no run_resume before it (reward_result "left", docs/58 7.3) is not the run's.
        //
        // At each run_resume (it goes on at floor F), the part before keeps its lines up to its checkpoint below F (the gate's
        // Descend: extract_choice "descend" at floor F-1) - or, a resumed part killed again before that gate, up to its own
        // run_resume; failing both, every line of floor F or deeper is dropped. The rest was played again from the checkpoint.
        public static List<List<Line>> Runs(IEnumerable<Line> lines)
        {
            // Each session's lines by seq, a line read twice once; the sessions in the order they began (their first line's
            // wall clock, then their id).
            var sessions = new Dictionary<string, SortedDictionary<long, Line>>(StringComparer.Ordinal);
            var firstTime = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Line line in lines)
            {
                if (!sessions.TryGetValue(line.Session, out SortedDictionary<long, Line> session))
                    sessions[line.Session] = session = new SortedDictionary<long, Line>();
                if (!session.ContainsKey(line.Sequence))
                    session[line.Sequence] = line;
            }
            foreach (KeyValuePair<string, SortedDictionary<long, Line>> session in sessions)
            {
                foreach (Line line in session.Value.Values)
                {
                    firstTime[session.Key] = line.Text("t") ?? string.Empty;
                    break;
                }
            }
            var order = new List<string>(sessions.Keys);
            order.Sort((a, b) =>
            {
                int byTime = string.CompareOrdinal(firstTime[a], firstTime[b]);
                return byTime != 0 ? byTime : string.CompareOrdinal(a, b);
            });

            // Each run's parts, its own session's first and then in session order; a run's place is its first part's.
            var parts = new Dictionary<string, List<List<Line>>>(StringComparer.Ordinal);
            var ownParts = new Dictionary<string, int>(StringComparer.Ordinal);
            var place = new Dictionary<string, (int session, long line)>(StringComparer.Ordinal);
            var runs = new List<string>();
            for (int s = 0; s < order.Count; s++)
            {
                string id = order[s];
                var resumed = new HashSet<string>(StringComparer.Ordinal);
                var partOf = new Dictionary<string, List<Line>>(StringComparer.Ordinal);
                foreach (Line line in sessions[id].Values)
                {
                    if (line.Run == null)
                        continue;
                    bool own = line.Run.Length > id.Length + 1 && line.Run.StartsWith(id + "-", StringComparison.Ordinal);
                    if (!own && line.Event == RunResume)
                        resumed.Add(line.Run);
                    if (!own && !resumed.Contains(line.Run))
                        continue;
                    // Every run_resume opens a part: a second one in one session (a restore that failed and loaded again), or
                    // one in the run's own session (a test's kill keeps the session), so the play before it is cut as any
                    // other part's.
                    if (!partOf.TryGetValue(line.Run, out List<Line> part) || (line.Event == RunResume && part.Count > 0))
                    {
                        part = new List<Line>();
                        partOf[line.Run] = part;
                        if (!parts.TryGetValue(line.Run, out List<List<Line>> list))
                        {
                            parts[line.Run] = list = new List<List<Line>>();
                            runs.Add(line.Run);
                        }
                        if (own)
                        {
                            ownParts.TryGetValue(line.Run, out int before);
                            list.Insert(before, part);
                            ownParts[line.Run] = before + 1;
                            if (before == 0)
                                place[line.Run] = (s, line.Sequence);
                        }
                        else
                        {
                            list.Add(part);
                            if (list.Count == 1)
                                place[line.Run] = (s, line.Sequence);
                        }
                    }
                    part.Add(line);
                }
            }

            runs.Sort((a, b) => place[a].CompareTo(place[b]));
            var result = new List<List<Line>>(runs.Count);
            foreach (string run in runs)
            {
                List<List<Line>> list = parts[run];
                var joined = new List<Line>();
                for (int p = 0; p < list.Count; p++)
                {
                    List<Line> part = list[p];
                    Line next = p + 1 < list.Count && list[p + 1].Count > 0 && list[p + 1][0].Event == RunResume ? list[p + 1][0] : null;
                    joined.AddRange(next == null ? part : BeforeCheckpoint(part, (int)next.Integer("floor_index", 0)));
                }
                result.Add(joined);
            }
            return result;
        }

        // A part's lines that stand once the climb goes on at floor resumedAt (Runs).
        private static List<Line> BeforeCheckpoint(List<Line> part, int resumedAt)
        {
            int cut = -1;
            for (int i = part.Count - 1; i >= 0 && cut < 0; i--)
            {
                Line line = part[i];
                if (line.Event == ExtractChoice && line.Text("choice") == "descend" && line.Integer("floor_index", 0) == resumedAt - 1)
                    cut = i;
            }
            if (cut < 0 && part.Count > 0 && part[0].Event == RunResume)
                cut = 0;
            if (cut >= 0)
                return part.GetRange(0, cut + 1);
            var kept = new List<Line>(part.Count);
            foreach (Line line in part)
            {
                if (line.Integer("floor_index", 0) < resumedAt)
                    kept.Add(line);
            }
            return kept;
        }
    }
}

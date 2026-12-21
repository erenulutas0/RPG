# The closed test's report (docs/73 tasks 32 and 65)

It reads the game's own telemetry from many phones and writes one Markdown page against docs/59 section 5's gates, and, on
request, the owner's dashboard: one HTML page in Turkish.

    dotnet run --project Tools/TelemetryReport -c Release -- <folder of phones> [page.md] [page.html]
    dotnet test Tools/TelemetryReport/Tests -c Release

**Input.** Each subfolder of `<folder>` is one phone: a pull from `Tools/Device/Pull-DeviceEvidence.ps1`, or a copy of a phone's
`telemetry` folder.
- Every `*.jsonl` under it is read. Lines are deduplicated on (session, seq), as DevicePull does, so a batch written into two rotated files
  counts once; lines that are cut or broken are counted and skipped.
- A `logcat*.txt` beside the files gives the phone's frame times (FrameTimeProbe's `[Perf] window` lines). The telemetry holds none.

**The page.** Every share is printed with its count, `n of m (x %)`, never alone; a test checks it. The page has:
- builds (`app_version`, development);
- retention D1, D7 and D30 by first-open day on Europe/Istanbul days. A phone is back on a day it began a play session, by a launch
  (`session_start`) or a return that started a new one (`play_session`). Each day is counted only for phones old enough to have it by
  their own pull's date, the `yyyyMMdd` of the pull folder's name (`device-yyyyMMdd-HHmmss`, the PC's clock; a phone pulled twice takes
  the later). A folder that names no date is cut off at the latest session begun in any phone's files;
- play session length (from `play_session`) and play sessions begun a day, launches and returns, against 6-10 minutes and 2-4 a day;
- a climb killed and resumed in a later launch (`run_resume`, docs/75 section 13) is one run: begun by its `run_start`, ended by its
  one `run_end`; the page counts such runs and their resumes;
- each phone's first run, step by step;
- deaths by floor and killer;
- the achievements (below);
- frame times by phone;
- reward offers seen and taken;
- the questions docs/59 asks that today's events cannot answer.

**The achievements** (task 65). Each phone's lines go through the game's own adapter and engine (`AchievementTelemetry`,
`AchievementEngine`, compiled by `AchievementRules/`), so the report counts as the phone would.
- For each achievement: the phones that earned it on their first-open day, by D7 and in their first hour of play, all together and
  by first-open day. A hero's achievement counts only the phones that played that hero.
- "By D7" counts only phones old enough for it, "first hour" only phones that played an hour. The hour is the run's clock, with
  its choices and pauses, without the background and without the play a kill lost.
- Beside them, docs/76 section 4's simulated players, read from the document at the build. The two are compared on the share of
  single runs whose own events grant it, and called different only when the phones' whole 90 % interval lies outside the
  simulated cohorts' range.

**The dashboard** (a file named `.html`) is one file with nothing fetched, for a phone or a desk, light or dark. It names no phone,
pull folder, session or run. It shows retention, the first session step by step, run lengths, deaths by floor and killer, heroes, weapons
(taken of offered, and victories of the runs that carried them), achievements, and the sessions cut short and lines lost. Each bar's
share has its count, and each chart its table.
- **The first session** is read only from phones whose `first_open` is in their files; the page says how many are not. The phone keeps
  about three files of 256 KB, so a phone played long and pulled once, late, has lost it: pull the testers early and often.
- **Crashes** are not in the telemetry. The page counts sessions that ended in neither the background nor a closed run, the
  phone's last session left out.
- Achievement names are docs/83's drafts.
- A sample from made-up phones: `TELEMETRY_SAMPLE_OUT=<folder> dotnet test Tools/TelemetryReport/Tests -c Release`.

**The tests** use generated phones with known answers:
- a phone that returns on days 2 and 8;
- one that opens at 22:30 UTC, which is the next Istanbul day;
- one whose clock jumps a day mid-session;
- two builds;
- a rotated pair of files with three lines in both;
- a cut last line and a broken line;
- an empty folder;
- a phone with no ended session;
- a day of one launch and two returns (three play sessions);
- a phone back the next day by a return alone (an active day);
- two pulls dated by their folders, one too early for D7;
- a climb killed on floor 2 and resumed in a later launch;
- a phone that earns achievements on day 1, day 3 and day 10, and one pulled too early for D7, with the dashboard's numbers for both;
- a phone whose first launch is not in its files;
- the numbers below, read again from the samples.

**Run on `Tools/CombatChecks/DeviceSamples`** (two real pulls from 2026-11-12, schema 1, trimmed), it reads 1 phone, 3 sessions and 51
lines, and 17 `[Perf]` windows. The two pulls share a session, so they are one phone pulled twice (task 38), its 3 lines in both read once. Its
four whole runs earn seven achievements, all on the day read.

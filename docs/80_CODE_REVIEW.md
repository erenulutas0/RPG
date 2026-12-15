# 80 - A review of the game's code (2026-12-15)

docs/73 task 34: bugs a player would meet, not style. Five sections, one PR each. This branch holds section (b); section (a) (Save, Economy,
Progression, Monetisation) is in its own PR, and the lead joins the page as they merge. Each finding has its file and line, what the player
(or the owner) would see, how sure it is and how it was checked. Each fix comes with a test that failed before it
(`Tools/CombatChecks/CodeReview*Tests.cs`).

## (b) Analytics and Localisation

Nothing here is a bug a player sees on screen. The four findings are what the owner would read wrong in the closed test's telemetry, and one
latent Turkish text bug. All four files are compiled by `Tools/CombatChecks`.

| # | Where | What would be seen | How sure | How checked | Fix |
|---|---|---|---|---|---|
| b1 | `Analytics/FileTelemetryStore.cs` `Append` (the rotation in a batch), with `TelemetryLog.Flush` | A batch that crosses the 256 KB rotation and fails at it (a full disk: the old file filled, the rename done, the new file's write refused) had its first lines on disk in `events.1.jsonl`; the log retried the whole batch, so those lines were written again in `events.jsonl`. DevicePull drops repeated (session, seq) pairs, so its pages were right; raw counts and any other reader counted them twice | Sure: reproduced | `AFailedRotationDoesNotWriteItsBatchTwice`: a folder where the rotated file must go makes the move fail; A was in both files | The store keeps the bytes of the last append that failed part-way; a retry that begins with them skips them |
| b2 | `FileTelemetryStore.cs` `Append` (seeks to the end and writes) | A power cut or a killed write leaves the file without its last newline; the next launch's `session_start` was glued to the fragment, the merged line did not parse, and that launch had no `session_start` (app version, platform, launch ordinal) | Possible on a phone (no fsync); the effect is sure | `ATornLastLineDoesNotSwallowTheNextLaunchsFirst` | Once a store, before its first append, a file that does not end with a newline gets one: the fragment stays a broken line of its own |
| b3 | `Analytics/TelemetryLog.cs` `Enqueue` (a full buffer drops the oldest line), `TelemetrySession.Start`, RunTelemetry's firsts | `first_open` (and `first_death`, `first_basma`) are saved as taken before their line reaches the disk. While writes fail (another process holds the file, a full disk) and 512 more lines come, the buffer dropped its oldest line: the install's only `first_open`, so its cohort line was gone for good | Possible; reproduced with a small buffer | `AFirstIsNotTheLineTheFullBufferDrops` | A first is enqueued as kept: a full buffer drops the oldest other line |
| b4 | `Localisation/LocTable.cs` `Unquote` | Any cell that began and ended with `"` was read as a spreadsheet's quoting, so a Turkish line `"Ateş" ve "Buz"` would show `Ateş" ve "Buz`. No row has that shape today; `LocalisationChecks` compares the English column with the code, so only a Turkish cell would slip | Sure that it would; latent today | `QuotesThatAreTheTextStay` (a spreadsheet's `"Altın ""bol"""` still reads `Altın "bol"`) | A cell is unquoted only when no single quote stands inside it |

**Not fixed, said plainly:** b3 still loses a first when the app is killed before any write of it succeeds, since the counter was saved as taken.
Writing the first again on the next launch would trade a lost line for a doubled one. That is the owner's choice, and LifetimeTelemetry's comment
says "written twice, never lost", which is not quite true.

**Looked at and left out, each refuted:**
- Culture formatting: every number goes through the invariant culture, and keys are checked by character range.
- Days and the Istanbul day: the client computes none; `t` is UTC.
- Sequence numbers across launches: each launch has a new session id.
- The device clock: documented until the Android boot clock is on.
- Consent: the files are local only.
- Growth: capped at 3 × 256 KB and 512 lines.
- Turkish endings after a number: no Turkish cell has an apostrophe suffix after a placeholder.
- Turkish casing: `Loc.UpperFor` / `LowerFor` handle İ and ı.
- A language switch, the BOM, a tab inside a cell: each is handled and tested.

**What was read.**
- In full: every file of `Analytics/` and `Localisation/` but RunTelemetry and the interfaces, including their `Unity/` folders.
- About 250 of RunTelemetry's 2,040 lines: its begin, tick, pause, end, death and anvil events.
- Not read: the interfaces, RunTelemetryContext, the rest of RunTelemetry, and the scene list. Whether lines are lost when the app is backgrounded
  outside a gameplay scene is not known.

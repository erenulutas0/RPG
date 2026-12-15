# Attack on lists two and three (docs/73 task 38, 2026-12-15)

The server's part of list two was attacked in task 25 (PR "server 25"). This is the game side: tasks 27, 28, 32, 33, 36 and 37. The method:
- a hostile read of each branch against `origin/main`;
- a failing test first for each finding;
- the fix on the attacked task's own branch, so each lands with its task. Each commit is titled "attack 38 on <task>".

| # | Task | Finding | How sure | Done |
|---|---|---|---|---|
| 1 | 27 | **A resumed floor can copy its items.** `RunBank.OnItemDropped` deposits an item the moment it drops, and the resumed floor replays the same loot stream from the gate's index, so the same item is deposited again. A farm | Sure (code) | **Not fixed:** the fix is in `Economy/`, outside 27's files. docs/75 has two proposals, and until then the scene must not resume a floor on which an item dropped |
| 2 | 27 | **The checkpoint store resumed the furthest-down copy of any run.** An older run's checkpoint in the backup beat a new run's first gate | Sure | **Fixed:** the newest good copy's run, then that run's furthest copy (test first). The scene clears at a fresh run's start |
| 3 | 27 | A copy that failed to open was cleared with the bad ones | Sure (code) | **Fixed:** nothing is removed after an open failure. The test guards it but did not fail on Windows, where a locked file cannot be deleted |
| 4 | 27 | A kill between the gate's deposit and the checkpoint's write banks the gate again | Sure (order) | **Proposed** in docs/75: write the checkpoint first, then a deposit idempotent by the gate |
| 5 | 28 | **A group counter with no group pooled the whole run.** Hits carry no cast id today, so "in one cast" meant "in one run" for eleven achievements | Sure | **Fixed:** group counters count only events of a group (test first: Hammer Time was granted over three casts) |
| 6 | 28 | A newer build's save section is not read; the older build then grants again and writes over it | Low (only if the section's version moves without the profile's) | Noted |
| 7 | 28 | A window can stop expiring if game time goes backwards (a per-floor clock, a resume) | Low (depends on the scene's clock) | Noted: feed one monotonic run clock |
| 8 | 32 | **One phone pulled twice was two phones**, its lines and deaths counted twice | Sure | **Fixed:** pulls sharing a session are merged, each line once; the root's own files only (test first) |
| 9 | 32 | `"st":1e400` threw `FormatException` and ended the report; one line from a clock thrown ahead made every cohort "mature" with nobody back | Sure | **Fixed:** numbers past range read as none; the last day is the latest session start (tests first) |
| 10 | 33 | **The only lifetime copy changed on the disk wrote `first_open` again** | Sure | **Fixed:** a copy failing its check counts as unreadable, so every first stays taken (test first) |
| 11 | 36 | The plural check missed case endings ("{0} düşmanlara") and numbers written out | Sure | **Fixed:** wider, number placeholders only (test first; the first version flagged "{weapon} vuruşları", right as it is) |
| 12 | 37 | `MineLaid`'s comment gave its units as milli-units; the core writes milli-units x Precision | Sure | **Fixed** (comment) |
| 13 | 37 | The Anvil's pin is caught at the strike, so it dazes a foe whose dash or riposte turns the blow away | Sure (code) | Noted: as burn stacks and Shield Rush already work. docs/74 says those blows are turned away, so the lead's call |

**Dropped, each refuted:**
- 27: the checksum (damage, not tampering), parsing (nothing throws), another game version (refused).
- 28: sequence wrap and run-id reuse (a long; unique ids), a null target (ignored), overflow.
- 33: one changed byte (FNV-1a changes), a BOM or trailing space.
- 37: blows per tick (worst case 12 of 16), determinism, the hash, the replay.
- 32: deep nesting (caught), envelope-named fields.

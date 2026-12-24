# 117 - A daily board for the trial: a design (LIST-6 task 89, 2026-12-24)

Players would compare their score of the day: every try of a day plays the same seed (docs/89 section 1), so "who did it best
today" is a natural question. This page weighs how a score could be believed, and recommends one way. **No code.**

## 0. What there is to build on

- **The trial** (docs/89): one kind, one goal and one seed a day, from the phone's local date; the goal is met or not. Hero and weapon
  are lent for the run; **the player's own gear, skills and relic stay** (section 1).
- **The server** (docs/73 section 2): accounts with a random id and a drawn name, no free text, "the server decides" the ranked arena
  because a result the phone reports cannot be believed; the Open arena (with gear) stays on the phone for that reason.
- **The game's run is not repeatable from its inputs on another machine.** The scene steps its rules by the phone's frame time
  (`Time.deltaTime`), and a measurement of the same seeds at 30-120 frames a second (task 73, on the lead's branch) ended a few per
  cent apart in harm, gold and seconds; the simulation (`Tests/Support`) is a 1/60 s mirror for research, not the scene.

So a score of the day is the phone's word about a run that depends on its own save. That decides most of what follows.

## 1. What the score is

A trial run's goal is met or not; for a board, a number among the met: **the seconds the run took to meet the goal** (lower is
better), with the floors cleared as a tie-break. Only met tries count; the best try of the day is a player's score. The day is the
trial's own (its seed's day), so a player in another time zone plays the same board's day.

## 2. Three ways to believe a score

### A. Replay from the inputs (the server plays the run again)

The phone records the run's inputs (the stick each frame, the cards, the skills' presses) and sends them; the server plays the same
seed with them and keeps the score it finds.
- **Needs:** a run that is the same on every machine: the scene stepped at a fixed 1/60 s with the frame time only drawing (a rewrite
  of `EncounterController`'s and the services' stepping: every weapon's clock drops the part of a frame it overran), the floor's rules runnable on the server (today only
  the arena's duel core is), the player's gear and relic sent and believed (they live in an editable save), and every Unity-side
  behaviour (physics-free motion, the views' timings) kept out of the rules. The recording: about 60 stick samples a second, a 5-minute
  floor about 18,000 frames, some 30-60 KB a run compressed.
- **Cost:** the largest by far: months of the game's core, a server running full floors (seconds of CPU each), storage for
  recordings. **Who cheats:** a player with a modded save (better gear) still wins: the replay believes the gear it is sent.
  **Deletion:** recordings are personal data tied to the id; deleted with the account.

### B. Check what is possible (the server judges the claim)

The phone sends its claim (seconds, floors, the goal's count, the hero, the gear's power) and the server refuses what cannot be:
seconds under the fastest a pilot ever met the goal in (docs/89's `DailyTrialResearch` gives the distribution per kind), a kill count
past the floor's spawns, a level past the experience the floor holds, gear above the profile's reachable power.
- **Cost:** small: one endpoint, one table, bounds per kind read from the research and kept with `TrialCalendar.Version`.
- **Who cheats:** a careful cheater who stays inside the bounds (a time 10 % better than the best honest run, a better sword). The top
  of a public board would be theirs within days; the middle would be honest.
- **Deletion:** a row per player and day; deleted with the account; the board shows drawn names only.

### C. Friends only (nobody to cheat for)

Scores go up as in B, but each player sees only the boards of the people they chose: by an invite code shown on their account page
(the server already makes ids and names; a code is a short random token the player can renew), or later the Play Games friends list.
A public "top 100" is not shown.
- **Cost:** B's, plus a link table (two ids) and the code's endpoints.
- **Who cheats:** a friend, against friends who know them. The bounds of B still stop the absurd.
- **Deletion:** the account's rows and links go; a friend's board loses the line.

## 3. Recommended: C, with B's bounds, and A never for this

The board's point is a shared day among people who talk about it; a public ranking of an unverifiable, gear-dependent score would be
won by the few who edit their saves and would make the honest top feel worthless. C keeps the fun with almost no attack surface, and
costs little more than B. A is the only honest public board, and it costs the game's core; it is not worth it for a daily card.

**What to decide first (the owner):** whether the trial needs a board at all before the release (docs/89 ships without one; the
server is not on the release's path, docs/55).

## 4. Tasks, with sizes (for C with B's bounds)

| # | Task | Where | Size |
|---|---|---|---|
| 1 | Wire objects: a score (day, kind version, seconds, floors, goal count, hero), a board's line (drawn name, score), an invite code | `Server/src/Contracts` | S |
| 2 | Bounds per trial kind and goal from `DailyTrialResearch`, versioned with `TrialCalendar.Version`, with a test that reads the research's table | `Server/src/Rules` | M |
| 3 | `POST /v1/trial/score` (the best of the day kept; refused past the bounds, with a stable code), `GET /v1/trial/board?day=` (the player and their friends) | `Server/src/Host` | M |
| 4 | Invite codes: make, renew, add a friend by code, remove one; a limit of friends (50) | Host + Rules | M |
| 5 | Store: two tables (scores by day, friend links), retention (scores kept 30 days), deletion and export cover them | Host storage | S |
| 6 | `THREATS.md` rows (a forged score, a code guessed, a friend spammed) each with its test | `Server/` | S |
| 7 | The client's calls (`ArenaClient`), retried as the others | `Server/src/Client` | S |
| 8 | Privacy texts: the friends' boards show drawn names and scores; nothing else | `docs/store`, `Server/PRIVACY.md` | S |
| 9 | The game's screen: the board under the trial's card, the code on the account page | the game (the lead's) | M |

S under a day, M one to three days. Without 9 the rest is the server's alone and can be built and tested on this machine, as the arena
was.

## Özet

- Günün denemesinde herkes aynı tohumu oynuyor; skorlar karşılaştırılmak isteniyor.
- Skora güvenmenin üç yolu: (A) sunucunun koşuyu girdilerden yeniden oynaması, (B) imkânsız skorları reddetmek, (C) yalnız arkadaşlar arası tablo.
- A pahalı ve yine de hileye açık: oyun kare hızına göre değişiyor ve oyuncunun eşyası düzenlenebilir kayıtta duruyor.
- B ucuz ama kurallar içinde kalan hileci genel tablonun tepesini alır.
- Öneri: C (davet koduyla arkadaş tablosu) + B'nin sınırları; herkese açık ilk 100 yok.
- 9 iş, çoğu küçük; sunucu tarafı bu makinede kurulup test edilebilir, ekran liderin.
- Önce karar: sürümden önce bir tablo gerekli mi (deneme onsuz da çıkıyor).

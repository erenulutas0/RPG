# Cryptforge arena server

The server of docs/55's phases P1a and P2: accounts, a backup of the save, and the ranked arena against other players'
saved heroes, decided by the server. The work list and the rules of the work are `docs/73_SERVER_PLAN.md`. Nothing here
is deployed; it is built and tested on one machine.

## Layout

| Path | What | Target |
|---|---|---|
| `src/Contracts/` | the wire objects: plain classes with public camelCase fields, so Unity's `JsonUtility` reads them | netstandard2.1, C# 9 |
| `src/Rules/` | accounts, ladder, seasons, matchmaking; no ASP.NET, no SQL. References the game's arena core, never copies it | net10.0 |
| `src/Host/` | the ASP.NET Core minimal-API process: endpoints, the store, migrations, admin commands | net10.0 |
| `src/Client/` | what the game uses to talk to the server: `ArenaClient`, transport / JSON / clock / storage behind interfaces | netstandard2.1, C# 9 |
| `tests/` | NUnit tests, including the host over real HTTP on a free local port | net10.0 |
| `tools/Drill/` | the update drill (task 21) | net10.0 |
| `tools/Console/` | the arena console: every screen of `INTEGRATION.md` through `ArenaClient` (task 24) | net10.0 |
| `tools/Load/` | the load generator: whole days of play (task 14), or each endpoint on its own | net10.0 |
| `tools/LeagueSim/` | twelve weeks of the league rules (task 18) | net10.0 |
| `tools/BigDb/` | a database of 4.5 million fights (task 20) | net10.0 |
| `tools/Soak/` | weeks of play at speed, looking for what grows (task 35) | net10.0 |

The duel is the game's own: `src/Rules` references `Tools/UnityCompileCheck/Arena/Cryptforge.Arena.csproj`, which
compiles `Assets/_Project/Scripts/Arena/` exactly as Unity does (netstandard2.1, no engine).

## Build, run, test

From the repository root (the .NET 10 SDK; packages come from the machine's NuGet cache):

    dotnet test Server -p:NuGetAudit=false
    ASPNETCORE_ENVIRONMENT=Development dotnet run --project Server/src/Host

Then `GET /healthz` answers `{ "status": "ok", "rulesVersion": 2, "rulesHash": "1AF9F58A1ED37422" }` (today's table;
`Server:Rules` picks another), and in a
development run `GET /v1/dev/duel` plays one fixed duel with the core (the first match of the game's pinned batch).
Outside Development that endpoint does not exist.

## The store

One SQLite file (`Server:Database`, default `.data/arena.db` under the host's content root; `Server/.gitignore` keeps
`.data/` out of git). Every piece of SQL sits behind `IStore` (`src/Rules/Storage.cs`), implemented once by
`SqliteStore` (`src/Host/Storage/`). A request is one `Read` or `Write` call, and one call is one transaction.

- **Migrations** are numbered in `src/Host/Storage/Migrations.cs`; the database's `PRAGMA user_version` is the last one
  applied, each migration runs in its own transaction with the bump, and the host migrates at start. Never edit a
  shipped migration: add the next one. A database newer than the server is refused.
- A migration that rebuilds a table is marked `RebuildsTables`: it runs with foreign keys off (SQLite's own procedure;
  the pragma cannot change inside a transaction) and runs `PRAGMA foreign_key_check` before it commits.
- **WAL**, `synchronous=NORMAL`, foreign keys on every connection, `STRICT` tables.
- **Writes** begin `IMMEDIATE`; a request waits for the write lock up to `Server:StorePatienceMs` (default 10 s), then
  the host answers 503 `busy`. Reads run on a WAL snapshot and are not blocked by a writer.

## Endpoints

| Method and path | Body / answer | Since |
|---|---|---|
| `GET /healthz` | `HealthReply`: the process lives | 01 |
| `GET /readyz` | `HealthReply` when the store reads and no stop has begun, else 503 | 64 |
| `POST /v1/handshake` | `HandshakeRequest` -> `HandshakeReply`, or 426 `update_required` | 02 |
| `POST /v1/accounts` | -> 201 `CreateAccountReply` (player id, secret shown once, drawn name) | 04 |
| `POST /v1/sessions` | `SessionRequest` -> `SessionReply` (token for 24 h), or 401 | 04 |
| `POST /v1/sessions/play-games` | `PlayGamesRequest` -> `SessionReply` for the linked account, or 401 (`play_games_unlinked` when the code is good and no account is linked to it) | 04, 178 |
| `DELETE /v1/sessions` | revokes the caller's token -> 204 | 04 |
| `DELETE /v1/sessions/all` | revokes every session of the player -> 204 | 16 |
| `POST /v1/account/secret` | `RenewSecretRequest` (current secret, new one made on the phone) -> 204; old secret and every session end; resendable | 16 |
| `GET /v1/account` | -> `AccountReply` | 04 |
| `POST /v1/account/name` | a new name from the word list, three times a UTC day (docs/311) -> `AccountReply` | 04 |
| `POST /v1/account/play-games` | `LinkPlayGamesRequest` (a code, and the secret for a new link) -> `AccountReply`, 401, or 409 `play_games_taken` | 04, T58 |
| `DELETE /v1/account` | `DeleteAccountRequest` (the secret, or a code of the linked Play Games account) deletes every row of the player -> 204, or 401 | 05, T58 |
| `GET /v1/account/export` | -> `AccountExport` (account, saves, defence, fights) | 05 |
| `PUT /v1/save` | `SaveUploadRequest` -> `SaveUploadReply`, or 409 `SaveConflictReply` with both headers | 06 |
| `GET /v1/save`, `GET /v1/save/{revision}` | -> `SaveDownloadReply`, or 404 | 06 |
| `GET /v1/save/history` | -> `SaveHistoryReply` (the newest five, newest first) | 06 |
| `PUT /v1/arena/defence` | `DefenceRequest` -> `DefenceReply`, or 422 `invalid_build` | 07a |
| `GET /v1/arena/defence` | -> `DefenceReply`, or 422 `no_defence` | 07a |
| `GET /v1/arena/tickets` | -> `TicketsReply` (five a UTC day) | 07a |
| `GET /v1/arena/opponents` | -> `OpponentsReply` (the current offer's unfought cards), or 422 `no_defence` | 09b |
| `POST /v1/arena/opponents/refresh` | -> a new `OpponentsReply` | 09b |
| `POST /v1/arena/fights` | `FightRequest` + `Idempotency-Key` header -> `FightReply` | 07b |
| `GET /v1/arena/league` | -> `LeagueReply` (season, week, league, the group's table with rivals marked) | 10b |
| `GET /v1/arena/claims` | -> `ClaimsReply` (rewards not collected yet) | 10b |
| `POST /v1/arena/claims/{claimId}/collect` | -> `ClaimView` (idempotent: marked once, answered every time) | 10b |
| `GET /v1/arena/fights/{fightId}` | -> `FightReply` (its two players only, else 404) | 07b |
| `GET /v1/arena/fights[?cursor=]` | -> `FightHistoryReply`: 50 a page, newest first, and `nextCursor` ("" after the last); the export stays whole | 07b, 17 |
| `GET /v1/dev/duel` | `DevDuelReply` (Development runs only) | 01 |
| `POST /v1/dev/store-probe` | takes the write lock and counts players (Development runs only) | 03 |

Signed-in calls send `Authorization: Bearer <token>`. A token that is unknown, malformed, revoked or past its 24 hours,
or whose player is gone, is 401 `unauthorized` - every refusal reads the same.

Every error is an `ErrorReply` `{ "code": "...", "message": "..." }`; the codes and their HTTP statuses are in
`src/Contracts/Errors.cs` and `src/Host/ApiErrors.cs`. A code never changes meaning once shipped. An unknown path is
404 `not_found`; an unhandled failure is 500 `internal` with no internals in the message.

The wire objects for tasks 03-09 (accounts, sessions, export, save backup, defence, tickets, opponents, fights,
history) are declared in `src/Contracts/` ahead of their endpoints, so the phone's side can be written against them.

CI: `.github/workflows/server.yml` runs the same `dotnet test` on pull requests and pushes that touch `Server/`, the
arena core or the workflow, with a read-only token and a sparse checkout.

## The core pin

`CoreIdentityTests` pins the default table's version (2), their content hash (`1AF9F58A1ED37422`) and the fingerprint of
the game's fixed batch of 50 best-of-three duels (`0E7077FD7DB78B0E`), the same values the game's `ArenaBuildTests` and
`DuelCoreTests` pin. A change to the core moves the game's pins first; this test then fails until the server's pins
in `src/Rules/CoreIdentity.cs` move with them. So the phone and the server can never drift silently.

## Limits

`Server:Limits:*` - `PerAddress` (300 a minute), `PerToken` (120 a minute), `AccountsPerAddressAtOnce` (30) and
`AccountsPerAddressPerHour` (10: one more every six minutes, docs/270), `AccountsPerNetworkPerHour` (150), `SessionsPerAddress` (20 a minute), `RequestSeconds` (15), `MaxBodyBytes` (1 MB);
for the save's own path `SaveSeconds` (240), `SavesAtOnce` (256) and `SavesAtOncePerAddress` (32), see "A save at 32 kbit/s"; counted by the store for
each player and UTC day, `UploadsPerDay` (20) and `NamesPerDay` (3, docs/311). An
IPv6 caller is its /64. Account creation also gives each IPv6 /48 a looser budget of its own,
`AccountsPerNetworkPerHour` (task 42, review of 2026-12-17): a mobile carrier's players share a /48. A /64's refused
requests spend none of it. `MaxDatabaseMb` (20,480): new accounts stop at 90 % of it, save uploads
at 100 %; see "The disk" below. The threat model, with the test that covers each attack, is `Server/THREATS.md`.

### The disk

The ceiling reads the pages in use (`page_count` less `freelist_count`), not the file. The disk the database takes is
the file's high-water mark plus the WAL:
- **The file never shrinks.** SQLite reuses freed pages but gives none back without `VACUUM`. Once retention or a deletion
  frees room, the ceiling clears, while the file keeps its largest size.
- **Fights go on past the ceiling.** Only new accounts and uploads stop, so the file can grow beyond `MaxDatabaseMb`. Plan
  the disk for the ceiling plus the fights of the days an operator needs to make room.
- **The WAL comes on top.** It stays near 4 MB under SQLite's automatic checkpoints (task 14). A long read, such as an
  online backup, holds the checkpoint back, and the WAL grows meanwhile.

## Runbook

The machine itself, from an empty Linux machine (service, proxy and certificate, daily backup, alarms, log limits, updates):
`Server/deploy/README.md`; its cost and the law on where the data lies: docs/116.

Every command runs against the database without starting the server (`--db <path>`, or `Server__Database`, or
`.data/arena.db` in the current folder). Stop the server before a restore; everything else can run beside it.

    dotnet run --project Server/src/Host -- admin backup backups/arena-2026-12-14.db   # online, consistent, checked
    dotnet run --project Server/src/Host -- admin restore backups/arena-2026-12-14.db  # server stopped; --create for a new path, --delete-again below
    dotnet run --project Server/src/Host -- admin retention                            # fights > 90 days, unused accounts > 30 days, saves only > 90 days without a sign-in or upload, idle > 400 days
    dotnet run --project Server/src/Host -- admin replay <fightId>                     # re-run a stored fight, compare the fingerprint
    dotnet run --project Server/src/Host -- admin find-player "True Fox"               # accounts by display name or part of it; "A player asks for deletion" below
    dotnet run --project Server/src/Host -- admin show-player <playerId>               # one account: is it still used?
    dotnet run --project Server/src/Host -- admin delete-player <playerId>             # everything of one player
    dotnet run --project Server/src/Host -- admin abuse-report 7                       # leads for a person, never a ban
    dotnet run --project Server/src/Host -- admin season                               # the season and week; closes ended weeks
    dotnet run --project Server/src/Host -- admin stats                                # schema, players, fights, size

**Before an update, the old build's server may still be running.** `admin backup` copies any schema this build
understands and never migrates; every other command but `restore` refuses an older schema and says so.

**When the machine itself is gone:** `Server/deploy/arena-back.sh` goes from an empty machine to a running server with the newest whole backup by
one command, and with `--here FOLDER` it does the same on any computer as practice (docs/265).

**After a restore:**
- The replaced database is kept as `<db>.before-restore` (then `-2`, `-3`): no kept copy is ever written over. It holds
  players' data; delete it once the restored one is known good. To undo a restore, restore that copy.
- Everything goes back to the backup's moment: a session signed out since works again until its 24 hours end, a renewed
  secret is the old one again (a phone with a Play Games link recovers, one without reads `Lost`), and save uploads since
  are gone (the phone's next one is a conflict, and the player chooses).
- Accounts deleted since are back. The command counts them; `--delete-again` deletes them, and is right only when the
  replaced database was whole.

**The machine's clock** is the arena's: days, weeks, seasons and retention read it. A clock set a year ahead closes weeks and
deletes accounts. Check that it is synchronised (NTP) before the server starts, and take a backup first after moving it.
- **A week closed early** (the clock jumped over Monday 00:00 and was set back) stays closed and has paid. What is fought in the
  rest of it counts for the week after, and the league page shows that week.
- **The daily deletion waits a day** when the wall clock and the machine's own counter disagree by more than ten minutes, or when
  a start finds the clock three days or more from the one it trusted last (kept in the database, so a restart does not forget
  it; a server that was off for that long waits too). The log has an error line and `job_failures` rises. The day begins anew at
  each start. It is for looking at the clock: once it has passed, whatever the clock then says is believed. `admin retention` by
  hand does not wait.
- **One day deletes a tenth of the accounts at most** (five at least), by hand too. If more are due, the rest waits for the next days
  with an error line and an alarm each day. So a wrong clock that nobody looked at costs a tenth, not all. A crowd of a month ago
  that never played takes a few such days: then the alarm is only that.
- **An account made while the clock stood in the past** is due as soon as the clock is right: the day's wait is all it has. Nobody has
  met this; the machine's own time service keeps the clock from starting before the last time it knew.

**A start that is refused** says so in one line on the error stream (`error: ...`), ends with 1 and, but for the last line of this table, changes nothing in the file:

| The line says | What it is | What to do |
| --- | --- | --- |
| "it is there but empty" | a cut file, or a disk that was full when it was made. A server that took it for a new one would greet every player as a stranger | restore a backup; on a machine where the server has never run, delete the file |
| "it is damaged" | pages are missing or do not hang together (`PRAGMA quick_check`: 0.7 s on a file of 440 MB in the disk's cache; a file larger than the memory takes as long as the disk needs to read it, and the log says so first) | keep the file, restore a backup |
| "newer than this server's" | an older build on a newer database | run the newer build |
| "the disk is full" | no room for the log | make room (above) |
| "another program keeps it locked" | an admin command, or another copy of the server | end it |
| "the file or its folder cannot be written" | the file is another user's (a restore run as root), or the disk went read-only | give the file **and the `-wal` and `-shm` files beside it** to the server's user (on Linux they were made with the file's old rights); look at the disk |
| "the disk does not read or write it" | a bad sector, a disk gone | look at the disk, then restore a backup |
| "address already in use" | another copy of the server. If this build is the newer one, it has migrated the database already | end it, and start the newer build |

A path with no file at all is a new server's: it starts, with a warning that names the path, since a mistyped setting looks the same.

**What a bad evening costs** (`BadLuckTests`): a fight on a full disk is answered `storage_full`, takes no ticket and is paid once
when it is sent again; a season's end cut by a full disk or a kill goes on at the week it had reached and pays each player once;
two copies on one file start and close a season together without paying twice (their rate limits are each their own, so it is not
a way to run); a backup taken in the middle of a season's end holds whole weeks.

The server itself: `Server:Logging=json` writes one JSON line per request (route template, status, milliseconds;
nothing personal) to the console; `GET /metricz` (on its own loopback port, `Server:MetricsPort`; off by default) gives the counters and the last 1,024 requests' P50
and P95. A `MetricsPort` that is also a public port stops the start; one that is not a port, or is asked for but not
bound (Kestrel's own endpoints replace the urls), is a warning at the start, on the error stream when the log is off; the retention job runs daily (`Server:RetentionJob=false` turns it off); the league closer every minute.
`OperationsTests.EveryAdminCommandRuns` runs each command above, and `RestoreDrillTests` the worst day: a backup taken
under load, the database destroyed, the backup restored, the players going on.

`/healthz` is for whatever restarts the process, `/readyz` for whatever sends it traffic. Restarting on `/readyz` would turn a
busy disk into an outage.

**Settings** (`Server:*`) are checked at the start. A value that cannot be read (a limit of "5 GB") stops it with the name;
a name no one reads, and `FakePlayGames` outside Development, are warnings.

### A player asks for deletion and cannot sign in

For a player who lost the phone and has no Play Games link (PRIVACY.md section 3). One who can still open the arena, or has
the link, deletes the account in the game: answer with that.

`admin find-player "<name or part of it>"` lists at most 20 accounts, a whole name first, and says when there are more. Case
does not matter, and i, İ, I and ı are one letter. A row is: player id, name, created, last sign-in, Play Games linked,
saves, fights. `admin show-player <playerId>` adds when the last save was uploaded and when the player last began a fight.
Both only read, beside a running server or on a backup. Neither shows a secret, a token, a hash, the rating or an opponent.
Times are UTC.

1. **Ask** these, all at once, and never say which answer was wrong or what the server holds:

   | Question | What it is worth |
   |---|---|
   | The player id, or the display name as exactly as you remember it | Finds the account; proves nothing. Every opponent sees both |
   | In which month did you start with the arena? | Counts: nobody else sees it. Right within a month of `created` |
   | When did you last play it? | Counts: nobody else sees it. Right within about two weeks of the latest of the three dates |
   | Had you linked Play Games? | Counts only against: "no" to a linked account does not fit; "yes" means the game can delete it |

   Hero, weapon, league, wins and losses prove nothing: opponents and the league group see them. Never ask for the secret,
   an e-mail's password, an identity document or a payment receipt: the server has nothing to compare them with.
2. **It fits** when exactly one account has the name and both dates are right. Two accounts with one name: only the dates
   decide, and if they fit both, neither is deleted. An account used since the letter was written does not fit.
3. **Answer the same whether it fits or not:** if what was written fits an account, that account is deleted after 14 days
   unless it is used meanwhile; if it fits none, the account goes by itself once it is no longer played (30, 90 or 400 days,
   PRIVACY.md); whoever still has the game can keep the account by opening the arena.
4. **Note** the player id and the day of the answer where the letters are kept, not the letter's text beside the id.
5. **After 14 full days**, `admin show-player <playerId>` again. If the last sign-in, the last upload or the last fight begun
   is later than the letter, the owner is playing: do not delete, and close the request. A token lives 24 hours, so an account in
   use shows a new sign-in well within the wait. Otherwise `admin delete-player <playerId>`, at once after looking.
6. **Forget** the note. Backups from before still hold the account until they rotate; after a restore, look at the requests
   carried out since that backup.

There is no `delete-player --after 14d`, on purpose (decisions log).

### Updating the server (task 21)

1. **Back up** (`admin backup`), as above.
2. **Stop it gracefully**: Ctrl+C, SIGTERM, or the service manager's stop. The listener closes; the requests in flight finish
   within `Server:StopSeconds` (30 by default); the league closer and retention end; then the WAL is folded into the
   database. The log says `stopped: the WAL is folded into the database`. A kill or a crash skips all this and loses
   nothing committed: the next start reads the WAL.
3. **Start the new build.** It migrates the schema forward. It refuses, before writing a byte, a file it does not
   understand:
   - not SQLite;
   - a schema newer than its own (an older build started on a newer database);
   - tables that are not what its migrations make at the file's version.
   The refusal names the file and why. Then run the right build, or restore a backup.
4. **A rules change** is `Server:Rules`:
   - `current`, the two heroes' table, is the default;
   - `release` is the first release's, version 6, the one the phone fights under (docs/74 section 15);
   - `six` is docs/74's table;
   - `shared` is docs/74 section 11's, the six heroes with docs/70's shared weapons (research's until the lead ships it).
   Phones on the other table get 426 `update_required` for new fights. A fight already made is still answered by its key
   under either table. `admin replay` re-runs a match under the table it was fought under.

**The drill**, one command: a running server is updated under load while clients retry, a rules change and a season's
turn fall in the same minute, and every answer is checked against the database.

    dotnet run --project Server/tools/Drill -c Release -- 200 4 8                        # 200 players, 4 fights each, 8 s down
    dotnet run --project Server/tools/Drill -c Release -- 200 4 8 E:/server-tmp/drill hard  # the stop cuts connections

Its exit code is 0 only when no fight is missing, doubled or unanswered. Results: see the PR of task 21. `DrillTests`
runs both stops with 40 players. The "hard" stop is `StopAsync` with its wait cancelled, inside the drill's own
process: Kestrel cuts the connections with requests in flight, but the process lives on and the stop's callbacks run.
It is not a process kill. A real kill inside an open write is `StoreTests.AKilledProcessLeavesNoHalfWrittenFight`,
which kills a process of its own (`tests/CrashWriter`).

## Load (task 14)

`Server/tools/Load` runs the real host in-process on a loopback port, on a clock it moves a day at a time, with
every simulated player an `ArenaClient` (the game's own client) over HTTP. Each day each player asks for an offer
before each of its five fights, a fifth upload a 2 KB save, and once a week each reads its league.

    dotnet run --project Server/tools/Load -c Release -- 2000 7 1,8,32    # players, days, concurrent players

Measured on the development machine (12 logical cores, NVMe, Windows, .NET 9 Release; client and server share the
machine), 2,000 players over 7 days, 70,000 fights per row, latency of the fight call as the client sees it:

| Concurrent | Fights/s | P50 ms | P95 ms | P99 ms | Failed |
|---|---|---|---|---|---|
| 1 | 607 | 0.9 | 1.5 | 11.7 | 0 |
| 8 | 730 | 5.6 | 17.3 | 20.7 | 0 |
| 32 | 700 | 22.2 | 37.9 | 43.9 | 0 |

- **Database growth:** 189.6 MB for 70,000 fights, 2,000 players, their 2,800 saves (5.7 MB) and a week of leagues:
  about **2.6 KB a fight** (event log 0.9 KB compressed, two build sides 0.4 KB, the rest rows and indexes). The WAL
  stays near 4 MB (SQLite's automatic checkpoints keep up). With the 90-day retention, 10,000 players fighting five
  times a day would hold about 4.5 million fights, about 12 GB.
- **The first bottleneck is the single writer.** Every fight is one write transaction, and SQLite allows one writer at
  a time: throughput stays at 600-730 fights a second from 1 to 32 concurrent players, and only latency grows. One
  fight holds the lock for about 1.4 ms, of which 0.23 ms is the simulation and the log's encoding
  (`LoadRun.CoreCost`: 0.13 ms and 0.10 ms) and the rest is SQL and the commit.
- **Fixed along the way.** The first runs had 591 fights a second and a P99 of 588 ms at 32 concurrent: waiting writers
  met at SQLite's lock, where the driver polls with sleeps. Writers of one process now queue on a gate in
  `SqliteStore.Write`, which brought P99 to 44 ms. Asking for an existing offer was a write; it is now a read
  (half of all write transactions before).
- **What 700 fights a second means:** a day of five fights for 10,000 players is 50,000 fights, about 70 seconds of
  writer time. If it ever matters, the next steps are to simulate outside the lock (re-checking the ticket and the
  offer inside it) and to batch several fights into one transaction.
- **Not measured:** a network between client and server (TLS, distance), a slower disk such as a small VPS, more than
  2,000 players (offers scan the nearest by rating with an index), and runs longer than a week.

### The first evening (2026-12-28, docs/270)

    dotnet run --project Server/tools/Load -c Release -- evening phones=5000 addresses=1000,100,30 speed=240 fights=0

Phones that open the game for the first time within some hours, half of them on a bad net (800 ms, one call in ten lost), each asking for an
account, a session, a defence and its fights; `mobile` is the share of them behind the carriers' `addresses`. The clock runs `speed` times as fast, and
the limits with it.

### Each endpoint on its own (2026-12-22)

    dotnet run --project Server/tools/Load -c Release -- endpoints 2000 32 4    # players, concurrent callers, seconds each

The same machine (12 logical cores, NVMe, Windows, .NET 9 Release, client and server together), 32 callers on loopback,
2,000 players, 4 seconds a row. **It was not idle:** other work filled its cores that night, so the runs had above-normal
priority. An earlier build of the same night at normal priority gave a quarter to nine tenths of these rates. Read them as
orders of magnitude.

| Endpoint | Requests/s | P50 ms | P99 ms | Max ms | Requests | Failed |
|---|---|---|---|---|---|---|
| `GET /healthz` | 66,559 | 0.3 | 2.5 | 336 | 266,278 | 0 |
| `GET /readyz` | 61,233 | 0.3 | 4.7 | 51 | 245,141 | 0 |
| `POST /v1/handshake` | 75,873 | 0.2 | 3.2 | 73 | 303,509 | 0 |
| `POST /v1/sessions` | 6,096 | 3.1 | 23.3 | 28 | 24,404 | 0 |
| `GET /v1/account` | 39,097 | 0.5 | 5.1 | 34 | 156,403 | 0 |
| `POST /v1/account/name` | 14,937 | 1.7 | 8.4 | 35 | 59,766 | 0 |
| `PUT /v1/arena/defence` | 7,355 | 3.7 | 12.4 | 25 | 29,450 | 0 |
| `GET /v1/arena/tickets` | 40,032 | 0.5 | 5.1 | 41 | 160,205 | 0 |
| `PUT /v1/save (16 KB)` | 2,360 | 10.3 | 28.7 | 55 | 9,458 | 0 |
| `GET /v1/save (16 KB)` | 11,818 | 2.8 | 9.7 | 49 | 47,300 | 0 |
| `GET /v1/save/history` | 29,137 | 0.8 | 5.0 | 53 | 116,601 | 0 |
| `GET /v1/arena/opponents (new)` | 3,777 | 7.4 | 20.2 | 23 | 2,000 | 0 |
| `GET /v1/arena/opponents` | 17,497 | 1.1 | 7.4 | 52 | 70,006 | 0 |
| `offer + POST /v1/arena/fights` | 587 | 53.1 | 84.4 | 114 | 2,375 | 0 |
| `GET /v1/arena/fights/{id}` | 20,058 | 1.0 | 6.5 | 52 | 80,247 | 0 |
| `GET /v1/arena/fights` | 12,245 | 2.0 | 11.6 | 53 | 48,998 | 0 |
| `GET /v1/arena/league` | 6,613 | 4.6 | 14.5 | 45 | 26,464 | 0 |
| `GET /v1/arena/claims` | 29,597 | 0.7 | 5.8 | 33 | 118,543 | 0 |
| `GET /v1/account/export` | 10,809 | 2.1 | 13.7 | 64 | 43,245 | 0 |
| `POST /v1/arena/opponents/refresh` | 3,537 | 8.4 | 18.2 | 60 | 14,181 | 0 |
| `GET /v1/arena/defence` | 34,486 | 0.6 | 5.0 | 62 | 137,956 | 0 |
| `POST /v1/accounts` | 12,212 | 1.4 | 18.0 | 36 | 48,863 | 0 |
| `DELETE /v1/account` | 138 | 229.7 | 262.8 | 265 | 581 | 0 |

Not measured: the calls a player makes once or that end the caller's session (a new secret, a Play Games link, a sign-out),
and a claim's collect.

- **The first bottleneck is still the single writer.** Reads and calls without the store answer 6,600-76,000 a second. The
  writes line up behind one lock: a fight about 590 a second with its offer, a 16 KB save 2,360, a new offer 3,500-3,800.
- **Longest holds of the lock:** closing a week with about 2,000 players in it 39 ms; retention's past days 38 ms; deleting a
  player 7-30 ms, because every offer of the day is searched for its id (2,000 offers here, at their longest). If they
  grow in line with the players (not measured), 10,000 would make them some 200 ms, 200 ms and up to 150 ms.
- **A stuck writer no longer stops the reads** (THREATS.md T49). With 256 writes waiting on a lock held from outside, the
  slowest `/healthz` took 6 ms. Before, 200 waiting writes held it for 55 s. On one or two cores that was not true at
  first: see the last column below.
- **Who runs the queued writes** decides how the server does on a small or a busy machine. Fights a second at 32 callers
  (five fights for each of 200 players, 400 in the last row), and the P99 of a read beside them; medians of three runs in
  turn. "Blocking" is the way before the queue, "pool" the queue on a thread of the thread pool, "own" the server now.

  | Machine | Blocking | Pool | Own | Read P99: blocking / pool / own | Slowest read, lock held 8 s elsewhere |
  |---|---|---|---|---|---|
  | 1 core | 231 | 227 | 221 | 163 / 130 / 47 ms | 8.1 s / 1.2-3.8 s / 65-105 ms |
  | 1 core, 2 busy threads beside it | 75 | 78 | 93 | 519 / 386 / 90 ms | |
  | 2 cores | 258 | 269 | 332 | 153 / 23 / 39 ms | 8.1 s / 2.3-4.2 s / 19-38 ms |
  | 2 cores, 4 busy threads beside it | 87 | 99 | 226 | 520 / 85 / 148 ms | |
  | 12 cores, other work, normal priority | 231 | 147 | 329 | 110 / 18 / 21 ms | |

  - The server was pinned to the cores and had `DOTNET_PROCESSOR_COUNT` set; the first four rows ran above normal priority,
    as the busy threads did. The measuring tool was a throw-away and is not in the repository.
  - The thread goes before the others (`ThreadPriority.AboveNormal`) when there is more than one core. At normal priority
    the own thread did about as well as the pool's beside busy threads. On one core the raised priority was worse (119-145
    fights a second in three runs, against 209-223), so it is not raised there.
  - .NET ignores thread priorities on Linux, by its documentation. There, expect the reads' gain and not the raised
    priority's; **not measured**.
  - The price: a lone caller's fight takes 5-6 ms instead of 3-4, two hand-overs between threads. The thread waits 5 s for
    the next write, since starting one took 30 ms on this machine: without that wait the lone fight took 23 ms.
  - At below-normal priority nothing could be told: 11 of 15 runs, of every kind, were not done in 90 s beside the
    machine's other work.
  - Tried and dropped: up to 16 queued writes in one transaction, each in a savepoint. It was not clearly faster than
    the pool's queue in any setup (212, 72, 246 and 88 against 204, 73, 261 and 99 in the first four rows, four runs each).
- The table of endpoints above is from before the own thread.
- **`secure_delete`** showed no cost that could be told from the noise.
- **The tools' own bug:** since the limit of 150 new accounts an hour for a network, the load run, the drill and the soak
  stopped at their 151st player. They now lift every caller's limit through `ServerSettings.LiftCallerLimits`.

## Leagues over twelve weeks (task 18)

`Server/tools/LeagueSim` plays the league rules (`Leagues`: groups of up to 50 in the order players first fight, rivals
below 20 at their weekly targets, the top fifth up with at least 10 points, the bottom fifth down, a soft reset every
four weeks, the weekly boosters) for players of known strength and uneven diligence:

    dotnet run --project Server/tools/LeagueSim -c Release -- 12 18 30,300,5000    # weeks, seed, sizes

It is not the duel. A fight's winner is drawn from the two strengths (a logistic of their difference, standard normal
strengths, draws 2 %). A rival is a player of strength 0. The foe is someone of the same league that week two times in
three and a rival one time in three. Diligence: a fifth fight once a week, three tenths one fight a day, three tenths
every ticket on four days, a fifth every ticket every day. Seed 18 + size. It runs in about two seconds.

##### 30 players, 12 weeks

- The strongest tenth (3): 0 % reach the top league in 12 weeks.
  one a day: 0 of 2;  four days, every ticket: 0 of 1;

Players by league after the week's close (and, in brackets, the groups that played in that league during the week):

| Week | League 0 | League 1 | League 2 | League 3 | League 4 |
|---|---|---|---|---|---|
| 1 | 24 (1) | 6 (0) | 0 (0) | 0 (0) | 0 (0) |
| 4 | 25 (2) | 5 (1) | 0 (0) | 0 (0) | 0 (0) |
| 5 | 20 (0) | 9 (2) | 1 (0) | 0 (0) | 0 (0) |
| 8 | 26 (2) | 4 (1) | 0 (0) | 0 (0) | 0 (0) |
| 9 | 22 (1) | 7 (1) | 1 (0) | 0 (0) | 0 (0) |
| 12 | 25 (2) | 3 (0) | 2 (1) | 0 (0) | 0 (0) |

- Moves a player over 12 weeks (the season's reset not counted apart): mean 2.8; 50 % turn round twice or more (up then down then up), 27 % four times or more.

| Diligence | Players | Seals a week | Scrolls a week | Final league (mean) |
|---|---|---|---|---|
| once a week (1 days x 1) | 6 | 0.00 | 0.00 | 0.0 |
| one a day (7 days x 1) | 9 | 0.00 | 0.08 | 0.0 |
| four days, every ticket (4 days x 5) | 9 | 0.06 | 0.58 | 0.2 |
| every ticket (7 days x 5) | 6 | 0.06 | 0.67 | 0.8 |


##### 300 players, 12 weeks

- The strongest tenth (30): 20 % reach the top league in 12 weeks, the median at week 7, the first at week 6.
  once a week: 0 of 5;  one a day: 0 of 9;  four days, every ticket: 2 of 12;  every ticket: 4 of 4;

Players by league after the week's close (and, in brackets, the groups that played in that league during the week):

| Week | League 0 | League 1 | League 2 | League 3 | League 4 |
|---|---|---|---|---|---|
| 1 | 245 (4) | 55 (2) | 0 (0) | 0 (0) | 0 (0) |
| 4 | 261 (6) | 31 (0) | 5 (1) | 3 (1) | 0 (0) |
| 5 | 217 (6) | 69 (1) | 9 (0) | 5 (2) | 0 (0) |
| 8 | 248 (6) | 34 (1) | 10 (1) | 8 (1) | 0 (0) |
| 9 | 208 (3) | 68 (3) | 13 (0) | 8 (2) | 3 (0) |
| 12 | 241 (5) | 35 (2) | 11 (0) | 13 (2) | 0 (0) |

- Moves a player over 12 weeks (the season's reset not counted apart): mean 2.8; 45 % turn round twice or more (up then down then up), 28 % four times or more.

| Diligence | Players | Seals a week | Scrolls a week | Final league (mean) |
|---|---|---|---|---|
| once a week (1 days x 1) | 60 | 0.00 | 0.02 | 0.0 |
| one a day (7 days x 1) | 90 | 0.00 | 0.01 | 0.0 |
| four days, every ticket (4 days x 5) | 90 | 0.04 | 0.33 | 0.4 |
| every ticket (7 days x 5) | 60 | 0.20 | 0.71 | 1.0 |


##### 5,000 players, 12 weeks

- The strongest tenth (500): 6 % reach the top league in 12 weeks, the median at week 7, the first at week 5.
  once a week: 0 of 87;  one a day: 0 of 152;  four days, every ticket: 1 of 165;  every ticket: 30 of 96;

Players by league after the week's close (and, in brackets, the groups that played in that league during the week):

| Week | League 0 | League 1 | League 2 | League 3 | League 4 |
|---|---|---|---|---|---|
| 1 | 4110 (84) | 890 (16) | 0 (0) | 0 (0) | 0 (0) |
| 4 | 4405 (90) | 497 (8) | 91 (4) | 7 (0) | 0 (0) |
| 5 | 3739 (76) | 1082 (22) | 154 (2) | 21 (1) | 4 (1) |
| 8 | 4249 (86) | 572 (10) | 147 (3) | 32 (3) | 0 (0) |
| 9 | 3620 (69) | 1116 (27) | 209 (3) | 49 (2) | 6 (0) |
| 12 | 4180 (83) | 599 (14) | 175 (4) | 46 (1) | 0 (0) |

- Moves a player over 12 weeks (the season's reset not counted apart): mean 2.7; 44 % turn round twice or more (up then down then up), 26 % four times or more.

| Diligence | Players | Seals a week | Scrolls a week | Final league (mean) |
|---|---|---|---|---|
| once a week (1 days x 1) | 1000 | 0.00 | 0.03 | 0.0 |
| one a day (7 days x 1) | 1500 | 0.00 | 0.03 | 0.0 |
| four days, every ticket (4 days x 5) | 1500 | 0.01 | 0.18 | 0.2 |
| every ticket (7 days x 5) | 1000 | 0.07 | 0.51 | 0.7 |



**What looks wrong (proposed, not retuned):**
1. **The pyramid is a floor.** At 5,000 players four in five end the twelve weeks in league 0, and leagues 3-4 hold about
   1 % of them. Each season's soft reset pushes everyone down one league, and the 10-point floor shuts out anyone who
   fights a few times a week. A player fighting once a day earns about 7-14 points a week at best, so they can never rise.
   Proposal: scale the floor with the league (for example 6 in league 0, 10 above), or count a rival win as 2 in the lowest
   league.
2. **Diligence beats strength.** Of the strongest tenth, "every ticket" players reach the top league about a third of the
   time and the others almost never. That may be intended for a weekly league, but then the top league is a measure of
   time spent, not skill. The hidden rating (Glicko) still matches by skill.
3. **Players yo-yo.** About 45 % of players turn round twice or more in twelve weeks, and about 27 % four times. The bottom
   fifth of a group of 50 drops even when it played well against a strong group. Proposal: only a player who also lost more
   than they won goes down.
4. **Few boosters.** "Every ticket" players earn about 0.07-0.2 Forge Seals and 0.5-0.7 Efsun Scrolls a week; the others
   almost nothing. docs/55 3.5's bound is 2 and 3 a week for the top three of the top league, so the bound is far from
   binding. If boosters are meant to come from the arena, the bands need to reach lower leagues.

## A database of 4.5 million fights (task 20)

`Server/tools/BigDb` builds the database README predicts for 10,000 players fighting five times a day, kept 90 days:
4,550,000 fights over 91 days among 10,000 players. Each fight has a real fight's sides, match and compressed event log.
The tool then measures retention on the day past 90, and the load generator's day (2,000 new players, 8 at once) on
that database:

    dotnet run --project Server/tools/BigDb -c Release -- <folder> 10000 50000 91            # build and measure
    dotnet run --project Server/tools/BigDb -c Release -- <folder> 10000 50000 91 measure 4  # measure a kept one, 4 days on

| Measure | Value |
|---|---|
| Built in | 23.9 minutes (one writer, batches of 20,000 fights) |
| File | **14,227 MB** (about 3.1 KB a fight with the indexes), WAL 4 MB |
| A fight on it (8 at once) | 530-569 fights/s, P50 7.4-7.9 ms, **P95 22-24 ms**, P99 26-28 ms |
| Retention, a day of 50,000 | 19-24 s of batches, never one transaction |
| Retention's longest hold of the write lock | 515 ms with fixed batches of 1,000; 388 ms of 250; **105-132 ms adapting** (below) |

What the first measure found:
- **A missing index.** `fight_keys.fight_id` had none. Each old fight's delete cascaded into a scan of 4.5 million keys,
  and the day of 50,000 ran for hours before it was stopped. Migration 11 adds `fight_keys_fight`. `SchemaTests` now
  requires every foreign key's child column to lead an index.
- **Fixed batches hold the lock too long.** The fights' ids are random, so their rows are spread across a 14 GB file. Even
  250 fights a batch held the lock up to 388 ms. Retention's batch now adapts: it is halved after one batch over 40 ms
  and grown by half after one under 15 ms, between 10 and four times `Server:RetentionBatch` (250).

**The 100 ms goal is missed by 5-32 ms** at the longest. A batch averages 29 ms (50,000 fights in about 670 batches,
19 s). The rare longer batch is almost certainly SQLite's automatic checkpoint, which runs inside a commit once the WAL
passes 1,000 pages. Not tried, so not claimed: turn the automatic checkpoint off during retention and run a passive
checkpoint between batches.

## The server against a model of itself (task 85, 2026-12-24)

`ModelCheckTests` plays random sequences of real HTTP calls by thirty players (a deleted one is replaced), each with two phones:
creating an account, signing in (now and then with a wrong secret), the account's view, a new name, signing out here and
everywhere, a new secret (retried after a lost answer), the save backup (uploads from either phone on the revision it knows,
retries, conflicts, the day's quota of `Limits:UploadsPerDay`, set to 3 in this host so that it is met), downloads of the newest and of a revision, the history, and
deletion. Now and then the clock moves on up to eight hours (sessions expire after 24, days turn) and the host restarts on the
same database. One answer in twenty is lost: the phone goes on from what it knew. A small model predicts every answer's
status and what it holds; the first difference is reported with its seed and step, and the seed plays the same calls again.

- With the tests: seeds 1-3, 1,500 steps each (about 25 s).
- By name: `MODEL_SEED=1 MODEL_STEPS=1000000 dotnet test Server/tests --filter AMillionSteps` (`MODEL_OUT` for its log).
- 2026-12-24, seed 1: **1,000,000 steps, no difference**, 14.4 minutes on one thread: 2,240 accounts, 8,829 deletion calls, 2,015
  restarts, 31,851 clock moves, 89,199 upload calls, 35,867 downloads, 69,655 histories, 158,643 sign-ins, 26,168 new secrets (calls,
  whatever their answer). At the quota of 20 a day it was never met: a UTC day is about 190 steps, a player's one or two uploads.
- Again with the quota at 3, seed 1, 200,000 steps, no difference, 1.8 minutes: 18,108 upload calls of which 179 refused by the
  day's quota (429), 1,798 deletion calls of which 464 deleted (the others a wrong secret or a dead session, refused as predicted).
- A "busy" answer (503: the write lock not had within `StorePatienceMs`, 300 ms in the tests) did nothing, as it says; the phone
  tries again. Two came in the million steps, on a machine loaded by other runs. A first run without the retry stopped at step
  6,287 on one; the same seed replayed found none there.
- Not in the model yet: the arena (defence, tickets, opponents, fights, the league and its claims) and Play Games; the export
  and the handshake; rate limits (lifted here) and the database's ceiling; retention (off here); two phones at once (each call
  ends before the next starts); a renewal with a wrong current secret; malformed bodies. The upload rule is written as the server's
  own (`SaveBackup.Decide`): a fault in the rule itself would be copied, not caught. A busy answer after a write that did commit
  would be hidden for an upload, a name, a sign-in or a new account (a review of this check, 2026-12-24).

## A slow net and a slow disk (LIST-6 task 86)

`Server/tests/SlowNetTests.cs` puts a network between the client (`ArenaClient` over `HttpClientTransport`, its own retries and
backoff) and the real host: half a round trip each way, 1 Mbit/s, and a share of requests or answers lost (a lost answer: the
server did the work, the phone never hears it); every store write is held longer, as a slow disk's fsync would. One player
plays a session: a new account, a 200 KB save, a defence, opponents, three fights, the tickets, the fights' list. The client
gives up on a call after 10 s. `ALossyNetAndASlowDiskFightEachFightOnce` runs with the suite (200 ms, 20 % loss, 100 ms disk,
3 s limit); the table and the slow link are explicit:

    dotnet test Server/tests -c Release --filter "FullyQualifiedName~TheSlowNetsTable"      # about 7 minutes
    dotnet test Server/tests -c Release --filter "FullyQualifiedName~TheSaveOnASlowLink"   # about 2 minutes

| Round trip | loss | disk write | account | save 200 KB | fight (mean) | whole session | calls sent / lost | fights stored / tickets / heard | pending |
|---|---|---|---|---|---|---|---|---|---|
| 50 ms | 0 % | 0 ms | 0.7 s | 2.5 s | 0.1 s | 4 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 50 ms | 0 % | 200 ms | 0.3 s | 2.9 s | 0.3 s | 5 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 50 ms | 10 % | 0 ms | 0.1 s | 2.5 s | 0.1 s | 24 s | 15 / 2 | 3 / 3 / 3 | 0 |
| 50 ms | 10 % | 200 ms | 0.3 s | 13.2 s | 3.7 s | 26 s | 15 / 2 | 3 / 3 / 3 | 0 |
| 200 ms | 0 % | 0 ms | 0.2 s | 2.8 s | 0.2 s | 5 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 200 ms | 0 % | 200 ms | 0.5 s | 3.2 s | 0.4 s | 7 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 200 ms | 10 % | 0 ms | 0.2 s | 2.8 s | 0.2 s | 16 s | 14 / 1 | 3 / 3 / 3 | 0 |
| 200 ms | 10 % | 200 ms | 0.5 s | 3.2 s | 0.4 s | 18 s | 14 / 1 | 3 / 3 / 3 | 0 |
| 800 ms | 0 % | 0 ms | 0.9 s | 4.0 s | 0.8 s | 13 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 800 ms | 0 % | 200 ms | 1.0 s | 4.4 s | 1.0 s | 16 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 800 ms | 10 % | 0 ms | 0.8 s | 4.0 s | 4.3 s | 23 s | 14 / 1 | 3 / 3 / 3 | 0 |
| 800 ms | 10 % | 200 ms | 1.0 s | 14.8 s | 1.8 s | 53 s | 16 / 3 | 3 / 3 / 3 | 0 |
| 3000 ms | 0 % | 0 ms | 3.0 s | 8.4 s | 3.0 s | 42 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 3000 ms | 0 % | 200 ms | 3.7 s | 8.8 s | 3.2 s | 45 s | 13 / 0 | 3 / 3 / 3 | 0 |
| 3000 ms | 10 % | 0 ms | 13.5 s | 8.4 s | 3.0 s | 63 s | 15 / 2 | 3 / 3 / 3 | 0 |
| 3000 ms | 10 % | 200 ms | 3.3 s | 19.2 s | 6.7 s | 75 s | 16 / 3 | 3 / 3 / 3 | 0 |

The player's wait, measured on 2026-12-24 (one session a row, so a row with loss is one draw of the dice):
- **Nothing was ever counted twice.** In every row the server stored three fights for three tickets and the phone heard all
  three; a lost answer was resent with its idempotency key and found the stored fight. Nothing was left pending.
- **Loss costs the backoff, not the round trip.** A lost call waits 0.5, then 1 s, before it is sent again, so at 10 % loss
  a session took 16-26 s on a fast link against 4-7 s without, and 63-75 s at a 3 s round trip.
- **A slow disk only shows with loss**: a write held 200 ms is felt where a lost answer makes the call go round again.
- **On a slow link the server's own limit cuts the save.** At 64 kbit/s (8,000 bytes a second) a 200 KB save takes about
  26 s to send. The host gives a request `Server:Limits:RequestSeconds` (15 s) from its headers to its answer, the body's
  reading included, so a body that comes in slowly is cut at 15 s whatever the phone waits: four attempts, Offline after
  67-68 s, 800 KB of the phone's data spent. With the body held and sent whole (the network's delay alone) or with the
  server's limit at 60 s, it arrives:

| Round trip | link | the body | phone's limit | server's limit | the save | calls sent | session |
|---|---|---|---|---|---|---|---|
| 800 ms | 64 kbit/s | held, then sent whole | 10 s | 15 s | Offline after 44 s | 16 calls sent | 55 s the session |
| 800 ms | 64 kbit/s | held, then sent whole | 40 s | 15 s | Ok after 39 s | 13 calls sent | 50 s the session |
| 800 ms | 64 kbit/s | streamed to the server | 40 s | 15 s | Offline after 67 s | 16 calls sent | 78 s the session |
| 800 ms | 64 kbit/s | streamed to the server | 60 s | 15 s | Offline after 68 s | 16 calls sent | 78 s the session |
| 800 ms | 64 kbit/s | streamed to the server | 60 s | 60 s | Ok after 48 s | 13 calls sent | 59 s the session |

  The cut falls at about the save's size over 15 s: a 16 KB save (the load test's) passes down to about 9 kbit/s, a 200 KB
  one needs about 110 kbit/s, the largest the server takes (`SaveBackup.MaxBytes`, 512 KB) about 280 kbit/s. Mended
  since: the next section. (The table above is as measured before it.)

### A save at 32 kbit/s (LIST-7 task 112)

What was compared, and what was built:

| Way | What it gives | Taken? |
|---|---|---|
| A longer limit for the save's path alone | 200 KB at 32 kbit/s needs 68 s, 512 KB 175 s; every other call keeps its 15 s | **Yes**: `Limits:SaveSeconds`, 240 s, on `PUT` and `GET /v1/save` (a download is cut the same way) |
| A packed save (gzip) | A profile packs to a third and less, so most saves need a third of the time and the data | **Yes**: `SaveUploadRequest.packed` and `size`, sent where it is smaller; unpacked to `size` + 1 bytes and never past 512 KB. The save stored, its hash and its size are the unpacked bytes' |
| The save in parts | A lost connection costs a part, not the save | **No**: the server would keep half-sent saves (a table, their age, their deletion, one more list of a player's data) for the few links where a whole save fails four times |

- **Many slow senders.** Each save on its way holds a connection and up to 2 MB (the body, its base64 and its bytes), so they are
  counted (`SaveSlots`): 256 in all, 32 an address, two a player. Kestrel still drops a body under 240 bytes a second. Nobody
  can shut the others out:
  - A player's third takes the place of that player's oldest, so connections that died without a word cost the player nothing.
  - When all 256 are held, the network that holds the most (an IPv6 /48, an IPv4 /24) gives up its oldest to a newcomer from a
    network that holds at least two fewer. The phone that was cut sends again.
  - Past an address's 32, or when no network has more than its share, the answer is 503 `busy` with `Retry-After: 5`, which the
    client waits out.
- **A stop** waits for the requests in flight, but not for a save that has been on its way for ten seconds: it is cut, and the
  phone sends it again.
- **A download** asks for the headers first, a small call: they give the save's size, so its time limit is this save's and not the
  largest's. On a link that stalls the player hears it in about a minute for a usual save, not in fifteen.
- **The phone's limit goes by the size** (`TransportRequest.TimeoutSeconds`): 10 s and the bytes sent at 3,000 a second, at most
  230 s, below the server's own.
- **Old and new together.** A phone from before the field sends `data` as ever. A new phone at an older server gets 400 for the
  packed save (its `data` is empty) and sends the plain bytes.

Measured on 2026-12-25 (`SaveSlowNetTests.TheSaveAtThirtyTwoKilobits`, by name, 5 minutes): 32 kbit/s, 300 ms round trip, one
call in twenty lost (the request or the answer), seeds 1-40, the real client and host on one machine.

| The save | arrived | calls sent | median | longest |
|---|---|---|---|---|
| 200 KB that gzip makes no smaller | 40 of 40 | 44 | 77 s | 178 s |
| 200 KB as the game writes it | 40 of 40 | 44 | 8 s | 27 s |

200 phones sending 200 KB at 32 kbit/s at once: all 200 arrived, and eight fast players' calls stayed as they were (median 0.3 ms
before and while, 95th percentile 1.0 and 0.7 ms, 99th 2.7 and 2.8 ms). Loss here is a whole call lost, not packets: a real
link with 5 % of its packets lost also slows TCP itself, which this does not show.

### Each limit's reason

As read on 2026-12-24 against the measurements above (the reasons are this reading's, not the original choice's):

| Limit | Value | Why this value |
|---|---|---|
| The client's attempts (`ClientOptions.MaxAttempts`) | 4 | A lost call at 10 % loss arrives within four tries 9,999 times in 10,000; each try past that only spends the phone's data |
| New accounts of one address (`AccountsPerAddressAtOnce`, `AccountsPerAddressPerHour`) | 30 at once, then 10 an hour | A school class, a dormitory and a cafe are one address each. With 10 in a fixed hour half of a class of twenty was sent away for up to an hour (docs/270); in a whole day an address can make 270 instead of 240 |
| The first wait (`FirstDelay`), doubled each try, jittered half to whole | 0.5 s | Long enough that a busy server's queue moves (a fight is 2-8 ms), short enough that a lost packet costs the player under a second |
| The longest wait (`MaxDelay`) | 8 s | A `Retry-After` past it is not waited out: the game says "no connection" rather than freeze for longer |
| The phone's call limit (HttpClient, the test's) | 10 s | Above the server's 99th percentile under load (README "Load") and an 800 ms round trip, below a player's patience; the save is the exception above |
| The server's request limit (`RequestSeconds`) | 15 s | Above the phone's 10 s, so the phone gives up first and resends with the same key; the save has its own |
| The save's limit (`SaveSeconds`; the phone's 10 s + size / 3,000 B/s, at most 230 s) | 240 s | The largest save (512 KB, 700 KB in base64) needs 175 s at 32 kbit/s; the phone gives up before the server |
| The saves on their way at once (`SavesAtOnce`, `SavesAtOncePerAddress`) | 256, 32 | 256 of the largest hold about 500 MB; an address is a household, or a carrier's many players, whose saves mostly take seconds |
| The store's patience (`StorePatienceMs`) | 10 s (300 ms in tests) | A write waiting longer is answered 503 `busy` with `Retry-After`, which the client backs off from. At 10 s it equals the phone's limit, so a phone gives up as the answer comes; harmless (the resend carries the same key) but a patience of 8 s would let the phone hear `busy` |

## Decisions log

- **01.** `WebApplication.CreateSlimBuilder` and no logging providers by default: nothing personal can reach a log line
  before task 13 adds structured logs on purpose. JSON includes fields, because the wire objects are field-only classes
  for `JsonUtility`. 64-bit values are 16 upper-case hex digits. The host tests start the real host on
  `127.0.0.1:0` and talk HTTP to it, because no test-host package is on docs/73's list.
- **02.** Contracts are sealed `[Serializable]` classes with public camelCase fields, scalar / contract / one-dimensional
  array types only, every field initialised (strings to "", arrays empty), so nothing on the wire is null; a reflection
  test (`ContractShapeTests`) enforces it, and a negative test proves the check catches each forbidden shape. Times are
  ISO 8601 UTC strings to the second; hashes are 16 hex digits read in either case. The handshake refuses with 426
  `update_required` on a different wire version, rules version, rules hash or an app below `Server:MinAppVersion`
  (default 0.1); an app version that is not `major.minor[.patch[.build]]` is 400 `bad_request`. Bodies are read by
  `JsonBody.Read` (64 KB default): malformed JSON, a wrong content type or an oversized body become error replies.
- **03.** SQLite through `Microsoft.Data.Sqlite.Core` with the e_sqlite3 bundle (both on docs/73's list). The driver
  retries a busy statement itself up to its connection timeout, so the store's patience is that timeout (whole seconds,
  at least 1) and a still-busy call becomes `StoreBusyException` -> 503 `busy`. `synchronous=NORMAL` under WAL: a killed
  process never loses or tears a committed transaction (tested), a power cut may lose the last commits but never
  corrupts the file; `FULL` is a one-line change if task 14 says the fsync is cheap. The kill tests start
  `tests/CrashWriter` (a small console program, not part of the server) as a real process and kill it inside an open
  transaction, after a commit, and at random moments of a write loop.
- **04.** Player ids are `p` + 32 random hex digits; secrets and tokens 64 random hex digits from
  `RandomNumberGenerator`. The store keeps only their SHA-256 (and the SHA-256 of a linked Play Games id); a secret is
  compared in constant time, and an unknown player costs the same work as a wrong secret. Display names are drawn from
  40 adjectives x 40 nouns x 10,000 numbers; players cannot type one. Play Games sits behind `IPlayGamesVerifier`: the
  fake (`fake-play-games:<id>`) only in Development or with `Server:FakePlayGames=true`, otherwise a verifier that
  accepts nothing - a real one needs a Google project, the owner's decision. Tests prove no secret, token or Play Games
  id appears in any stored column or in any log line at any level.
- **05.** Deleting is one transaction: the player's sessions cascade; a fight only it had a person in (against a rival,
  or against a player already deleted) is removed with its sides; a fight shared with another player stays in that
  player's history with this side's id set to NULL (migration 4 rebuilt `fights` so the side columns are nullable, and
  added the winner and the rival flag). Builds in `fight_sides` are ids only, no name. **Rule for every later table:**
  a row that carries a player's id hangs off `players` with `ON DELETE CASCADE`, or `DeletePlayer` handles it; the
  delete test scans every column of every table at run time, so a table added later is checked without editing it.
- **06.** The save is an opaque blob (1 byte to 512 KB, base64 on the wire) with a revision. An upload names the revision
  it was based on and is stored only when that is still the newest (`SaveBackup.Decide`); otherwise 409 with the
  server's header and the upload's, and the player chooses: download the server's, or upload again on its revision.
  The same bytes on the previous revision are a retry whose answer was lost and answer 200 without a new revision.
  Only the newest five revisions are kept (pruned in the upload's transaction); saves cascade with the account and
  are in the export (headers only).
- **07a.** `RankedBuilds.Check` refuses what the game's resolver would repair: an unknown hero, weapon, skill or line;
  a weapon the hero cannot carry; a skill not the hero's; other than exactly three skills or `RankedLines` line types;
  a duplicate; a line outside the hero's ranked pool (the burn line only for a hero that burns); a policy other than
  `careful`/`bold`; line types are read by exact enum name only. A handicap has no field on the wire. After the check,
  the resolver must take the build as it is (no repair happened); every one of 300 generated rivals passes, so the
  check is strict without being wrong. The defence is stored as `BuildData` ids with the core's build hash and the
  rules version it was set under. Tickets: five per UTC day, keyed by `yyyy-MM-dd`; `UseTicket` is one upsert.
- **07b.** `FightService.Fight` is one transaction: the Idempotency-Key (the same request again returns the fight it
  made; another request with the key is 409), the attacker's own defence, the opponent (another player's defence,
  re-checked under the current rules, or a generated rival `rival-0`..`rival-999` from `Server:RivalSeed`), a ticket,
  and only then the seed from `RandomNumberGenerator`; the core plays the best of three with its log; the fight, its
  two sides (ids), its match (seed, rules version and hash, fingerprint, rounds, the why, the log) and the key are
  stored together. A drawn match (level after five rounds) is `winner: "draw"` (migration 7 allows it). The request's
  hash for the key is over its fields, each length-prefixed. Until task 09's offers, any player with a defence or any
  rival could be fought (task 09b checks `offerId`). The event log is stored in `EventLogCodec`'s plain
  version 1; task 08 adds the compact compressed form.
- **08.** The event log on the wire and in the store is `EventLogCodec` version 2 (or 3 when a kind needs it, see
  below): the magic, version, count and the
  log's FNV-1a fingerprint, then a raw deflate stream of the events, each one byte (kind, side, new-round and
  has-effect bits), the effect when present, the tick as a delta within its round, and value / extra / aux as zig-zag
  varints. **Measured over 2,000 best-of-three duels of generated rivals: 368 events a fight; plain (version 1)
  11,791 bytes, compact 942 bytes on average (1,735 at most), 8 % of plain**; base64 in `FightReply.eventLog` adds a
  third. Decoding refuses a wrong magic or version, an impossible count, a truncated, garbled or overlong body, ticks
  or rounds going backwards, unknown kinds, effects or sides, and any log whose events do not match its fingerprint,
  always as `InvalidDataException`; inflation stops at the count's bound (a 64 MB deflate bomb allocates under 8 MB).
  Version 1 stays readable but has no checksum and is no longer written.
  **Version 3 (docs/73 task 41)** is version 2 with a whole byte for the kind: the six heroes' and the shared weapons'
  kinds passed four bits (`MineLaid` is 16). The head byte keeps the side and the two flags, the kind follows it. The
  server writes version 3 only for a log with a kind past four bits, and version 2 for every other log, so a server
  rolled back to before version 3 still replays those (review of 2026-12-17); the fight stores the version it wrote.
  Versions 1, 2 and 3 stay readable, and version 2's encoder refuses a kind past its four bits.
- **09a.** The hidden rating is Glicko-2 exactly as Glickman's 2012 example paper (tau 0.5; the paper's worked example
  is a test: 1464.06 / 151.52 / 0.05999). The arena is asynchronous, so a rating period is one fight, both sides
  updated against the other's pre-fight rating; an idle day grows the deviation as the paper's step 6, never past a
  new player's 350. An offer is three ids drawn at random from the 12 nearest eligible players by rating - never the
  player, never a foe already offered to it that day - and generated rivals fill it when players run short.
  **Simulated season** (2,000 players with known strengths, 20 days, five fights a day, offers from each player's 41
  neighbours by rating): Spearman 0.990 between final rating and true strength, mean rating 1497.8, 240,000 offered
  foes, none repeated within a day.
- **09b.** Every player with a defence has a hidden rating row (the store's `SetDefence` keeps that true). An offer is
  stored per player with its id, UTC day, the offered ids, those fought and every id offered that day: `GET` returns
  it while it is today's and has an opponent left, else draws a new one (`RandomNumberGenerator`); `refresh` draws one
  now. Candidates are the 20 nearest by rating on each side (two indexed range queries). A fight must name the
  current offer's id and one of its unfought opponents (else 422 `opponent_not_offered`); yesterday's offer is dead.
  In the fight's transaction both players' ratings move (idle days first grow each deviation); a fight against a
  generated rival is unrated, so rivals never give or take a rating. The rating is on no answer, the export included
  (see "For the lead" in the PR: GDPR export vs a hidden number).
- **10a.** League rules (`src/Rules/Leagues.cs`): five tiers `league_0`..`league_4`; weeks turn on Monday 00:00 UTC;
  seasons are four weeks counted from the epoch Monday 2026-12-14. A group holds up to 50 real players; below 20 it
  is filled with generated rivals whose points come from the group's own seed (the same group always shows the same
  rivals; their points changed in task 18, below). Points: an attack won 2, drawn 1; a defence won 1. After a week the top
  fifth of the table (at least one; from 10 points, task 18) goes up, the bottom fifth down; rivals never move and a player with no points
  never goes up. The season's soft reset is one league down. Weekly rewards are Forge Seals and Efsun Scrolls only,
  at most 2 and 3 (docs/55 3.5's top group), nothing for no points; the season's reward is a cosmetic frame.
- **10b.** A fight records league points in its own transaction: the attacker joins the week's first group of its
  league with room (up to 50) on its first fight of the week; the defender scores only if it is playing that week.
  A week that has ended is closed - tables, next week's leagues, the week's claims and, after a season's fourth week,
  the season's frame - by a background tick every minute (`Server:LeagueCloser=false` turns it off) and by every
  league or claims request; weeks close oldest first, one transaction each, and a closed week never closes again, so a
  server that was off over a turn catches up exactly. A player's league is stored with the season it was set in, and
  the soft reset is applied when it is read in a later season, however many seasons passed. Claims are unique per
  player, kind and period; collecting marks the claim once and always answers it, and the phone grants a claim's
  items once per `claimId` (it keeps the ids it granted), so a lost answer is safe to retry.
- **11.** `ArenaClient` (`src/Client`, netstandard2.1, C# 9, no engine type). The game implements `ITransport`
  (UnityWebRequest, or the included `HttpClientTransport`), `IJson` (`JsonUtility`), `IClock` and `IClientStore` (its
  save). Every call ends in a `CallResult` - `Ok`, `Offline`, `Refused` (with the error code), `UpdateRequired` or
  `SignedOut` - never an exception for the network. Calls are retried with exponential backoff and jitter (0.5 s
  doubling to 8 s, four tries) when nothing came back, on 503 and 5xx, and on 429 `rate_limited`, but only where a
  retry cannot act twice: reads, PUTs, a fight (its `Idempotency-Key`), a claim's collect, a save on its base revision.
  A name redraw and the account's deletion are not retried; an offer refresh neither (it would spend today's foes).
  `CreateAccount` refuses (`account_exists`, nothing sent) while an account is stored, so a stored secret is never lost.
  A fight's key and request are stored before it leaves and cleared only by an answer, so a fight sent before the app
  closed is resent with the same key (`ResumePendingFight`). The token is renewed five minutes before it expires and
  once more on a 401.
- **12.** ASP.NET Core's built-in rate limiter (in the shared framework, nothing downloaded): fixed windows per address
  and per token chained globally, stricter windows on account creation and sign-in; keys live in memory only, the
  token as a short hash. A rejection is 429 `rate_limited` with Retry-After. Kestrel caps every body at 1 MB (413
  `payload_too_large`, also for chunked bodies), headers at 16 KB and 10 s; a request times out after 15 s. Collusion
  and win-trading are a report (`AbuseSignals`: repeat pairs, one-way wins, feeders), never an automatic action.
  `THREATS.md` lists the attacks; a test checks that every test it names exists.
- **13.** Logs: no provider by default; the framework's own categories pass only warnings for any provider (its
  request lines carry raw paths with ids); our request line carries the endpoint's route template, so
  `/v1/arena/fights/{fightId}` and never the id. Metrics: `System.Diagnostics.Metrics` counters (meter
  `Cryptforge.Server`) and a loopback-only `/metricz`. Backup is SQLite's online backup, checked with
  `integrity_check`; restore refuses a broken file and keeps the replaced database beside it. Retention deletes
  fights after 90 days (their matches, sides and keys cascade), accounts that never played after 30 days, and
  accounts with no sign-in or save upload for 400 days, through `DeletePlayer` (the rule asked again inside each delete).
- **14.** The load generator is a tool project, so it does not rot: a smoke test runs 30 players over 8 days through
  it. In-process writers queue on a `SemaphoreSlim` before SQLite's lock (same patience, the same `StoreBusyException`
  when it runs out). An existing offer is served by a read transaction.
- **15.** `Server/PRIVACY.md` lists every column (what, why, how long, personal or not, who sees it), what must change
  in `docs/store/` the day the arena goes online, and ten questions for a lawyer. `PrivacyTests` keeps its rows and the
  migrated schema equal in both directions, so a new column fails the build until it has a row.
- **16.** Attacked by its author and by an independent read-only review. Fixed, each with a test that failed first
  (`AttackTests`, two in `ClientTests`):
  1. IPv6 callers rotated addresses inside their /64 past every limit; the limits now key a /64, and IPv4-mapped as IPv4.
  2. Free refreshes were unbounded and each rewrote a growing offer row; sixty foes a day at most.
  3. A fight at Monday 00:00 joined the new week at the old league (weeks closed only on the minute tick), dodging a
     demotion; the first fight of a week now closes ended weeks in its own transaction. That fight's transaction is
     larger once a week (it closes every group).
  4. A deleted player's id stayed in other players' offers; `DeletePlayer` now takes it out.
  5. Session rows were never deleted; retention removes spent ones, keeping each player's newest (the idle clock).
  6. The client timed its token by the server's clock read against the phone's; a phone a day ahead signed in on
     every call. Sessions now carry `expiresInSeconds`.
  7. The client forgot a pending fight on a busy server or a failed sign-in (a made fight never shown), and a new
     fight overwrote a pending key; now kept until an answer about it, and a new fight is refused while one waits.
  8. Linking Play Games replaced an existing link (a stolen token became a permanent sign-in); now refused.
  9. The export left out league weeks and claims; now in it (the rating waits on PRIVACY.md question 4).
  10. The season reward went only to the last week's players; now to everyone who played in the season.
  11. No way to shut out a stolen secret or token: `DELETE /v1/sessions/all`, and `POST /v1/account/secret` with the
      current secret and a new one made on the phone (stored there first; resending is answered the same), with
      `ArenaClient.SignOutEverywhere` and `.RenewSecret`.
  12. The client backed off 0.5-4 s against a rate limit's minute window; it now waits a 429's `Retry-After`, or hands
      a longer wait back at once (`CallResult.RetryAfter`).
  A second independent review of these changes found, and tests first fixed: a renewal refused with 401 dropped a
  pending secret the server may already hold (a lock-out); a Play Games link made with a stolen token outlived a new
  secret (a new secret now drops the link); a pending fight was dropped on SignedOut, and one never answered had no way
  out (`DiscardPendingFight`); past the day's bound an offer of no one fightable was kept; season 1's reward missed the
  weeks before the epoch; trimming the day's list let a foe be offered twice. Not changed: closing ended weeks inside a
  fight touches at most the week just ended - the league closer runs once before the server takes requests, so a
  backlog after downtime is closed there, not in a fight.
  Left for the lead then, and built since: rival wins and thin groups (18), the save quota (20, 42), `/metricz` behind a
  same-machine proxy (19).
- **17.** The lead's review of the first list, each point with a test that failed before (`ReviewTests`, two in
  `ClientTests`): (a) the request log is outermost, so 503 `busy` and 500 are logged and counted; an unhandled exception
  is logged by type, route and stack, never its message. (b) The league closer and the retention job share one loop
  that logs, counts (`job_failures` in `/metricz`) and retries any failure after `Server:JobRetrySeconds` (60); the
  closer's first turn still runs inside the start, so ended weeks close before the first request. (c) A fight's key is
  looked up before the rules and the build, so a fight made before a server update is answered by its key; a new key
  under old rules is still `update_required`. (d) `admin restore` keeps the replaced database through SQLite's backup
  (its WAL's rows included; its raw files when SQLite cannot read it); `admin backup` writes `<file>.partial` and moves
  it into place only once `integrity_check` passes; every command but `restore` refuses a database that does not
  exist. (e) `ArenaClient.CreateAccount` refuses (`account_exists`) while an account is stored. (f) A name redraw is not
  retried, as written. (g) The fight history comes in pages of 50 with a keyset cursor (`<ms>.<fightId>`); a cursor
  this server did not give is 400.
- **18.** docs/73 section 5's league decisions:
  - Each rival has its own weekly target, 4-40 from the group's seed, shown as the share of the week that has passed
    (`Leagues.Standings(groupId, players, weekShare)`; `LeagueService.Table` passes 1000 at the close and the real share
    in the league page).
  - Going up needs at least 10 points.
  - A win against a rival pays 1 point and a draw pays nothing.

  Two tests that relied on the old thin-group rule now play three days a week or set one player's points.
  `LeagueSim` is a tool project with a smoke test, like the load generator.
- **19.** `Server:TrustedProxies` (addresses and CIDR ranges, comma separated; none by default): X-Forwarded-For is read
  only when the connection comes from one of them. The hops are read from the right, skipping listed proxies, and the
  first hop that is not one is the client; a hop that does not parse stops the walk. `/metricz` moved to
  `Server:MetricsPort` (127.0.0.1 only; off by default), added beside the public addresses; on the public port it is the
  404 of any unknown path. The test host opens a free metrics port.


- **20.** docs/73 section 5's quota (T36):
  - **Uploads.** Twenty accepted uploads a UTC day for each account (`upload_days`, migration 10; `upload_quota` 429,
    not retried; `Server:Limits:UploadsPerDay`). A retry of an upload already stored does not count.
  - **Database ceiling.** `Server:Limits:MaxDatabaseMb` (20,480). Past it, new accounts and uploads answer 503
    `storage_full`, which the client does not retry. Fights go on. `/metricz` shows `storage_full` and `database_mb`.
    The file is measured at most every five seconds.
  - **Retention.** It deletes in adapting batches (above). Migration 11 indexes `fight_keys` by fight. `SchemaTests`
    checks every foreign key.
- **42.** The review points on lists two and three (docs/73 task 42), each with a test that failed first
  (`ServerReviewTests`):
  - (a) `CheckAccount` read `Lost` for a living Play Games account when the game gave no code; it now reads
    `PlayGamesNeeded`, and `Lost` only after a 401 to a fresh code.
  - (b) `UsePlayGamesAccount` keeps the account it replaces (`StoredAccount.previousPlayerId`, `.previousSecret`);
    `UsePreviousAccount` goes back to it.
  - (c) `LinkPlayGames` is not retried: its code works once.
  - (d) A `MetricsPort` equal to a public port stops the start; asked for but not bound, or not a port, it is warned.
  - (e) `admin restore` to a path with no database says so and needs `--create`.
  - (f) The drill's "hard" stop is named for what it is: `StopAsync` with its wait cancelled, inside the process, not a
    kill.
  - (g) T36, as the lead decided:
    - account creation counts an IPv6 caller by its /64 (ten an hour; thirty at once since docs/270) and its /48
      (`AccountsPerNetworkPerHour`, 150 an hour; review of 2026-12-17); requests and sessions stay /64;
    - an account with no defence and no fight goes after 90 days without a sign-in, its saves with it;
    - new accounts stop at 90 % of `MaxDatabaseMb`, uploads at 100 %.
  - (h) The soak's herd. The client kept a fight refused `ticket_empty` (429) pending, as if the server were busy. The
    soak resent a pending fight at once, without its wait, so every player resent its fight in a loop until 00:00 UTC.
    At the day's turn, all 2,000 pending fights were fought in the same instant. A game would also have resent
    yesterday's fight on its next launch. `ticket_empty` now clears the pending fight, and the soak waits before a
    resend. The soak's table also gives the fight call's P95 from the server's own request log (`ServerRequestLog`),
    beside the client's.
  - (i) The disk bound, above ("The disk").
  - From the review of task 17: an exception after the answer started escaped the request log. Such a request is now
    logged and counted as a 500 - unless the client hung up (`RequestAborted`): that is logged as 499 and is not
    counted as an error (review of task 42).
- **64.** The third attack (2026-12-22), from outside and from the operator's chair; each finding with a test that failed
  first (`AttackThreeTests`, `OperatorTests`; THREATS.md T46-T57). What was decided on the way:
  - A signed-in request with a body asks for its session twice: before the body, to refuse early, and inside its write.
  - A request's write waits for its turn without a thread (`IStore.WriteAsync`): one thread runs the queue. It is a thread
    of its own, not the pool's, and with more than one core it goes before the others ("Each endpoint on its own", above).
    Admin commands and jobs still block.
  - `secure_delete` is on for every connection (its cost: "Each endpoint on its own", above).
  - A claim's id is a hash of player, kind and period, so closing a week again makes the same claims.
  - Retention also deletes the tickets, offers, upload counts and name counts of past days: none is read once its day is over.
  - The background jobs' switches are read after the host's configuration is whole. They were read before it, so the tests
    that turned them off ran with both on.
  - The admin commands do not migrate. A restore still does: the server is stopped, and its next start would.
  - `MigrationDataTests` migrates every older schema with rows in every table, then runs the jobs over them.
  - The drill holds one player's fight back until the server is down. With reads no longer waiting behind writes, a graceful
    stop answers nearly every fight in flight, and the drill's resends fell from 14-31 a run to 0-2.
  - T58, as the lead decided the same night: deleting an account needs its secret or a fresh code of its Play Games account,
    not a token alone. Linking Play Games then needed the secret too, or a thief would have linked their own and used its
    code. The deletion stays a `DELETE` with a body. HTTP gives such a body no general meaning, and some proxies drop or
    refuse it: check the one in front of the server before going online.
  - Retention ends when a stop begins, not once the listener has closed.
- **Support (2026-12-22).** `admin find-player` and `admin show-player` (`SupportTests`, THREATS.md T59).
  - They open the database read-only (`SqliteStore.OpenReadOnly`). A store's ordinary opening sets WAL mode, which would
    change a backup file an operator only looks into.
  - The name is compared by a function of ours, not `LIKE`: SQLite's folds ASCII only, and with `instr` a `%` in the input is
    only a `%`. The names are English words and the players Turkish, so i, İ, I and ı are one letter rather than two pairs.
  - No `delete-player --after 14d`. It needs a table of requests (a migration and one more list of players' data), and a restore
    would lose or revive requests. The daily job would then delete, with nobody looking, on the word of someone who proved
    little. By hand it is one more look and one command, for letters that should be rare. If they are not, build it then.
- **114 (LIST-7).** Bad luck, tried one by one. Four things were wrong:
  - A fight after a week was closed early went into the closed week, where nothing ever pays it (`LeagueService.WeekFor`).
  - An empty file was a new database, and a cut one started and failed later, or stopped with a stack (`SqliteStore.Understands`).
    The whole file is checked at each start: seconds, against an arena that loses some of its players without a word.
  - A clock in the wrong year made the daily job delete every account (`ClockWatch`). A day's wait is not a cure: it is a day in
    which the watch can call someone.
    A review (task 125) then broke the first form of it: the wait lived in the process alone, and what players did was the measure.
    One sign-in under the wrong year and a restart, and everyone would have been deleted at once. Both are kept in the database now
    (migration 12), and one day never takes more than a tenth.
  - `deploy/arena.env` left `Server:Rules` at its default, which is not the table the phone fights under: every phone would have
    been told to update. It names `release` now, and `DeployFilesTests` holds it there.
- **144 (LIST-8).** The contract is closed from the first phone on (docs/273). `Golden/messages.txt` holds every message both ways and whom a break hits;
  `GoldenMessagesTests` sends them again. `PhoneOne/` is the client library of that day under another name, never edited, and `FrozenPhoneTests` plays a week with it.
  - A new door, code or word goes into the file first; its answer is written by the explicit test `WriteTheAnswers`, which leaves the old ones as they are.
  - A new table (`Server:Rules`) is turned on only when an app that carries both tables has been out for some weeks: a phone with another table gets 426 and no fight.
- **170 (LIST-9).** A name may be drawn again three times a UTC day (`name_days`; `Server:Limits:NamesPerDay`; docs/311, THREATS.md).
  - The refusal is `rate_limited` with Retry-After until midnight UTC: no new word, so every phone reads it. `/metricz` counts it with the others.

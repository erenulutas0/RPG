# The arena in the game: what each screen calls (docs/73 task 24)

This page is for building the arena screens without reading the server. Every call goes through `ArenaClient`
(`Server/src/Client`, netstandard2.1). `Server/tools/Console` plays every screen below in this order, against a server of its
own:

    dotnet run --project Server/tools/Console -c Release

`ConsoleTests` runs it on every build.

## What the game gives the client

The client is built once, with the game's own pieces behind four interfaces:

    new ArenaClient(transport, json, clock, store, new ClientOptions { PlayGamesCode = ... })

| Piece | What the game supplies |
|---|---|
| `ITransport` | The HTTP call: `UnityWebRequest` on the phone (`HttpClientTransport` in tools and tests). It throws `TransportException` when nothing came back. **A call's own time:** `TransportRequest.TimeoutSeconds`, when above 0, is how long that one call may take, its body's sending included (`UnityWebRequest.timeout`); 0 means the transport's own limit (10 s). Only the save names one. |
| `IJson` | `JsonUtility`. The wire objects are plain `[Serializable]` classes with public fields. |
| `IClock` | UTC now and a delay. |
| `IClientStore` | Four things in the game's save; see the next section. |
| `ClientOptions.PlayGamesCode` | A fresh server auth code from the Play Games plugin. It is asked for each new token of an account that signs in by Play Games. |

## What the game keeps in its save

| Field | What it is | Rule |
|---|---|---|
| `StoredAccount.playerId`, `.secret` | The account. | Kept for the account's life. Lose them and the account is gone, unless Play Games is linked. |
| `StoredAccount.pendingSecret` | A new secret sent whose answer did not come back. | Kept until the client clears it. |
| `StoredAccount.playGames` | The phone signs in with Play Games, not a secret. | Set by the client (`CheckAccount`, `UsePlayGamesAccount`). |
| `StoredAccount.previousPlayerId`, `.previousSecret`, `.previousPendingSecret` | The account `UsePlayGamesAccount` replaced on this phone. | Set and cleared by the client (`UsePlayGamesAccount`, `UsePreviousAccount`). Keep it like the account itself: it is the only way back to that account. |
| `PendingFight` (key and request) | A fight sent without an answer. | Saved before the fight leaves and cleared only by its answer. Write it to disk at once: an app killed in a fight resends it with the same key, and it is fought once. |
| Each claim id granted | The league's rewards. | The game grants a claim once by its id, whatever the server answers again. |
| The save backup's last revision | The base of the next upload. | From `UploadSave` and `DownloadSave`. |

## The rules' table

The server fights under one table, `Server:Rules`; the phone must send and use the same one, or every new fight is
`UpdateRequired`.

| `Server:Rules` | Table | Version | The phone's side |
|---|---|---|---|
| `current` (default) | Two heroes: the Vanguard and Ilya | 2 | `ArenaTables.Local(false)` |
| `release` | The first release's arena: six heroes, two shared weapons, no Ember Mines (docs/74 section 15) | 6 | `ArenaTables.Local(true)`, every player's |
| `six` | docs/74's six heroes on their own weapons | 3 | `ArenaTables.Named("six")`; no phone fights under it |
| `shared` | The six heroes with docs/70's shared weapons: research, not for players | 4 | None: `ArenaTables.Named` refuses it |

One object goes everywhere: the handshake, `FightRequest.rulesVersion` and `.rulesHash`, `RankedBuilds.Check` and
`ArenaResolver.Resolve`. A build may carry any weapon the table gives its hero: the server asks nothing about what a
player owns, and since 2026-12-23 neither does the phone (`ArenaProfileBuild.WeaponOf`). The phone's arena is version 6
since 2026-12-23, so the server it meets must be started with `Server:Rules=release`: the default is still `current`,
and a phone of today would be turned away by it. Phones not updated get the update screen, and their pending fights are
still answered.

## How each `CallOutcome` reads, everywhere

| Outcome | Meaning | What the game shows |
|---|---|---|
| `Ok` | The answer is in `Value`. | The screen. |
| `Offline` | Nothing came back after the client's retries (four tries, backing off). | "No connection" and a retry button. The pending fight is kept and resent with its key. |
| `Refused` | The server said no. `ErrorCode` says why (`ErrorCodes`). | Per screen, below. `Status` 429 or 503 with `RetryAfter`: "busy, try in N s". `storage_full`: "the arena is full, try later". |
| `UpdateRequired` | The app or its arena rules are not the server's (426). | "Update the app" with a store link. Never retry. |
| `SignedOut` | No account, or its sign-in was refused. `ErrorCode` says which: `unauthorized` (the server does not know this key), `play_games_needed`, `play_games_other` or `play_games_unlinked`; empty with no account stored. | Run `CheckAccount` (the first visit). **Only `unauthorized` may make the game forget the stored account.** |

## 1. The first visit, and every launch

**Calls**
1. `Handshake(appVersion, rules.Version, hash)`: `UpdateRequired` means the update screen. `rules` is the table this build's
   arena fights under (see "The rules' table" below), never `ArenaRules.Current` by habit.
2. `CheckAccount(playGamesCode)`: pass a code when the player has Play Games, null otherwise.

**What `CheckAccount` answers, and what the game shows**

| `AccountCheck.State` | What happened | What the game shows |
|---|---|---|
| `SignedIn` | This phone's account signs in. With `ViaPlayGames`, the secret this phone held was refused (a damaged save, an old backup), but Play Games is linked to this very account: the phone now signs in by Play Games. | The arena. Offer the Play Games link if not linked yet (`Account().playGamesLinked`). |
| `NoAccount` | No account here, and none linked to Play Games. | `CreateAccount()`, then the name (`RedrawName()` for another). |
| `PlayGamesAccountFound` | No account here, but Play Games is linked to one: a new phone, or a reinstall. | "Continue as `<name>`?" Yes calls `UsePlayGamesAccount(check)`; No calls `CreateAccount()`. |
| `OtherAccount` | This phone holds one account, and Play Games is linked to another (`StoredPlayerId`, `PlayGamesPlayerId`). **This is "a wrong account".** | Ask which to keep, with both names. `UsePlayGamesAccount(check)` switches and gives up a fight pending for the old account. The old account is kept on the phone (`previousPlayerId`); see "Going back" below. Keeping this phone's account changes nothing. |
| `PlayGamesNeeded` | This phone's account signs in by Play Games, and the game gave no code (the plugin is signed out, or gave none), or one Play Games did not take. Nothing is known about the account yet. | "Sign in to Play Games to reach your arena account", with the plugin's sign-in. Then `CheckAccount(code)` again. **Never** "your account is gone": the account may be alive. |
| `Lost` | This phone's account is refused and Play Games knows no account: a secret refused, or, for a Play Games account, a good code no account is linked to (`play_games_unlinked`). **This is "a lost account":** it was deleted, removed by retention (unused 30 days; saves but no defence and no fight, 90 days without a sign-in; no sign-in for 400), or its secret was replaced on a phone with no Play Games link. | "Your arena account is gone" and `CreateAccount()` (clear the stored account first). Without Play Games, lost and replaced cannot be told apart. |
| `Offline` / `UpdateRequired` | As above. | As above. |

**Going back** (after `UsePlayGamesAccount` replaced this phone's account): while `previousPlayerId` is set, the
settings show "Use this phone's earlier arena account" with its id. `UsePreviousAccount()` makes it the phone's account
again; it signs in by its secret. The Play Games account stays linked to Play Games, so the next `CheckAccount(code)`
reads `OtherAccount` and the player can choose again. A fight pending for the Play Games account is given up. An earlier
account that signed in by Play Games is not kept: Play Games finds it again.

**The Play Games link:** `LinkPlayGames(code)`.
- Linking the same one again is the same link.
- The client sends the account's secret with the code; a token alone makes no link (THREATS T58). The game does nothing for
  it.
- Not retried: the code works once. `Offline` means: ask the plugin for a new code and link again.
- `Refused` `play_games_taken` means that Play Games is another player's, or this account already has another. Show "linked
  to another arena account".
- **Renewing the secret (`RenewSecret`, the "stolen?" button) unlinks Play Games** (task 16). Offer the link again
  afterwards.

**Not retried:** `RedrawName` (each call draws a new name; three a UTC day, then `Refused` `rate_limited`: show the wait
from `RetryAfter`, which is hours here and under a minute when it is the general limit), `LinkPlayGames` (its code works once) and `DeleteAccount`.

## 2. The defence

- `SetDefence(build)`: the hero, weapon, three skills, policy (`careful` or `bold`) and the ranked line types (the `ArenaStat`
  names: `Damage`, `AttackSpeed`, `CritChance` and so on).
- `Refused` `invalid_build` (422): its message says what is wrong; the old defence stands. `RankedBuilds.Check` is the rule.
  The phone can run it before sending.
- Ranked ignores gear (THREATS T19): the defence is the build only.

## 3. The offers

- `Tickets()`: `ticketsLeft` of `ticketsPerDay` (5), and `resetsAt` (the next 00:00 UTC). Show the time left by the
  server's clock, never the phone's.
- `Opponents()`: the day's offer of three. Each card has its name, whether it is a generated rival, and its build.
- `Opponents(refresh: true)`: a new offer, at most 60 foes a day. Past that it answers the current offer.
- `Refused` `no_defence`: send the player to the defence screen first.

## 4. The fight and its replay

**Fighting**
- `Fight(new FightRequest { offerId, opponentId, build, rulesVersion, rulesHash })`.
- **The key is the client's.** Never fight while `HasPendingFight`; resend it with `ResumePendingFight()` (it answers
  `fight_pending` otherwise). On launch, a pending fight is resumed before anything else.

**What a refusal means**

| `ErrorCode` | Meaning |
|---|---|
| `ticket_empty` | No tickets left today. The fight is not pending: it was never made, and is not resent tomorrow. |
| `opponent_not_offered` | Already fought, or another offer's. Refresh the offers. |
| `idempotency_conflict` | Cannot happen through the client. |
| `UpdateRequired` | The rules changed. The pending fight is forgotten; it was never fought (the key comes first, task 17). |

- A fight the server made before an update is answered by its key under the new rules too (the drill, task 21).
- `DiscardPendingFight()` is the way out of a fight that can never be answered. Its ticket stays spent.

**The answer**
- `winner` (`attacker`, `defender` or `draw`) and the rounds.
- `why`: two or three effect ids, for the string table.
- Both fighters' builds.
- `seed` and `fingerprint`.
- `eventLog` (base64, `eventLogVersion`).
- `ticketsLeft`.

**The replay** has two roads:
- **Re-run it on the phone.** `DuelCore.BestOfThree(ArenaResolver.Resolve(attacker, rules), ArenaResolver.Resolve(defender,
  rules), seed)` gives the same fingerprint, with `rules` the table of the fight's own `rulesVersion`: an old fight was
  fought under the old table. The core is the game's own `Scripts/Arena`.
- **Decode the event log.** The decoder (`EventLogCodec`) lives in `Server/src/Rules` today, not in the game. Moving it
  under `Scripts/Arena` is the lead's choice. A decoder must read versions 2 and 3 (`eventLogVersion`): 3 is written only
  for a fight with one of the newer event kinds.

**Later**
- `FightById(id)` reads one fight again.
- `FightHistory(cursor)` gives pages of 50, newest first. Pass `nextCursor` until it is empty.
- Fights are kept 90 days.

## 5. The league

`League()` gives:
- the season, the week of the season (1-4) and when the week ends;
- the player's league (`league_0` and up);
- once the player has fought this week, the group's standings: rivals marked, `isMe` marked, and how many move up and down
  (`moveCount`).

The week closes at Monday 00:00 UTC, on the first request after it or the server's minute tick. Show the countdown from
`weekEndsAt`.

## 6. Claims

- `Claims()` lists the week's and season's rewards (items with ids and counts).
- `Collect(claimId)` collects one. It is idempotent on the server, and the game grants once by `claimId`, kept in its save.
- A claim comes when a week closes, so the first week has none.

## 7. The save backup

**Uploading:** `UploadSave(baseRevision, bytes)`. The server never reads the bytes.
- **It may take minutes on a slow link:** 10 s and the size at 3,000 bytes a second, at most 230 s a try, four tries. So upload in
  the background, never behind a waiting screen, and cancel with the token when the player leaves.
- **Packed by itself:** the client gzips the save where that makes it smaller, and sends it plain to a server that does not know
  the field, or on a phone whose runtime cannot gzip. The game does nothing for it.
- **First upload:** base 0.
- **Conflict:** `Refused` `save_conflict` (409) means another phone uploaded since. `Conflict` holds both headers; show
  both and let the player choose: download theirs, or upload this one on their revision.
- **Same bytes again:** the same bytes on the same base are the same upload.

**Limits**

| Code | Meaning |
|---|---|
| `payload_too_large` | Over 512 KB. |
| `upload_quota` | 20 a UTC day. |
| `storage_full` | The server is full. New accounts get it first, at 90 % of the server's ceiling; uploads at 100 %. |

**Reading:** `DownloadSave()` gives the newest; `SaveHistory()` gives the last 5 headers. Kept while the account is:
400 days after the last sign-in, or 90 days when the account has no defence and no fight.

## 8. Delete my account

- `Export()` returns the account, the save headers (the bytes come from `DownloadSave`), the defence, the fights, the
  league weeks and the claims, as one document. PRIVACY.md section 3 says what it leaves out. Offer it before deleting.
- **"Delete my data" calls `DeleteEveryAccount()`, and erases nothing on the phone before it answers `Ok`** (task 178). It
  deletes the stored account and the one put aside for it (`StoredAccount.previous*`): the phone holds the only key to
  both. `Ok` means that no key stored on the phone opens an account any more. On any other answer keep the file, for a key
  thrown away leaves an account nobody can delete. Nothing is taken out of the store, so asking again goes on where it ended;
  an answer lost on the way is asked for again by a sign-in. With no account stored it answers `Ok` and sends nothing. Where
  Play Games stands in the way of the stored account, the one put aside is deleted all the same.
- Where the player uses Play Games, run `CheckAccount(code)` first: an account whose secret was replaced on another phone
  signs in by Play Games from then on and is deleted here; without that look its old secret opens nothing, the answer is
  `Ok`, and the account lives on with the other phone.
- `DeleteAccount()` deletes the stored account alone and is sent once. It proves whose account it is: the client sends the stored secret or, on a phone signed in by Play Games
  (`StoredAccount.playGames`), a fresh code it asks `ClientOptions.PlayGamesCode` for. That may show the plugin's sign-in,
  so ask "are you sure?" first.
- The body travels with a `DELETE`. `UnityWebRequest.Delete` sends none: the game's `ITransport` builds a
  `UnityWebRequest(url, "DELETE")` with its own upload handler.

  | Answer | What the game shows |
  |---|---|
  | `Refused` `play_games_needed` | "Sign in to Play Games to delete this account", then again. Nothing was sent. |
  | `Refused` `unauthorized` | The server did not take the proof, and never says why. Run `CheckAccount`, then again. |
  | `Refused` `rate_limited` | "Try again in a minute" (`RetryAfter`): it shares the sign-ins' limit. |
  | `SignedOut` `play_games_other` | Play Games is signed in as somebody else on this phone: "Sign in as yourself to delete this account", then again. |
  | `SignedOut` `play_games_unlinked` | No account is linked to who is signed in to Play Games: it was deleted before, or this is somebody else and the account lives. Ask: "Is this your Play Games account? Then your arena account is already gone, and the data on this phone can go." Only at the player's yes erase the phone; else sign in as oneself, then again. |
  | `SignedOut` `unauthorized` | `DeleteAccount` only: this phone can no longer sign in, see below. (`DeleteEveryAccount` answers `Ok`.) |
  | `Offline` | It may be gone or not. "No connection. Nothing on this phone was deleted; try again." The next try tells. |

- **A player who lost the secret** (a new phone, a wiped save) reaches the account by Play Games, when it was linked, and
  deletes it there. **One who has neither** cannot: show the privacy policy's contact address and this phone's player id, if
  it still has one. PRIVACY.md section 3 says what happens then.
- On `Ok`, clear the stored account and the pending fight in the game's save; the client keeps them, and a later
  `CheckAccount` reads `Lost`.
- Everything with the player's id is removed. Fights against other players keep the other side's half.

## For the lead

- `CheckAccount` never switches accounts without the player's word, except to sign in by Play Games as the very same account.
- An account signed in by Play Games is never swapped for another in silence: when Play Games names somebody else, every call
  reads `SignedOut` (`play_games_other`) and `CheckAccount` reads `OtherAccount`, with or without a code passed to it. Before task 178 the calls went to the other
  person's account, `DeleteAccount` and `UploadSave` among them.
- The client does not clear the stored account after `DeleteAccount`. The game's save is the game's, and an easy undo
  matters here.
- The server tells "unknown player" and "wrong secret" apart for no one (THREATS T2). A lost account is told from a wrong
  one by Play Games, the only second witness. Without a link, a refused account can only read `Lost`.

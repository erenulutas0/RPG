# The arena server and players' data (docs/73 task 15) - a draft

This is an engineer's draft for the owner and, later, a lawyer: what the arena server stores, why, for how long and who
can see it; what must change in `docs/store/` the day the arena goes online; and the questions only a lawyer can
answer. It is not legal advice and not a privacy policy. Nothing here is live: the server is not deployed (docs/73).

The controller would be the developer (docs/store/kvkk-aydinlatma-tr.md section 1). Where the server runs - and so
whether data leaves Turkey - is the owner's decision (docs/55 section 9, answers 4 and 7).

## 1. What is never stored

- No name, e-mail, phone, address, birth date or free text from a player: display names are drawn by the server from a
  word list.
- No IP address in any table or log line. The rate limiter keeps the address only in memory, for a minute or an hour,
  to count requests (`Server/src/Host/Limits.cs`); request logs carry route templates, not paths or addresses.
- No clear secret, token or Play Games id: only their SHA-256.
- No location, no device identifier, no advertising id, no purchase.

## 2. Every table and column

"Player data" marks what is personal data in the GDPR/KVKK sense: a pseudonymous player id is personal data, because
it singles out one person's account even without a name. "Seen by" lists who can read it through the API: the player
itself, its opponent in a shared fight, the other members of its weekly league group, or nobody (server only).
Operators with access to the machine can read everything; that access is the owner's.

| Table.column | What it holds | Why | Kept | Player data | Seen by |
|---|---|---|---|---|---|
| players.player_id | Random id, `p` + 32 hex | The account's key | Until the account is deleted, or 30 days unused, or 90 days without a sign-in when it has saves but no defence and no fight (task 42), or 400 days without a sign-in | Yes (pseudonymous id) | The player; its opponents (in a fight's reply) |
| players.display_name | A name drawn from a word list | Shown to opponents and the league | As the account | Yes (linked to the id) | Everyone it fights or shares a group with |
| players.created_at | When the account was made | Retention of unused accounts | As the account | Yes | The player (export) |
| players.secret_hash | SHA-256 of the account's secret | Sign-in | As the account; replaced when the player renews it | Yes (credential) | Nobody |
| players.play_games_hash | SHA-256 of the linked Play Games id | Sign-in with Play Games | As the account | Yes (links to a Google account) | Nobody |
| sessions.token_hash | SHA-256 of a sign-in token | Checking requests | 24 hours of use; the row until retention after it expires or is signed out (each player's newest stays) | Yes | Nobody |
| sessions.player_id | Whose session | Checking requests | As above | Yes | Nobody |
| sessions.created_at | When the session began | Expiry; retention of idle accounts | As above | Yes (activity time) | Nobody |
| sessions.expires_at | When the token stops working | Expiry | As above | Yes | Nobody |
| sessions.revoked_at | When it was signed out | Sign-out | As above | Yes | Nobody |
| saves.player_id | Whose save | Backup | Newest five revisions, until the account goes | Yes | The player |
| saves.revision | The save's revision | Conflict detection | As above | Yes | The player |
| saves.size | Its size in bytes | Integrity, limits | As above | Yes | The player |
| saves.sha256 | Its hash | Integrity | As above | Yes | The player |
| saves.uploaded_at | When it was uploaded | Shown to the player in a conflict | As above | Yes (activity time) | The player |
| saves.data | The game's save file, opaque | The backup itself | As above | Yes (the game's progress; no personal fields inside, by the game's design) | The player |
| defences.player_id | Whose defence | Fights | As the account | Yes | Nobody (the build is shown) |
| defences.build_json | The ranked build: hero, weapon, skills, policy, line types (ids) | Others fight it | As the account | Yes (linked to the id) | Players offered this opponent |
| defences.build_hash | The build's content hash | Audits | As the account | Yes | The player |
| defences.rules_version | Rules it was set under | Audits | As the account | Yes | The player |
| defences.updated_at | When it was set | Audits | As the account | Yes (activity time) | The player |
| tickets.player_id | Whose tickets | Five fights a day | The UTC day; the row until the daily retention after next | Yes | The player (as a count) |
| tickets.day | The UTC day | As above | As above | Yes | The player |
| tickets.used | Fights used that day | As above | As above | Yes (activity) | The player |
| fights.fight_id | Random id | The fight's key | 90 days | Yes (linked to both players) | Its two players |
| fights.attacker_id | Who attacked (NULL once that account is deleted) | History | 90 days | Yes | Its two players |
| fights.defender_id | Who defended (NULL for a rival or a deleted account) | History | 90 days | Yes | Its two players |
| fights.defender_is_rival | Whether the defender was generated | History | 90 days | No | Its players |
| fights.winner | Who won | History, league points | 90 days | Yes | Its two players |
| fights.fought_at | When | History, retention | 90 days | Yes (activity time) | Its two players |
| fight_sides.fight_id | The fight | Replay | 90 days | Yes (via the fight) | Its two players |
| fight_sides.side | Attacker or defender | Replay | 90 days | No | Its two players |
| fight_sides.build_json | That side's build (ids) | Replay | 90 days | Yes (via the fight) | Its two players |
| matches.fight_id | The fight | Replay | 90 days | Yes (via the fight) | Its two players |
| matches.seed | The seed the server drew | Replay | 90 days | No | Its two players |
| matches.rules_version | Rules it was fought under | Replay, disputes | 90 days | No | Its two players |
| matches.rules_hash | The rules' content hash | Replay, disputes | 90 days | No | Its two players |
| matches.fingerprint | The match's fingerprint | Replay check | 90 days | No | Its two players |
| matches.attacker_rounds | Rounds the attacker won | History | 90 days | Yes (via the fight) | Its two players |
| matches.defender_rounds | Rounds the defender won | History | 90 days | Yes (via the fight) | Its two players |
| matches.why | The effects that decided it (ids) | The result screen | 90 days | No | Its two players |
| matches.log_version | The event log's format | Replay | 90 days | No | Its two players |
| matches.event_log | The fight's events, compressed | Watching the fight | 90 days | Yes (via the fight) | Its two players |
| matches.rival_name | A generated rival's name | History | 90 days | No | Its player |
| fight_keys.player_id | Whose request | One fight per request | With the fight (90 days) | Yes | Nobody |
| fight_keys.idem_key | The phone's Idempotency-Key | As above | As above | Yes (linked) | Nobody |
| fight_keys.request_hash | Hash of the request | As above | As above | No | Nobody |
| fight_keys.fight_id | The fight it made | As above | As above | Yes (linked) | Nobody |
| fight_keys.created_at | When | As above | As above | Yes (activity time) | Nobody |
| ratings.player_id | Whose rating | Matchmaking | As the account | Yes | Nobody |
| ratings.rating | Hidden Glicko-2 rating | Matchmaking | As the account | Yes (a profile of skill) | Nobody (hidden in play; see question 4) |
| ratings.deviation | Its deviation | Matchmaking | As the account | Yes | Nobody |
| ratings.volatility | Its volatility | Matchmaking | As the account | Yes | Nobody |
| ratings.games | Rated fights played | Matchmaking | As the account | Yes (activity) | Nobody |
| ratings.last_day | Last rated day | Idle growth of the deviation | As the account | Yes (activity time) | Nobody |
| offers.player_id | Whose offer | Matchmaking | The UTC day; the row until the next daily retention | Yes | The player |
| offers.offer_id | Random id | Fights name it | As above | Yes (linked) | The player |
| offers.day | The UTC day | Offers expire daily | As above | Yes | The player |
| offers.offered_at | When it was made | Shown to the player | As above | Yes (activity time) | The player |
| offers.opponents | Offered player ids and rivals | Fights | As above | Yes (other players' ids) | The player (as cards) |
| offers.fought | Those fought from it | Once each | As above | Yes | The player |
| offers.offered_today | Everyone offered that day | No repeats in a day | As above | Yes (other players' ids) | Nobody |
| player_leagues.player_id | Whose league | Leagues | As the account | Yes | The player |
| player_leagues.league | Its league tier | Leagues | As the account | Yes | The player; its group |
| player_leagues.season | Season it was set in | The soft reset | As the account | No | Nobody |
| league_groups.group_id | A week's group | Leagues | Kept (no player data) | No | Its members |
| league_groups.week | The week | Leagues | Kept | No | Its members |
| league_groups.league | The tier | Leagues | Kept | No | Its members |
| league_groups.members | How many joined | Group size | Kept | No | Nobody |
| league_members.player_id | Who played that week | The table | Until the account goes (see question 6) | Yes | Its group (by display name) |
| league_members.week | The week | The table | As above | Yes | Its group |
| league_members.league | Tier that week | The table | As above | Yes | Its group |
| league_members.group_id | Which group | The table | As above | Yes | Its group |
| league_members.points | Points that week | The table | As above | Yes (activity) | Its group |
| league_members.wins | Wins that week | The table | As above | Yes | Its group |
| league_members.losses | Losses that week | The table | As above | Yes | Its group |
| league_members.draws | Draws that week | The table | As above | Yes | Nobody |
| upload_days.player_id | Whose uploads | The save quota (20 a UTC day) | Today's row only; older days go with the next upload or the next daily retention | Yes | Nobody |
| upload_days.day | The UTC day | As above | As above | Yes | Nobody |
| upload_days.uploads | Accepted uploads that day | As above | As above | Yes (activity) | Nobody |
| name_days.player_id | Who drew another name | Three a UTC day (docs/311) | Today's row only; older days go with the next draw or the next daily retention | Yes | Nobody |
| name_days.day | The UTC day | As above | As above | Yes | Nobody |
| name_days.names | Names drawn again that day | As above | As above | Yes (activity) | Nobody |
| weeks_closed.week | A closed week | Closing once | Kept (no player data) | No | Nobody |
| weeks_closed.closed_at | When | Operations | Kept | No | Nobody |
| clock.id | Always 1 | One row | Kept (no player data) | No | Nobody |
| clock.trusted_at | The machine's clock at the last daily look that found nothing wrong | No deletion by a wrong clock | Kept, written over daily | No | Nobody |
| clock.waits | Whether the deletions wait a day | As above | As above | No | Nobody |
| claims.claim_id | A hash of the player, kind and period | Collect once | Until the account goes | Yes (linked) | The player |
| claims.player_id | Whose reward | Rewards | As above | Yes | The player |
| claims.kind | Week or season | Rewards | As above | No | The player |
| claims.period | Which week or season | Rewards | As above | Yes | The player |
| claims.items | The reward's items | Rewards | As above | Yes | The player |
| claims.created_at | When it was earned | Rewards | As above | Yes | The player |
| claims.collected_at | When it was collected | Collect once | As above | Yes (activity time) | The player |

## 3. The player's rights, as built

- **Access and portability:** `GET /v1/account/export` returns the account, the save headers, the defence and the fight
  history (task 05), the league weeks and the reward claims (task 16). Not in it: the rating (hidden, question 4), and the
  rows that serve one day or one sign-in - session times, the tickets, uploads, offers and drawn names of the day, the fight keys
  (question 11). The saves are in it as headers; their bytes come from `GET /v1/save/{revision}`.
- **Erasure:** `DELETE /v1/account` removes every row that carries the player's id in one transaction; a fight shared
  with another player stays in that player's history with this side nameless (task 05, tested by scanning every
  column of every table, and from other players' offers since task 16). The deleted bytes are written over in
  the database file (THREATS.md T48). Backups made before the deletion still hold the account until they rotate, and so does
  the `.before-restore` copy a restore keeps, until the operator deletes it (question 3). A restore names the accounts it
  brings back and can delete them again (T52).
  It takes the account's secret (on the phone) or its linked Play Games account, so a stolen token cannot delete (T58).
- **Erasure for a player who has neither** (a lost phone, no Play Games link): by writing to the policy's contact address.
  The server knows no name or e-mail, so nothing it holds can prove who is writing. Proposed, for the lawyer (question 12):
  - The player names the player id, if it is known, or the display name; the month they started; roughly when they last
    played; and whether Play Games was linked.
  - The operator looks with `admin find-player` and `admin show-player` (README, "A player asks for deletion and cannot sign
    in": the questions, and which answers count). The commands show the id, the name, the dates of creation, last sign-in,
    last upload and last fight begun, whether Play Games is linked, and how many saves and fights: no more than the check
    needs, and no secret, token, hash, rating or opponent.
  - The operator never tells the writer what the server holds, nor whether an account was found: that would hand a stranger
    someone's data. Opponents see the id and the name too, so knowing them proves little; the wait below is the real protection.
  - The answer is the same for every letter: an account that fits is deleted after 14 days unless it is used meanwhile; one
    that does not goes by itself: 30 days unused, 90 days with saves only, 400 days after the last sign-in. Not playing is
    enough.
  - After the 14 days the operator looks again. An account used since the letter is its owner's, and stays; otherwise
    `admin delete-player <playerId>`. A person does this, not the daily job (README, decisions log).
  - The weak point: an owner who does not open the arena within the 14 days is not warned, as the server has no address to
    write to.
- **Rectification:** the only free-form field, the display name, is redrawn on request; nothing else is entered by the
  player.

## 4. What must change in docs/store/ the day the arena goes online

Today's store documents say the game has no account and sends no gameplay to a server of its own. With the arena:

1. **Data safety** (`docs/store/data-safety-answers.md`):
   - "Account creation" becomes "My app allows users to create an account" (an account is made for the arena). An
     **account-deletion web link** becomes required, beside the in-app delete (task 05's `DELETE /v1/account`), and
     the link's page must say what is deleted and what is kept.
   - New collected types: **Personal info > User IDs** (the player id; the Play Games link if built) for App
     functionality and Account management; **App activity > Other actions** (fights, league results) for App
     functionality; **Files and docs** or **Other user-generated content**? The save backup is the app's own file - a
     question for the reviewer (question 7). None is shared with third parties.
   - "Encrypted in transit: Yes" only if the deployment uses TLS (THREATS.md T21).
   - "Users can request deletion: Yes" (in-app and the web link).
2. **Privacy policy** (`docs/store/privacy-policy-en.md`, `-tr.md`): a new section for the arena server: the data of
   section 2 by purpose, the retention of section 2 (90 days for fights, the account until deletion or inactivity),
   who sees what (opponents and league groups see the display name, the build and results), where the server runs
   and its host, the rights of section 3 and how to use them.
3. **KVKK aydınlatma metni** (`docs/store/kvkk-aydinlatma-tr.md`): the categories (kimlik: takma kimlik;
   işlem güvenliği: şifre özeti, oturum; müşteri işlem: oyun ilerlemesi yedeği, maç geçmişi), purposes, legal grounds
   (sözleşmenin ifası for the arena; meşru menfaat for abuse signals), retention, transfers abroad if the server is
   outside Turkey, and the application route.
4. **Reviewer notes** (`docs/store/reviewer-notes.md`): how a reviewer reaches the account deletion and the arena.

## 5. Questions for a lawyer

1. Is a random player id with a drawn display name personal data under KVKK in this setting, and does the arena make
   the developer subject to VERBIS registration (docs/55 section 4.3)?
2. If the server runs outside Turkey, which transfer route applies (standard contracts notified within five business
   days, per the 2024 amendment), and who signs with the host?
3. Backups: how long may a backup keep a deleted account, and must deletion reach backups or may they rotate out?
4. Must the export include the hidden rating, or can a hidden matchmaking number be kept out as a trade secret / to
   protect the game's integrity?
5. Must the export include abuse-report signals about the player (computed on demand, never stored)?
6. League tables: when a player deletes the account, its past weeks' rows go; is it fine that other players' past
   tables then show one entry fewer, or must they keep a nameless row?
7. The save backup: does Google's Data safety form count an app's own opaque save file as "Files and docs" collected?
8. Abuse signals (THREATS.md T9) are read by a person and never decide anything automatically: is that enough to stay
   outside the rules on automated decision-making, and must the policy mention them?
9. Minimum age and the arena: the game is not aimed at children; does an account system change what the store rating
   and the policy must say?
10. Legal ground for the abuse report and the rate limiter's in-memory address use: legitimate interest, and is a note
    in the policy enough?
11. Must the export also list the rows that live a day (tickets, uploads, offers, names drawn) and the session times, or is naming
    them in the policy enough?
12. Is the path for a player with neither secret nor Play Games link (section 3) enough proof, and is the wait of 14 days
    within the time the law allows (KVKK art. 13: 30 days)? The owner approved the path on 2026-12-22 (docs/95 decision 23);
    the question to the lawyer stands.

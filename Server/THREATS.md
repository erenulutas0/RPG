# The arena server's threat model (docs/73 task 12)

Who attacks: a player with a modified client, a script against the public API, a group of colluding accounts, someone
who reads the open repository. What they want: free wins, rating, rewards, other players' data, or the server down.
What is out of scope until the owner decides to go online: the network in front of the process (TLS, a reverse proxy,
a firewall, DDoS protection) and the machine itself.

Every entry names the test that covers it, or says plainly why there is none. Test names are in `Server/tests/`.

| # | Attack | Defence | Covered by |
|---|---|---|---|
| T1 | Steal or forge a token | Tokens are 256 random bits; only their SHA-256 is stored; a token that is unknown, malformed, expired (24 h), revoked or whose player is gone never passes, and every refusal reads the same | `AccountTests.ABadTokenNeverPasses`, `.OnlyHashesAreStored` |
| T2 | Guess a secret | 256-bit secrets; only hashes stored and compared in constant time; an unknown player costs the same as a wrong secret; sign-in limited per address | `AccountTests.AWrongSecretOrUnknownPlayerIsTheSame401`, `.SecretsMatchInConstantTimeAndOnlyThemselves`, `LimitTests.SignInAttemptsAreLimitedPerAddress` |
| T3 | Create accounts in bulk (alts, spam) | Account creation limited per address per hour | `LimitTests.AccountCreationIsLimitedPerAddress` |
| T4 | Send a result, a rating, a seed or a handicap | The wire has no field for any of them; the server draws the seed, runs the duel and stores it; the rating is never sent | `FightTests.TheServerDecidesAndBothSidesReadIt`, `DefenceTicketTests.ARefusedDefenceIs422AndKeepsTheOldOne` (an injected "handicap" is ignored), `OfferTests.TheRatingIsOnNoAnswer` |
| T5 | Predict the seed | Drawn with `RandomNumberGenerator` inside the fight's transaction, after the ticket is spent | No test: a cryptographic generator's output cannot be tested for unpredictability; the order is in `FightService.Fight` |
| T6 | Replay a fight request to fight twice or keep re-rolling | The `Idempotency-Key` returns the same fight (same seed) for the same request, 409 for another; a new key needs an offered, unfought opponent and a ticket | `FightTests.TheSameKeyIsOneFightAndOneTicket`, `.TheSameKeyInParallelIsOneFight`, `.AfterACrashTheKeyStillMeansOneFight`, `ClientTests.AFightIsFoughtOnceWhateverTheNetworkDoes` |
| T7 | Race requests to spend more than five tickets | The ticket count and the fight are one IMMEDIATE transaction | `FightTests.FiveTicketsADay`, `StoreTests.ThirtyTwoParallelWritersLoseNothing` |
| T8 | Pick weak opponents to farm | Only the current offer's unfought opponents can be fought; offers come from the rating's neighbours and never repeat a foe in a day; self is never offered | `OfferTests.*`, `FightTests.BadFightRequestsAreRefused` (self, unknown, another offer) |
| T9 | Collude: win-trade, feed an alt | Rival fights are unrated; same-day repeats impossible; pairs and feeders are flagged in a report for a person, never banned automatically | `LimitTests.TheAbuseReportFlagsPairsAndFeeders`, `OfferTests.BothRatingsMoveAndRivalsAreUnrated` |
| T10 | Send a build the game would repair into something stronger | The server refuses, never repairs: unknown ids, foreign weapons or skills, counts, duplicates, lines outside the pool | `DefenceTicketTests.EveryRepairIsARefusal` |
| T11 | Read or change another player's data | Every read and write is keyed by the caller's own id from its token; another player's fight, save or claim is 404 like a missing one | `FightTests.TheServerDecidesAndBothSidesReadIt` (a stranger gets 404), `SaveBackupTests.SavesArePrivateAndGoWithTheAccount`, `LeagueTests.AClaimPaysOnceWhateverIsRetried` |
| T12 | Collect a reward twice | A claim is unique per player, kind and period and is marked collected once; the phone grants once per claim id | `LeagueTests.AClaimPaysOnceWhateverIsRetried`, `ClientTests.ACollectRetriedOrDoubledIsOneCollect` |
| T13 | Flood the API | Fixed-window limits per address and per token (in memory), 429 `rate_limited` with Retry-After | `LimitTests.OneTokenIsLimited`, `.OneAddressIsLimited` |
| T14 | Send huge or endless bodies | Per-endpoint limits (64 KB, a save 512 KB) and Kestrel's own (1 MB), both answered 413; malformed JSON is 400; Kestrel's slow-body rate and a 10 s header timeout | `LimitTests.ABodyPastTheServersLimitIs413`, `SaveBackupTests.BadUploadsAreRefused`, `HandshakeTests.MalformedBodiesAreErrorRepliesNotExceptions`; slow bodies: Kestrel's defaults, not retested here |
| T15 | Feed a crafted event log to a decoder | The server decodes only logs it wrote; the phone's decoder refuses corruption, impossible counts and deflate bombs without a large allocation | `EventLogTests.CorruptLogsAreRefusedNeverCrash`, `.ADecompressionBombIsRefused`, `.AnImpossibleCountIsRefusedBeforeAnything` |
| T16 | SQL injection | Every statement takes parameters; no SQL is built from input | `LimitTests.InjectionStringsAreJustValues` |
| T17 | Harvest personal data from logs or the database | No request logging by default; no address in any table or log (rate-limit keys live in memory, tokens only as a hash); secrets, tokens and Play Games ids never stored clear; deletion removes every row | `AccountTests.SecretsAreInNoLogLine`, `.OnlyHashesAreStored`, `DeleteExportTests.DeletingRemovesEveryRowWithThePlayersId` |
| T18 | Change the phone's clock for extra tickets or an early week | Days, weeks, expiries and seasons are the server's clock only | No attack surface: the wire has no time the server reads |
| T19 | Tamper with the save backup to gain power | The save is opaque to the server and never read by it; ranked builds are checked on their own and gear does not count in ranked | `SaveBackupTests.*` (opaque bytes round-trip); the reason is the design (docs/73 section 2) |
| T20 | Hide behind or exhaust a shared address | Behind a reverse proxy every caller has the proxy's address; the forwarded-address header must be trusted only from that proxy when the server is deployed | No test: deployment is out of scope (docs/73); listed for the owner's deployment step |
| T21 | Read traffic on the wire | TLS is the deployment's | No test: out of scope until deployment |
| T22 | Make the database the bottleneck | Writes wait a bounded time and answer 503 `busy`; the client backs off | `StoreTests.TheHostAnswersABusyStoreWith503Busy`, `ClientTests.RetriesBackOffExponentially`; capacity: task 14 |
| T23 | Guess ids (players, fights, claims) | Ids are 64-128 random bits; a missing thing and someone else's thing are the same 404 | Covered with T11 |
| T24 | Deserialization tricks (type names, polymorphism) | System.Text.Json into sealed field-only classes, no type handling | `ContractShapeTests.*` |
| T25 | Play with an old client after a balance patch | The handshake and every fight carry the rules version and hash; a mismatch is 426 | `HandshakeTests.TheEndpointAnswersTheReplyOr426`, `FightTests.BadFightRequestsAreRefused` |
| T26 | Get rewards by deleting and recreating accounts | A new account starts in league 0 with a new rating; account creation is rate-limited | `LimitTests.AccountCreationIsLimitedPerAddress`; league start: `LeagueTests.TheLeaguePageShowsTheGroupWithRivalsMarked` |

## What a person does with the abuse report

`AbuseSignals.Report` over the last window of player-versus-player fights lists `repeat_pair`, `one_way` and `feeder`
signals. Each is a lead, not a verdict: friends who play each other a lot look the same as a feeder. The admin command
that prints the report comes with task 13. No signal changes anything by itself.

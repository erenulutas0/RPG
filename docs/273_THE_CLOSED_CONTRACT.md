# 273 - The closed contract (2026-12-28)

LIST-8 task 144. A phone in somebody's pocket cannot be called back. Whoever does not update goes on sending the messages of the day he installed, for years.
What may never change from that day on, and who is told when it does?

**Now a test says so, by the message and by whom it hits.** Before today the names and types of the fields were held (`WireHistoryTests`); a new form of a
time, another status, another word or a moved door would have gone through every test and broken every phone.

## 1. What was built

| In `Server/tests` | What it is |
|---|---|
| `Golden/messages.txt` | One conversation of the first phone with the server: 60 messages, both ways, all 27 doors under `/v1`, 15 refusals. Each says for whom it is: "every player of the arena, once a day: by this code the phone lets go of the fight" |
| `GoldenMessagesTests` | Sends those requests again and holds today's answers to the golden ones: the status, the code, every field there, each value of the same kind. A new field breaks nothing; a new code, a new door and a new word (a league, a reward at any score, a reason) must be written into the file first |
| `PhoneOne/` | The game's own client library and its contracts, copied as they are, under another name |
| `FrozenPhoneTests` | That old phone plays a week against today's server: account, defence, fights, a lost answer, the save and a second phone, sign-out, deletion. Twenty of them fill a league's group, and the one that wins the week collects its reward. A fight of 89 days ago still plays, one whose answers were all lost is shown two days later. A hash pins the copy, so nobody mends the old phone by accident; until the first build is out another test holds the copy to the sources |
| `FirstDayTests` | What the first day's server wrote down and told: an account's row and a fight's note as literal hashes, a link to Play Games, how long a token lives, how long "busy" may ask to wait, and the limits, which may grow and not shrink |

A broken message reads like this:

> "sixth fight of the day" (POST /v1/arena/fights). This breaks: every player of the arena, once a day: by this code the phone lets go of the fight. The answer
> was 429: {"code":"ticket_empty",...} It is now 403.

**Tried by breaking the server** in nine ways, each taken back:

| The break | Golden messages | Old phone | The older test |
|---|---|---|---|
| Times with thousandths | 40 red | - | - |
| "No tickets left" with 403 | 2 | - | - |
| The winner called "me" | 1, by luck (see below) | - | - |
| The league as a bare number | 1 | - | - |
| The rules' hash in small letters | 0, then the check was mended: 10 | - | - |
| "No defence" as "not found" | 1 | - | - |
| The tickets' door moved | 2 | 1 | - |
| A request must carry something new | 2 | 5 | - |
| A field turned into a property | - | - | 12 |
| Nothing (25 runs in a row) | 0 | 0 | 0 |

**A second reader** was given the tests and asked for changes that harm players and leave everything green. They found nine, and each was right. The worst: another way
of hashing a secret would have lost **every account**, because the golden conversation begins with an empty database and signs in what it has just made. All of them are
red now, each tried. (Two of my own tests let their break through at the first try, a comparison written the wrong way round and a wait that was never reached; that is why each is tried.)

| The break | Whom it would have hit | Red now |
|---|---|---|
| Secrets kept by another hash | every account, and the way back by Play Games | `AnAccountOfTheFirstDaySignsIn`, `AnAccountLinkedOnTheFirstDayIsFoundByPlayGames` |
| 60 calls a minute for an address instead of 300 | everyone behind one address | `NoLimitIsTighterThanOnTheFirstDay` |
| "Busy, wait 30 s" | the phone takes more than eight seconds for a no: each hiccup becomes a failure | `ABusyServerNamesNoWaitThePhoneWouldNotWait`, `ARequestPastItsTimeNamesNoSuchWaitEither` |
| A new reward from 20 points on | collected, shown to nobody, gone | `TheServerSaysNoWordTheFirstPhoneDoesNotKnow` |
| One more part in the note of a fight request; or the note honoured for a day only | whoever lost the answer: ticket spent, fight never seen | `TheNoteOfAFightRequestIsStillReadTheSameWay`; `AFightWhoseAnswersWereLostIsShownDaysLater` |
| The league's table with oneself on top | the last one sees himself rise | `TheFirstPhoneStillGetsTheRewardOfAWeekItWon` |
| Fights older than a week without their events | whoever looks at an old fight | `AFightOfLongAgoStillPlays` |
| A token's life in thousandths of a second | whoever taps something that is not asked twice | `AnAccountOfTheFirstDaySignsIn` |
| The winner called "me" | everyone; it was red before only when one of five fights on chance seeds was won | `ItKnowsWhoWonWhicheverSideThatIs` and two more |

## 2. What may never change

| What | Whom it hits | Allowed |
|---|---|---|
| The address of the server and the 27 doors (method and path) | everyone at once | a new door beside the old |
| A field's name, type and meaning; that it is there | whoever reads it | a new field in an answer |
| What a request must carry | everyone who has not updated | a new field that may be missing, and missing means "the first phone" |
| The status and the code of a refusal | the phone chooses what it does by them | a new code only where the first phone's general sentence is good enough |
| Forms: a time as `2026-12-14T09:30:00Z`, a hash as 16 capital hex digits, base64, whole numbers | everyone | - |
| Words: win, loss, attacker, league_3, forge_seal, the 36 reasons of a fight | the phone shows nothing for one it does not know | a new app first, the word months later |
| The secret: 64 hex digits, good as long as the account is kept (an unused one 30 days, one with saves only 90, any other 400 days after its last sign-in), and **how the server keeps it** | an account is gone without it | a longer one for new accounts, never a rule that shuts out the old |
| `Idempotency-Key` on a fight, `claimId` on a reward: twice sent is once done | whoever loses the net at the wrong second pays or is paid twice | - |
| The event log's versions 1, 2 and 3 | every fight already stored and every phone that shows one | a version 4 only for phones that say they read it |
| 426 `update_required` | it is the one sentence by which an old phone learns that it is old | - |

The wire's own version number is no way out: it shuts out every older phone in one second. It is the emergency exit.

## 3. What must be settled before the first phone goes out

Free today, dear afterwards. In this order:

1. **The address.** The game does not call the server yet, so none is written anywhere. It must be a name the owner holds (a domain), never the machine's number
   or the host's name: moving house would cut off every phone. And no pinned certificate: it runs out while the phone sleeps.
2. **Two tables in the app** (section 4). A phone that knows only one table cannot be taught another.
3. **Accounts nobody holds.** The answer to "make me an account" is lost now and then, the phone asks again and a second account is born (task 142, pull request 69, counted them). If the phone
   makes the secret itself and sends it along, asking twice finds the same account. The field may be missing, so it can come later too; but phones without it stay.
4. **The general sentence.** The page must have words for a code it does not know, a reward it does not know (a season's frame comes with a new name every season:
   `frame_s2_league_3`, read by its form) and a reason it does not know. The client library hands all three through as they are, but for one place: a refusal of the **sign-in** itself
   reaches the page as "refused" without its code and its sentence, so a new code there would say nothing at all. The page is not built yet.
5. **On the day the build leaves the house:** run `FreezeThePhone` once more, commit, and note the build's number in `PhoneOne/README.md`. Then `Shipped` in `FrozenPhoneTests` becomes true. Until
   then a test asks for a new freeze whenever the client changes.

## 4. The day the duel's table changes

The one break nobody would call one. Each new number in the duel is a new table with a new hash, and the server answers every phone with another hash 426. The test
`APhoneWithYesterdaysTableLosesTheArenaAndNothingElse` shows it: account, defence and save go on, the fights do not. The server is changed in a second, the phones
update over days or weeks. **Every balance change of the arena would shut the arena for most of its players.**

The way round it needs nothing new on the wire (`APhoneThatCarriesTwoTablesPlaysOnEitherSideOfTheChange`):

1. The new app carries both tables, today's and the coming one. It asks with the coming one; refused, it asks with today's.
2. The app goes out. Nothing changes for anybody.
3. When nine of ten players have it, the server's setting `Server:Rules` is turned. The new phones change over by themselves; the last tenth is told to update.

It costs a few kilobytes and one rule: **no table is turned on before an app that knows it has been out for some weeks.** The server cannot count yet who has which app;
the handshake carries the app's version, so a counter by version in `/metricz` would do.

## 5. What this does not hold

- Six of the seventeen codes never come up in the conversation (`payload_too_large`, `upload_quota`, `storage_full`, `rate_limited`, `busy`, `internal`): their status and meaning are held, and of
  `busy` the wait; what the phone does with the others is held by its own older tests. No other header is held.
- Rows of the first day: an account, a link and a fight's note. A whole database of a released build should be kept beside them on the day there is one.
- No real phone and no Unity: the old phone is the client library, not the game's screens. `JsonUtility` is stood in for by a reader with the same limits.
- The words are the ones the server can say today. What the game writes under them is the game's matter.
- The answers' numbers are not held, only their kinds: what a fight's result means is held by the duel's own golden files.
- The conversation runs on the default table; the first release's table has its own test (`RulesTableTests`).

## Özet

Oyunu bir kez yükleyip hiç güncellemeyen biri, sunucuya yıllarca aynı mesajları yollar. Artık her mesajın altın bir kopyası var (60 mesaj, 27 kapı). Sunucuda bir şey
değişip eski telefonu bozarsa test hangi mesajın bozulduğunu ve kimi vurduğunu söylüyor. Ayrıca bugünkü telefon kodunun donmuş bir kopyası her testte bir hafta oynuyor.
Sonra ikinci bir okuyucudan, testlerin göremeyeceği bozmalar bulması istendi; dokuz tane buldu. En ağırı bütün hesapları kaybettirirdi (gizli anahtarın saklanma biçimi).
Hepsi için sınama yazıldı ve her biri denendi.

İlk telefon çıkmadan karar bekleyenler: sunucunun adresi size ait bir alan adı olmalı. Uygulama iki duello tablosunu birden taşımalı; yoksa her denge değişikliğinde
güncellemeyen herkes arenanın dışında kalır. Hesabın gizli anahtarını telefon üretmeli, yoksa bağlantı koptuğunda sahipsiz hesaplar doğar.

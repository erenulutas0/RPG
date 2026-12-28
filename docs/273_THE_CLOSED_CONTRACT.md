# 273 - The closed contract (2026-12-28)

LIST-8 task 144. A phone in somebody's pocket cannot be called back. Whoever does not update goes on sending the messages of the day he installed, for years.
What may never change from that day on, and who is told when it does?

**Now a test says so, by the message and by whom it hits.** Before today the names and types of the fields were held (`WireHistoryTests`); a new form of a
time, another status, another word or a moved door would have gone through every test and broken every phone.

## 1. What was built

| In `Server/tests` | What it is |
|---|---|
| `Golden/messages.txt` | One conversation of the first phone with the server: 60 messages, both ways, all 27 doors under `/v1`, 15 refusals. Each says for whom it is: "every player of the arena, once a day: by this code the phone lets go of the fight" |
| `GoldenMessagesTests` | Sends those requests again and holds today's answers to the golden ones: the status, the code, every field there, each value of the same kind. A new field breaks nothing; a new word, a new code and a new door must be written into the file first |
| `PhoneOne/` | The game's own client library and its contracts, copied as they are, under another name |
| `FrozenPhoneTests` | That old phone plays a week against today's server: account, defence, fights, a lost answer, the save and a second phone, the week's reward, sign-out, deletion. A hash pins the copy, so nobody mends the old phone by accident |

A broken message reads like this:

> "sixth fight of the day" (POST /v1/arena/fights). This breaks: every player of the arena, once a day: by this code the phone lets go of the fight. The answer
> was 429: {"code":"ticket_empty",...} It is now 403.

**Tried by breaking the server** in nine ways, each taken back:

| The break | Golden messages | Old phone | The older test |
|---|---|---|---|
| Times with thousandths | 40 red | - | - |
| "No tickets left" with 403 | 2 | - | - |
| The winner called "me" | 1 | - | - |
| The league as a bare number | 1 | - | - |
| The rules' hash in small letters | 0, then the check was mended: 10 | - | - |
| "No defence" as "not found" | 1 | - | - |
| The tickets' door moved | 2 | 1 | - |
| A request must carry something new | 2 | 5 | - |
| A field turned into a property | - | - | 12 |
| Nothing (25 runs in a row) | 0 | 0 | 0 |

## 2. What may never change

| What | Whom it hits | Allowed |
|---|---|---|
| The address of the server and the 27 doors (method and path) | everyone at once | a new door beside the old |
| A field's name, type and meaning; that it is there | whoever reads it | a new field in an answer |
| What a request must carry | everyone who has not updated | a new field that may be missing, and missing means "the first phone" |
| The status and the code of a refusal | the phone chooses what it does by them | a new code only where the first phone's general sentence is good enough |
| Forms: a time as `2026-12-14T09:30:00Z`, a hash as 16 capital hex digits, base64, whole numbers | everyone | - |
| Words: win, loss, attacker, league_3, forge_seal, the 36 reasons of a fight | the phone shows nothing for one it does not know | a new app first, the word months later |
| The secret: 64 hex digits, worth something for ever | an account is gone without it | a longer one for new accounts, never a rule that shuts out the old |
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
   `frame_s2_league_3`, read by its form) and a reason it does not know. The client library hands all three through as they are; the page is not built yet.
5. **On the day the build leaves the house:** run `FreezeThePhone` once more, commit, and note the build's number in `PhoneOne/README.md`. Until then the copy follows the sources.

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

- No real phone and no Unity: the old phone is the client library, not the game's screens. `JsonUtility` is stood in for by a reader with the same limits.
- The words are the ones the server can say today. What the game writes under them is the game's matter.
- The answers' numbers are not held, only their kinds: what a fight's result means is held by the duel's own golden files.
- The conversation runs on the default table; the first release's table has its own test (`RulesTableTests`).

## Özet

Oyunu bir kez yükleyip hiç güncellemeyen biri, sunucuya yıllarca aynı mesajları yollar. Artık her mesajın altın bir kopyası var (60 mesaj, 27 kapı). Sunucuda bir şey
değişip eski telefonu bozarsa test hangi mesajın bozulduğunu ve kimi vurduğunu söylüyor. Ayrıca bugünkü telefon kodunun donmuş bir kopyası her testte bir hafta oynuyor.
Dokuz ayrı bozma denendi; biri kaçtı, sınama düzeltildi, şimdi onu da görüyor.

İlk telefon çıkmadan karar bekleyenler: sunucunun adresi size ait bir alan adı olmalı. Uygulama iki duello tablosunu birden taşımalı; yoksa her denge değişikliğinde
güncellemeyen herkes arenanın dışında kalır. Hesabın gizli anahtarını telefon üretmeli, yoksa bağlantı koptuğunda sahipsiz hesaplar doğar.

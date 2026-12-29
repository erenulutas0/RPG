# 311 - How often a name is drawn (2026-12-29)

LIST-9 task 170, judged on `main` 18c3bc4b2. The arena draws every player's name: an adjective, a noun and a number, 40 x 40 x 10,000. No player types one.
How often may one draw again, and what is a certain name worth to somebody who wants it?

**In short:** any two words of the list could be had by will in thirteen minutes. A player may now draw three times a day, and a wanted pair takes one account a year and a half.
**The limit slows a hand, not a program:** new accounts still bring any pair in about a day. A pair that nobody should wear has to leave the word list. That is the owner's to decide, and no word was taken out here.

## 1. What it was, and what it is now

Drawing again (`POST /v1/account/name`) had only the general limit of 120 calls a minute. A pair of words is one draw in 1,600.

| How a wanted pair is had, on average | Before | Now |
|---|---|---|
| One account, drawing again | 13 minutes | **533 days**; half of those who try have it within a year, 1 in 18 within a month |
| The pair **and** the number: another player's whole name | 93 days | never (14,600 years) |
| One word alone | 20 seconds | 13 days |
| A program that makes accounts from one address: four draws each at once, three more every day | 5 minutes, with three sign-ins | **22 hours: the way that is left** |
| The same from a whole IPv6 /48 | less | under two hours |
| By chance, wanting nothing | 1 player in 1,600 | the same |

**The limit:** three names a UTC day for each player (`DisplayNames.DrawsPerDay`; `Server:Limits:NamesPerDay`). The name an account begins with is not counted.
The fourth call gets the answer every phone knows from the other limits: `rate_limited`, with the time until the next day. The count is in the store (`name_days`), so neither a restart nor a second sign-in begins it anew.
Three is enough to get away from a name one dislikes, and too few to hunt one by hand.

**Why the way over new accounts stays open.** An address may make thirty accounts at once and ten an hour, because a school class shares one address (docs/270). A second budget for names by address would turn 22 hours into about three days:
no answer to a program that waits, and one more rule to keep. Each new account also starts from nothing: no league, no points, no kept save.

## 2. What a name is worth

- **Nothing to sell.** Names are not unique, cannot be given away, and do nothing in a fight.
- **A flag.** Opponents, the league's group and the list of fights show it. Thirty accounts with the same two words are a uniform that the game itself put on them.
- **A mask.** "Storm Hawk 412" beside "Storm Hawk 4127" reads as the same player. The phone receives the player's id, but no screen has to show it.

So the harm lies in the two words, not in the number. A list without a bad pair needs no limit at all; a list with one is not saved by a limit, for chance alone gives it to 6 players of 10,000.

## 3. Taking a word out

Nobody plays on the server yet, so today it costs nothing. Later, names already drawn would stay until somebody renames them.

- **A noun or an adjective:** one word in `Server/src/Rules/Accounts.cs`. With another in its place the count stays 40 x 40, which `MutantsWireTests` holds.
- **A number:** `Draw()` takes any below 10,000. Leaving some out is a few lines there, in `IsDrawable`, and a test.
- Which words and numbers, and why, is with the owner in the task's note.

## 4. Tests

`NameDrawTests`, four, three of them red first: three a day and the next at midnight UTC, the refusal's code and its time, the last name stays; two phones of one player share the count; forty calls at once draw three; the default.
The setting is lifted for tools and tests with the others. `THREATS.md` has a row, `PRIVACY.md` three. `/metricz` counts this refusal among `rate_limited`, which docs/270 reads as a sign of phones kept out: look at the route in the log before believing it.

## Özet

- Oyuncu adlarını sunucu bir kelime listesinden çekiyor. Belirli iki kelimeyi isteyen biri onu **13 dakikada** alabiliyordu, çünkü yeniden çekmenin sınırı yoktu.
- **Artık günde üç kez** yeniden çekilebiliyor. Tek hesapla istenen çift ortalama bir buçuk yıl sürüyor.
- **Sınır eli yavaşlatır, programı durdurmaz:** durmadan yeni hesap açan bir program istediği çifti yaklaşık bir günde bulur. Bunu kapatmak bir okul sınıfını dışarıda bırakırdı.
- Şans da kalır: 10.000 oyuncunun altısı belirli bir çifti hiç istemeden alır.
- Bu yüzden kimsenin taşımaması gereken bir ad varsa **kelime listeden çıkmalı**. Hangileri olduğu görev notunda yazılı; ben hiçbirini çıkarmadım, karar sahibin.
- Sunucuda henüz oyuncu yok. İlk hesap açılmadan yapılırsa bedeli yok.

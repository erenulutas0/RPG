# 268 - What players of this genre complain about (2026-12-28)

LIST-8 task 149. The ten commonest complaints in 2025 and 2026, how the game stands on `main`, and one line of what to do for each. Read on 2026-12-28; nothing was built.

## How it was counted

Nine games of the genre on Steam, through [VaporLens](https://vaporlens.app), which sums up the written reviews by machine. It gives each complaint a weight, how often it is named over all reviews. Behind six of the nine stand 175,000 reviews
(Megabonk 105,664, Vampire Survivors 19,987, Halls of Torment 19,691, Brotato 17,879, Deep Rock Galactic: Survivor 8,726, Soulstone Survivors 2,820); for Army of Ruin, Grind Survivors and Entropy Survivors no number is shown.
The ranking is by **in how many of the nine** a complaint is listed, then by its weight.

**Three weak points.** The words are the machine's, not a player's. The reviews of older games go back before 2025. And **phones are hardly in it**: Google's store pages gave no text, Apple's show a handful of picked reviews, three of them from this time. So the money complaint
(row 10) stands on fewer sources than it deserves; on phones it is the first one that comes up in every search.

## The ten

| # | Complaint | In how many of 9, highest weights | The game on `main` today | One line of what to do |
|---|---|---|---|---|
| 1 | **It crashes, and the run is gone.** "A crash can wipe 20-30 minutes of progress" (Halls of Torment) | 9; .25 Halls of Torment | A climb is written down at each gate, and a killed app begins that floor again (docs/75, on for everybody). So a crash costs one floor (about 7 minutes for a person, docs/115), not the climb. Nothing tells us of a crash but Google's vitals | Say it: one line at the first gate, "from here on nothing is lost if the phone rings". It is built and no player knows it |
| 2 | **It stutters when the screen is full**, late in the run most of all | 9; .30 Deep Rock, .21 Soulstone | At most 40 foes stand at once (`HordeRule.SceneCap`), the picture aims at 60. Measured on one strong phone only (docs/121) | One cheap phone in the closed test, on the last floor; then docs/148's choice "draw the fight at 30" |
| 3 | **Grind**: hours of gathering before one is strong enough | 8; .37 Deep Rock, .37 Army of Ruin | The first tier is built for no gear at all, so no grind stands before the first win. A whole set at +9 is about 36 days at an hour a day (docs/79) | Leave the pace, show the next step: docs/88's near goals are built and stand behind a switch; the closed test's third-day question on a goal (docs/115, no. 5) decides them |
| 4 | **Too little in it**: maps, foes, weapons | 8; .20 Army of Ruin (five maps) | Five floors and a finale, six heroes with a weapon of their own, four shared weapons, four tiers | Nothing now. Six heroes are more than most have; tell of them on the store page, before the floors |
| 5 | **Always the same** after some hours | 8; .37 Brotato, .33 Army of Ruin | The rooms and the order of events are much the same from climb to climb; what changes is the hero, the cards and the tier | The trial of the day (docs/89), another rule each day on the same floors, is built and behind a switch: the cheapest answer |
| 6 | **Balance**: a wall at one step, and things not worth taking | 7; .30 Deep Rock ("Hazard 3-4"), .29 Brotato | Every tier and each hero is measured (docs/78, 77). For a clumsy hand the heroes lay between 36 of 100 won (Vanguard) and 92 (Bastion) in docs/77, on purpose | Say it on the hero's card: "forgiving" and "for a sure hand", in place of making them alike |
| 7 | **No playing together** | 7; .23 Vampire Survivors, .21 Brotato | Alone. The arena fights another player's build, not the player | No promise on the store page. The word "multiplayer" does not belong there |
| 8 | **It is not told**: what evolves with what is found in a wiki | 5; .20 Vampire Survivors | A weapon evolves with its matching book. **The game says so nowhere before it happens**; the one hint is an achievement ("Evolve a weapon with a matching tome") | The book's card names the weapon it belongs to when the hero holds it. One line on a card, the best return on this page |
| 9 | **One cannot see the blow** for the effects | 5; .25 Vampire Survivors | Marks on the ground come before every heavy blow. No setting lowers effects, there is none for shaking either | A setting "fewer effects": the hero's own at half strength, the foes' marks never |
| 10 | **Money**: advertisements, a price on every step, paid add-ons | 4 on Steam, .17 Deep Rock; on phones the loudest: "You cannot 100% complete timed events without buying extra event currency" (Archero 2, 21 March 2025), "adds went from about 30 seconds to about a minute" (Archero 2, 14 October) | One video after a run, by choice, and one product that skips it; power is never sold (docs/58). No energy, no forced advertisement | Put it on the store page in plain words: "no energy, no forced ads, power is never sold" |

**Just below:** luck decides too much (4 of 9; the first complaint of Megabonk, .19); the maker has gone silent (4; .11 there: "no updates for months"); **a run is too long** (3; .18 Vampire Survivors, .16 Halls of Torment, both at
30 minutes, .05 Soulstone). Ours is some 22 minutes for a skilled hand and 37 for a person by docs/77's reckoning, and it can be left at every gate. A marketing article of [19 May 2026](https://howtomarketagame.com/2026/05/19/2026-state-of-bullet-heavens-how-vital-shell-succeeded/)
has a maker say of the genre: "they feel like they are engineered to get me stuck for 200 hours".

## What stands out

1. **Of the ten, four are already answered and not told** (1, 3, 6, 10). They cost a line each, not a build.
2. **Two are real gaps with little work**: what evolves with what (8), and fewer effects (9).
3. **One is unknown**: how it runs on a cheap phone (2). It is also the commonest complaint of all together with the crashes.
4. What we cannot have, we should not hint at (7).

## Not checked

No reviews of Google Play could be read, so nothing here is counted on phones. The game's column is from `main`'s code and pages; no player of ours was asked. docs/115's ten questions ask about row 3 (no. 5) and the length (no. 6); none asks about rows 5, 8 and 9.

## Sources (read 2026-12-28)

VaporLens: [Megabonk](https://vaporlens.app/app/3405340/megabonk), [Deep Rock Galactic: Survivor](https://vaporlens.app/app/2321470/deep_rock_galactic_survivor), [Vampire Survivors](https://vaporlens.app/app/1794680/vampire_survivors),
[Halls of Torment](https://vaporlens.app/app/2218750/halls_of_torment), [Brotato](https://vaporlens.app/app/1942280/brotato), [Army of Ruin](https://vaporlens.app/app/1918040/army_of_ruin), [Soulstone Survivors](https://vaporlens.app/app/2066020/soulstone_survivors),
[Grind Survivors](https://vaporlens.app/app/3816930/grind_survivors) (updated 2026-12-01), [Entropy Survivors](https://vaporlens.app/app/2602030/entropy_survivors) (updated 2026-09-12). The others show no date.
App Store: [Archero 2](https://apps.apple.com/app/6502820653) (reviews of 24 January 2025, 21 March 2025 and an "Oct 14" without a year), [Survivor!.io](https://apps.apple.com/us/app/survivor-io/id1528941310) and
[Heroes vs. Hordes](https://apps.apple.com/app/id1608898173) (older reviews only, not counted).

## Özet

Bu türün dokuz oyununda oyuncuların en çok yakındığı on şey sayıldı (Steam yorumlarının özetleri; telefon mağazalarından çok az yorum okunabildi).
Sıra: çökme ve kaybolan sefer, takılma, angarya, az içerik, tekrar, dengesizlik, birlikte oynayamama, anlatılmayan kurallar, karmaşık ekran, para.
Dördünün cevabı bizde zaten var ama oyuncuya söylenmiyor: kapıda kayıt, eşyasız kazanılan ilk zorluk, kahraman farkı, zorla reklam ve satılan güç olmaması. Her biri bir satır yazı.
İki gerçek eksik az iş ister: hangi silahın hangi kitapla evrildiğini oyun önceden söylemiyor; efekt azaltma ayarı yok.
Bilinmeyen tek şey ucuz telefonda nasıl çalıştığı; en sık şikâyet de o.
Birlikte oynama yok, mağaza sayfası da ima etmemeli.

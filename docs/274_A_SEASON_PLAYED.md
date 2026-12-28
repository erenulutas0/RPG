# 274 - A season, played before it is played

LIST-8 task 143, 2026-12-28. A thousand players, three months, those who stop and those who cheat, over the arena's own rules: the offers are
`Matchmaking`'s, the hidden rating is Glicko, the week is `Leagues`', every fight is the duel itself (best of three, the first release's table).
**Nothing in `Server/src` is changed.** Tool: `Server/tools/LeagueSim`, `dotnet run ... -- season [first seed] [seeds] [part]`; eight seeds a line,
52,000 to 174,000 fights each (153,000 in the world of section 1). One run, 50 minutes; all numbers of this page are from it but
those of the last small table, which are from a second one over the same seeds.

**Invented are the people**, and every number below hangs on it: a fifth fights once a week, three tenths once a day, three tenths on four days with
every ticket, a fifth every day with every ticket (five). Half stop after their first week, then 30, 22, 17, 14 and 10 of 100 a week, the diligent more
seldom; and in any week 12 of 100 stay away. A thousand come on the first day and 150 every week after. Builds are drawn from 240 of the server's own, the
worst wins 28 of 100, the best 72, and people get better the longer they stay. Two builds fight at most 32 different fights; later ones between them are drawn from those.

## 1. The shape, week by week

| Week | Fought | League 0 | 1 | 2 | 3 | 4 | Of a table's entries people (0/1/2/3/4), of 100 | Up | Down | Foe who has stopped, of 100 fights |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 879 | 879 |  |  |  |  | 100 | 160 | 0 | 0 |
| 2 | 582 | 485 | 97 |  |  |  | 96/82 | 113 | 19 | 42 |
| 3 | 536 | 408 | 113 | 15 |  |  | 98/86/74 | 105 | 22 | 52 |
| 4 | 521 | 372 | 119 | 27 | 3 |  | 98/96/100/16 | 102 | 28 | 58 |
| **5, a new season** | 527 | 486 | 35 | 5 | 2 |  | 100/100/23/9 | 106 | 7 | 61 |
| 6 | 530 | 429 | 90 | 8 | 2 | 1 | 100/100/38/13/5 | 106 | 18 | 64 |
| 7 | 556 | 411 | 119 | 19 | 5 | 2 | 97/93/93/23/11 | 111 | 26 | 65 |
| 8 | 572 | 397 | 134 | 32 | 5 | 4 | 97/100/100/25/21 | 114 | 33 | 67 |
| **9, a new season** | 581 | 525 | 42 | 8 | 7 | 0 | 100/100/41/33 | 117 | 8 | 68 |
| 10 | 598 | 475 | 104 | 11 | 7 | 3 | 99/80/53/33/14 | 120 | 20 | 69 |
| 11 | 604 | 437 | 130 | 24 | 7 | 6 | 99/100/100/33/30 | 117 | 30 | 70 |
| 12 | 627 | 431 | 145 | 36 | 8 | 7 | 97/90/100/40/36 | 123 | 36 | 71 |
| **13, a new season** | 633 | 567 | 47 | 10 | 9 | 0 | 99/91/51/46 | 128 | 9 | 72 |

- **It is no ladder but a floor with a few steps on it.** In a season's last week seven of ten stand in the lowest league, in its first nine of ten.
- **The upper leagues are empty rooms.** League 3 and 4 hold at most nine people each of six hundred; half and more of their tables are generated
  rivals. The first comes to league 3 in week 4, to league 4 in week 6.
- **Three other worlds.** With nobody new after the first day 125 fight in week 13, and it is less a floor: in week 12 only 54 of 100 stand in the lowest league, since those who are left are the
  diligent. With nobody who ever stops (880 a week) league 4 holds 11 at most. Where all have found the best builds already the shape is the same.
- **72 of 100 defences met in week 13 belong to people who have stopped.** The pool never ran dry (less than one fight in two hundred went to a generated rival), but it is not free: a defence that
  belongs to nobody wins nobody a point. In the world where nobody stops, who comes once a day has 13 points a week; here 10, since his own defence is attacked more seldom.

## 2. Who gets what

Those who fought in the last week:

| Who | How many | Best league | Points a week | of them by defences | Seals a month | Scrolls a month |
|---|---|---|---|---|---|---|
| once a week | 49 | 0.0 | 2.4 | 1.4 | 0.0 | 0.1 |
| once a day | 134 | 0.2 | 9.8 | 2.8 | 0.0 | 0.0 |
| four days, every ticket | 216 | 0.6 | 22.9 | 2.8 | 0.0 | 0.2 |
| every day, every ticket | 233 | 1.5 | 38.3 | 3.1 | 0.4 | 1.8 |

- **The ladder counts fights, not skill.** Where somebody stands goes with how much he fights at .83 and with how good his build is at .16 (rank
  correlation, 1 is all). The better half of the once-a-day has 10 points a week, the worse half of the every-ticket 37. (Skill is here how good one's *build* is. Who also *answers* the build he sees is another matter: section 3.)
- **Who comes once a day can hardly rise at all.** Ten points are needed to rise (`Leagues.MinPointsToRise`); his seven fights, half of them won, bring about seven and his defence nearly three.
  And a fifth of a table rises, while those with every ticket are by themselves more than a fifth. 40 of 100 (±5) who stayed eight weeks ever left the lowest league. The first prize of the lowest league goes to its first
  three alone.
- That no fight may be lost is not the reason: the matchmaker gives everybody foes he beats half the time (46 to 52 of 100 in every row), as it should.
  **So points, which count wins, can only count how often one came.**

## 3. Cheats, and who thinks

The same people twice, honest and not: 80 twins who live the same days with the same dice of their own and use every ticket, three in five of them on four days a week and two on seven; they are never away. The world around them is not the same to the fight, since
one other offer moves everything after it. In brackets half the interval of 90 % over the eight seeds.

| Way | Fights won of 100 | Points a week | above the twin | League, mean | above the twin | Scrolls a month | above the twin | Named by the week's report, of 100 weeks |
|---|---|---|---|---|---|---|---|---|
| honest | 50 | 29.4 |  | 0.49 |  | 1.2 |  | 0 |
| the worst defence there is, for easier foes | 51 | 29.3 | -0.0 (±0.4) | 0.52 | +0.03 (±0.11) | 1.4 | +0.2 (±0.3) | 1 |
| takes the weakest defence of three, and asks until three are there | 52 | 30.1 | +0.7 (±0.4) | 0.66 | +0.17 (±0.08) | 1.8 | +0.6 (±0.2) | 1 |
| asks for new offers until one is weak | 52 | 29.9 | +0.5 (±0.6) | 0.55 | +0.06 (±0.12) | 1.4 | +0.2 (±0.4) | 7 |
| rises, then stays away in the season's last week | 50 | 25.5 | -3.8 (±0.4) | 0.31 | -0.18 (±0.06) | 0.7 | -0.5 (±0.2) | 0 |
| three more accounts of his own that lose to him | 51 | 30.2 | +0.8 (±0.5) | 0.46 | -0.03 (±0.08) | 1.1 | -0.1 (±0.3) | 5 |
| the same three, and he goes down to where they stand | 46 | 28.0 | -1.4 (±0.5) | 0.34 | -0.15 (±0.05) | 0.7 | -0.6 (±0.2) | 2 |
| **no cheat: thinks.** Keeps three builds and sends the one that does best against the card | 68 | 38.3 | +9.0 (±0.7) | 1.33 | +0.84 (±0.03) | 4.3 | +3.0 (±0.2) | 29 |
| **a program that answers the card**: plays the duel against every build on offer and sends the best answer of all | 92 | 49.0 | +19.7 (±0.7) | 1.70 | +1.21 (±0.07) | 5.2 | +4.0 (±0.2) | 62 |

- **The old tricks pay little.** A bad defence gives its points away; three accounts that lose to their owner bring him .8 points a week and no league; to go down to them costs him more than they give. The weakest of three pays a little (+.17 of a league): the card shows
  which it is.
- **The card shows the whole build, and the attack is sent afterwards.** Whoever answers what he sees wins 68 of 100 with three builds of his own and a clear head, and 92 with a program that does nothing but play the public duel at
  home. No server is broken into and no message is forged; nothing in the rules forbids it. It is worth a league and a quarter and four scrolls a month.
- That is no reason to hide the card: reading the foe and answering him is the game's best thought. It is a reason to **decide when** the answer is given. **With the build settled before the offer is seen, and nothing else changed, the program wins 59 and stands .24 (±.16)
  of a league above its twin instead of 1.21**, the thinking one 53 and .22 (±.10) instead of .84.
- **Where many think, the others pay.** With 300 of the first thousand thinking they win 71 of 100 and everybody else has 21.1 points a week instead of 22.2.
- **The week's report names the wrong people.** Two honest players a week; the one who thinks in 29 of 100 weeks; the program in 62; the three accounts, the only ones that break a rule, in 5. It looks for pairs that met six times, for who won five times of somebody
  and never lost, and for a defender whose eight lost defences or more all went to one attacker or two; who plays well among few has those. It is a list of whom to look at, never of whom to punish, as `AbuseSignals` says of itself.
- Forged messages, bought accounts and teams who agree outside the game were not played.

## 4. What the rules could be

One number each against today, the world of section 1; mean league and scrolls are those of who stayed eight weeks or more:

| Rules | In leagues 0/1/2/3/4, of 100 | People in a table | Once a day: ever rose, of 100 | Mean league: once a day / four days / every ticket | Scrolls a month, the same | Place explained by skill / by fights |
|---|---|---|---|---|---|---|
| **today** | 78/17/3/1/1 | 99/90/76/38/27 | 40 (±5.0) | 0.02 / 0.14 / 1.00 | 0.0 / 0.2 / 2.1 | 0.16 (±0.04) / 0.83 (±0.01) |
| six points are enough to rise from the lowest | 78/17/3/1/1 | 99/89/76/39/26 | 42 (±5.5) | 0.03 / 0.14 / 1.00 | 0.0 / 0.2 / 2.1 | 0.16 (±0.04) / 0.83 (±0.01) |
| only who lost more than he won falls | 77/18/3/1/1 | 98/87/76/39/27 | 39 (±5.4) | 0.03 / 0.16 / 1.02 | 0.0 / 0.2 / 2.1 | 0.16 (±0.04) / 0.82 (±0.01) |
| **three tenths rise**, not two | 67/22/7/3/1 | 97/94/90/79/45 | 64 (±5.4) | 0.06 / 0.25 / 1.57 | 0.0 / 0.2 / 3.0 | 0.14 (±0.04) / 0.89 (±0.00) |
| no reset between seasons | 60/23/10/4/3 | 98/100/75/99/85 | 45 (±4.7) | 0.05 / 0.39 / 2.18 | 0.0 / 0.3 / 3.4 | 0.15 (±0.03) / 0.89 (±0.00) |
| who stays away falls | 80/16/3/1/1 | 98/96/69/26/21 | 39 (±6.9) | 0.02 / 0.12 / 0.81 | 0.0 / 0.2 / 1.9 | 0.15 (±0.04) / 0.81 (±0.01) |
| **the first fifteen fights of a week count** | 79/17/4/0/0 | 99/91/78/17/- | 38 (±5.3) | 0.03 / 0.46 / 0.53 | 0.0 / 0.9 / 1.0 | 0.27 (±0.04) / 0.43 (±0.05) |
| the best fifteen count | 78/17/4/1/0 | 99/89/80/22/12 | 40 (±4.4) | 0.03 / 0.14 / 0.87 | 0.0 / 0.2 / 1.8 | 0.15 (±0.04) / 0.82 (±0.01) |
| **a win pays by the foe** | 78/16/3/1/1 | 99/96/71/45/33 | 38 (±4.1) | 0.04 / 0.22 / 0.89 | 0.0 / 0.3 / 2.0 | 0.36 (±0.04) / 0.51 (±0.03) |
| a league opens when 40 fight in the one below it | 79/18/3/0/0 | 99/87/73/-/- | 39 (±5.1) | 0.03 / 0.14 / 0.75 | 0.0 / 0.2 / 1.6 | 0.15 (±0.03) / 0.83 (±0.01) |
| the first fifteen, and by the foe | 80/17/3/0/0 | 99/96/76/18/7 | 51 (±4.8) | 0.08 / 0.42 / 0.48 | 0.1 / 0.9 / 1.0 | 0.39 (±0.04) / 0.24 (±0.04) |
| the best fifteen, and by the foe | 79/16/3/1/1 | 99/100/71/44/34 | 39 (±4.5) | 0.03 / 0.24 / 0.88 | 0.0 / 0.4 / 1.9 | 0.36 (±0.04) / 0.46 (±0.04) |
| the first fifteen, by the foe, three tenths rise | 70/21/7/2/0 | 99/95/88/58/21 | 67 (±5.4) | 0.18 / 0.73 / 0.81 | 0.1 / 1.3 / 1.4 | 0.39 (±0.04) / 0.27 (±0.05) |
| **+ no reset** | 54/22/12/7/5 | 100/99/99/92/100 | 68 (±5.2) | 0.42 / 1.59 / 1.71 | 0.2 / 2.2 / 2.2 | 0.39 (±0.04) / 0.32 (±0.05) |

"By the foe": a win over a foe whose hidden rating is below 1450 pays one point, below 1600 two, above it three (today every win pays two); a generated rival and a draw pay what they pay today.

- **Two rules make it a ladder of skill**: only the *first* fifteen fights of a week count, and a win pays by how strong the foe is. Then the place goes more with skill (.39) than with time (.24), and who comes on four days has the scrolls of him who
  comes on seven. **The *best* fifteen do nothing**: among 35 fights there are always fifteen wins, or nearly.
- **Two more fill it**: three tenths rise, and nobody is thrown back at a season's end (the frames of a season can still be counted from its own weeks). Then five leagues hold people, not rooms of generated rivals, and two of three who come once a day leave the lowest.
- **What it costs.** (1) Of the 35 fights of who uses every ticket **twenty pay nothing**: fights for the fun of it, or a reason to stop on the third day. Without the two rules that fill the ladder his league falls from 1.0 to .5. (2) To pay by the foe **shows the foe's hidden rating**, in three steps, which the
  server tells nobody today. (3) The prizes: 2.2 scrolls a month instead of .2 for who comes on four days; the prize of a league can be made smaller for that, its number is not proposed here. Seals hardly move.
- **And the build is settled before the offer is seen**: one builds his attack, then asks for foes, and picks among three. Reading the card stays (which of the three does this build beat?), answering it with another build goes.

**All five together, and the same people again.** Does the proposal open a door of its own?

| Way | Fights won of 100 | Points a week | above the twin | League, mean | above the twin | Scrolls a month | above the twin | Named by the week's report, of 100 weeks |
|---|---|---|---|---|---|---|---|---|
| honest | 50 | 17.0 |  | 1.02 |  | 1.8 |  | 0 |
| the worst defence there is, for easier foes | 51 | 16.3 | -0.7 (±1.7) | 0.98 | -0.04 (±0.28) | 1.7 | -0.2 (±0.6) | 1 |
| takes the weakest defence of three, and asks until three are there | 52 | 20.0 | +3.0 (±1.6) | 1.43 | +0.41 (±0.23) | 2.8 | +0.9 (±0.4) | 1 |
| asks for new offers until one is weak | 52 | 19.8 | +2.8 (±1.5) | 1.40 | +0.38 (±0.19) | 2.7 | +0.9 (±0.4) | 7 |
| rises, then stays away in the season's last week | 51 | 14.5 | -2.5 (±0.8) | 1.06 | +0.04 (±0.12) | 1.5 | -0.3 (±0.2) | 0 |
| three more accounts of his own that lose to him | 51 | 19.5 | +2.5 (±1.7) | 1.32 | +0.30 (±0.25) | 2.5 | +0.6 (±0.5) | 5 |
| the same three, and he goes down to where they stand | 46 | 14.1 | -2.9 (±0.9) | 0.63 | -0.38 (±0.14) | 0.6 | -1.2 (±0.2) | 2 |
| **no cheat: thinks.** Keeps three builds and sends the one that does best against the card | 54 | 21.9 | +4.9 (±1.6) | 1.76 | +0.74 (±0.22) | 3.5 | +1.7 (±0.5) | 1 |
| **a program that answers the card**: plays the duel against every build on offer and sends the best answer of all | 59 | 27.8 | +10.8 (±1.2) | 2.49 | +1.47 (±0.13) | 5.6 | +3.8 (±0.4) | 17 |

Up to twelve new offers a day are asked for there. The same with two a day:

| Above the honest twin, mean league | today | the proposal, twelve new offers a day | the proposal, two a day |
|---|---|---|---|
| takes the weakest of three | +0.17 (±0.08) | +0.41 (±0.23) | +0.29 (±0.13) |
| asks until one is weak | +0.06 (±0.12) | +0.38 (±0.19) | +0.24 (±0.24) |
| three more accounts | -0.03 (±0.08) | +0.30 (±0.25) | +0.20 (±0.21) |
| thinks | +0.84 (±0.03) | +0.74 (±0.22) | +0.66 (±0.17) |
| the program | +1.21 (±0.07) | +1.47 (±0.13) | **+1.62 (±0.15)** |

- **To choose the foe pays more than today**, for with fifteen fights that count each one weighs twice. Fewer new offers may make it less; the intervals are too wide to say so.
- **The program gains more than today, not less, and a limit on asking is no cure.** I held the asking for the cause until it was played. It no longer answers the card and wins 56 to 59 of 100 instead of 92; but it has the best build of the game from its first day, everybody else finds his over
  weeks, and a ladder that counts skill lifts whoever has it. Whoever copies that build from a page gets the same. If that is so, what helps is a table on which the best build is not much better than the twentieth, and no rule of the league; it is read from the runs, not played apart.
- Who thinks, without a program, keeps about what he has today (+.74 against +.84). Three accounts of his own bring +.30 (±.25), today nothing: too wide to say more than that it is not better.

## 5. What was not done

- The people are guesses. Twenty real weeks would change the table of section 1; they would hardly change that points count fights.
- How far the program comes where everybody has found the best builds already was not played, nor a new offer at a price.
- Teams of cheats who agree outside the game, bought accounts, and a second season's frames as a wish of their own were not played.
- "Thinks" and the program answer with the first release's table and with perfect knowledge of the duel; a person who guesses instead of computing wins less than 68.
- Time zones and the hour of day are left out; a day is a day.

## Özet

- 1000 oyunculu, üç aylık bir sezon, sunucunun kendi kurallarıyla sekiz kez oynatıldı. Oyuncuların davranışı uydurma; sunucuda hiçbir şey değişmedi.
- **Bu bir merdiven değil:** on kişiden yedisi en alt ligde kalıyor, üst iki lig neredeyse boş.
- **Sıralama beceriyi değil, kaç dövüş yapıldığını sayıyor.** Günde bir dövüşen 100 kişiden 60'ı en alttan hiç çıkamıyor.
- Eski hileler (kötü savunma, yan hesaplar) neredeyse hiçbir şey kazandırmıyor.
- **Asıl açık:** kart rakibin bütün kurulumunu gösteriyor, saldırı sonra seçiliyor. Evde hesap yapan bir program dövüşlerin 92'sini kazanıyor; kural bunu yasaklamıyor.
- **Öneri:** saldırı kurulumu rakipler görülmeden seçilsin; haftanın ilk 15 dövüşü sayılsın; galibiyet rakibin gücüne göre puan versin; onda üçü yükselsin; sezon sonunda kimse geri atılmasın.
- Bedeli: her bileti kullanan için 35 dövüşün 20'si puansız kalır, gizli güç puanı üç basamakta görünür.
- Bu beş kural birlikte, oyunun en iyi kurulumunu ilk günden kullanan programı durdurmuyor; yeni rakip istemeyi günde ikiyle sınırlamak da durdurmadı (oynatıldı).
- Karar sizin. En sağlam ilk adım: yalnızca "kurulum önce seçilsin"; tek başına programın üstünlüğünü beşte bire indiriyor.

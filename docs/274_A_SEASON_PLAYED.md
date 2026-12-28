# 274 - A season, played before it is played

LIST-8 task 143, 2026-12-28. A thousand players, three months, those who stop and those who cheat, over the arena's own rules: the offers are
`Matchmaking`'s, the hidden rating is Glicko, the week is `Leagues`', every fight is the duel itself (best of three, the first release's table).
**Nothing in `Server/src` is changed.** Tool: `Server/tools/LeagueSim`, `dotnet run ... -- season [first seed] [seeds] [parts]`; every line is sixteen worlds
(seeds 9-24) of 71,000 fights each and more, 152,000 in the world of section 1. The page's numbers are five runs of about an hour, one thread each.

**Invented are the people**, and every number below hangs on it: a fifth fights once a week, three tenths once a day, three tenths on four days with
every ticket, a fifth every day with every ticket (five). Half stop after their first week, then 30, 22, 17, 14 and 10 of 100 a week, the diligent more
seldom; and in any week 12 of 100 stay away. A thousand come on the first day and 150 every week after. Builds are one set of 240 the server's own rivals would
carry, put in order by 1,920 fights each: the worst wins 41 of 100, the middle 50, the ninth tenth 57, the best 66. Two builds have at most 32 different fights; later ones between them are drawn from those. People get better the longer they stay.
An honest player takes one of his three foes blindly: **he never reads the card.**

## 1. The shape, week by week

| Week | Fought | League 0 | 1 | 2 | 3 | 4 | Of a table's entries people (0/1/2/3/4), of 100 | Up | Down | Foe who has stopped, of 100 fights |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 879 | 879 |  |  |  |  | 100 | 160 | 0 | 0 |
| 2 | 586 | 491 | 95 |  |  |  | 98/89 | 112 | 19 | 42 |
| 3 | 536 | 409 | 114 | 14 |  |  | 97/89/71 | 105 | 22 | 52 |
| 4 | 524 | 376 | 118 | 26 | 3 |  | 100/93/100/15 | 102 | 28 | 57 |
| **5, a new season** | 526 | 484 | 35 | 5 | 2 |  | 99/100/25/9 | 105 | 7 | 61 |
| 6 | 540 | 437 | 91 | 8 | 3 | 1 | 99/100/39/17/8 | 109 | 18 | 64 |
| 7 | 555 | 410 | 119 | 19 | 4 | 2 | 97/96/93/22/12 | 111 | 27 | 65 |
| 8 | 567 | 396 | 130 | 32 | 5 | 5 | 97/100/100/23/24 | 112 | 32 | 67 |
| **9, a new season** | 584 | 529 | 41 | 8 | 7 | 0 | 99/100/38/33 | 118 | 8 | 68 |
| 10 | 593 | 470 | 103 | 11 | 6 | 3 | 99/80/53/32/16 | 117 | 20 | 69 |
| 11 | 608 | 440 | 134 | 23 | 7 | 5 | 99/100/98/33/27 | 121 | 31 | 70 |
| 12 | 617 | 420 | 147 | 35 | 7 | 8 | 98/92/100/33/39 | 120 | 36 | 71 |
| **13, a new season** | 631 | 565 | 46 | 9 | 11 | 0 | 99/100/45/53 | 127 | 9 | 72 |

- **It is no ladder but a floor with a few steps on it.** In a season's last week seven of ten stand in the lowest league, in its first nine of ten.
- **The upper leagues are empty rooms.** Leagues 3 and 4 hold at most eleven people each of six hundred; about half of their tables, and mostly more, are generated
  rivals. The first comes to league 3 in week 4, to league 4 in week 6.
- **Three other worlds.** With nobody new after the first day 122 fight in week 13, and it is less a floor: in week 12 only 54 of 100 stand in the lowest league, since those who are
  left are the diligent. With nobody who ever stops (880 a week) league 4 holds ten at most. Where all have found the best builds already the shape is the same.
- **72 of 100 defences met in week 13 belong to people who have stopped.** The pool never ran dry (less than one fight in two hundred went to a generated rival), but it is not free: a defence that
  belongs to nobody wins nobody a point. In the world where nobody stops, who comes once a day has 13 points a week; here 10, since his own defence is attacked more seldom.

## 2. Who gets what

Those who fought in the last week:

| Who | How many | Best league | Points a week | of them by defences | Seals a month | Scrolls a month |
|---|---|---|---|---|---|---|
| once a week | 50 | 0.0 | 2.3 | 1.4 | 0.0 | 0.1 |
| once a day | 137 | 0.2 | 9.8 | 2.8 | 0.0 | 0.0 |
| four days, every ticket | 217 | 0.6 | 23.0 | 2.8 | 0.0 | 0.2 |
| every day, every ticket | 226 | 1.5 | 38.4 | 3.0 | 0.4 | 1.9 |

- **The ladder counts fights, not skill.** Where somebody stands goes with how much he fights at .84 and with how good his build is at .13 (rank correlation, 1 is all). The better
  half of the once-a-day has 10 points a week, the worse half of the every-ticket 37. (Skill is here how good one's *build* is. Who also *answers* the build he sees is another matter: section 3.)
- **Who comes once a day can hardly rise at all**: of those who came for eight weeks and still fought in the last, 29 of 100 (±3) ever fought a week above the lowest league. His seven fights, half of them won,
  bring about seven points and his defence nearly three. It is not the ten points that are needed to rise (`Leagues.MinPointsToRise`): with six the 29 stay 29. It is the share: a fifth of a table rises, and
  those with every ticket are by themselves more than a fifth of it. With three tenths the 29 are 50 (section 4).
- That no fight may be lost is not the reason: the matchmaker gives everybody foes he beats half the time (47 to 52 of 100 in every row), as it should.
  **So points, which count wins, can only count how often one came.**

## 3. Cheats, and who thinks

The same people twice, honest and not: ten in each world, 160 in all, of every skill, who live the same days with the same dice of their own and use every ticket, three in five of them on four days a week and two on seven;
they are never away. The world around them is not the same to the fight, since one other offer moves everything after it. In brackets half the interval of 90 % over the sixteen worlds.

| Way | Fights won of 100 | Points a week | above the twin | League, mean | above the twin | Scrolls a month | above the twin | Seals a month | above the twin | Named by the week's report, of 100 weeks |
|---|---|---|---|---|---|---|---|---|---|---|
| honest | 51 | 29.8 |  | 0.52 |  | 1.3 |  | 0.4 |  | 1 |
| the worst defence there is, for easier foes | 52 | 29.8 | +0.0 (±0.2) | 0.52 | -0.00 (±0.06) | 1.2 | -0.1 (±0.2) | 0.3 | -0.1 (±0.2) | 0 |
| takes the weakest defence of three, and asks until three are there | 52 | 30.2 | +0.4 (±0.2) | 0.51 | -0.01 (±0.06) | 1.2 | -0.1 (±0.2) | 0.3 | -0.1 (±0.1) | 1 |
| asks for new offers until one is weak | 52 | 30.3 | +0.5 (±0.3) | 0.64 | +0.12 (±0.09) | 1.8 | +0.4 (±0.3) | 0.6 | +0.2 (±0.2) | 5 |
| rises, then stays away in the season's last week | 51 | 25.7 | -4.1 (±0.3) | 0.30 | -0.22 (±0.03) | 0.7 | -0.7 (±0.1) | 0.1 | -0.3 (±0.1) | 0 |
| three more accounts of his own that lose to him | 50 | 30.2 | +0.4 (±0.4) | 0.51 | -0.01 (±0.06) | 1.2 | -0.1 (±0.2) | 0.2 | -0.1 (±0.1) | 6 |
| the same three, and he goes down to where they stand | 44 | 27.3 | -2.5 (±0.3) | 0.24 | -0.28 (±0.05) | 0.4 | -1.0 (±0.2) | 0.0 | -0.3 (±0.1) | 5 |
| **no cheat: thinks.** Keeps three builds and sends the one that does best against the card | 66 | 38.0 | +8.2 (±0.4) | 1.35 | +0.83 (±0.09) | 4.3 | +3.0 (±0.3) | 2.1 | +1.7 (±0.2) | 25 |
| **no program: copies.** Has read which build is the best and attacks with it from the first day | 56 | 32.4 | +2.6 (±0.4) | 0.97 | +0.45 (±0.12) | 2.8 | +1.5 (±0.4) | 1.2 | +0.8 (±0.3) | 1 |
| **a program that answers the card**: plays the duel against every build on offer and sends the best answer of all | 91 | 49.1 | +19.3 (±0.5) | 1.72 | +1.20 (±0.08) | 5.4 | +4.0 (±0.3) | 2.6 | +2.2 (±0.2) | 63 |

- **The old tricks pay nothing, or little.** The worst defence brings no easier wins that count. Three accounts that lose to their owner bring him .4 points a week and no league; to go down to them costs him more
  than they give. The weakest of three foes: nothing. To ask until one is weak: a tenth of a league, if that.
- **The card shows the whole build, and the attack is sent afterwards.** Who has three builds of his own and tries each at home against the card wins 66 of 100; a program that tries all 240 wins 91. No server is
  broken into and no message is forged; nothing in the rules forbids it. It is worth 1.2 leagues, four scrolls and two seals a month.
- **Who only copies the best build** - from a friend, from a video - and fights blindly wins 56 and stands .45 (±.12) of a league higher. That is no cheat and no program.
- **Where many think, most of it goes**: with 300 of the first thousand thinking they still win 69 of 100, but stand only .25 (±.01) above their twins, since they stand in each other's tables. Everybody else has
  20.9 points a week instead of 21.9.
- **The week's report names the wrong people.** Two honest players a week; the one who thinks in 25 of 100 weeks; the program in 63; the owner of three accounts, the one who means to deceive, in 6. It looks for pairs that met six times, for
  who won five times of somebody and never lost, and for a defender whose eight lost defences or more all went to one attacker or two. Ten programs live in each world and meet each other; how much of the 63 is that, and what a single
  one would show, was not separated. It is a list of whom to look at, never of whom to punish, as `AbuseSignals` says of itself.
- Forged messages, bought accounts and teams who agree outside the game were not played.

## 4. What the rules could be

One number each against today, the world of section 1. Leagues and tables are of weeks 10 to 13 (the end of one season and the first week of the next); scrolls and seals are the mean of
all thirteen weeks, places that of all weeks somebody fought in; people are those who came eight weeks or more and still fought in the last:

| Rules | In leagues 0/1/2/3/4, of 100 | People in a table | Once a day: ever rose, of 100 | Mean league: once a day / four days / every ticket | Scrolls a month, the same | Seals a month, the same | Place explained by skill / by fights |
|---|---|---|---|---|---|---|---|
| **today** | 77/18/3/1/1 | 99/92/74/38/27 | 29 (±3.2) | 0.03 / 0.14 / 1.03 | 0.0 / 0.2 / 2.1 | 0.0 / 0.0 / 0.5 | 0.13 (±0.04) / 0.84 (±0.01) |
| six points are enough to rise from the lowest | 77/18/3/1/1 | 99/92/74/37/27 | 29 (±3.3) | 0.03 / 0.14 / 1.03 | 0.0 / 0.2 / 2.1 | 0.0 / 0.0 / 0.5 | 0.13 (±0.03) / 0.84 (±0.01) |
| only who lost more than he won falls | 77/18/3/1/1 | 98/88/75/38/27 | 28 (±3.4) | 0.04 / 0.16 / 1.04 | 0.0 / 0.2 / 2.1 | 0.0 / 0.0 / 0.5 | 0.14 (±0.03) / 0.82 (±0.01) |
| **three tenths rise**, not two | 66/23/7/3/1 | 96/95/88/80/46 | 50 (±2.5) | 0.06 / 0.29 / 1.61 | 0.0 / 0.3 / 3.0 | 0.0 / 0.0 / 0.7 | 0.11 (±0.03) / 0.89 (±0.00) |
| no reset between seasons | 60/23/10/4/3 | 98/99/75/99/83 | 45 (±3.5) | 0.07 / 0.41 / 2.21 | 0.0 / 0.3 / 3.5 | 0.0 / 0.0 / 0.8 | 0.14 (±0.03) / 0.89 (±0.00) |
| who stays away falls | 80/16/3/1/0 | 98/97/68/27/20 | 28 (±2.1) | 0.03 / 0.13 / 0.84 | 0.0 / 0.2 / 2.0 | 0.0 / 0.0 / 0.4 | 0.13 (±0.04) / 0.81 (±0.01) |
| **the first fifteen fights of a week count** | 79/18/3/0/0 | 98/91/78/16/5 | 31 (±2.5) | 0.04 / 0.46 / 0.53 | 0.0 / 0.9 / 1.0 | 0.0 / 0.1 / 0.1 | 0.23 (±0.03) / 0.43 (±0.02) |
| the best fifteen count | 78/18/4/1/0 | 98/90/81/23/13 | 28 (±2.6) | 0.03 / 0.16 / 0.91 | 0.0 / 0.3 / 1.9 | 0.0 / 0.0 / 0.3 | 0.12 (±0.04) / 0.83 (±0.01) |
| **a win pays by the foe** | 78/17/3/2/1 | 99/95/71/47/31 | 30 (±3.4) | 0.04 / 0.25 / 0.90 | 0.0 / 0.3 / 1.9 | 0.0 / 0.0 / 0.5 | 0.42 (±0.02) / 0.53 (±0.03) |
| a league opens when 40 fight in the one below it | 78/18/3/0/0 | 99/88/72/-/- | 29 (±3.0) | 0.03 / 0.14 / 0.76 | 0.0 / 0.2 / 1.6 | 0.0 / 0.0 / 0.2 | 0.13 (±0.03) / 0.83 (±0.01) |
| the first fifteen, and by the foe | 79/17/3/0/0 | 98/96/78/16/7 | 40 (±2.6) | 0.08 / 0.46 / 0.49 | 0.1 / 1.0 / 0.9 | 0.0 / 0.1 / 0.1 | 0.47 (±0.02) / 0.25 (±0.03) |
| the best fifteen, and by the foe | 78/17/3/1/1 | 98/97/71/43/31 | 32 (±3.8) | 0.05 / 0.27 / 0.88 | 0.0 / 0.4 / 1.9 | 0.0 / 0.0 / 0.5 | 0.43 (±0.02) / 0.47 (±0.03) |
| the first fifteen, by the foe, three tenths rise | 69/22/7/2/0 | 98/93/89/60/18 | 54 (±2.9) | 0.16 / 0.77 / 0.83 | 0.1 / 1.4 / 1.4 | 0.0 / 0.2 / 0.2 | 0.46 (±0.02) / 0.30 (±0.03) |
| **+ no reset** | 54/22/12/7/5 | 99/100/99/98/100 | 65 (±3.3) | 0.44 / 1.61 / 1.71 | 0.3 / 2.2 / 2.2 | 0.0 / 0.4 / 0.4 | 0.47 (±0.02) / 0.34 (±0.03) |
| the first fifteen, three tenths, no reset, and not by the foe | 51/24/13/7/5 | 95/93/100/84/100 | 71 (±2.7) | 0.14 / 1.93 / 2.10 | 0.0 / 2.6 / 2.7 | 0.0 / 0.4 / 0.5 | 0.23 (±0.03) / 0.51 (±0.01) |
| the best fifteen, by the foe, three tenths, no reset | 52/23/12/7/5 | 97/99/99/89/100 | 57 (±3.2) | 0.21 / 1.25 / 2.24 | 0.0 / 1.7 / 2.9 | 0.0 / 0.1 / 0.7 | 0.40 (±0.03) / 0.63 (±0.02) |

"By the foe": a win over a foe whose hidden rating is below 1450 pays one point, below 1600 two, above it three (today every win pays two); a generated rival and a draw pay what they pay today.

- **Two rules make the place go by the build**: a win pays by how strong the foe is, and only the *first* fifteen fights of a week count. Then the place goes more with the build (.47) than with time (.25), and who comes on
  four days has the scrolls of him who comes on seven. The *best* fifteen alone do nothing (.12 / .83): among 35 fights there are always fifteen wins, or nearly.
- **Two more fill it**: three tenths rise, and nobody is thrown back at a season's end (the frames of a season can still be counted from its own weeks). Then five leagues hold people, not rooms of generated rivals, and two of
  three who come once a day fight above the lowest for a while.
- **What it costs.** Of the 35 fights of who uses every ticket **twenty pay nothing**: fights for the fun of it, or a reason to stop on the third day. To pay by the foe **shows the foe's hidden rating**, in three steps, which the
  server tells nobody today. And the prizes: 2.2 scrolls a month instead of .2 for who comes on four days, .4 seals instead of none - and that is the mean of a first quarter which everybody begins at the bottom; with three tenths rising, two falling and no reset the leagues go on filling upwards after it. The prize of a league can
  be made smaller for that, by how much is not proposed here.
- **Without the pay by the foe** the same leagues fill and more of the once-a-day rise (71), but the place goes by time again (.23 / .51).
- With the *best* fifteen beside the other three the place still goes more by time (.40 / .63), and who has every ticket keeps his lead (2.9 scrolls against 1.7).

## 5. The same people again, under each step

How much higher than his honest twin somebody stands, in leagues (there are five), half the 90 % interval in brackets. Where the build is settled before the foes are seen, the program sends the best build there is and looks for a foe for it. It was
played three ways, and the third is the one that counts:

- *hasty*: asks for new offers, up to twelve a day (the server gives twenty offers a day in all, and nobody twice), until a foe is there whom it beats nine times of ten; else it takes the best of the last three;
- *patient, nine of ten*: settles the one of the sixty best that beats most of the cards it saw yesterday, asks in the same way, and lets the ticket go when no such foe comes;
- *well played*: the same, content with a foe whom it beats 75 times of 100, and when its asking is used up it fights the best on offer: no ticket goes to waste. Where one foe is given and none asked for: whomever it is given.

"The proposal" is the four rules of section 4 together (its row "+ no reset") and the build settled first.

| Rules | Honest: mean league | Thinks | Copies | The program, hasty | patient, nine of ten | well played |
|---|---|---|---|---|---|---|
| today | 0.52 | +0.83 (±0.09) | +0.45 (±0.12) | +1.20 (±0.08) | - | - |
| today, **the build settled first** | 0.52 | +0.20 (±0.08) | +0.45 (±0.12) | +0.25 (±0.08) | +0.35 (±0.15) | **+1.14 (±0.08)** |
| today, the build settled first, **three foes and no new offer** | 0.52 | +0.20 (±0.08) | +0.45 (±0.12) | - | - | +0.63 (±0.09) |
| today, the build settled first, **one foe given** | 0.49 | +0.03 (±0.05) | +0.45 (±0.09) | - | -0.49 (±0.06) | +0.45 (±0.06) |
| **the whole proposal** | 1.20 | +0.49 (±0.14) | +1.24 (±0.13) | +1.28 (±0.12) | +1.88 (±0.11) | - |
| the proposal, every win pays two | 1.54 | +0.41 (±0.16) | +0.80 (±0.11) | +0.65 (±0.11) | +1.44 (±0.13) | - |
| the proposal, **one foe given** | 1.28 | -0.01 (±0.16) | +1.13 (±0.12) | - | -1.25 (±0.11) | +0.86 (±0.11) |
| the proposal, one foe given, every win pays two | 1.56 | -0.01 (±0.12) | +0.83 (±0.13) | - | -1.55 (±0.10) | - |

The program again with other bars: how sure it wants to be of a foe before it fights him.

| Rules | any foe | 40 of 100 | 60 | 75 | 90 |
|---|---|---|---|---|---|
| today, the build settled first, three foes to choose from, up to twelve new offers: **well played** | +0.63 (±0.09), 60 won | +0.83 (±0.08), 64 won (*) | +0.98 (±0.09), 71 won | **+1.14 (±0.08), 83 won** | +0.88 (±0.11), 80 won |
| today, the build settled first, **three foes, no new offer** | +0.63 (±0.09), 60 won | -0.38 (±0.04), 65 won | - | - | - |
| the proposal, **three foes, no new offer** | +1.28 (±0.11), 60 won | +1.05 (±0.10), 65 won | -0.04 (±0.12), 76 won | - | - |
| today, the build settled first, **one foe given** | +0.45 (±0.06), 56 won | -0.42 (±0.06), 67 won | -0.47 (±0.06), 78 won | -0.49 (±0.06), 86 won | -0.49 (±0.06), 96 won |
| the proposal, **one foe given** | +0.86 (±0.11), 56 won | +0.18 (±0.14), 67 won | -0.82 (±0.12), 78 won | -1.07 (±0.10), 86 won | -1.25 (±0.11), 95 won |

(*) Played by the patient one that lets a ticket go; so low a bar is missed so seldom that it hardly matters.

The scrolls a month in the same order (honest: how many; the others: how many more), and how often they win:

| Rules | Honest: scrolls a month | Thinks | Copies | The program, hasty | patient, nine of ten | well played | Fights won of 100, in this order |
|---|---|---|---|---|---|---|---|
| today | 1.3 | +3.0 (±0.3) | +1.5 (±0.4) | +4.0 (±0.3) | - | - | 51 / 66 / 56 / 91 / - / - |
| today, **the build settled first** | 1.3 | +0.7 (±0.3) | +1.5 (±0.4) | +0.9 (±0.3) | +1.3 (±0.5) | **+4.0 (±0.3)** | 51 / 54 / 56 / 61 / 93 / 83 |
| today, the build settled first, **three foes and no new offer** | 1.3 | +0.7 (±0.3) | +1.5 (±0.4) | - | - | +2.2 (±0.3) | 51 / 54 / 56 / - / - / 60 |
| today, the build settled first, **one foe given** | 1.2 | +0.1 (±0.2) | +1.6 (±0.3) | - | -1.2 (±0.2) | +1.6 (±0.2) | 51 / 51 / 56 / - / 96 / 56 |
| **the whole proposal** | 2.3 | +1.1 (±0.3) | +2.8 (±0.3) | +3.5 (±0.3) | +5.7 (±0.3) | - | 51 / 54 / 56 / 61 / 93 / - |
| the proposal, every win pays two | 2.9 | +1.0 (±0.3) | +1.9 (±0.2) | +2.0 (±0.3) | +4.5 (±0.2) | - | 51 / 54 / 56 / 61 / 93 / - |
| the proposal, **one foe given** | 2.3 | +0.1 (±0.3) | +2.7 (±0.3) | - | -2.2 (±0.2) | +2.2 (±0.2) | 51 / 51 / 56 / - / 95 / 56 |
| the proposal, one foe given, every win pays two | 3.1 | +0.0 (±0.3) | +1.8 (±0.3) | - | -3.0 (±0.2) | - | 51 / 51 / 56 / - / 95 / - |

- **The build settled first does next to nothing by itself against a program that does it well.** Patient, and content with a foe whom it beats 75 times of 100, it wins 83 and stands +1.14 (±.08) above its twin, with four scrolls and two seals a month more: as good as today (+1.20 ±.08). I had written, and proposed, that this one step cuts the
  program to a fifth; that was a hasty program, and a patient one that would have nine of ten or nothing. A reader of this page saw it.
- **The person who thinks loses by it only if he takes the first three foes**: from .83 to .20 (±.08). If he looks for new foes as patiently as the program does (up to twelve offers a day, each read and tried at home) he keeps +0.96 (±0.09), 73 won: the rule pays the asking and not the thought.
- **What feeds the program then is the asking.** With the first foe it is given it stands +.45, with the best of three and *no new offer* +.63 (±.09), 60 won; with up to twelve new offers a day +1.14. So there is a middle rule: **the build settled first, three foes to choose from, and none asked for again.** It halves the program's lead,
  leaves .18 between it and somebody who has only read which build is the best (+.45 ±.12), and leaves the choice among three. (The next three come when these are fought. A program that stops for the day when only bad ones are left does itself no good: content with 25 of 100 it stands +.05 (±.09), with 40 it falls to -.38. It has to take every fight.)
- **One foe given, and the build settled first**: the programs that were tried gain no more by it than who copies, +.45 of a league either way. Every bar above "any foe" costs it: with one foe a day to look at, it passes its tickets away. The one who thinks stands +.03 (±.05): nothing is left to think about but the build.
  (With one foe given and the build sent *after* the card is seen the program answers it as it does today; that was not played, it is section 3.)
- **Under the whole proposal, the build settled first and the foe still chosen, the program gains more than anywhere: +1.88 (±.11), 8 scrolls a month in all.** So do all who have the best build (who copies +1.24, today +.45). Part of it is the pay by the foe: without it (every win pays two) +1.44 and +.80. Which share the other three have was not separated. **With three foes and no new offer under the same four rules it stands +1.28 (±.11), and who copies +1.24 (±.13): it gains what the best build is worth and no more.** So the
  four rules that make the ladder one of the build must not come while the foe can be asked for. (The four without the settled build were not played against a program.)
- With one foe given under the proposal the program tried stands +.86, less than who copies (+1.13); the best one was not found. Who plays seven days has twenty tickets more than fights that count, and could pass a bad foe now and then: that was not played.
- With two new offers a day instead of twelve, under the proposal, who takes the weakest foe, who asks until one is weak and who keeps three accounts fall from +.32, +.35 and +.20 to about a tenth of a league; the hasty program stands +1.56 (±.12) and not +1.28. The patient one was not played so.
- Where *everybody* has found good builds (the upper eighth) the hasty program stands 1.26 (±.12) above its twin and who only takes the weakest of three .31 (±.10).

The proposal in full, with the seals and the week's report:

| Way | Fights won of 100 | Points a week | above the twin | League, mean | above the twin | Scrolls a month | above the twin | Seals a month | above the twin | Named by the week's report, of 100 weeks |
|---|---|---|---|---|---|---|---|---|---|---|
| honest | 51 | 18.4 |  | 1.20 |  | 2.3 |  | 0.5 |  | 1 |
| the worst defence there is, for easier foes | 52 | 15.1 | -3.3 (±0.8) | 0.77 | -0.43 (±0.10) | 1.2 | -1.0 (±0.2) | 0.2 | -0.3 (±0.1) | 0 |
| takes the weakest defence of three, and asks until three are there | 52 | 20.4 | +2.0 (±0.8) | 1.53 | +0.32 (±0.12) | 2.9 | +0.7 (±0.3) | 0.7 | +0.2 (±0.1) | 1 |
| asks for new offers until one is weak | 52 | 20.7 | +2.3 (±1.1) | 1.55 | +0.35 (±0.14) | 3.1 | +0.8 (±0.3) | 0.7 | +0.2 (±0.1) | 5 |
| rises, then stays away in the season's last week | 51 | 15.1 | -3.3 (±0.4) | 1.12 | -0.08 (±0.07) | 1.7 | -0.6 (±0.1) | 0.3 | -0.2 (±0.1) | 0 |
| three more accounts of his own that lose to him | 50 | 20.0 | +1.6 (±1.0) | 1.40 | +0.20 (±0.12) | 2.5 | +0.3 (±0.3) | 0.4 | -0.0 (±0.1) | 6 |
| the same three, and he goes down to where they stand | 44 | 12.4 | -6.0 (±0.7) | 0.39 | -0.81 (±0.10) | 0.2 | -2.1 (±0.2) | 0.0 | -0.4 (±0.1) | 5 |
| **no cheat: thinks.** Settles the best of his three builds and fights the one of the three whom it beats most often | 54 | 21.9 | +3.5 (±0.9) | 1.70 | +0.49 (±0.14) | 3.4 | +1.1 (±0.3) | 0.8 | +0.4 (±0.1) | 1 |
| **no program: copies.** Has read which build is the best and attacks with it from the first day | 56 | 26.7 | +8.3 (±0.9) | 2.45 | +1.24 (±0.13) | 5.1 | +2.8 (±0.3) | 1.5 | +1.0 (±0.2) | 1 |
| **the program, hasty** | 61 | 28.8 | +10.4 (±1.0) | 2.49 | +1.28 (±0.12) | 5.8 | +3.5 (±0.3) | 1.9 | +1.4 (±0.2) | 20 |
| **the program, patient, nine of ten** | 93 | 38.6 | +20.2 (±1.3) | 3.08 | +1.88 (±0.11) | 8.0 | +5.7 (±0.3) | 3.7 | +3.2 (±0.2) | 54 |

- Of the old tricks the worst defence costs its owner .43 of a league here, and three accounts he sinks to .81; to choose the weakest foe, to ask until one is weak and to feed on three accounts, which pay nothing today or a tenth, bring .20 to .35.
- Where 300 think under it, they stand .21 (±.02) above their twins (today .25).

**The old tricks where one foe is given**, under the proposal, and a new one that the fifteen counted fights could open: *who dives* attacks with the worst build in every fight that does not count, so that his rating falls and next week's foes are easier.

| Above the honest twin, mean league | the proposal, one foe given | the same, every win pays two |
|---|---|---|
| the worst defence there is | -0.51 (±0.10) | -0.19 (±0.13) |
| three more accounts of his own | +0.02 (±0.13) | +0.01 (±0.12) |
| dives | -0.31 (±0.08) (47 won) | +0.02 (±0.13) (47 won) |

None of them pays where one foe is given. Who dives loses .31 where a win pays by the foe (easier foes pay less there) and gains nothing where every win pays two. (He dives with an honest player's build; with the best one it was not played.)

## 6. In which order

| | The program, well played | Who thinks | Who copies the best build | What is left to do before a fight |
|---|---|---|---|---|
| as it is | +1.20, 91 won | +.83 | +.45 | read three cards, choose, answer |
| **the build settled first, three foes, no new offer** | +.63, 60 won | +.20 | +.45 | read three cards, choose |
| the build settled first, one foe given | +.45, 56 won | +.03 | +.45 | nothing but the build |

1. **The build settled first must not come alone**: with new offers for the asking whoever looks long enough keeps his lead, with a program or without. It wants one of the two lower rows with it.
2. **I would take the middle one, and not before a program is seen.** It halves what a program gains and leaves something to think about; the last row takes the rest of it, and the thought too. Until then the thought before the fight is what the arena has, and its price is known: a league and four scrolls a month to whoever runs a program,
   whom the week's report names in some 60 of 100 weeks.
3. **Only after that, if at all, the four that make it a ladder of the build**: the first fifteen fights count, a win pays by the foe, three tenths rise, no reset. They fill the leagues, and they make a good build worth more to whoever found it and to whoever copied it: +1.13 to +1.24 instead of +.45. How far the best build stands above the rest
   (it wins 66, the ninth tenth 57) is then the thing to look at, and that is the duel's table and no rule of the league. Together with the middle row a program has no more of them than who copies (+1.28 ±.11 against +1.24 ±.13); who thinks was not played there.

Three tenths rising instead of two, by itself, lets 50 instead of 29 of 100 of the once-a-day off the floor for a while, but what it pays goes to those with every ticket (scrolls 2.1 to 3.0 a month, the once-a-day still none), and the place goes a little more by time (.84 to .89). Nothing of this is applied; it is the owner's to say.

## 7. What was not done

- The people are guesses. Twenty real weeks would change the table of section 1; they would hardly change that points count fights.
- Honest players here never read the card. Real ones do a little; every "above the twin" of this page is therefore a little too high.
- "Thinks" and the programs know the duel's table of the first release perfectly and try each fight sixty times at home; somebody who guesses wins less than 66. The programs know all 240 builds and no others.
- A real program can search beyond these 240 builds; none here did.
- One set of 240 builds was drawn. Another set has another best one; how far it stands above the rest (66 to 57 for the ninth tenth) is what "copies" is worth.
- Ten of each kind live in a world together, meet each other and share the few places of the upper leagues. One alone may stand higher, and be named less.
- Teams who agree outside the game, bought accounts, a new offer at a price, a second season's frames as a wish of their own, time zones and the hour of day were not played.
- An earlier form of this page put the builds in order by sixty fights each, which is half chance, and tried only a hasty program. All its numbers were played again on new seeds. Its shapes stayed; its first proposal, the build settled first by itself, did not.

## Özet

- 1000 oyunculu, üç aylık bir sezon, sunucunun kendi kurallarıyla on altı kez oynatıldı. Oyuncuların davranışı uydurma; sunucuda hiçbir şey değişmedi.
- **Bu bir merdiven değil:** on kişiden yedisi en alt ligde, üst iki lig neredeyse boş. Sıralama donanımın iyiliğini değil, dövüş sayısını ölçüyor. Günde bir dövüşüp iki ay kalan 100 kişiden 71'i en alttan hiç çıkamıyor.
- Eski hileler (kötü savunma, yan hesaplar) neredeyse hiçbir şey kazandırmıyor.
- **Asıl açık:** kart rakibin bütün donanımını gösteriyor, saldırı sonra seçiliyor. Evde hesap yapan bir program 100 dövüşün 91'ini kazanıp dürüst ikizinden 1,20 lig (±0,08) yukarıda duruyor; hiçbir kural bunu yasaklamıyor.
- **"Donanım rakip görülmeden seçilsin" tek başına çare değil:** iyi oynayan bir program istediği kadar yeni rakip isteyip yine 100'de 83 kazanıyor (+1,14 lig).
- **Orta yol:** donanım önce seçilsin, üç rakip kalsın, ama yeni rakip istenemesin. Programın üstünlüğü yarıya iniyor (+0,63), rakip seçme zevki kalıyor. Üç yerine tek rakip verilirse +0,45'e iniyor, ama düşünecek bir şey de kalmıyor.
- En iyi donanımı bir yerden kopyalayan her durumda 0,45 lig kazançlı.
- Ligleri dolduran dört kural (ilk 15 dövüş sayılır, güçlü rakip çok öder, onda üç yükselir, sıfırlama yok) ancak orta yolla birlikte gelmeli: o zaman program, en iyi donanımı kopyalayandan fazlasını kazanmıyor (+1,28 ve +1,24).
- **Önerim:** ilk program görülene kadar böyle kalsın; görülürse orta yol. Karar sizin.

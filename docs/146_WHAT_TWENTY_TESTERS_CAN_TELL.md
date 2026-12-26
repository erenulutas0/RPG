# 146 - What twenty testers can and cannot tell us (2026-12-25)

LIST-7 task 121. Twenty people play for fourteen days. How large must a difference be before we may believe it, and what do we do when
the answer is unclear? For each of docs/115's ten decisions: the number to look at, the line that decides, the middle ground. The
sums are exact (binomial; Clopper-Pearson 90 % intervals; Fisher and sign tests, two-sided at 10 %) and can be run again:
`python Tools/SmallTest/small_test.py`. What is **assumed** is marked so.

## 1. In one table

| Question | What 20 people can tell | What they cannot |
|---|---|---|
| Is a trouble there at all? | A trouble that meets 1 in 10 people is met by somebody with 88 % chance, 1 in 7 with 95 % | One that meets 1 in 50 is missed two times in three |
| Is a trouble gone? | 0 of 20 means it meets fewer than 14 % of people (95 % sure) | "Nobody complained" is not "nobody will" |
| What share says yes? | 5 of 20 is 10-46 %; 10 of 20 is 30-70 % | Any share within 20 points |
| Did a change on day 7 help? | The same 20 asked before and after: count only those whose answer **changed**: believe it at 15 of 20, 12 of 15, 10 of 12, 9 of 10 one way | One fewer than that is chance |
| Is version A better than B, 10 people each? | 0 of 10 against 4, 1 against 6, 3 against 8 | Anything smaller; and even a true 10 % against 60 % shows so only two times in three. **Do not split the testers** |
| Retention | That it is not zero | D1 of 25 % from 35 % (docs/59's own line): 5 and 7 of 20. The soft launch's 300-500 are for that |
| How often a run is won, how long it is | Only large moves: section 4 | A balance step: the simulation reads those |

Friends are kind. Every share of praise from people the owner knows is an upper bound; every share of trouble is a lower one.

## 2. The sums

**A share.** `k` yes of 20, and the 90 % interval of the true share:

| k | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 10 | 12 | 15 | 20 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| true share, % | 0-14 | 0-22 | 2-28 | 4-34 | 7-40 | 10-46 | 14-51 | 18-56 | 22-61 | 30-70 | 39-78 | 54-90 | 86-100 |

**A line.** How often a line fires, by the true share of people who have the trouble:

| Line | 5 % | 10 % | 15 % | 20 % | 30 % | 40 % | 50 % |
|---|---|---|---|---|---|---|---|
| 3 of 12 (docs/115) | 2 | 11 | 26 | 44 | 75 | 92 | 98 |
| 4 of 12 (docs/115) | 0 | 3 | 9 | 21 | 51 | 77 | 93 |
| 3 of 20 | 8 | 32 | 60 | 79 | 96 | 100 | 100 |
| **5 of 20** | 0 | **4** | 17 | 37 | 76 | **95** | 99 |
| 7 of 20 | 0 | 0 | 2 | 9 | 39 | 75 | 94 |

So the number of a rule must grow with the number of answers: "3" is a fair line for twelve and a false alarm in one test of three for
twenty. **5 of 20** is the line this page uses: where one person in ten would say it of any game (assumed) it fires once in
23 tests, and where four in ten say it, it fires 19 times in 20.

| Answers received | 9 | 10 | 12 | 14 | 16 | 18 | 20 |
|---|---|---|---|---|---|---|---|
| Line for a **trouble** (one in ten would say it of any game) | 4 | 4 | 4 | 4 | 5 | 5 | 5 |
| ... finds it where four in ten have it, % | 52 | 62 | 77 | 88 | 83 | 91 | 95 |
| Line for a **matter of taste** (15 % would) | 4 | 4 | 5 | 5 | 6 | 6 | 7 |
| ... finds it where four in ten say it, % | 52 | 62 | 56 | 72 | 67 | 79 | 75 |

Each line fires in at most one healthy test of twenty. The second and fourth rows are the price of few answers: with ten of them a
trouble that four in ten have stays under the line in four tests of ten. "Under the line" is then not "there is none".

**Seven lines at once.** Section 3 has four lines of the first kind and three of the second: a perfectly healthy game still sets off at least
one of them in **one test of five** (1 - 0.957^4 x 0.978^3 = 22 %). So no single line changes the game alone: each has a second sign below.

**Before and after.** The same person before and after a change is worth far more than two groups. Of 20 who changed their answer, 15
in one direction is the line (4 % by chance; 14 is 11.5 %). It finds a change that helps 80 % of people four times in five, and
one that helps 65 % only one time in four. People who answer the same both times are left out: with 12 left the line is 10.

**An average.** One number a person (minutes a sitting, a mark from 1 to 5): the 90 % interval is ± 0.39 of the spread between people. With
a mark whose spread is 1 (assumed): ± 0.4. An average of 3.5 is anything from 3.1 to 3.9.

**Runs are not people.** 20 testers with 15 runs each are 300 runs, but one person's runs resemble each other. With a likeness of 0.3
(assumed; 0.1 in brackets) they are worth 58 (125) independent runs, and doubling the runs a person adds little: 62 (154).
More people help, more hours of the same people do not. A win share near one half is read to ± 7 to ± 11 points (one near 10 % to ± 4 to ± 6), so a
balance change of 5 points cannot be seen here.

## 3. The ten decisions

"Healthy" is what we would live with. Under the low number: leave it. At the line: change it, **if the second sign agrees**. Between: the last
column. Lines are for 20 answers; the table above has them for fewer (5 is its first line, 7 its third).

**The second sign comes from few phones.** The closed test's build sends nothing (docs/119): its log is read by cable, from the testers the owner
can meet. So the signs below are shares of the **phones pulled**, not of twenty. With five or more pulled they count; with fewer, watching
three people play takes their place, and without either an answer at the line is a reason to ask those who gave it, not yet to change the game.

| # (docs/115) | The number to look at | Leave | The line | Second sign | Between, or the two disagree |
|---|---|---|---|---|---|
| 1 Knew what to do | "Hayır" | 0-2 | 5 | First run in the telemetry: a quarter of the phones without `hall_reached` for the second hall in the first 3 minutes | Watch three new people play their first five minutes without a word. That tells more than twenty answers |
| 2 Cards too often | "Çok sık" | 0-3 | 7 (a matter of taste: healthy is nearer 15 %) | A run's `choice_sec` over its `upgrade_selected`: under 1.5 s a choice they are not being read | Ask on day 3 again. Same people, 10 that moved: believe 9 |
| 3 First fall unfair | The same killer named unfair | 0-2 | 5 | It ends the first lost run (`run_end`'s killer) on four phones in ten | Soften nothing; make the warning clearer (a sign costs no balance) |
| 4 The stick | Mark, and the same complaint | 4.0 and up | 5 people the **same** thing, or an average under 3.1 | `stick_on_button` with `stick_held` false: a quarter of the phones in their first two runs | Between 3.1 and 3.9 the average says nothing. Only the words count |
| 5 A goal on return | "Hayır" | 0-3 | 7 | Of the phones that came back, fewer than half began a run within 2 minutes of opening | Turn the near goals on: they are built, cheap and can be turned off. An unclear answer is no reason to wait |
| 6 Stopped, tired | "Yoruldum / çok uzun" | 0-2 | 5 | `extract_choice`: four phones in ten never once walked out at the first gate | Ask how long a sitting should be. The gate already offers a stop |
| 7 The Anvil | "Basmadım" or "anlamadım" | 0-3 | 7 | `anvil_attempt`: four phones in ten have none by day 3 though they had the gold | On the phones pulled the log is worth more than the answer: nobody misremembers there |
| 8 Will play on | The reasons, not the share | - | A reason named by 5 | Phones with a session on days 12-14 | No line on "yes": friends say yes. 10 of 20 yes is 30-70 % |
| 9 Stutter, heat | "Sık", with the phone's model | - | **1** on a phone of 4 GB or less, 2 on others | Frame times by phone, where a cable was possible | A fault of a machine is not a matter of shares. Two phones of one maker are a pattern worth an evening |
| 10 Resumed | "Hayır" | 0, with 5 or more "evet" | **1** | The report's runs cut short with no `run_resume` after them on the same phone | Fewer than 5 "evet": not tested. Ask five people to close the app in the middle of a run |

Three kinds, then:

- **Faults (9, 10):** one is enough. Counting is for matters of opinion.
- **What people did (1, 3, 6, 7):** on the phones pulled the log says it better; the answers say how many and why.
- **What people feel (2, 4, 5, 8):** the answer decides, only at the line, and only if the game can be changed back.

## 4. What must not be asked of this test

- **"Is retention good enough?"** To tell a D1 of 25 % from 35 % four times in five takes some 260 people a group (two shares,
  two-sided 10 %). The soft launch has 300-500; this test has 20 who were asked to stay.
- **"Is the new balance better?"** Section 2: ± 7 to ± 11 points.
- **"Which of two icons, names, prices?"** 10 against 10 sees only 0 against 4 or 3 against 8. Page 118: change one thing
  at a time and look before and after; even the store's own traffic will be too small to split at first.
- **"Does anybody pay?"** If 2-3 % of players paid (assumed), a healthy game would still show 0 of 20 in more than half of such tests.

## 5. How to spend the twenty

1. **All on the same version.** A new version on day 7 for all, with the same three questions (2, 4 and 7) asked again: that is the one
   comparison twenty people can carry.
2. **Watch five of them play**, in a room or by a shared screen, saying nothing. A trouble that meets one person in three is seen among
   five with 87 % chance (1 - 0.67^5). No form comes near that.
3. **Write the lines down before day 1** and do not move them after the answers have come.
4. **Fewer than nine answers to a question:** treat it as a conversation; no line holds.
5. **Pull the telemetry on days 1, 3, 7 and 14 from everyone you can meet**, and decide before day 1 who those are: a phone keeps only its last
   three files, and the second signs live or die by how many are read.

## Sahip için özet

- 20 kişi "sorun var mı" sorusunu iyi, "yüzde kaç" sorusunu kötü cevaplar: 20'de 10 demek %30 ile %70 arası demektir.
- Çizgi: aynı şeyi **20 kişiden 5'i** söylerse ciddiye al; 2 ve altıysa bırak; 3-4 ise belirsizdir, birini oynarken izle.
- Eski kural "12'de 3" idi. 20 kişide 3 yanlış alarm verir (sağlam bir oyunda üç testten birinde).
- Takılma, ısınma, kaldığı yerden devam edememe: bunlarda **bir kişi yeter**, bu bir oran işi değil, hata işidir.
- Testçileri ikiye bölme. Yeni sürümü 7. günde herkese ver, aynı üç soruyu yeniden sor. Yalnız cevabı değişenleri say: 20'de 15, 12'de 10 aynı yöne giderse inan.
- Elde tutma, denge, ikon ve fiyat bu testten okunmaz; onlar için 300-500 kişilik açılış gerekir.
- Telemetri telefondan dışarı çıkmıyor: yalnız kabloyla bağlayabildiğin telefonlar okunur. Kimler olacağını 1. günden önce seç, en az 5 telefon.
- En değerlisi: 5 kişiyi hiç konuşmadan oynarken izlemek.
- Çizgileri cevaplar gelmeden yazdık; sonra oynatmayalım.

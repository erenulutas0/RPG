# 115 - The testers' questions (LIST-6 task 84, 2026-12-24)

Ten short questions, asked on day 1, day 3 and day 14 of the closed test, each tied to a decision it would change, in Turkish and
English. Then where to find twenty testers without paying, and how to keep twelve for fourteen days. Nobody was written to.

`docs/store/closed-test-testers.md` section 5 already holds one form of fourteen questions for any time. This page does not replace
it: it times ten questions to the moments they can be answered, and ties each to what the owner would do with the answer. The
three short forms can be three sections of one Google Form ("Gün 1", "Gün 3", "Gün 14"), or three forms sent on those days.

## 1. The questions

Twelve testers cannot measure a share (docs/59 section 5: one tester is 8.3 points; page 119: 6 of 12 is anything from 25 % to 75 %).
So each question has a **rule set before the answers come**: what count of the twelve changes the decision. Counts below are "of
the testers who answered".

### Day 1 (after the first session)

| # | TR | EN | Answers | The decision it changes | The rule |
|---|---|---|---|---|---|
| 1 | İlk seferde ne yapman gerektiğini kendi başına anladın mı? | Did you work out by yourself what to do in your first run? | Evet / kısmen / hayır | The first ten minutes' hints (`first-run`) and the hall that comes to the player: keep as they are, or add a first-run step | 3 or more "hayır": the first run gets one more hint before anything else is built |
| 2 | Kart seçme ekranı ne sıklıkla geldi? | How often did the card choice come up? | Çok sık / iyi / az | The offers' pace: page 120 counts about 13 card offers in the first 90 seconds, one stop every ~7 s | 4 or more "çok sık": a slower offer pace (fewer, stronger cards) goes into the next build |
| 3 | Seni ilk düşüren ne oldu, ve haksız geldi mi? | What brought you down first, and did it feel unfair? | Kısa metin + Adil / haksız | The first floor's harm: the pit's spill and the first boss (docs/77 section 4: the floor-1 pit at half its harm is a candidate) | 3 or more name the pit or the first boss as unfair: the softer floor-1 pit goes in |
| 4 | Parmağınla yönetmek rahat mıydı? Ne zorladı? | Was steering with your finger comfortable? What was hard? | 1-5 + kısa metin | The stick (size, dead zone, where it appears) | Average under 3.5, or 3 or more name the same thing: that thing is changed first |

### Day 3

| # | TR | EN | Answers | The decision it changes | The rule |
|---|---|---|---|---|---|
| 5 | Oyunu yeniden açtığında bir hedefin var mıydı? Neydi? | When you opened the game again, did you have a goal? What was it? | Evet (yazın) / hayır | The near goals (docs/88) and the trial of the day (docs/89), both built and still behind development switches | 4 or more "hayır": the near goals are switched on for players in the next build; then the trial |
| 6 | Bir oturumda kaç dakika oynadın, ve neden bıraktın? | How many minutes did you play in a sitting, and why did you stop? | 1-5 / 5-15 / 15-30 / 30+ dk + neden | Session length: a floor takes a person about 7.5 minutes and the whole climb about 37 (page 119); the gates' extract is the natural stop | 4 or more "yoruldum / çok uzun": an earlier, clearer stopping point (the first gate's extract offered plainly) |
| 7 | Örs'te eşyanı bastın mı? Ne işe yaradığını anladın mı? | Did you strike your gear at the Anvil? Did you understand what it is for? | Bastım ve anladım / bastım ama anlamadım / basmadım | The first gate pointing to the Anvil (page 119's third proposal) and the Anvil's first words | 4 or more "basmadım" or "anlamadım": the first gate leads to the Anvil once |

### Day 14 (the last day)

| # | TR | EN | Answers | The decision it changes | The rule |
|---|---|---|---|---|---|
| 8 | Test bitince oynamaya devam eder misin? Etmezsen neden? | Will you keep playing after the test? If not, why? | Evet / belki / hayır + neden | What comes before the soft launch (docs/59 section 5's rules start only there; this answer chooses which of them to work on first) | The reason named by most "hayır" answers is the first thing worked on |
| 9 | Telefonun hangisi? Oyun takıldı, ısındı ya da kapandı mı? | Which phone do you have? Did the game stutter, get hot or close? | Model + Hiç / bazen / sık | The weak phones' settings: a 30 fps lock and lighter effects (page 121) | 2 or more "sık" on phones of 4 GB or less: the weak class's settings go in before the release |
| 10 | Sefer yarıda kesildiğinde (arama, kapanma) kaldığın yerden devam edebildin mi? | When a run was cut (a call, the app closed), could you go on where you were? | Olmadı / evet / hayır | The resume offer (docs/75) and what the store texts say about it | 1 "hayır" with a description is a bug to find; 3 or more "olmadı" means it was never met in the test: say so before trusting it |

Each question takes under twenty seconds. None asks for a name, an e-mail or a profile (the form's first line stays: "Yanıtların
yalnızca oyunu düzeltmek için kullanılır. / Your answers are used only to fix the game.").

## 2. Where twenty testers come from without paying

Page 118 (the research on the first players) has the sources; in short:

1. **People who know the owner**, by message: friends, family, colleagues. The quickest five to ten, and the likeliest to stay.
2. **Public calls on Turkish forums**: DonanımHaber and Technopat (their Android or game-development sections, within each forum's
   rules on self-promotion), and Reddit's Turkish game-making community. Page 118 measured 4-12 replies a thread there.
3. **Game-making communities**, where developers test each other's closed tests in turn (a common practice since Play's 12-tester rule;
   the owner tests theirs back). Read each place's rules first; trade time, never money.
4. **A university's game-development or computer club**, by one message to its organisers.

Invite 18-24 (the testers' text says so already): Play counts only those opted in for 14 days in a row, and one who leaves starts again.

## 3. How to keep twelve for fourteen days

- **Day 0:** the invitation says plainly what is asked (14 days, a few runs, three short forms) and that leaving the test restarts the
  count. The opt-in link and the install link in one message.
- **Day 1:** a thank-you to each by name, with the first form. Anyone who has not opted in by the evening gets one reminder.
- **Day 3:** the second form, with one line of what was already learned or fixed ("Kart ekranı çok sık geliyordu diyenler oldu, ...").
  Testers stay when they see that their answer changed something.
- **Day 7:** one short message, no form: a new build if there is one, and a count ("12 kişiyiz, 7 gün kaldı").
- **Day 12:** a reminder that the last two days count, and that uninstalling is fine after day 14, never before.
- **Day 14:** the last form and a thank-you; the testers' names (only of those who want it) in the game's credits.
- **Throughout:** answer every message within a day; never send more than one message a day; never ask for a public review (closed
  testers cannot write one, and asking is against Play's rules).
- **Keep count:** Play Console shows the opted-in testers; check it on days 1, 3, 7 and 12, and invite one more for each who left.

## Özet

- On kısa soru üç güne dağıtıldı: gün 1'de dört, gün 3'te üç, gün 14'te üç; Türkçe ve İngilizce.
- Her soru bir karara bağlı ve karar kuralı cevaplardan önce yazıldı (12 kişiyle oran ölçülemez, sayı ölçülür).
- Örnek: 12 kişiden 4'ü "kart ekranı çok sık" derse kart temposu yavaşlatılır; 4'ü "hedefim yoktu" derse yakın hedefler açılır.
- Mevcut 14 soruluk formun yerine geçmiyor; zamanlanmış üç kısa bölüm olarak ekleniyor.
- 20 testçi: önce tanıdıklar, sonra DonanımHaber/Technopat ve oyun geliştirici toplulukları (karşılıklı test), bir üniversite kulübü.
- 12'yi 14 gün tutmak: 18-24 davet, 1., 3., 7., 12. ve 14. günlerde kısa mesaj, her cevabın neyi değiştirdiğini söylemek.
- Kimseye yazılmadı.

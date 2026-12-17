# 71 - The new floors' gate bosses: Choirmaster Nine and the Starved Astronomer (design, 2026-12-09)

> **Sahibe (Türkçe kısa not):** Koro'nun boss'u **Koro Şefi Dokuz** çanı kendisi çalar: dokuz vuruşluk bir sayaç, iki
> "vuruş" halkası, dokuzuncu vuruşta çan dalgası (sütun gölgesine geç); %50'de her çanda bir sütunu susturur. Gözlemevi'nin
> boss'u **Aç Gökbilimci** etrafında saat ibresi gibi dönen bir ışın ve ayağının dibine "güneş noktası" atar; %50'de külü
> orta terasın tepesine kadar çağırır, dövüş üst terasa sıkışır. İkisi de yalnızca kendi katında olabilir. Sayılar başlangıç;
> simülasyon (tohum 1-2000) ölçecek. En önemli üç soru bölüm 8'de.

A proposal for the lead's review (the owner delegated gameplay calls; docs/64's way). It designs the gate bosses docs/66
left for "later" - **Choirmaster Nine** for the Choir of Gears (floor 4) and **the Starved Astronomer** for the Ashen
Observatory (floor 5) - as buildable, measurable fights. **Nothing is built.** Every number is a starting value for the
simulation to fit on docs/56's exploration seeds 1-2000; nothing here spends a confirmation block.

Sources: docs/66 (the floors as built: M0-M2, `BellRule` at the fitted 2.0 s / 16 s / 12 u/s / 7 %, `AshTideRule` at O1's
numbers, section 8.10's questions, M3), the research report `docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md`
(the bosses' first sketches; its ChatGPT section 5), docs/44 section 1.8 (the lines), `WardenRule`, `RegentRule`,
`MyrrRule` and docs/64 (the house's gate fight: one clock, one mark, a feet rule, a 50 % phase), docs/70 sections 7, 14
and 15 (the band: careful fights 45-65 s with human hands; g3h's shares), docs/57 (skills), docs/56 (the balance rule),
docs/53 (arrival levels), `ClimbScaling` (the tiers), docs/HANDOFF_2026-12-08.md (rules).

---

## 0. The short version

| | Forge Warden (1) | Glass Regent (2) | Rootmother Myrr (3) | **Choirmaster Nine (4)** | **The Starved Astronomer (5)** |
|---|---|---|---|---|---|
| The read | A circle at the hero, r 2.2 | A lane through the hero | A snare that creeps after the hero | **A nine-beat count on the bell; the ninth beat is the bell's wave** | **A beam that turns round him like a clock hand** |
| The dodge | Run out of the circle | Sidestep the lane | Keep walking | **Be behind a pillar on the ninth beat** (and out of his downbeat ring between) | **Stay ahead of the beam or beyond it; cross it while it is dark** (and out of his sun spot) |
| The floor's rule in his fight | - | - | - | **He conducts the floor's bell**: its clock is his count; the chapels give no shelter while he stands | **He calls the floor's ash tide** at 50 %: it rises to the north terrace and holds there |
| Phase two (50 %) | faster marks, horde thickens | the same | the same (saplings dropped) | **faster count; each toll he hushes the pillar nearest the hero for the next** | **the tide called; the beam faster and reversing each turn; faster spots** |
| Cost per landing (authored; the floor's blow scale on top) | 20 % | 10 % | 10 % + planted 1 s | downbeat **10 %**, toll **14 %** | sun spot **10 %**, beam **12 %**, the ash's 6 %/s while it holds |
| Clock | 6 s / 4 s, 1.1 s | 6 / 4, 1.7 s | 6 / 4, 1.2 s | **beat 1.25 s / 1.0 s**; downbeats on beats 2 and 4 (1.1 s); breath 2.5 / 2.0 s | spot **6 / 4 s, 1.2 s**; beam **14 s / 11 s a turn** |
| Lines (docs/44 1.8) | | | | "We remember differently." / "On the ninth beat—kneel." / "There were... ten of us." | "Do not look at the sun." / "The lens has found you." / "It was bright... before we fed it." |
| Starting share (today's frame ; g3h's frame) | 10 ; 15 | 11 ; 13.5 | 4.7 ; 7.2 | **3.1 ; 4.7** | **2.0 ; 3.1** |

**The recommendation in one paragraph.** Make each boss the floor's own rule in a person. Nine owns the bell: the floor's
16 s clock stops while he stands and the bell tolls on his count instead, so the toll you learned on the floor becomes his
big attack, with his small downbeat rings between to keep the hero walking, and in phase two he silences one pillar a toll
so the hero must read which shadow is gone. The Astronomer owns the light and the ash: a turning beam the hero walks ahead
of, a sun spot on the Warden's clock, and at half health he calls the ash up to the north terrace, so the second half is
fought on a 12-deep strip where the slowed hero can no longer outwalk his beam. Reuse the house's bodies - the Warden's
clock and circle, the Regent's lane test and feet rule, the bell's `Reach`/`Strikes`/`Pay`, the ash's `InAsh`/`TickDamage`/
`Pace` - and add four small pure classes. Fit each share in the simulation against the Warden stand-in at the same gate,
the band 45-65 s, every cohort inside docs/56's bar; build behind `development/new-floor.txt`, the default batch
byte-identical.

## 1. What binds both designs

| Lesson (measured) | Where | What it binds here |
|---|---|---|
| A gate fight is one clock with one mark, a hold window, a 50 % phase | `WardenRule`, `RegentRule`, `MyrrRule` | Each boss keeps a Warden-clock mark (Nine's downbeat, the Astronomer's sun spot); the floor's rule is the second verb, not a third clock |
| A telegraph is read in 0.8-1.2 s on a phone; longer for a positional read | `WardenRule.Telegraph`, `RegentRule.Telegraph` 1.7 | Marks 1.1-1.2 s; the toll's breath 2.0-2.5 s (the floor's fitted warning is 2.0 s); the called tide 3.0 s |
| **A stillness read charges the clumsy cohort as much as the standing one** | docs/52 (the Pollen Wraith), docs/64 section 2 | **Nine's ninth beat is the bell (go to a shadow), not the research's "kneel" (stand still anywhere)** - "kneel" stays his bark |
| A ring at the hero's feet costs the clumsy cohort through the dodge, not the damage | docs/52 (the Thornling), docs/64 | At most two marks per count (Nine), one per beat of the Warden's clock (the Astronomer): about 11 a fight, the Warden's count - not the research's eight rings a count |
| The hold window made a hero at a long-telegraph boss's side safe | docs/50, `RegentRule.FeetReach` | Both bosses' feet rule from the start (1.5) |
| No unavoidable damage | docs/66 C1's R4, O1's T1-T3 | Every toll has a reachable shadow in its race (validator row); the beam never turns while the sun spot burns; the called ash only drains once it holds |
| The share fixes the level, the heroes' spread is their own | docs/70 sections 7, 14, 15 | One share a boss, read for all six heroes; Nix at the top edge and the Beaconkeeper at the bottom are expected |
| A boss's extra fight seconds cost the clumsy cohort through the horde | docs/63 17, docs/70 7 | Blow and weapon scaled with the share (the cost-neutral fight) |
| Parity: one non-inlined body per shared product; `(int)((float)(a * b) + .5f)` | docs/21, docs/66 4 | The beam's angle is a table, not live trig (section 3.6) |

---

## 2. Choirmaster Nine (the Choir of Gears, floor 4)

### 2.1 Fantasy and read

*Dokuz tanığın tek sese eritildiği koro makinesi* (docs/44 1.8): nine witnesses of the same night, melted into one organ of
bronze and walnut, still disagreeing. He is the bell's conductor: nine lights on his chest count the beats, and on the ninth
the Choir's bell answers him. His death line names the hero as the tenth witness ("There were... ten of us.").

**The read in one line:** *count to nine, then be behind a pillar.*

### 2.2 How he uses the floor's rule (why this fight cannot happen on the court)

1. **He conducts the bell.** From his reveal to his fall the floor's own bell clock (`BellClock` on its 16 s period) is
   suspended; the bell tolls on his ninth beat instead, with the floor's own swing (the dais glows, the ring swells), the
   floor's own wave (12 units a second from the bell's centre), and the floor's own shadows. The hero has learnt the toll on
   the way to the gate; at the gate it becomes the boss's attack, on a count the hero can see.
2. **There is no outside while he conducts.** On the floor the chapels, the gate's alcove and the entry passage are out of
   the wave (`BellReach.Outside`). In his fight a walker the wave would read `Outside` is struck when the front passes the
   octagon's corner (`BellHall.EndRadius`, 23.27): only the pillars' shadows shelter. Without this a hero fights him from a
   chapel's floor and never meets the toll.
3. **The toll strikes him too.** The bell's `BossShare` (0.05 of his maximum, C1's) when the front passes him in the open:
   the floor's verb - *draw the crowd in, then step behind a pillar* - applied to the boss. Through the breath he stands
   still with both arms raised (2.4), so a hero who leaves him in the open lane and shelters makes the bell work for it.
4. **Phase two silences pillars** (2.3): the shadows are the floor's geometry; his phase two takes one away a toll, so the
   hero must cross the hall - and drag him and the crowd - to another.

The court has no bell, no pillars and no shadows: none of the four can be played there.

### 2.3 Moves

**The count** (his clock, no damage of its own). A beat every **1.25 s** (phase two **1.0 s**); nine beats a count. The
lights on his chest and nine ticks on a ring round the bell's dais (world space, radius 6.0, readable at phone size) light
one a beat. The count restarts at each toll. A count is 11.25 s (9.0 s in phase two).

| Move | Beat | Telegraph | Shape | Damage (authored, x the floor's blow scale) | Counterplay (one thumb) |
|---|---|---|---|---|---|
| **The Downbeat** (x2 a count) | marked on beats 2 and 4 (t 2.5 s and 5.0 s after a toll; 2.0 / 4.0 s in phase two) | **1.1 s** (the Warden's) | a ring of sound, **r 2.0**, at the hero's spot as it is marked (the Warden's circle) | **10 %** of the hero's maximum | walk out: 2.0 + the pilots' 0.6 margin is 2.6 units, 0.74 s at 3.5 u/s, inside the 1.1 s after a 0.25 s reaction |
| **The Breath** | beats 7-8 (from t 8.75 s; 7.0 s in phase two) | the floor's swing, **2.5 s** (2.0 s in phase two, the fitted `WarningSeconds`) | the dais glows, the ring swells (BellView's), his ninth light swells, he raises both arms and stands still | none | walk to a lit (un-hushed) shadow |
| **The Toll** ("On the ninth beat—kneel.") | beat 9 (t 11.25 s; 9.0 s) | the breath above, then the wave's run (1.25 s to the strips' nearest node) | the floor's wave: `BellRule.Reach` on the floor's hall, **Outside read as Struck** (2.2), the hushed pillar's shadow read as Struck (phase two) | **14 %** to the hero; the floor's 0.40 to every enemy; 0.05 to Nine in the open | be in a shadow when the front passes; the shadow nearest any hall spot is within the race (2.7) |
| **The Hush** (phase two) | chosen as each toll's wave ends | the whole next count, 9.0 s: the pillar's shadow drawn hollow (grey, its silver edge gone), a small brass mute on the pillar | the pillar whose shadow is nearest the hero as the wave ends (`ChoirmasterRule.HushedPillar`) | its shadow shelters nothing next toll | go to another pillar; the next one's strip is 10-15 units away, 3-4 s at the hero's walk, read 9 s ahead |
| **The Baton** (his weapon) | always, through the weapon's own interval | - | melee, reach 1.7 | 5.5 every 1.8 s (the Grafting Hook's), x the floor's tier and weapon scale | held (no swing) from each downbeat's mark to 1.5 s after its blow, and from the breath to 1.5 s after the toll - **but never for a hero within 1.5 of him as the mark or the breath begins** (his feet, the Regent's rule) |

**Phase two (50 % of his health)** - "We remember differently" (his spawn line, said again at the threshold): the beat
quickens to 1.0 s, the breath to 2.0 s, the downbeats to beats 2 and 4 of the shorter count, the hush begins, and the floor's
horde thickens round him (`EnrageBehaviour`, inherited, as every gate boss).

**A count, phase one** (t from a toll): 0-1.94 the wave runs to the corner (no mark) - 2.5 downbeat 1 marked, 3.6 it lands -
5.0 downbeat 2 marked, 6.1 it lands, his baton held to 7.6 - 6.1-8.75 a free kite of 2.65 s - 8.75 the breath - 11.25 the
toll. Phase two: 2.0 / 3.1, 4.0 / 5.1, the breath at 7.0, the toll at 9.0.

**Why this shape.**
- **The ninth beat is the bell, not "kneel".** The research's ninth beat cost a moving hero 25 % and a still one nothing.
  That is a stillness meter, which docs/52 measured costing the clumsy cohort as much as the standing one, and with one
  thumb it is solved by lifting the thumb. The bell's shadow is a positional read the floor has already taught, it is
  shared with the crowd (the toll takes 40 % of every enemy struck), and "kneel" survives as his telegraph bark: the hero
  kneels behind a pillar.
- **Two downbeats a count, not eight.** Eight 6 % rings a count is the Thornling's ring every 2.5 s that docs/52 found
  costing the clumsy cohort through the dodge. Two a count give about 11 marks a 55 s fight, the Warden's 11, and keep the
  verbs apart: walk between the downbeats, stop in a shadow for the toll.
- **No downbeat in the breath or the wave.** The breath and the wave are the toll's; a ring under a hero standing in a
  shadow would ask it to leave its shelter. So no two of his attacks overlap in time: fairness by construction.
- **The count is visible twice** (his chest, the dais's ring): the phone's view is 9 x 28 and he may be off it; the dais
  is the hall's centre and the toll's source.
- **The hush, not the miscount.** The research's phase two let him toll on beat 7 "but the lights tell the truth". On a
  phone with the sound off the lights are the whole read and a lie in the rhythm is noise; the hush uses the floor's own
  geometry, is told 9 s ahead, and makes the hero move the fight. The miscount is question 3.
- **He stands still through the breath**: the vulnerability window the Warden has after its blow, placed where the hero is
  busy sheltering - a ranged hero punishes it, a melee one chooses between the window and the shadow.

### 2.4 Numbers to start from

| Number | Start | Sweep | Note |
|---|---|---|---|
| Health share (`_foundryGateHealthShare`) | **3.1** today's frame ; **4.7** g3h's | 2.4-4.0 ; 3.6-6.0 | Floor 4's gate boss health factor is `ClimbScaling.Health(4)` 2.744 x `Boss(4)` 1.3225 = **3.629**; 300 x 3.1 x 3.629 = 3,375 (Myrr's 3,178 x 1.06); 300 x 4.7 x 3.629 = 5,117 (Myrr's g3h 4,869 x 1.05) |
| Blow scale (`_foundryGateBlowScale`) | 1.0 ; **0.45** | 0.35-1.0 | g3h's three are 0.40 / 0.36 / 0.46 |
| Weapon scale (`_foundryGateWeaponScale`) | 1.0 ; **0.45** | 0.35-1.0 | the baton's 5.5 x floor 4's damage tier (2.524) x the run's difficulty x this |
| Body | 300 authored, walk **0.8** (the Warden 1.0, Myrr 0.9) | 0.7-1.0 | slow: the hero leaves him in the open at the breath |
| Beat | 1.25 s ; phase two 1.0 s | 1.0-1.5 ; 0.85-1.25 | count 11.25 / 9.0 s |
| Downbeat | r 2.0, 1.1 s, 10 %, beats 2 and 4 | r 1.6-2.2; 0.9-1.2 s; 6-14 % | the Warden's circle and telegraph |
| Breath | 2 beats, at least `BellRule.WarningSeconds` (2.0) | - | 2.5 s / 2.0 s |
| Toll share (hero) | **14 %** | 7-20 % | the floor's bell is 7 % as a hazard; here it is the boss's attack |
| Toll on Nine | 0.05 of his maximum (`BellRule.BossShare`) | 0-0.08 | about 2.5 of 5 tolls a fight strike him: ~12 % of his health, inside the share's fit |
| Toll on enemies | 0.40 (the floor's) | - | - |
| Hush | 1 pillar a toll, phase two only | 0-2 | 2 is a harder variant, read only |
| Feet | 1.5 (`RegentRule.FeetReach`) | - | - |
| Escort | 2 Cinder Mites (the Regent's and Myrr's wave) | 0-2 | Bell Thralls later, as the floor's elite |
| Target | careful fight with human hands **45-65 s** (P50), every hero | - | expected ~5 tolls and ~11 downbeats a fight |

Harm a second, every landing taken (today's frame): (2 x 10 + 14) % per 11.25 s = 3.0 % a second, phase two 3.8 %;
the Warden's 20 % per 6 s is 3.3 %. A careful hero takes almost none of it; the standing one meets the downbeats.

### 2.5 Pure rule vs scene

| Piece | Pure (CombatChecks and EditMode) | Scene | Simulation |
|---|---|---|---|
| The count | **new `ChoirmasterRule`** (constants, sweeps, `ChoirmasterLevers` as `BellLevers`) and **`NineCount`** (beats, the downbeats' marks and blows, the breath, the toll; `Advance(dt, phaseTwo)` returning a step as `WardenSlamClock` does; frozen by the reveal) | `NineService` (or a branch of `WardenSlamService`, as Myrr's) | `DescentSimulation.Nine.cs` steps the same `NineCount` at the point of the frame `StepNewFloor` steps the bell |
| The downbeat's hit | the Warden's circle through `MyrrRule.InSnare` (r 2.0), the pay `WardenRule.BlowShare(ChoirmasterRule.DownbeatShare, blowScale)` | `WardenSlamView`'s ring | the same bodies |
| The toll | **`BellClock.Ring()`** (new: a toll now, the same front and per-walker memory, `Strikes`); **`ChoirmasterRule.TollReach(BellReach, hushed)`**, one body: `Outside` -> `Struck` once the front passes `EndRadius`; a shadow of the hushed pillar -> `Struck`; **`BellRule.ShelteringPillar(hall, x, y)`** (new, additive: the pillar index whose shadow holds the point, or -1); pay `BellRule.Pay(max, WardenRule.BlowShare(TollShare, blowScale))` | `BellService` in conductor mode (its clock suspended, `Ring()` on the count) | `StepNewFloor`'s bell branch reads the count |
| The hush | **`ChoirmasterRule.HushedPillar(hall, x, y)`**: the pillar whose shadow strip is nearest (ties to the lower index) | `BellView` draws it hollow; a brass mute sprite on the pillar | the pilot's shelter goal excludes it |
| The baton's hold | `MyrrRule.HoldsHook`, `AtHerFeet` with `ChoirmasterRule.FeetReach` | the boss's `WeaponRuntime` | the same |
| The lines | - | `BossBarkView` (docs/64 13) | - |

Every product the scene and the simulation share goes through one of these bodies, never inlined; nothing is rounded to
an int.

### 2.6 What the simulation must model and measure

**Model.** Floor 4 on the Choir at floor 4's tier (B0's placement, section 5); Nine at the gate in the Warden stand-in's
place behind `FoundryLevers.NewFloorBoss` (`None` = the stand-in; `Own`). The pilots' habits (`NewFloorHabits`, its own
dice): **careful / standing** - shelter every toll from the breath's reaction, in the nearest un-hushed shadow node it
reaches before the front (M2's goal, `Outside` nodes excluded in his fight), hold still until the front passes; dodge the
downbeat as the Warden's mark. **first-card** - 3 breaths in 4; reads the hush only at the breath (so it may find its
pillar hollow and run on). **clumsy** - half the breaths, 0.5 s late; never reads the hush. **auto-farmer** - never.

**Readings** (per fight, every run): tolls; the hero struck / sheltered / caught by the hush / no un-hushed shelter in its
race; downbeats marked and landed; the tolls that struck Nine and the health they took; the baton's landings (at his feet
or not); the fight's length; the killing blow (toll, downbeat, baton, horde).

**Rows that must pass** (seeds 1-2000, typical hands; heroes: the Vanguard, Ilya and Nix on today's roster, all six
reported; paired by seed against the Warden stand-in at the same gate):

| Row | Target |
|---|---|
| Careful fight, P50 with human hands | **45-65 s** for each hero; at least half of the Vanguard's and Ilya's fights inside |
| Climb completion against the stand-in, clumsy / careful / first-card | point **>= -1.0**, 90 % CI lower bound **>= -1.5** (docs/56's bar, read as an exploration target) |
| Standing cohort against the stand-in | **no easing past +1.0** (his feet); reported |
| Unavoidable tolls (frame-perfect careful: no un-hushed shelter in its race) | **<= 0.05 a fight** |
| The rule felt | careful shelters **>= 90 %** of tolls; first-card struck **>= 1** a fight; clumsy dies to his moves more than careful |
| Tolls striking Nine | reported (expected 2-3 a fight; if over 3.5 the 0.05 comes down) |
| Floor 4's length P50 against the court's floor 4 | reported |

**Validator rows** (`ChoirOfGearsValidator`, new): **R4-breath** - every hall cell's race to a shadow at the 2.5 s and
2.0 s breath (C1's R4 at 2.0 s: 4 cells past it, all on the dais's rim); **R4-hush** - the same with each of the eight
pillars hushed in turn: the cells with no other shadow in the race, by pillar (reported; above 20 cells for any pillar, the
phase-two breath goes back to 2.5 s).

**Byte-identical.** Without `FoundryLevers.NewFloorBoss` (and without B0's placement lever) the default batch is as
shipped: docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe, 15 of 17 files byte-identical, the two
`foundry-batch.md` differing only in date and `Wall s` (docs/65 2.5). In the scene: without `development/new-floor.txt`
nothing changes; with it and no boss word, the stand-in plays as M1 built (2.8).

### 2.7 Lines (EN docs/44's; TR drafts for docs/60)

| Moment | English | Turkish (draft) |
|---|---|---|
| Spawn; again at 50 % | We remember differently. | Biz farklı hatırlıyoruz. |
| Telegraph (the first breath of each phase) | On the ninth beat—kneel. | Dokuzuncu vuruşta—diz çök. |
| Death | There were... ten of us. | Biz... on kişiydik. |

### 2.8 Build steps (one agent each)

| Step | Work | Needs | Done when | Size |
|---|---|---|---|---|
| **N1** rule + simulation | `ChoirmasterRule`, `NineCount`, `BellClock.Ring`, `BellRule.ShelteringPillar`, `TollReach`, `HushedPillar`; their tests; `DescentSimulation.Nine.cs`; the habits; the validator's R4-breath and R4-hush; the probe `NewFloorBossesResearch` (`nine:share=...` words, as docs/64's); the share fitted on seeds 1-200, the rows read on 1-2000 | B0 | CombatChecks green; the rows table; the gate byte-identical | 3-4 agent-days |
| **N2** scene greybox | Nine as a prefab variant of the Warden's (Myrr's way), a greybox look (a tall dark block with nine dots); `NineService`; `BellService`'s conductor mode; `BellView`'s count ring and hollow shadow; the downbeat through `WardenSlamView`; barks; telemetry `nine_toll` (toll, hero struck / sheltered / hushed / outside, boss struck, health); `development/new-floor.txt` = `choir` plays Nine, `choir warden` the stand-in; PlayMode flows | N1, M1 | the owner plays him on the S23 | 3 agent-days |
| **N3** art | Blender, `Tools/ArtReview/BuildBlenderChoirmaster.py` (Myrr's route: script-built toon model, rigged; idle, walk, downbeat, breath-and-toll, death; both facings), the count's and the hush's sprites | the owner's sheet (2.9) | review sheets in `ArtDirection/` (untracked) | 3 agent-days |

### 2.9 Art: ChatGPT prompts for the owner

*Bu iki istemden beğendiğin 1-2 görseli `dokuz_A1.png`, `dokuz_B1.png` gibi adlarla gönder. "No text" yazmazsa tekrar iste.*

**A. Choirmaster Nine, design sheet** (replaces the research's D: the count and the bell, not the kneel)

```
Boss design sheet for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, light from the
upper left, plain dark background, tall portrait frame. CHOIRMASTER NINE: a towering choir machine made from nine
witnesses melted into one voice. A tall body of dark bronze (#6B4E2E) and walnut like a church organ, NINE brass throats
(pipes) fanned around its head, a face of nine mismatched ivory masks (#CFC6B4) fused into one, each mouth slightly open;
long thin conductor arms holding an iron baton. Nine small round lights run down its chest: eight glow pale amber-white,
the ninth swells brighter. Show it three times at the same scale: walking with the baton low; both arms raised high,
perfectly still, the ninth light blazing (the breath before the bell); bringing the baton down. Clear silhouette readable
at 120 pixels tall. No text, no letters, no numbers.
```

**B. Nine's fight, from the game camera**

```
A close game scene, painted low-poly 3D, fixed top-down camera at about 45 degrees, light from the upper left, tall
portrait frame: the inside of an octagonal stone hall of bells and gears, warm dark stone floor (#3A3531) with thin ivory
inlay lines. At the centre a huge dark-bronze bell on a round dais; a ring of nine small lit ticks circles the dais, seven
of them lit. Ivory-grey pillars with dark bronze bands stand in a ring; behind each pillar a narrow dark-indigo shadow
(#262A52) with a thin silver edge (#C9D0E8) runs to the wall; one pillar wears a small brass mute and its shadow is grey
and hollow. A pearl-white ring of sound (#ECE8F5) runs out from the bell across the floor, broken where the shadows are.
A tall organ-like boss with nine brass pipes round its head stands in the open with both arms raised; a tiny hero kneels
inside one indigo shadow. Readable at phone size; walkways dark and clear. No text, no UI.
```

---

## 3. The Starved Astronomer (the Ashen Observatory, floor 5)

### 3.1 Fantasy and read

*Motor hesaplarındaki felaketi gizlemiş gözlemci* (docs/44 1.8): the astronomer who proved the Engine's ash was darkening
the sky and wrote zero where tomorrow should have been (codex C25). Gaunt, his eyes bound in ash-grey cloth, a great brass
telescope grown out of his back; he feeds on the last sunlight and calls the ash that starves him.

**The read in one line:** *walk ahead of the light; at half his health, climb above the ash.*

### 3.2 How he uses the floor's rule (why this fight cannot happen on the court)

1. **He calls the tide** (phase two, "the Starving Tide"): the floor's ash rises over the whole middle terrace and holds,
   so the second half is fought on the north terrace (42 x 12, less the dome) and its three stairways' tops. The floor's
   read - *a dashed line shows where the ash will stop* - is his telegraph.
2. **The ash slows the hero under his beam's tip.** In the ash the hero walks 2.1 units a second (`HeroPaceShare` 0.6).
   His beam's tip moves 3.4 units a second in phase two: a hero pushed into the ash cannot outwalk it there. The tide line
   becomes a wall the beam pins the hero against - the beam and the tide are one fight.
3. **The floor's band tides run through phase one.** He walks out after the gate opens (the floor's clock past its length),
   so every tide reaches the last minute's band (y 23); the stairways' bottoms and the middle terrace's south band come and
   go under the ash as the fight drifts.

The court has no terraces, no tide and no dome; the beam alone could play there, the fight could not.

### 3.3 Moves

| Move | Clock | Telegraph | Shape | Damage (authored, x the floor's blow scale) | Counterplay (one thumb) |
|---|---|---|---|---|---|
| **The Lens Sweep** | always (from the end of the reveal), one turn every **14 s** (phase two **11 s**) of turning time; it starts pointing away from the hero | a pale wedge of **25 degrees** ahead of the beam (1.0 s at 14 s a turn; **35 degrees**, 1.07 s, at 11 s) | a beam from his lens, **reach 6.0, 1.4 wide** (the Regent's lane: `RegentRule.InLane` from him through the beam's unit point) | **12 %**, once a pass (the walker's memory of the pass, `BellClock.Strikes`' way) | stay ahead of it (its tip moves 2.7 u/s, the hero 3.5), step beyond 6.6, or cross it while it is dark (below) |
| **The Lens Has Found You** (sun spot) | the Warden's clock: **6 s / 4 s** | **1.2 s** (Myrr's) | a circle of focused light, **r 1.6**, at the hero's spot | **10 %** | walk out (1.6 + 0.6 is 2.2 units, 0.63 s) |
| **The focus** (rule of the two) | while the spot's telegraph runs | - | the beam goes **dark and still** (the lens holds one light at a time) and resumes where it stopped after the spot burns | none | the dark beam can be crossed: step out of the spot *across* it to its safe side |
| **The reversal** (phase two) | every full turn | the lens's ring flares **1.0 s**, the beam still | the beam turns back the other way | - | turn your circle with it |
| **The Starving Tide** (phase two, once) | at 50 %, held until his fall | **3.0 s**: the floor's dashed line jumps to the called line and turns ember, the lens tilts down to the basin | the floor's ash rises from wherever its front stands at **2.5 u/s** to **y 35** (the middle terrace's top, a unit under the north break), the whole hall's width; holds; ebbs at 4 u/s after his fall | **slows while it rises, drains only once it holds**: the floor's 6 % a second, 0.5 s ticks (`AshExposure`) | climb a stairway onto the north terrace; set off by the rise and it never catches you (2.5 u/s is under the hero's 2.96 northward on the worst diagonal to a stairway) |
| **The Sextant** (his weapon) | its interval | - | melee, reach 1.7 | 5 every 1.8 s (the Glass Rod's), x the tier and weapon scale | held from the spot's mark to 1.5 s after its burn, never for a hero within 1.5 of him as the mark goes down (his feet) |

**Phase two (50 %)** - the tide is called, the beam turns faster and reverses each turn, the spots come every 4 s, the
horde thickens (`EnrageBehaviour`). He has no bark at the threshold in docs/44: the lens tilting down and the ember line are
the read (a line for the owner's pen is question 6).

**Why this shape.**
- **The beam is his signature** (the research's "none of the other four comes rotating"); a clock hand reads at a glance,
  and its wedge is a telegraph that is always on screen. **It reuses the Regent's lane test** as its hit (a lane from him
  through a point on the circle), so it adds a clock, not geometry.
- **Reach 6.0, not the dome's edge.** The research's beam crossed a 10 x 22 dome. In the hall a full-floor beam covers
  every point each turn and the only dodge is to outrun its tip; at 6.0 the tip moves 2.7 u/s at 14 s a turn and 3.4 at
  11 s (the hero 3.5), so a dry hero can always stay ahead, and a slowed one (2.1) only within 4.7 of him in phase one and
  3.7 in phase two: the tide makes it bite (3.2).
- **The beam goes dark while the spot is aimed.** Two attacks never land in the same second, and the dark beam is the
  window a hero who is being chased by it crosses through - a skill read, not a coincidence.
- **The spot is the Warden's mark** (one ring a beat, the house's count, docs/52's lesson), and his feet rule is the
  Regent's from the start.
- **The called ash slows before it drains.** O1's T2 bounds the floor's tides at half the hero's health for the worst walk
  out; a line at y 35 from the basin's south-west corner is about 30 units, 14 s in the ash, 85 % with a draining rise -
  the floor's "it pushes, it does not kill" broken. Draining only once it holds keeps the push and bounds the bite (3.6's
  validator row).
- **The tide holds to his fall** (the research's "the arena narrows", Hades' Tisiphone): one change the player reads once,
  rather than a third clock on his floor. A rising-and-ebbing call is question 4.

### 3.4 Numbers to start from

| Number | Start | Sweep | Note |
|---|---|---|---|
| Health share | **2.0** today's frame ; **3.1** g3h's | 1.5-2.6 ; 2.4-4.0 | floor 5's factor `Health(5)` 3.8416 x `Boss(5)` 1.5209 = **5.843**; 300 x 2.0 x 5.843 = 3,506 (Myrr's x 1.10); 300 x 3.1 x 5.843 = 5,434 (Myrr's g3h x 1.12) |
| Blow scale ; weapon scale | 1.0 ; 1.0 today, **0.45 ; 0.45** g3h | 0.35-1.0 | the sextant's 5 x floor 5's damage tier (3.534) x difficulty x this |
| Body | 300 authored, walk **0.9** | 0.8-1.0 | |
| Beam reach ; width | 6.0 ; 1.4 | 5.0-7.0 ; 1.0-1.6 | the lane's half-width 0.7 |
| Beam turn | 14 s ; 11 s | 11-18 ; 9-14 | turning time only: with the focus's pauses (1.2 s of each 6 s / 4 s beat) a turn takes about 17.5 s / 16.7 s with the flare; about 3 passes of a given bearing a 55 s fight |
| Wedge | 25 ; 35 degrees | 20-40 | about 1.0 s ahead |
| Beam share | 12 % | 8-15 % | once a pass |
| Reversal flare | 1.0 s | 0.8-1.2 | phase two |
| Sun spot | r 1.6, 1.2 s, 10 %, 6 / 4 s | r 1.4-2.0; 1.0-1.4 s; 8-14 % | |
| Called tide | warning 3.0 s, rise 2.5 u/s, line y 35, drain on hold | 2-4 s; 2-3 u/s; y 31-35 | the floor's drain, tick and slow |
| Feet | 1.5 | - | |
| Escort | 2 Cinder Mites | 0-2 | Void Moths later |
| Target | careful **45-65 s** with human hands | - | expected ~11 spots, ~3 beam passes |

Harm a second, every landing taken (today's frame): the spot 1.7 % (2.5 % in phase two), the beam about 0.7 %, the ash
6 % a second only for a hero who stays in it. Lighter on the mark than the Warden; the beam and the ash ask for the walk.

### 3.5 Pure rule vs scene

| Piece | Pure | Scene | Simulation |
|---|---|---|---|
| The beam | **new `AstronomerRule`** (constants, `AstronomerLevers`) and **`LensSweep`** (the angle as an integer of tenths of a degree, the direction, paused while focusing, the phase-two reversal and its flare, each walker's pass memory); the beam's direction from **`AstronomerRule.BeamUnit(tenths)`**, a table of 3,600 float unit vectors built once by one body (3.6); the hit **`RegentRule.InLane`** | `LensSweepView` (a quad and a wedge, the Regent's lane colours turned gold, `#FFE8A3`) | `DescentSimulation.Astronomer.cs` |
| The sun spot | `WardenSlamClock.Tune(6, 4, 1.2)`; `MyrrRule.InSnare` (r 1.6); `WardenRule.BlowShare` | `WardenSlamView`'s circle, gold | the same |
| The called tide | **new `CalledTide`**: called at a clock, the warning, the front from the floor's front at the call (`AshTide.FrontY`) rising to the line, `Holds`; **`CalledTide.InAsh(x, y)`** one body: the floor's `AshTide.InAsh` or south of the called front on the hall; the drain only while it holds (`AshTideRule.TickDamage` through the hero's one `AshExposure`), the slow always (`AshTideRule.Pace`) | `AshTideService` and `AshTideView` take the called front and the ember line | `StepNewFloor`'s ash branch |
| The sextant's hold | `MyrrRule.HoldsHook`, `AtHerFeet` | `WeaponRuntime` | the same |

### 3.6 What the simulation must model and measure

**Model.** Floor 5 on the Observatory at floor 5's tier (B0); the Astronomer at the gate behind `NewFloorBoss`. Habits:
**careful / standing** - when the wedge will reach its bearing within reach + 0.6: inside 4.5 of him, walk on round him in
the beam's direction; farther, step out past 6.6; while the beam is dark, cross it if it is behind the beam's back by the
shorter way; the spot as the Warden's mark; at the call's warning, walk to the nearest stairway top north of the line.
**first-card** - the beam 3 passes in 4, the call at once. **clumsy** - half the passes, 0.5 s late; the call 1.0 s late;
leaves the ash after 1 s in it (M2's). **auto-farmer** - never.

**Readings**: beam passes of the hero's bearing, strikes, strikes in the ash; spots marked and landed; the call's moment,
the hero's walk out, seconds in the called ash, its ticks and their health; the floor's band tides during the fight;
landings within 1 s of each other from two of his sources; the killing blow; the fight's length.

**Rows that must pass** (as 2.6, against the Warden stand-in at floor 5's gate):

| Row | Target |
|---|---|
| Careful fight P50, human hands | **45-65 s** each hero |
| Climb completion vs the stand-in, clumsy / careful / first-card | **>= -1.0**, bound **>= -1.5** |
| Standing vs the stand-in | no easing past +1.0; reported |
| Unavoidable hits (frame-perfect careful): beam strikes; two of his landings within 1 s | **<= 0.1 a fight; 0** |
| The careful pilot in the called ash | **<= 1 s** P50 a fight; ash deaths in his fight **<= 1 %** of runs |
| The rule felt | first-card struck by the beam **>= 0.5** a fight; clumsy dies to him more than careful |

**Validator rows** (`AshenObservatoryValidator`, new): **T2-called** - for the called line, the worst walk out at the
slowed pace from a hero caught as the rise begins, with the drain off until the hold: **<= 50 %** of health (expected about
25 %); **T5** - the north terrace's dry floor in phase two (walker nodes north of the line, less the dome and the
telescopes) and the widest circle of radius 4.5 it holds round any point: a hero can circle him there.

**Parity of the beam.** Mono and .NET may differ in the last bit of `Math.Cos`. The beam's direction is never computed in
the frame: `BeamUnit` reads a table of 3,600 unit vectors (one per tenth of a degree) that one non-inlined body builds once,
`(float)Math.Cos` / `Sin` of the angle in doubles; a test pins the table's checksum in CombatChecks and in EditMode (the
same number or the build fails). The angle steps by integer tenths (`(int)((float)(rate * dt) + .5f)` carried in an
int with its remainder), so both sides walk the same angles.

**Byte-identical.** As 2.6.

### 3.7 Lines

| Moment | English | Turkish (draft) |
|---|---|---|
| Spawn | Do not look at the sun. | Güneşe bakma. |
| Telegraph (the first spot of each phase) | The lens has found you. | Mercek seni buldu. |
| Death | It was bright... before we fed it. | Parlaktı... biz onu beslemeden önce. |

### 3.8 Build steps

| Step | Work | Needs | Done when | Size |
|---|---|---|---|---|
| **A1** rule + simulation | `AstronomerRule`, `LensSweep`, `BeamUnit`'s table, `CalledTide`; tests (the sweep, the focus, the reversal, the pass memory, the table's checksum, the tide's rise, hold, drain-on-hold); `DescentSimulation.Astronomer.cs`; habits; validator T2-called and T5; the probe's `astro:` words; fit and rows | B0 | as N1 | 4 agent-days |
| **A2** scene greybox | prefab variant of the Warden's; `AstronomerService`; `LensSweepView`; the gold sun spot; the called line and its ember in `AshTideView`; barks; telemetry `lens_pass`, `called_tide`; `new-floor.txt` = `observatory` (his), `observatory warden` (stand-in); PlayMode flows; a frame allocates nothing | A1, M1 | the owner plays him on the S23 | 3 agent-days |
| **A3** art | Blender `BuildBlenderAstronomer.py` (idle, walk, focus, turn-the-wheel, death; both facings), the beam and lens-flare sprites | the owner's sheet (3.9) | review sheets | 3 agent-days |

### 3.9 Art: ChatGPT prompts for the owner

*Beğendiğin 1-2 görseli `gokbilimci_A1.png`, `gokbilimci_B1.png` gibi gönder.*

**A. The Starved Astronomer, design sheet**

```
Boss design sheet for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, light from the
upper left, plain dark background, tall portrait frame. THE STARVED ASTRONOMER: a gaunt, very tall astronomer fused to a
giant brass-and-copper telescope (#9A5B3C) that grows out of his back like a spine and rises over his head, its great lens
facing forward; his robe is a faded star chart with most of its stars burned out; long thin hands, one turning a brass
wheel at the lens; his eyes are bound with ash-grey cloth, a white-gold glow (#FFE8A3) leaking through. Show him three
times at the same scale: walking; the lens tilted down, ash-grey dust falling from his hem; the lens blazing white-gold,
focusing a small bright spot on the ground ahead. Clear silhouette readable at 120 pixels tall. No text, no letters,
no numbers.
```

**B. His fight, from the game camera**

```
A close game scene, painted low-poly 3D, fixed top-down camera at about 45 degrees, light from the upper left, tall
portrait frame: the top terrace of a dark observatory hall, blue-black basalt floor (#23222E) with thin silver star-chart
lines (#8E95B0), a closed round dome behind. A gaunt astronomer with a brass telescope on his back stands in the middle; a
narrow white-gold beam of light (#FFE8A3) runs from his lens across the floor like a clock hand, with a faint pale slice of
light just ahead of it. Below the terrace's edge a tide of mauve-grey ash (#6E6672) full of tiny silver sparks has risen
to a thin ember dashed line; stone stairs climb out of it. A tiny hero walks ahead of the beam. No orange in the ash
except the dashed line. Readable at phone size. No text, no UI.
```

---

## 4. Shared between the two

**The lever and the switch.** `FoundryLevers.NewFloorBoss` (`None` the Warden stand-in, the default; `Own`), read only on a
floor that plays a new map; the scene's `development/new-floor.txt` second word (`warden` keeps the stand-in). Neither
changes anything without the floor's own lever or file, so the default batch's gate is the floors' own (docs/66 8.8).

**The probe** (`Tools/CombatChecks/NewFloorBossesResearch.cs`, explicit, refuses a seed past 2000): `stand-in` and each
variant on the same seeds; words `nine:share=4.7:blow=0.45:beat=1.25:toll=0.14:hush=1`,
`astro:share=3.1:reach=6:turn=14:spot=0.1:line=35`; `NEW_HEROES=all`; writes the rows tables of 2.6 and 3.6, a CSV a run,
paired-bootstrap columns (`Tools/BalanceRule/paired_bootstrap.py`).

**Telemetry** (the scene, both): `boss_move` (boss, move, phase, hit or dodged, the hero's health) beside `nine_toll`,
`lens_pass`, `called_tide`; `run_end.killed_by` names the move.

**Skills (docs/57) against these moves.** Every landing pays through the hero's `ApplyDamage` as the slam and the bell do,
so Iron Resolve, Molten Guard and the plate take their share and Cinder Ward (20 % of maximum, 2 s) absorbs a toll whole -
a press at the breath is a real choice. Shield Rush (4 units) and Phase Dash reach a shadow or cross a beam; whether a dash
is struck by the beam it crosses is the lane test on the frame's position, as the Regent's lane is today. Gate bosses are
not dazed and take half a slow (docs/57 3.0): Nine's count and the Astronomer's beam do not slow down.

**Size, both bosses**: B0 1-2 agent-days, N1 + A1 7-8, N2 + A2 6, art 6 + the owner's sheets; about 21 agent-days, inside
the research's estimate (~8 + 3 art a boss).

## 5. Placement as floors 4 and 5 (M3)

**Order: the Choir at floor 4, the Observatory at floor 5** (docs/44 1.6's order; the research's question 2). The bell's
read is one verb and is taught by the floor before its boss uses it; the Observatory adds the beam and the squeeze and
belongs where the climb is hardest. Docs/66 8.6 found both floors harder than the court for the standing and first-card
players (the maps themselves, 8.4), which suits the top of the climb.

**The climb.** Floors 1-3 on the court as shipped, floor 4 the Choir, floor 5 the Observatory, then the Final Swarm
(docs/44 1.6: the finale moves to the new top). Six stages; the map choice offers five starts, each opening when reached
(docs/53). Arrival levels by docs/53's method (the careful P50 a floor carries down): floor 2 31, floor 3 44; floors 4 and 5
are B0's to measure (extrapolated ~55 and ~65, less with `progression.txt`'s cap off). The floors' gates at 3:00
(`_foundryGateNotBeforeSeconds` 180, the Gardens') - the ash's last minute counts back from it (M2's floor length).

**Length.** The pilots play a floor in 4:10-4:40 (docs/66 8.6); a five-floor climb plus the finale is about 25 minutes
simulated; the owner plays a floor in 7-9 minutes (docs/HANDOFF 8), so 40-50 minutes from floor 1 - past docs/44's 5-15
minute session, which is why every gate offers its exit and the map choice offers deeper starts (a session from floor 4 is
about 15-20 minutes for a human). Suspend and resume between floors (docs/44 1.6) is the long-form answer, not built.

**The Final Swarm follows floor 5** at its own tier: moved from floor 4's height to floor 6's, `ClimbScaling` raises its
crowd by 1.4^2 = 1.96 in health and damage. Either it keeps floor 4's scaling (an asset field, `_climbScaled` off for the
finale with a fixed tier), or it is re-read at floor 6 - B0 measures both and the lead picks; the finale's own docs/36 numbers
were tuned at the top of four floors.

**B0, the placement lever (first, one agent).** `FoundryLevers.NewFloorsPlaced`: the six-stage climb in the simulation
(floors 4 and 5 on `FoundryFloor.Layout` at their tiers, the rooms and elites of the Gardens' pattern, the finale after),
the Warden stand-in at both new gates at a share that puts its careful fight in the band (the baseline both bosses read
against, as the Warden at floor 3 was Myrr's), arrival levels, the climb's completion and length by cohort. Default off,
the gate byte-identical. The scene's placement (floor assets `Floor_ChoirOfGears`, `Floor_AshenObservatory`, the map
choice to five, the descent onto an open map) is M3's own scene step after the owner's yes, and its confirmation read
(whole-climb change: 3,200 seeds on the next fresh block, 32001 on, recorded in docs/56 10) comes last, with the bosses in.

## 6. Risks

1. **Nine's own toll shortens his fight by luring** (about 12 % of his health at 2-3 strikes a fight); the fight's spread
   grows with the player's skill at it. Reported; the 0.05 is a lever (0-0.08).
2. **The hush and the 2.0 s breath can leave no shadow in reach** near the dais's rim (C1's R4: 4 cells at 2.0 s, before any
   hush). R4-hush measures it; the fallback is a 2.5 s breath in phase two.
3. **A busy screen on the Choir**: the wave, the downbeat ring, the count's ticks, the hollow shadow, the horde - on a 9 x
   28 view. The device read is the owner's; the count's ticks can go if the chest's lights read.
4. **The beam's trig parity** (3.6): the table and its pinned checksum are the guard; without them the scene and the
   simulation can strike a walker on different frames.
5. **The beam ignores walls** (the dome, the telescopes, the armillaries): cheap and exact, but it reads wrong where it
   crosses the dome's porch. Occlusion is a later lever on `OpenMap`'s solid cells if the owner minds.
6. **Phase two's squeeze** puts the horde, the beam and the hero on 42 x 12 less the dome: crowding deaths for the
   standing and clumsy cohorts may exceed the bar; the line's sweep (y 31-35) widens the strip.
7. **The tiers and the hero's power at floors 4-5 are guesses** until B0: a gate share is not portable across floors
   (floor 3's 4.7 at x2.254 fights as long as floor 2's 11 at x1.4); expect the fit to move both shares by a quarter.
8. **The clumsy cohort's long fights** (docs/70 14: P50 49-73 s under g3h) grow with every extra verb; its row is the bar.
9. **The pilots are not humans** (floors in 4:30 against 7-9 minutes; footwork at the boss's edge, docs/70 15).
10. **Two frames of shares** (today's and g3h's): if g3h does not ship, the bosses ship at today's frame; the probe reads
    both.
11. **Agent-written PlayMode flows were never run by their agent** (the handoff's lesson): N2 and A2 need the lead's run.

## 7. What is not designed here

The floors' enemies (the Husher, the Bell Thrall, the Void Moth, the Lens Stalker - the research's), floor art, the six-hero
balance, the finale's retune, ranks and codex entries (drafts welcome: Nine's "The Tenth Voice", the Astronomer's C25 is
written), and the Crown of Dawn (docs/44's F6).

## 8. Questions for the owner (for the lead to translate)

1. **Nine's ninth beat: the bell, not "kneel".** The research had the ninth beat punish any hero who moved. We measured that
   kind of "stand still" check hurting careless players as much as players who never move, and on one thumb it is solved by
   lifting the thumb. Recommended: the ninth beat is the floor's bell wave and the answer is a pillar's shadow; "On the
   ninth beat—kneel." stays as his line. Agree?
2. **No safe chapels in his fight.** On the floor the chapels are out of the bell's wave. In Nine's fight we propose they
   ring too, so the only shelter is a pillar's shadow (otherwise a player can fight him from a chapel and never meet his
   bell). Agree?
3. **Nine's phase two: the hushed pillar or the miscount?** Recommended: each toll he silences the pillar nearest you for
   the next toll (shown 9 s ahead). The research's alternative: he sometimes tolls on beat 7, and only his chest lights
   tell the truth - stronger as a story, weaker on a phone with the sound off.
4. **The Astronomer's phase two: a permanent squeeze?** Recommended: at half health the ash rises over the middle terrace
   and stays until he falls, so the end of the fight is on the top terrace. Alternative: the ash rises and falls on his
   own clock (more back-and-forth, one more thing to read).
5. **Order and the climb.** Choir as floor 4, Observatory as floor 5, the Final Swarm after them (six stages; about 40-50
   minutes from floor 1 for a human, 15-20 from floor 4). Agree, and should the finale keep today's difficulty or grow with
   its new height?
6. **Looks and a line.** The ChatGPT prompts in 2.9 and 3.9; and docs/44 gives the Astronomer no line for his half-health
   moment - would you like one (a draft: "Then let it be dark.")?
7. **The bell strikes Nine too** (5 % of his health each toll that finds him in the open): luring him into the open and
   sheltering yourself shortens his fight. Keep it, or make him immune to his own bell?

**The owner's answers (2026-12-10, 00:40): every recommendation accepted.** (1) the ninth beat is the floor's bell
wave, the answer a pillar's shadow, "On the ninth beat—kneel." stays his line; (2) the chapels ring too in Nine's fight;
(3) phase two is the hushed pillar (shown 9 s ahead); (4) the Astronomer's phase two is the permanent squeeze (ash over
the middle terrace from half health until he falls); (5) Choir floor 4, Observatory floor 5, the Final Swarm after them,
the finale raised with its new height (x1.96 re-read at floor 6); (6) the prompts as written and the Astronomer's
half-health line "Then let it be dark."; (7) the bell strikes Nine too (5 % a toll in the open). The owner also took
the lead's other recommendations (the 12-10 handoff's section 5 table) and asked for no further questions tonight.

## 9. B0 as built (2026-12-09)

Step B0 of section 5 on `lead-integrate-44` (`5bf897a7`): the six-stage climb in the **simulation only**, behind a
research lever, the Warden stand-in's shares fitted at both new gates, and the climb read on docs/56's exploration seeds
(fit on 1-200, read on 1-2000; no confirmation block spent - the next fresh block, 32001, is not this step's). No scene,
prefab, asset or setting changed; the default batch is byte-identical (9.8).

### 9.1 What and where

| File | What |
|---|---|
| `Tests/Support/DescentSimulation.NewFloorsPlaced.cs` (new) | the lever, the chain (`NewFloorsPlacedOf`), the stand-in's shares, the finale's two ways, the research controls |
| `Tests/Support/DescentSimulation.NewFloors.cs` | M2's rule now plays a floor's own `FoundryFloor.Rule` on any floor: `BeginNewFloor` reads `RuleOf(floor)` (the floor's rule, or on floor 1 M2's lever as before), resets the rule's clock, the bell, the ash and the pilot's memory for each new floor, draws the habit dice on stream `floor - 1` (floor 1's 0, M2's); `NewFloorOn` asks the floor in play |
| `Tests/Support/DescentSimulation.Foundry.cs` | two hooks: the run's constructor passes its chain through `NewFloorsPlacedOf` after M2's `NewFloorOf` (the same object without the lever), and `Descend` calls `BeginNewFloor` after the new floor's map and result (it returns at once on the court) |
| `Scripts/Combat/ClimbScaling.cs` | `Raised(authored, floors)`: an authored multiplier carried up the climb, `authored x Growth^floors`, one never-inlined body (the finale's x1.96 if the lead re-reads it at floor 6: the scene's `Floor_FinalSwarm` would author or compute the same float) |
| `Tools/CombatChecks/NewFloorsPlacedResearch.cs` (new, explicit) | the probe (9.3-9.7) |
| `Tests/EditMode/NewFloorsPlacedTests.cs` (new), `ClimbScalingTests.cs` | the tests (9.9) |

**The lever.** `FoundryLevers.NewFloorsPlaced` (off). On, the run's chain - floors 1-3 as the run gives them - is copied
down to floor 3 and continued: **floor 4 the Choir of Gears, floor 5 the Ashen Observatory, the finale floor 6**
(`PlacedChoirFloor`, `PlacedObservatoryFloor`, `PlacedFinaleFloor`). `FoundryLevers.Floors` still says how far a run goes
(6 reaches the finale). M2's floor-1 lever and the placement refuse to mix, as does a chain without floor 3 above the
finale (`NotSupportedException`).

**Floors 4 and 5** are the Gardens' pattern - floor 3's six rooms (three halls, the Forge, Thorn Post's Cinder Bloom elite
room, the gate), its horde (Pollen Wraith, Grunt, Runner), no modifier, none of V0.1's surges or extra elites - on the new
floor's map and sites (docs/66 M0: E, D1-D4, F, G) with its rule at the fitted numbers (the bell 2.0 s / 16 s / 12 u/s /
7 %; the ash O1's), the pilots' habits (`NewFloorHabits`), the horde's leash, the gate held for the floor's clock to read
**3:00** (`FloorThreeGateSeconds`, the Gardens'; the ash's last minute counts back from it), at **their own tiers**
(`ClimbScaling` by the floor's number: health x2.744 / x3.8416, damage x2.524 / x3.534, the gate boss's growth x1.3225 /
x1.5209). At both gates **the Forge Warden stands in** (Myrr's wave with the Warden in her place, her two Cinder Mites
kept) at the share below, with the rule's own blow and hammer (`GateBlowScale` / `GateWeaponScale` 0, as the Gardens'
stand-in `GloamWarden` plays). The hero walks onto each new map at its entry; the finale puts it back on the court.

**The finale** is `Floor_FinalSwarm` as the climb's floor 6. Kept (the default with the lever): its authored multipliers,
which are **1 / 0.92 - not floor 4's tier but floor 1's** (the asset is not climb-scaled; section 5 read "floor 4's
scaling" for it). `FoundryLevers.NewFloorsFinaleRaised`: two floors up, `ClimbScaling.Raised(x, 2)` - 1.96 / 1.8032,
which is exactly floor 3's climb tier.

**Research only:** `NewFloorsChoirShare` / `NewFloorsObservatoryShare` (the fit's shares; 0 for the constants), and two
controls - `NewFloorsOnCourt` (floors 4 and 5 the same Gardens' pattern on the court, no rule: the tiers read apart from
the maps) and `NewFloorsSwapped` (the Observatory at 4, the Choir at 5, each floor keeping its share).

### 9.2 The stand-in's shares (the fit, seeds 1-200)

Careful pilot, typical (human) hands, the Vanguard / Ilya, the climb to floor 5, the Warden's fight from walk-out to fall
(P50 of the fights it fell in; the share of them inside 45-65 s), and the runs that cleared each floor (of 200):

| Shares (floor 4 / 5) | Floor 4 fight, V / I (pooled) | Floor 5 fight, V / I (pooled) | Cleared 4, V / I | Cleared 5, V / I | Deaths in floor 5's gate fight, V / I |
|---|---|---|---|---|---|
| 3.0 / 2.0 | 46.2 / 47.5 (46.4) | 45.8 / 49.5 (48.0) | 177 / 196 | 74 / 112 | 35 / 49 |
| 3.4 / 2.3 | 49.5 / 53.6 (51.2) | 49.7 / 57.1 (53.6) | 174 / 197 | 63 / 106 | 42 / 56 |
| **3.6 / 2.4** | **51.9 / 55.9 (53.2)** | **53.8 / 58.9 (55.9)** | **172 / 196** | **59 / 99** | **47 / 59** |
| 3.8 / 2.6 | 54.1 / 58.5 (56.3) | 56.5 / 60.9 (59.4) | 173 / 197 | 61 / 99 | 43 / 60 |
| 4.2 / 2.9 | 59.0 / 64.0 (61.8) | 60.3 / 67.2 (65.0) | 173 / 195 | 54 / 92 | 51 / 64 |

About +13 s of the careful fight a unit of share at floor 4, +19 s at floor 5. **Fitted: `PlacedChoirWardenShare` 3.6,
`PlacedObservatoryWardenShare` 2.4** - the band's middle for both heroes on both floors (the Gardens' Myrr fight reads 47
s on the same seeds). For scale: 3.6 x 3.629 x 300 = 3,919 health at floor 4's gate, 2.4 x 5.843 x 300 = 4,207 at floor
5's, against the Gardens' stand-in 5.102 x 2.254 x 300 = 3,450 (3.17 and 1.97 would hold that health). Docs/71's starting
shares for the bosses (Nine 3.1, the Astronomer 2.0 in today's frame) sit under these by 0.4-0.5: section 7's "expect the
fit to move both shares by a quarter" was about right. The floor-5 fight is read on the careful runs that **reach** the
gate and survive it - half of them do not (9.3) - so its P50 leans on the stronger runs; every share costs floor-5 gate
deaths (35-51 Vanguard of 200 from 2.0 to 2.9), which is the tier's harm (9.4), not the fight's length.

### 9.3 The read (seeds 1-2000, the shipped roster)

`NewFloorsPlacedResearch.TheSixStageClimb`, the Vanguard and Ilya on today's release roster (`FoundryBatch.Shipped()`),
the careful, standing, first-card and clumsy pilots with typical (human) hands, 2,000 seeds each - 48,000 climbs in 109
minutes at `FOUNDRY_PARALLEL=6` - `shipped` (today's four stages) beside `kept` and `raised` (the six stages, the finale
as authored or raised):

    FOUNDRY_SEEDS=2000 FOUNDRY_PARALLEL=6 PLACED_HEROES=shipped PLACED_VARIANTS=shipped,kept,raised \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorsPlacedResearch.TheSixStageClimb"

Floors 1-3 play seed for seed as shipped (0 of 32,000 placed runs differ in outcome, length, level or health), so every
difference below is floors 4-6's.

**Arrival levels** (docs/53's method: the level a run carries down the checkpoint, the floor above's at its end, for the
runs that cleared it; P50 (P25-P75, range)):

| Arriving on | Careful, both heroes | Vanguard / Ilya (careful) | Standing | First-card | Clumsy |
|---|---|---|---|---|---|
| Floor 2 | 30 (30-31, 28-33; 3,913 runs) | 30 / 30 | 30 | 30 | 30 |
| Floor 3 | 44 (43-45, 42-48; 3,867) | 44 / 44 | 43 | 44 | 44 |
| **Floor 4 (the Choir)** | **53** (52-54, 51-58; 3,850) | 53 / 53 | 53 | 53 | 53 |
| **Floor 5 (the Observatory)** | **60** (60-61, 58-66; 3,698) | 60 / 61 | 60 | 60 | 60 |
| **Floor 6 (the finale)** | **67** (66-68, 64-73; 1,541) | 66 / 67 | 66 | 67 | 67 |

Section 5's extrapolation (~55 and ~65) was two and five levels high: the level curve flattens (+14, +9, +7, +7 a floor).
For the map choice (docs/53: the careful P50, the upper of the cohorts' medians) a start on floor 4 would carry **53**
and one on floor 5 **60** - read today, with `progression.txt`'s cap as shipped.

**The climb's completion by cohort** (the runs, of 2,000 a hero; every stage cleared), against today's four stages:

| Cohort | Today: floors 1-3 + finale (V / I / both) | Six stages (V / I / both) | Floor 4 cleared of those reaching it | Floor 5 cleared of those reaching it |
|---|---|---|---|---|
| careful | 94 / 99 / **96 %** | 29 / 48 / **39 %** | 96 % (3,698 of 3,850) | **42 %** (1,541 of 3,698) |
| standing | 85 / 96 / **91 %** | 13 / 23 / **18 %** | 90 % (3,273 of 3,621) | **22 %** (726 of 3,273) |
| first-card | 74 / 96 / **85 %** | 13 / 27 / **20 %** | 93 % (3,165 of 3,394) | **26 %** (816 of 3,165) |
| clumsy | 37 / 66 / **51 %** | 9 / 30 / **20 %** | 92 % (1,889 of 2,054) | **42 %** (790 of 1,889) |

(Today's per-hero columns are the `shipped` cell's: the Vanguard careful 1,873, Ilya 1,977 of 2,000, and so on.)
**Floor 4 is a floor like the others** (90-96 % of those who reach it clear it; the Gardens clear 97-100 %). **Floor 5 is
a wall**: it ends 58 % of the careful pilots' climbs that reach it and 74-78 % of the standing and first-card pilots'. The
clumsy pilot clears it as often as the careful one (42 %) because the clumsy runs that get that far are the lucky ones.

**Where floor 5 kills** (the careful pilot, both heroes, 2,157 deaths): the horde 1,523, the stand-in (its hammer and
slam) 406, the ash 170, the halls 58, the elite room 0 - and **1,077 of them (50 %) in the gate fight**, the horde still
on the hero while the Warden walks. The hero meets floor 5's gate at **0.44** of its health (careful P50; 0.96 at floor
3's, 0.84 at floor 4's; the Vanguard 0.39). Floor 4's 152 careful deaths: horde 93, stand-in 53, halls 6.

**The climb's length** (the sum of its floors' active seconds, the climbs completed, P10 / P50 / P90): careful 21:13 /
**22:00** / 22:56 (today's four stages 14:08), standing 21:31, first-card 21:38, clumsy 21:56 (P50s). By floor (P50 of
the runs that cleared it): 4:28, 4:31, 4:00, **4:08, 4:05**, 1:07 - the new floors as long as the Gardens (their 3:00 hold
sets it). For a human at docs/HANDOFF 8's 7-9 minutes a floor: **about 37-47 minutes** from floor 1, **16-20 minutes**
from floor 4 (section 5's 40-50 and 15-20).

**The stand-in's fights** at the fitted shares (walk-out to fall, P50; Vanguard / Ilya):

| Cohort | Floor 3's Myrr (shipped) | Floor 4's stand-in (3.6) | Floor 5's stand-in (2.4) |
|---|---|---|---|
| careful | 46.7 / 47.6 | **52.4 / 56.5** (52 % of the fights in 45-65 s) | **51.5 / 57.7** (52 %) |
| standing | 43.1 / 43.7 | 49.0 / 50.6 | 45.1 / 49.3 |
| first-card | 41.8 / 44.6 | 48.0 / 53.5 | 45.6 / 52.3 |
| clumsy | 43.7 / 43.8 | 50.7 / 52.8 | 53.7 / 57.3 |

Every careful P50 inside 45-65 s for both heroes on both floors, every cohort's P50 at 45-58 s: the fit holds out of
sample. (Floor 5's are the fights the hero lived through; 9.2.)

### 9.4 Why floor 5: the tier, then the map (controls, seeds 1-200)

The same climb with floors 4 and 5 on **the court** (the Gardens' pattern, no rule, the same tiers and shares) and with
the two new floors **swapped** (read at the first fit's 3.4 / 2.3, before 3.6 / 2.4; `PLACED_VARIANTS=kept,court,swapped`):

| Floors 4 / 5 | Careful: cleared 4 / cleared 5 (of reaching) | Standing | First-card | Clumsy | Careful health at gates 4 / 5 |
|---|---|---|---|---|---|
| Choir / Observatory (B0) | 97 / **46 %** | 92 / 26 % | 97 / 29 % | 92 / 47 % | 0.84 / 0.47 |
| court / court | 97 / **63 %** | 96 / 50 % | 98 / 48 % | 94 / 52 % | 0.87 / 0.63 |
| Observatory / Choir | 93 / **58 %** | 87 / 33 % | 91 / 40 % | 93 / 51 % | 0.80 / 0.56 |

**Floor 5's tier is most of the wall**: on the court itself, at x3.8416 health and x3.534 damage with the hero at level
60-61, a third of the careful runs and half of the standing ones end there (floor 4's tier costs 3 %). The level curve
(+7 a floor) no longer keeps up with `ClimbScaling`'s x1.4 a floor: the horde, not the stand-in, does the killing. **The
Observatory adds about 17 points** of floor-5 deaths to the careful pilot (24 to the standing one) over the court; the
Choir at floor 5 adds 5 (17 standing). At floor 4 the Observatory costs 4 points over the court, the Choir none. So the
order section 5 chose (the Observatory, the harder map, on top) stacks the hardest map on the hardest tier.

### 9.5 The finale both ways

Paired by seed - the same climb to floor 5, then the Final Swarm kept (1 / 0.92) or raised (x1.96: 1.96 / 1.8032):

| Cohort | Reached the finale (of 4,000) | Walked out: kept / raised | Change (90 % CI) | Entry level | Entry health | Swarm clock at the end |
|---|---|---|---|---|---|---|
| careful | 1,541 | 1,541 / 1,541 | 0.0 (0.0 to 0.0) | 67 | 0.29 | 66 s |
| standing | 726 | 726 / 726 | 0.0 | 66 | 0.22 | 66 s |
| first-card | 816 | 816 / 814 | -0.1 points of all runs (-0.1 to 0.0); -0.2 of those reaching it | 67 | 0.27 | 66 s |
| clumsy | 790 | 790 / 790 | 0.0 | 67 | 0.34 | 66 s |

**Neither way is a test at the top of six stages.** The pilot that reaches it (level 66-67, against today's 53) fights
the swarm's first minute (`PilotSwarmStay` 60 s) and walks out - 100 % kept, 99.8-100 % raised, even arriving with a
quarter of its health. Today's finale is the same walk-out (100 % of 2,054-3,850 arrivals a cohort). Raised costs two
runs in 3,873.

**Recommendation: raise it (x1.96, `ClimbScaling.Raised(x, 2)` on `Floor_FinalSwarm`'s authored 1 / 0.92, i.e. floor 3's
climb tier)** when M3 places the floors: it is free on completion (within 0.2 points for every cohort), it keeps the
climb's last room from being a floor-1-tier crowd met by a level-67 hero, and docs/44 1.6's "the finale moves to the new
top" then holds in its numbers as well as its place. Its own retune (docs/36's ladder, the 60 s stay) is section 7's
"not designed here" and stays so; the climb's difficulty lives at floor 5, not in the finale.

### 9.6 The six-hero roster (seeds 1-200)

All six heroes on the roster (docs/69 6: `RiftbladeOnRoster`, the three new heroes on it, so docs/70's three shared
weapons join the pool by default), the same four cohorts, typical hands, seeds 1-200 a hero, the same three variants
(`PLACED_HEROES=six`, 22 minutes). Climbs completed of 200, today's four stages / the six stages (finale kept), and the
careful pilot's reads:

| Hero | careful | standing | first-card | clumsy | Careful arrives on 4 / 5 / 6 | Careful stand-in s, floor 4 / 5 | Careful floor 5 cleared of reaching |
|---|---|---|---|---|---|---|---|
| Vanguard | 198 / 151 | 182 / 85 | 167 / 109 | 70 / 49 | 53 / 61 / 68 | 52.3 / 60.1 | 151 of 193 |
| Ilya | 200 / 171 | 189 / 100 | 198 / 140 | 125 / 89 | 54 / 61 / 68 | 51.8 / 59.1 | 171 of 200 |
| Nix | 183 / 139 | 168 / 83 | 122 / 92 | 55 / 39 | 53 / 61 / 68 | 52.3 / 60.6 | 139 of 181 |
| the Bastion | 200 / 197 | 199 / 189 | 200 / 177 | 185 / 173 | 53 / 60 / 67 | 42.2 / 44.5 | 197 of 200 |
| the Voltwright | 199 / 184 | 192 / 143 | 195 / 158 | 126 / 107 | 53 / 61 / 67 | 46.0 / 51.8 | 184 of 199 |
| the Beaconkeeper | 189 / 149 | 121 / 66 | 96 / 81 | 40 / 31 | 52 / 60 / 66 | 42.9 / 47.6 | 149 of 189 |

**On the six-hero roster floor 5 is a hard floor, not a wall**: the careful pilot clears it 77-99 % of the times it
reaches it (the release roster: 42 %), and the Vanguard's careful climb completes 151 of 200 (the release roster's 29 %
on 1-2000). The heroes arrive at the same levels; what differs is what they carry - each its own signature and docs/70's
shared weapons in the pool (`SharedWeaponsJoin.WithTheNewHeroes`) - so **the wall of 9.3 is the release roster's power at
floor 5's tier**, and it moves with the pool. The stand-in's careful fights stay in the band for the court's three
heroes (51.8-60.6 s; floor 5 near its top) and fall under it for the Bastion (42 / 45 s) and the Beaconkeeper at floor 4 (43 s;
docs/70 15's spread: one share a boss, the heroes' spread their own). The finale kept against raised: the same 2,902
climbs completed both ways (every hero, every cohort: no paired change). Floors 1-3 against `shipped`: 0 of 9,600 runs
differ.

### 9.7 What B0 says for the next steps

1. **Floor 5 at `ClimbScaling`'s x1.4 is not a floor 5 the release roster can climb.** With the Vanguard and Ilya on
   today's pool the careful pilot finishes the six stages in 39 % of runs (today's four: 96 %); floor 5 alone ends 58 %
   of the careful climbs that reach it and three in four of the standing and first-card ones - before any boss of its
   own. docs/56's harm bar would refuse it outright. On the six-hero roster (docs/70's pool) the same floor ends 1-23 %
   of the careful climbs (9.6): **the wall is the hero's power at that tier, and the pool sets it**. The bosses' fits
   (N1, A1) read against this stand-in; at floor 5 the stand-in's fight is half the floor's deaths and the horde does
   most of it, so a boss's share fitted there on the release roster would be fitted against the horde. **Recommended
   before A1 (and M3): B0b, a tier lever for the new floors** (floor 5 at floor 4's tier, or the growth above floor 3 at
   about x1.2, or the horde's clock capped on floors 4-5), read on both rosters the same way (1-200 / 1-2000); the lead
   picks one with the roster the floors will ship beside, then the shares here are refitted (a quarter of a unit, by
   9.2's slopes). The alternative - accept floor 5 as the climb's wall - is the owner's call (section 8's question 5)
   and should be asked with these numbers.
2. **Floor 4 is ready as a baseline**: the Choir at floor 4's tier plays like the Gardens (96 % careful clear, its gate
   in the band at 3.6), so N1 can fit Nine against this stand-in now.
3. **The order** (section 5: the Choir at 4, the Observatory at 5) stays right for the bell's teaching, but the
   Observatory is the harder map (9.4) on the harder tier; if the tier lever is not taken, swapping them is worth 12
   careful points at floor 5 on 1-200.
4. **The finale raised** (9.5), as M3's asset change, with the lead's yes.
5. **Arrival levels for the map choice**: floor 4 53, floor 5 60 (9.3), to be re-read after B0b.

**Doubts.** The floor-5 fights are survivors' fights (half the careful runs that reach the gate die in it), so their
P50 leans on the stronger runs; the pilots play a floor in about 4 minutes against the owner's 7-9, and a slower human
gives the horde more time at floor 5's tier (docs/67's clock), so the wall is likelier higher than lower; the stand-in
plays the rule's own blow and hammer (scale 1, as the Gardens' stand-in did), not floor 1's cost-neutral 0.85; the
Choir's room chest still stands on the dais (docs/66 8.1) as the simulation plays it; Myrr's floor-3 fight reads 47 s
here (docs/64 confirmed about 60 s before the weapon roster's C4/C5 frame), so "the band" for the stand-in is the same
frame the shipped gates read in today, not docs/64's; the controls were read at the first fit's shares (3.4 / 2.3), on
1-200 only.

### 9.8 The gate: nothing changes without the lever

Docs/65 2.5's gate as M2's 8.8: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4, and P0a's
Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary built at
`lead-integrate-44` (`5bf897a7`) and one built at this step's code (`f58dfc04`), each from its own folder with its own
`FOUNDRY_OUT` (the scratch folder, outside the repository):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md`, `foundry-gate.md` | byte-identical |
| 4 floors: the same five, `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |
| `outworks-p0a.csv` (111,946 bytes) and `outworks-p0a.md` | byte-identical |

**15 of 17 files byte-identical, the other two differing only in time.** Beside it the probe's own check: floors 1-3 of
every placed run against the shipped run on the same seed (outcome, length, level, health) - 0 of 4,800 runs differ on
seeds 1-200 (the controls included), 0 of 32,000 on 1-2000 (9.3).

### 9.9 Tests and checks

- `NewFloorsPlacedTests` (5, CombatChecks and EditMode): without the lever the chain is the shipped object (floors 1-3
  and the finale as floor 4, no layout, no rule), and the finale's and the fit's levers alone change nothing a run plays;
  with it six stages numbered 1-6 - floors 1-3 the court's (floor 3 keeps Myrr, the shipped chain untouched), floors 4
  and 5 on the Choir's and the Observatory's layouts with their rules, the Gardens' kinds, horde and 3:00 hold, the
  Warden in Myrr's place with her escort, the Bloom's elite room, the fitted shares and the rule's own blow and hammer,
  their tiers `ClimbScaling`'s; the finale floor 6 on the court, as authored or raised x1.96; the fit's shares replace
  the constants; M2's floor-1 lever and a two-floor chain are refused; on six careful Ilya seeds floors 1-3 play exactly
  as shipped, the floors come in order, floor 4 tolls (no ash, no pit), floor 5 drains (no bell: the Choir's rule ended
  with its floor), the stand-in falls at both gates on the runs that go on, and the finale opens back on the court with
  no rule (asserted on whichever seeds reach each floor; at least one must reach floor 5 and one the finale); the same
  clumsy six-stage run twice is the same run.
- `ClimbScalingTests`: `Raised` (x1 at 0 floors, floor 3's tier at 2 from 1 and 0.92, refuses a negative count).
- M2's `NewFloorsSimulationTests` (8) pass unchanged: floor 1's rule, dice and habits read as before.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,583 passed**, none failed (1,577 at `5bf897a7`; 6
  new). `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library
  -p:NuGetAudit=false`: 0 errors, 0 warnings. Two new `.meta` files, fresh random GUIDs; the duplicate check prints
  nothing.
- Parity: the only arithmetic the scene may later need is the finale's re-read, `ClimbScaling.Raised` (one never-inlined
  body, no int rounding); the placement itself is data (floor assets' knobs) and the rules are M2's bodies.

Unity's gates are the lead's (no Unity in the worktree). EditMode, the new class and those over what changed:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.NewFloorsPlacedTests;Cryptforge.Tests.NewFloorsSimulationTests;Cryptforge.Tests.ClimbScalingTests;Cryptforge.Tests.FoundrySimulationTests;Cryptforge.Tests.FloorSitesTests"

No PlayMode test reads anything this step changed (no scene script; `ClimbScaling` only gained a method).

## 10. B0b, the new floors' tiers (2026-12-09)

Section 9.7's first step on `lead-integrate-46` (`7c36f5c9`): a tier lever for floors 4 and 5, read on both rosters, then
the stand-in's shares refitted at the chosen tier. **Simulation only, research levers, off by default**; the default batch
is byte-identical (10.7). Probes on docs/56's exploration seeds 1-200, the two candidates on 1-2000; no confirmation block
spent. Data outside the repository: `E:/agent-b0b/reads/` (`p1`-`p7`; `an.py` reads a cell's floors cleared of reaching).

### 10.1 The levers

| Where | What |
|---|---|
| `Scripts/Combat/ClimbScaling.cs` | `HealthAbove(floor, fromFloor, growth)` / `DamageAbove(...)`: the climb's tier with `Growth` (x1.4) up to `fromFloor` and `growth` a floor above it, one never-inlined body each (the repeated multiplication of `Health`, so at `growth` = 1.4 it is `Health` / `Damage` to the bit; growth 1 above floor 4 is floor 4's tier). The scene's `EncounterController` would read the same body if M3 takes it. |
| `FoundryFloor.TierGrowth`, `TierFromFloor`, `HordeClockCap`; `ClimbHealth` / `ClimbDamage` | the floor's tier as every spawn reads it (`ClimbScaling.Health(n)` / `Damage(n)` replaced at every spawn site of the foundry, the open map, the Outworks and Myrr's roots; with `TierGrowth` 0 they are the old calls) and the horde's clock cap (`HordeClockCap`, read before `LaterHordeClockCap` in `CapsHordeClock`) |
| `FoundryLevers.NewFloorsTierGrowth`, `NewFloorsTierFrom` (0: floor 3), `NewFloorsHordeClockCap` | research: B0's floors 4 and 5 only (floors 1-3 and the finale untouched); nothing without `NewFloorsPlaced` |
| `FoundryLevers.NewFloorsTiered` + `PlacedTierGrowth` 1.05, `PlacedTierFrom` 3, `TieredChoirWardenShare` 4.6, `TieredObservatoryWardenShare` 3.6 | the recommendation (10.4) as one lever; the research levers still override their part |
| `NewFloorsPlacedResearch` | new words in `PLACED_SHARES` (`growth=G`, `from=F`, `clock=S`), the `tiered` variant, `PLACED_GATES` (docs/70's g3h for the six-hero roster: `NewHeroesResearch.GateShares`, the runs climbing `GloamChain`, which the placement continues from floor 3), and a summary table (each floor cleared of reaching, completion, gate health, the stand-in's fights, floor 5's deaths) |

The gate boss's own growth (`ClimbScaling.Boss`: x1.3225 / x1.5209 at floors 4 / 5) is left at the floor's number: the
stand-in's share carries it. Tiers at the tested growths (health; damage x0.92):

| Growth above floor 3 | Floor 4 | Floor 5 |
|---|---|---|
| x1.4 (ClimbScaling, B0) | 2.744 | 3.8416 |
| x1.3 | 2.548 | 3.312 |
| x1.2 | 2.352 | 2.8224 |
| x1.1 | 2.156 | 2.3716 |
| **x1.05** | **2.058** | **2.1609** |
| x1.0 | 1.96 | 1.96 (floor 3's) |
| x1.0 above floor 4 | 2.744 | 2.744 (floor 4's) |

### 10.2 The probe (release roster, seeds 1-200, B0's shares 3.6 / 2.4)

The Vanguard and Ilya, four cohorts, typical (human) hands, 1,600 climbs a variant (`p1-release`). Floors cleared of the
runs that reached them (floor 3 is the same in every row: 99.5 / 99.5 / 98.3 / 97.2 %), the careful pilot's climb
completed, health as the gate boss walks out (careful P50) and the stand-in's careful fights:

| Floors 4-5 | Floor 4: careful / standing / first-card / clumsy | Floor 5: careful / standing / first-card / clumsy | Careful climb | Careful health at gates 4 / 5 | Careful stand-in s, 4 / 5 |
|---|---|---|---|---|---|
| x1.4 (B0, `kept`) | 96 / 91 / 97 / 92 | **43 / 25 / 27 / 46** | 40 % | 0.84 / 0.47 | 53.2 / 55.9 |
| x1.3 | 98 / 95 / 98 / 94 | 69 / 52 / 51 / 69 | 65 % | 0.88 / 0.58 | 50.3 / 53.2 |
| x1.2 | 99 / 97 / 100 / 96 | 88 / 75 / 75 / 89 | 83 % | 0.91 / 0.71 | 48.1 / 47.1 |
| x1.1 | 100 / 99 / 99 / 97 | 96 / 91 / 94 / 97 | 92 % | 0.93 / 0.84 | 45.9 / 41.9 |
| x1.0 | 99 / 99 / 100 / 97 | 99 / 99 / 99 / 99 | 95 % | 0.96 / 0.92 | 42.6 / 35.3 |
| floor 5 at floor 4's tier | 96 / 91 / 97 / 92 | 86 / 74 / 74 / 89 | 80 % | 0.84 / 0.73 | 53.2 / 45.8 |
| x1.4, the horde's clock capped at 120 s | 98 / 93 / 98 / 93 | 53 / 31 / 36 / 52 | 50 % | 0.86 / 0.48 | 53.0 / 58.1 |
| x1.4, capped at 180 s | 97 / 91 / 97 / 92 | 48 / 26 / 27 / 47 | 44 % | 0.84 / 0.47 | 53.1 / 56.1 |

- **The tier is the lever; the horde's clock is not.** Capping the horde's growth at 2:00 on floors 4-5 buys 10 careful
  points at floor 5 (at 3:00, 5): the hero meets floor 5's gate at 0.48 of its health either way. The horde does most of
  floor 5's killing (9.3) because of its tier (x3.8416 health, x3.534 damage against a level-60 hero), not its clock.
- **Floor 5 at floor 4's tier** (x2.744) is not enough: 86 % careful, 74 % standing and first-card. The level curve
  (+9, +7 a floor) cannot carry x1.4 even once more above floor 4 for the release roster.
- The growth that puts floor 5 near floor 3 for the careful pilot is **x1.0-x1.1**; at those tiers the stand-in's fights
  fall under the band (42-46 s and 35-42 s at B0's shares), so the shares go up (10.3).

### 10.3 The shares refitted (seeds 1-200)

The same reads at x1.2, x1.1, x1.05 and x1.0 with the stand-in's shares raised into the band (`p2-release`,
`p5-release`):

| Growth, shares 4 / 5 | Floor 4 cleared: c / s / f / cl | Floor 5 cleared: c / s / f / cl | Climb completed: c / s / f / cl | Careful stand-in s, 4 ; 5 (in band) |
|---|---|---|---|---|
| x1.2, 4.2 / 3.0 | 99 / 97 / 99 / 96 | 83 / 69 / 71 / 84 | 79 / 61 / 61 / 42 % | 53.9 (52 %) ; 58.2 (44 %) |
| x1.1, 4.4 / 3.4 | 99 / 98 / 100 / 96 | 96 / 87 / 90 / 96 | 92 / 78 / 78 / 48 % | 52.3 (51 %) ; 57.1 (48 %) |
| x1.1, 4.4 / 3.0 | 99 / 98 / 100 / 96 | 95 / 89 / 92 / 97 | 91 / 79 / 80 / 49 % | 52.3 (51 %) ; 50.2 (47 %) |
| x1.1, 4.8 / 3.8 | 99 / 98 / 100 / 96 | 94 / 83 / 87 / 93 | 90 / 75 / 75 / 47 % | 55.9 (51 %) ; 64.2 (38 %) |
| x1.1, 5.2 / 4.2 | 99 / 97 / 99 / 96 | 93 / 83 / 86 / 92 | 88 / 73 / 75 / 46 % | 60.6 (44 %) ; 68.8 (33 %) |
| **x1.05, 4.6 / 3.6** | 99 / 99 / 100 / 97 | **97 / 93 / 95 / 97** | 93 / 83 / 83 / 49 % | **52.6 (51 %) ; 56.1 (47 %)** |
| x1.05, 4.6 / 3.9 | 99 / 99 / 100 / 97 | 97 / 92 / 94 / 97 | 93 / 83 / 82 / 49 % | 52.6 (51 %) ; 59.7 (41 %) |
| x1.0, 4.8 / 4.0 | 99 / 99 / 100 / 97 | 99 / 96 / 98 / 99 | 94 / 87 / 85 / 50 % | 51.9 (50 %) ; 56.1 (47 %) |
| x1.0, 4.8 / 4.4 | 99 / 99 / 100 / 97 | 98 / 95 / 98 / 98 | 94 / 86 / 85 / 50 % | 51.9 (50 %) ; 60.6 (43 %) |
| x1.0, 5.4 / 5.0 | 99 / 99 / 100 / 97 | 98 / 93 / 97 / 97 | 93 / 84 / 84 / 49 % | 57.6 (52 %) ; 68.2 (32 %) |

About +9-12 s of the careful fight a unit of share at floor 4 and +11-18 s at floor 5 at these tiers (9.2's 13 and 19
at x1.4: less health a unit). Each unit at floor 5 costs 1-5 points of floor-5 clears (the longer gate fight is the horde's
time). **x1.1 at 4.4 / 3.4** was read on 1-2000 first and gave floor 5 **93.8 %** careful against floor 3's 99.6 % (the
seeds 1-200 had read 96 %: they flatter floor 5 by about 2 points), standing 86.0 %, first-card 88.3 %, clumsy 93.8 %;
the careful climb 90 % (`p4-release-2000`). Six points under floor 3 for the careful pilot is not "about as often", so
the step down to **x1.05 at 4.6 / 3.6** was read on 1-2000 as the candidate.

### 10.4 The candidate on 1-2000 (release roster): x1.05, the stand-in at 4.6 / 3.6

`FoundryLevers.NewFloorsTiered` (`PLACED_VARIANTS=tiered`, 16,000 climbs, 33 minutes, `p6-release-2000`), beside B0's
`kept` on the same seeds (9.3). Floors cleared of the runs that reached them (Vanguard / Ilya runs in brackets for
floor 5):

| Cohort | Floor 3 | Floor 4: B0 -> B0b | Floor 5: B0 -> B0b | Floor 5, Vanguard / Ilya | Six stages completed: today's four / B0 / B0b |
|---|---|---|---|---|---|
| careful | 99.6 % | 96 -> **99.7 %** | 42 -> **96.8 %** | 95.4 / 98.2 % (1,779 of 1,865; 1,939 of 1,974) | 96 / 39 / **93 %** |
| standing | 98.9 % | 90 -> 98.4 % | 22 -> **92.7 %** | 91.0 / 94.3 % | 91 / 18 / **83 %** |
| first-card | 97.5 % | 93 -> 99.4 % | 26 -> **93.9 %** | 92.6 / 94.9 % | 85 / 20 / **79 %** |
| clumsy | 97.0 % | 92 -> 98.4 % | 42 -> **96.3 %** | 94.6 / 97.3 % | 51 / 20 / **49 %** |

- **Floor 4 now clears as floor 3 does** for every cohort (98.4-99.7 % against 97.0-99.6 %), **floor 5 within 3 points
  of floor 3 for the careful pilot** (96.8 against 99.6 %) and within 1 for the clumsy one; the standing and first-card
  pilots lose 4-6 points more there than on floor 3 - floor 5 stays the climb's hardest floor, as its place asks.
- **The climb** completes 93 % careful (today's four stages 96 %), 83 % standing (91), 79 % first-card (85), 49 % clumsy
  (51): the two new floors cost 2-8 points of a whole climb instead of B0's 31-73.

**Arrival levels** (docs/53's method, careful P50 (P25-P75)): floor 2 30, floor 3 44, **floor 4 53 (52-54), floor 5 60
(60-62), the finale 67 (66-69)** - B0's to a level (the tier does not move the level; floors 4-5 pay what they paid).
Standing, first-card and clumsy: 53 / 60 / 67 alike. The map choice's start levels stay 53 and 60 (9.7's step 5).

**Health as the gate boss walks out** (careful P50, floors 3 / 4 / 5): 0.96 / **0.94** / **0.87** (B0 0.96 / 0.84 /
0.44); the Vanguard 0.95 / 0.92 / 0.83; standing 0.95 / 0.93 / 0.86, first-card 0.94 / 0.91 / 0.85, clumsy 0.87 / 0.86 /
0.87.

**Deaths by place** (floor 5; rule / horde / hall / elite / boss; in the gate's fight), B0 beside:

| Cohort | Floor 5, B0b | Of them in the gate's fight | Floor 5, B0 (9.3, careful) | Floor 4 deaths, B0b |
|---|---|---|---|---|
| careful | 20 / 59 / 8 / 0 / 34 (121) | 104 | 170 / 1,523 / 58 / 0 / 406 (2,157; gate 1,077) | 11 |
| standing | 2 / 61 / 25 / 0 / 171 (259) | 217 | - | 58 |
| first-card | 32 / 102 / 4 / 0 / 68 (206) | 162 | - | 21 |
| clumsy | 12 / 38 / 7 / 0 / 17 (74) | 59 | - | 33 |

Floor 5's deaths fall 18-fold for the careful pilot; what is left is mostly the gate fight (86 %), the horde and the
stand-in's blows in it. For the standing pilot the stand-in's own hammer and slam are two thirds (171 of 259): the
standing hero struck at the boss's feet (docs/70 14's same pattern), which the floors' own bosses will answer, not the
tier.

**The stand-in's fights** (careful P50, walk-out to fall; share in 45-65 s): floor 4 **52.4 s** (51 %; Vanguard 50.3,
Ilya 54.0), floor 5 **56.2 s** (47 %; 53.8 / 58.1); standing 48.6 / 51.8, first-card 49.6 / 53.4, clumsy 50.0 / 56.3 -
every cohort's P50 in the band on both floors. Floor 3's Myrr reads 47.3 s on the same seeds.

**The climb's length** (completed climbs, careful): 21:18 / **22:20** / 23:46 (P10 / P50 / P90; B0 22:00); by floor
4:28, 4:31, 4:00, 4:07, 4:05, 1:07 - the new floors as long as the Gardens (their 3:00 hold); standing 21:54, first-card
22:04, clumsy 22:09. For a human at 7-9 minutes a floor, still about 37-47 minutes from floor 1 and 16-20 from floor 4.

### 10.5 The six-hero roster (seeds 1-200, g3h's shares)

All six on the roster (`PLACED_HEROES=six`) with docs/70 section 7's g3h on the shipped gates (`PLACED_GATES="f1=15:
blow=0.4:weapon=0.4;f2=13.5:blow=0.36:weapon=0.36;f3=7.2:blow=0.46:weapon=0.46"`: the harness combines them; floors 1-3
then climb `GloamChain`), the four cohorts, typical hands (`p3-six`, `p7-six`). The stand-in at floors 4-5 plays the
rule's own blow and hammer as in B0 (not g3h's x0.4). Floors cleared of reaching, the heroes pooled:

| Floors 4-5 | Floor 3: c / s / f / cl | Floor 4 | Floor 5 | Climb completed: c / s / f / cl | Careful stand-in s, 4 ; 5 |
|---|---|---|---|---|---|
| x1.4, B0's 3.6 / 2.4 | 100 / 99.9 / 98.7 / 98.5 | 98.7 / 96.5 / 98.5 / 97.6 | **86 / 65 / 77 / 83** | 84 / 58 / 63 / 40 % | 46.6 ; 53.5 |
| x1.2, 4.2 / 3.0 | the same | 99.7 / 98.1 / 99.8 / 99.3 | 95 / 89 / 93 / 96 | 93 / 80 / 77 / 47 % | 47.1 ; 50.3 |
| x1.1, 4.4 / 3.4 | the same | 99.9 / 99.2 / 99.9 / 99.8 | 98 / 95 / 98 / 99 | 96 / 86 / 81 / 49 % | 46.3 ; 49.0 |
| **x1.05, 4.6 / 3.6** (`tiered`) | the same | 99.9 / 99.1 / 100 / 100 | **98.6 / 96.3 / 98.3 / 99.3** | 97 / 88 / 82 / 49 % | 46.2 ; 47.9 |
| x1.0, 4.8 / 4.4 | the same | 99.9 / 99.6 / 100 / 100 | 99.3 / 97.1 / 99.1 / 99.5 | 98 / 89 / 82 / 49 % | 46.2 ; 52.2 |

Per hero at `tiered`, careful floor 5 cleared of reaching: Vanguard 194 of 199, Ilya 200 / 200, Nix 183 / 191, the
Bastion 200 / 200, the Voltwright 199 / 199, the Beaconkeeper 186 / 189; standing: Nix 169 / 179 and the Beaconkeeper
116 / 125 the lowest. Careful stand-in fights (floor 4 / 5): Vanguard 50.4 / 52.8, Ilya 49.7 / 52.2, Nix 51.5 / 53.3, the
Bastion 41.7 / 39.8, the Voltwright 44.4 / 44.8, the Beaconkeeper 41.4 / 42.8 s; arrivals 61 / 68 (floor 5 / finale,
careful P50) against the release roster's 60 / 67.

- **On the six-hero roster x1.05 makes floors 4 and 5 about as hard as floor 3** (98-99 % careful, 96 % standing at floor
  5): not trivial - floor 5 is still where the six heroes' careful climbs end most often (16 deaths of 1,200 runs; floor
  1 15, floor 2 6, floor 4 1) - but not a step up either. **x1.2** keeps floor 5 a step up on the six-hero
  roster (95 / 89 / 93 / 96 %) and is a wall again for the release roster's standing and first-card pilots (69-71 %).
- The stand-in's fights for the Bastion, the Voltwright and the Beaconkeeper sit under the band (40-45 s), as the shipped
  gates did before g3h raised them by half (docs/70 7): one share a boss, the three new heroes' boss damage their own.
- No hero, no cohort, completes less of the climb at x1.05 than at B0's x1.4 on these seeds.

### 10.6 Recommendation

1. **Take B0b's tier: floors 4 and 5 grow x1.05 a floor above floor 3** (`ClimbScaling.HealthAbove` / `DamageAbove`:
   health x2.058 / x2.1609, damage x1.893 / x1.988), **the stand-in at 4.6 / 3.6** (`FoundryLevers.NewFloorsTiered`) as
   the baseline the bosses' fits (N1, A1) read against. It turns floor 5 from a wall (42 % careful) into the climb's
   hardest ordinary floor (96.8 % careful against floor 3's 99.6 %, 93-94 % standing and first-card), floor 4 into floor
   3's equal, and puts both stand-in fights in the band; the climb completes 93 % careful (today's four stages 96 %).
2. **If the floors ship beside the six-hero roster** (with g3h), x1.2 with the stand-in at 4.2 / 3.0 is the alternative:
   floor 5 at 95 % careful and 89 % standing there - but 83 / 69 / 71 / 84 % on the release roster. The lead picks with
   the roster the floors ship beside (section 9.7's step 1); the lever takes either (`NewFloorsTierGrowth` 1.2,
   `NewFloorsChoirShare` 4.2, `NewFloorsObservatoryShare` 3.0).
3. **Not the horde's clock**: capping it is worth 5-10 careful points at floor 5 and leaves the wall.
4. **For M3's scene step**: the floor assets would carry the growth (or the tier number) and `EncounterController` read
   `ClimbScaling.HealthAbove` / `DamageAbove` where it reads `Health` / `Damage` today - one body, already in
   `Assets/_Project/Scripts`; no int rounding is involved. Not built here.
5. **The order** (9.7's step 3): at x1.05 floor 5's careful clear is within 3 points of floor 3's, so the swap is not
   needed for the tier's sake; the Observatory stays on top.
6. **Before a confirmation block**: this changes nothing shipped (the floors are not in the game); the whole-climb read
   docs/71 section 5 asks for (3,200 seeds from 32001) comes after the bosses, at the chosen tier.

**Doubts.** The pilots play a floor in about 4 minutes against the owner's 7-9: a slower human gives floor 5's horde more
time, so the real floor 5 is likelier a little harder than read (10.2's clock cap says the clock is worth up to 10 points
at x1.4, less at x1.05). Seeds 1-200 flattered floor 5 by about 2 points against 1-2000 (x1.1: 96 against 94 %), so the
six-hero rows (1-200 only) may be a point or two kind. The stand-in is a stand-in: Nine and the Astronomer add their own
verbs (the bell, the beam, the squeeze), and section 9.4 found the Observatory's map alone worth 17 careful points at x1.4
- at x1.05 its share of the floor's deaths is the rule's 20 of 121. The gate boss's `ClimbScaling.Boss` growth was left
at the floor's number (the shares carry it). The six-hero read keeps the stand-in's blow at scale 1 while the shipped
gates play g3h's x0.36-0.46, so the six-hero floors 4-5 are read a little hard against floors 1-3. Arrival levels are
unchanged (53 / 60 / 67) since the tier does not change what a floor pays; the level cap (`progression.txt`) is as
shipped.

### 10.7 The gate, tests and checks

**The gate** (9.8's): docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe, a binary built at
`lead-integrate-46` (`7c36f5c9`) and one at this step's code (`8064c5ea`), each with its own `FOUNDRY_OUT` under
`E:/agent-b0b/gate/`: **15 of 17 files byte-identical**, the two `foundry-batch.md` differing only in the date line and
the `Wall s` column (2 lines each).

**Tests** (CombatChecks and EditMode):

- `ClimbScalingTests.TheTiersAboveAFloorGrowByTheirOwnFactor`: at x1.4 `HealthAbove` / `DamageAbove` are `Health` /
  `Damage` to the bit for floors 1-7 from any floor 1-5; floors up to the one named keep their tiers; x1.2 above floor 3
  gives 2.352 / 2.8224; growth 1 above floor 4 is floor 4's tier; a growth of 0 and a floor 0 are refused.
- `NewFloorsPlacedTests.TheTierLeversShapeOnlyFloorsFourAndFive`: off by default, nothing without the placement (the
  same object); with it only floors 4 and 5 carry the growth and the clock cap, floors 1-3 and the finale ClimbScaling's
  own tiers; growth 1 above floor 4 puts floor 5 at floor 4's tier.
- `NewFloorsPlacedTests.TheTieredLeverPlaysB0bsRecommendation`: the recommendation's growth, floor and shares on floors
  4-5 only, nothing without the placement; a research share or growth still overrides its part.
- `NewFloorsPlacedTests.TheTierLeversChangeNothingBelowTheFloorTheyStartAbove`: on six careful Ilya seeds floor 5 at
  floor 4's tier leaves floors 1-4 exactly B0's, and plays floor 5 otherwise on some seed that reaches it (asserted over
  the seeds, at least one must reach floor 5); the clock cap leaves floors 1-3 B0's.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,596 passed**, none failed (1,592 at `7c36f5c9`; 4
  new). `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library
  -p:NuGetAudit=false`: 0 errors, 0 warnings. No new file (no `.meta`); the duplicate GUID check prints nothing.

Unity's gate is the lead's. EditMode, the classes over what changed:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.ClimbScalingTests;Cryptforge.Tests.NewFloorsPlacedTests;Cryptforge.Tests.NewFloorsSimulationTests;Cryptforge.Tests.FoundrySimulationTests"

The reads, for the record (from the repository, a Release build; `PLACED_GATES` for the six-hero rows):

    FOUNDRY_SEEDS=2000 FOUNDRY_PARALLEL=6 PLACED_HEROES=shipped PLACED_VARIANTS=tiered \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorsPlacedResearch.TheSixStageClimb"
    FOUNDRY_SEEDS=200 FOUNDRY_PARALLEL=6 PLACED_HEROES=shipped PLACED_VARIANTS=kept \
      PLACED_SHARES="g12:growth=1.2;g11:growth=1.1;f4g10:growth=1,from=4;c120:clock=120" dotnet test ... (as above)

## 11. N1 as built (2026-12-09)

Step N1 of section 2.8 on `lead-integrate-47` (`bcae75cc`): Choirmaster Nine's rule and his fight in the **simulation
only**, behind a research lever, his share fitted against the Warden stand-in at the same gate, the rows of section 2.6 read
on docs/56's exploration seeds (fit on 1-200, read on 1-2000; no confirmation block spent). No scene, prefab, asset or
setting changed; the default batch is byte-identical (11.8). The owner has not answered section 8: the **recommended**
options are built (the ninth beat is the bell's wave with the pillars' shadows as shelter, "kneel" his bark only; no
shelter out of the hall in his fight; the hushed pillar in phase two; the bell strikes him too) and the alternatives that
were cheap are levers (11.2). Data outside the repository: `E:/agent-n1/reads/`.

### 11.1 What and where

| File | What |
|---|---|
| `Scripts/Combat/ChoirmasterRule.cs` (new) | `ChoirmasterRule` (the numbers; `TollReach`, `HushedPillar`, `DownbeatDamage`, `TollDamage` - one never-inlined body each), `ChoirmasterLevers` (every number, `Check`), `NineCount` (the count: `Advance(dt, phaseTwo)` returning `Marked` / `Landed` / `Breath` / `Toll`; `HoldsBatonFor`, `Hush`, `ToToll`, `BreathProgress`, `BeatsLit`) |
| `Scripts/Combat/BellRule.cs` | additive: `BellRule.ShelteringPillar(hall, x, y, skip)` (never inlined, doubles); `BellHall.ShadowBesides`, `StripDistanceSquared` (the strip's distance without trigonometry); `BellClock.Conduct(on)`, `Conducted`, `Ring()`, `ReadConducted(ref lastToll, x, y, hushed, outsideShelters)`. Without a conductor `Step`, `IsWarning`, `WarningProgress` and `Strikes` compute what they did |
| `Tests/Support/DescentSimulation.Nine.cs` (new) | `ChoirmasterNine` (300, the Grafting Hook's 5.5 / 1.8 s as his baton, reach 1.7, walk 0.8), `FoundryLevers.NewFloorBoss` (`None` the stand-in, default; `Own`), `NineLevers`, `NineHealthShare`, `NineBlowScale`, `NineWeaponScale`; `NineAtGate` (B0's placed Choir), `NineAtFloorOne` (M2's floor 1); his fight, his waves, the hush, the pilots' habits and the readings (`FoundryResult.Nine*`) |
| `Tests/Support/DescentSimulation.Foundry.cs`, `.Vaults.cs`, `.HeroSkills.cs`, `.NewFloors.cs`, `.NewFloorsPlaced.cs` | hooks: `StepWarden` tunes and steps his count instead of the slam clock; `GateBossHeld` reads his baton; `EnemyAttack` counts its landings; the killing blow names his downbeat; every reader of the Warden's mark (the pilots' escape, the dash, the guard, the Rush, the footwork) reads `GateMarked` / `GateTelegraphProgress` / `GateTelegraph` / `GateHoldsWeaponFor` (the slam clock's own values without Nine); `StepBell` hands his waves to `NineReads` and picks the hush as they end; `NewFloorShelterGoal` asks `NineShelterGoal` while he conducts |
| `Tests/Support/ChoirOfGearsValidator.cs` | `ValidateNine(bell, nine)`: the rows R4-breath and R4-hush (`NineValidation`); C1's `Validate` untouched |
| `Tools/CombatChecks/NewFloorBossesResearch.cs` (new, explicit) | the probe: `TheGateBosses` (variants `stand-in`, `nine`, `nine:share=...` words), `TheChoirsRowsForNine` (the validator's rows), `OneFightTraced` (a trace of one fight) |
| `Tests/EditMode/ChoirmasterRuleTests.cs`, `NineSimulationTests.cs` (new) | the tests (11.9) |

### 11.2 The rule as built, and what the numbers moved

Section 2.3-2.4's Nine, with two of its own fallbacks taken because its own rules asked for them:

| Number | Section 2.4 | Built | Why |
|---|---|---|---|
| Beat | 1.25 s ; 1.0 s | 1.25 s ; 1.0 s | - |
| Downbeat | r 2.0, 1.1 s, 10 %, beats 2 and 4 | the same | a downbeat that could not land before the breath is not marked (phase two crossed late in a count): no two of his attacks overlap, by construction (`NineCount`) |
| Breath | 2.5 s ; **2.0 s** | 2.5 s ; **2.5 s** | section 2.6's own rule: R4-hush found **30** hall cells a pillar with no other shadow in the 2.0 s race (over its 20), 7 in the 2.5 s race (11.3); and the frame-perfect careful pilot met **0.093** unavoidable tolls a fight at 2.0 s against **0.000** at 2.5 s (seeds 1-200, share 4.0). The 2.0 s breath stays a lever (`breath2=2`) |
| Toll on the hero | 14 % | 14 % | - |
| Toll on Nine | **0.05** | **0.03** | section 2.6's rule ("if over 3.5 the 0.05 comes down"): about 4.2 of his 5 tolls strike him (he walks to the sheltered hero and stands in the open lane), 20 % of his health at 0.05; 0.03 takes 11-13 %, the "~12 %" of section 2.4 |
| Toll on enemies | 0.40 | 0.40 | - |
| Hush | 1 a toll, phase two | the same; chosen as each of his waves ends, the pillar whose strip is nearest the hero (`HushedPillar`: the strip's exact distance, ties to the lower index) | 2 a toll is refused (`Check`), not built |
| Feet | 1.5 | 1.5 | - |
| No shelter out of the hall | - | `TollReach`: Outside is Struck once the front reaches the octagon's corner (the wave's last frame), a point past the corner too | lever `chapels=1` (`OutsideShelters`, section 8's question 2's alternative) |
| Body | 300, walk 0.8, the Grafting Hook's 5.5 / 1.8 s | the same (`ChoirmasterNine`) | - |
| Share | 3.1 at x1.4 (today's frame) | **3.5** at B0b's floor 4 (x2.058 health, x1.3225 boss: 300 x 3.5 x 2.722 = 2,858 against the stand-in's 4.6 = 3,756); **9** on M2's floor 1 (floor 1's tier, its 0.85 blow and weapon) | 11.4 |

**Not built** (section 8's alternatives that are not cheap): "kneel" as a stillness check (question 1), the miscount (question 3); and Nine immune to his own bell is the lever `onnine=0` (question 7).

**The pilots** (section 2.6's habits, `NineHushOf`): careful and standing answer every breath from a reaction after it (`PilotRealism.GlowReaction`), walk to the nearest un-hushed shadow node they reach before the front (M2's race; no node out of the hall), and hold still until it passes; between tolls they **walk out of the hushed pillar's shadow** a reaction after the hush is shown (section 2.3's "read 9 s ahead"; without it the frame-perfect careful pilot on floor 1 stood deep in the hushed strip by the wall and met 0.35 unavoidable tolls a fight, R4-hush's cells; with it none). The first-card pilot answers 3 breaths in 4 and reads the hush only on arriving in its shadow (then runs on: 1.3 hollow shadows a fight); the clumsy pilot half the breaths, 0.5 s late, never reading the hush; the auto-farmer never. His downbeat is the Warden's mark for every reader of one (the escape at `MyrrRule.EscapeReach(2.0)`, the dash, the skills' footwork).

### 11.3 The validator's rows (`ChoirOfGearsValidator.ValidateNine`)

R4's walks (OpenMapNav's octile field, the hero at 3.5 u/s) to the nearest **strip** only, raced against the breath and the front's run to the strips' nearest node (`FrontReach`), 1,358 hall cells:

| Row | At 2.5 s / 2.5 s (built) | At 2.5 s / 2.0 s (section 2.3) |
|---|---|---|
| R4-breath: cells past the phase-one race / the phase-two race | **0 / 0** (pass) | 0 / 4 (C1's four on the dais's rim) |
| R4-hush: with each pillar hushed, the cells with no other shadow in the phase-two race | **7 for every pillar** (pass, at most 20; worst walk 14.9-15.1) | **30 for every pillar** (fails: the fallback) |

The seven are deep in the hushed strip by the wall - the walk out of the hush between tolls (11.2) keeps the pilots out of them.

### 11.4 The fit (seeds 1-200, careful, human hands, the release roster, B0b's floor 4)

The stand-in at 4.6: 52.6 s (Vanguard 50.4, Ilya 53.9; 51 % in 45-65 s). Nine's careful fight (walk-out to fall, P50; Vanguard / Ilya / pooled, share in band), and the pilot's unavoidable-in-practice tolls (no un-hushed shadow in its race, a fight):

| Variant | Fight s | In band | No shadow in reach |
|---|---|---|---|
| section 2.4 (breath 2.0, toll on him 0.05), share 3.6 / 4.0 / 4.4 / 4.8 / 5.2 | 53.0 / 54.5 / 59.1 / 62.7 / 65.1 pooled | 53 / 54 / 53 / 51 / 42 % | 0.09-0.16 |
| breath 2.5, 0.05, share 4.0 | 54.5 / 57.8 / 55.7 | 51 % | 0.000 |
| breath 2.0, 0.03, share 4.0 | 58.5 / 61.3 / 59.8 | 46 % | 0.138 |
| breath 2.5, 0.03, share 3.4 / 3.8 / 4.2 | 53.7 / 58.3 / 63.1 pooled | 49 / 45 / 43 % | 0.003-0.008 |
| **breath 2.5, 0.03, share 3.5 (built)** | 55.4 pooled (all cohorts read, 1-200) | 48 % | 0.005 |

About +12 s a unit of share at this tier (the stand-in's 9-12 s, section 10.3). **Fitted: `NineGateShare` 3.5** - the band's middle, a little over the stand-in's 52.6 s as section 2.6 asks nothing more of it. Floor 1's greybox (M2's placement, the stand-in Warden at floor 1's shipped 10 / 0.85 / 0.85: 44.8 s careful), Nine at 7 / 8 / 9 / 10: 46.9 / 53.1 / 55.6 / 59.3 s pooled; **`NineFloorOneShare` 9**.

### 11.5 The rows (seeds 1-2000, the release roster, B0b's tiered climb, Nine at floor 4)

`NewFloorBossesResearch.TheGateBosses`, the six-stage climb (`NewFloorsTiered`, `BOSSES_FLOORS=6`), four cohorts, typical (human) hands, 32,000 climbs in 56 minutes at `FOUNDRY_PARALLEL=8`; every variant paired by seed with the stand-in (floors 1-3 identical by construction; the change is the whole climb's):

| Row (section 2.6) | Target | Read | |
|---|---|---|---|
| Careful fight P50, human hands | 45-65 s each hero | **Vanguard 53.5 s (51 % in band), Ilya 53.7 s (52 %)**; pooled 53.5 (P10-P90 36-75). The stand-in 50.3 / 54.0 | pass |
| Climb completion vs the stand-in, careful | >= -1.0, bound >= -1.5 | **+0.7** (+0.4 to +1.0): 93.6 against 93.0 % | pass |
| ... first-card | the same | **-0.0** (-0.5 to +0.4): 79.2 / 79.2 % | pass |
| ... clumsy | the same | **0.0** (-0.2 to +0.2): 48.7 / 48.7 % | pass |
| Standing vs the stand-in | no easing past +1.0 | **+3.4** (+2.9 to +3.9): 86.0 against 82.6 % | **eases** (below) |
| Unavoidable tolls (frame-perfect careful) | <= 0.05 a fight | **0.000** (none in 3,995 fights); typical hands 1 in 3,847 | pass |
| Careful shelters | >= 90 % of tolls | **99.9 %** (0.00 struck a fight) | pass |
| First-card struck | >= 1 a fight | **0.98** a fight (0.82 open / 0.12 hushed / 0.04 out of the hall); 77 % sheltered | at the line |
| Clumsy dies to his moves more than careful | - | deaths in his fight by his moves (toll / downbeat / baton): clumsy **5 of 2,029** fights met, careful **1 of 3,847**; the stand-in's (hammer and slam) 5 / 2 | yes, weakly |
| Tolls striking Nine | 2-3, else the 0.05 comes down | **3.9** a fight careful (11.4 % of his health at 0.03), 3.5 standing, 3.5 first-card, 2.6 clumsy | over 3.5: the share came down (11.2) |
| Floor 4's length vs the court's floor 4 | reported | floor 4 P50 4:06 with Nine, 4:07 with the stand-in (careful); the clumsy 3:49 against 4:01 | - |

The whole cell (each hero alike; P50 fight s; per fight met: his tolls, the hero struck, the downbeats landed of marked, tolls on him (share of his health), his baton's landings (at his feet)):

| Cohort | Fight s (stand-in) | Cleared floor 4 (stand-in) | Climb (stand-in) | Change (90 % CI) | Tolls | Struck | Downbeats | On him | Baton (feet) |
|---|---|---|---|---|---|---|---|---|---|
| careful | 53.5 (52.4) | 99.9 (99.7) % | 93.6 (93.0) % | +0.7 (+0.4 to +1.0) | 4.87 | 0.00 | 0.21 of 10.7 | 3.9 (11.4 %) | 1.2 (0.4) |
| standing | 53.1 (48.6) | 99.5 (98.4) % | 86.0 (82.6) % | +3.4 (+2.9 to +3.9) | 4.69 | 0.00 | 0.26 of 10.3 | 3.5 (10.2 %) | 2.3 (0.7) |
| first-card | 49.3 (49.6) | 99.5 (99.4) % | 79.2 (79.2) % | -0.0 (-0.5 to +0.4) | 4.32 | 0.98 | 0.20 of 9.8 | 3.5 (10.1 %) | 0.9 (0.2) |
| clumsy | 41.0 (50.0) | 98.4 (98.4) % | 48.7 (48.7) % | 0.0 (-0.2 to +0.2) | 3.47 | 1.99 | 0.16 of 8.1 | 2.6 (7.6 %) | 1.1 (0.2) |

- **Nine is a fair fight and a mild one.** His downbeats land 2 % of the time (the Warden's circle a little smaller, the careful escape sized for it), his toll is answered 99.9 % by the careful and standing pilots, so the careful pilot loses 0.0 % of its health to his tolls a fight; his harm is the baton (1.2 landings) and the horde round him. Floor 4's careful clear goes 99.7 -> 99.9 %.
- **The standing pilot is eased by +3.4 points** (section 2.6 asks for no easing past +1.0). About a point of it is floor 4 itself (98.4 -> 99.5 %: the stand-in's hammer and slam kill the standing pilot 33 times in 3,608 fights, Nine's moves 2) and the rest floor 5 (92.7 -> 95.4 %), reached with more health (the hero leaves Nine's fight with what the Warden's 20 % slam took from it). The levers that harden him for the standing pilot are his downbeat (10 % at r 2.0; the Warden's 20 % at 2.2) and his baton at his feet; neither was moved here (section 2.4's starting values, the careful band fitted) - the lead's call, with question 1's.
- **The clumsy pilot's fight is short** (41 s): it does not walk to the shadows, so it keeps hitting; it is struck 2 times a fight (28 % of its health at 14 %) and pays nothing in clears (98.4 % both).
- **The first-card pilot is struck about once a fight** (0.98: section 2.6's ">= 1" at its line), most of it in the open (the breaths it lets pass) and 0.12 in a hollow shadow; its unreachable 0.06 a fight is the hollow found too late, as designed.

**The six-hero roster** (seeds 1-200, the release roster's gate shares on floors 1-3, not g3h; `BOSSES_HEROES=six`): careful fights Vanguard 49.2, Ilya 47.2, Nix 53.4, the Bastion 39.9, the Voltwright 39.6, the Beaconkeeper 37.3 s (the stand-in 49.6 / 49.3 / 50.6 / 42.2 / 44.1 / 42.0): the court's three heroes in the band, the three new ones under it by 5-8 s, as with every shipped gate before g3h (docs/70 15: one share a boss); completion changes 0.0 to +0.5 for every hero and cohort but Nix's clumsy (-0.5, -1.5 to 0.0); the careful pilot's unreachable shadows at most 0.01 a fight (the Bastion).

### 11.6 Tolls and shadows

| Reading (a fight met, seeds 1-2000) | careful | standing | first-card | clumsy |
|---|---|---|---|---|
| His tolls | 4.87 | 4.69 | 4.32 | 3.47 |
| Breaths answered / let pass | 4.64 / 0 | 4.42 / 0 | 4.01 / 1.13 | 1.29 / 1.90 |
| Struck: open / hushed / out of the hall | 0.00 / 0.00 / 0.00 | 0.00 / 0.00 / 0.00 | 0.82 / 0.12 / 0.04 | 1.11 / 0.60 / 0.28 |
| No un-hushed shadow in reach (typical hands) | 0.000 | 0.000 | 0.063 (hollow found late) | 0.008 |
| Hushes / walked out of early | 2.98 / 2.57 | 2.86 / 2.78 | 2.56 / - | 1.87 / - |
| Hollow shadows found on arrival | - | - | 1.30 | - |
| Health his tolls took (share of the hero's maximum) | 0.0 % | 0.0 % | 5.0 % | 7.6 % |
| Frame-perfect careful: unavoidable | **0.000** (seeds 1-2000; none in 3,995 fights) | | | |

At section 2.3's 2.0 s phase-two breath and 0.05 the frame-perfect careful pilot met 0.093 unavoidable tolls a fight (seeds 1-200): the row would fail; the fallback is what passes it. The hush works as a read: it usually falls on the pillar the hero just sheltered behind (nearest by construction), and the careful pilot walks out of 86 % of the hushes before the breath (the standing one 97 %).

### 11.7 Floor 1, the greybox's placement (seeds 1-2000)

M2's floor 1 on the Choir (`BOSSES_PLACEMENT=f1`: floor 1's tier and rooms, the stand-in Warden at floor 1's 10 / 0.85 / 0.85), Nine at 9 with floor 1's 0.85 blow and weapon, and a variant at blow 0.6:

| Cohort | Stand-in fight s, cleared | Nine fight s (V / I), cleared, change (90 % CI) | Nine at blow 0.6: cleared, change |
|---|---|---|---|
| careful | 44.9, 98.0 % | 53.8 (55.8 / 52.2), 99.4 %, **+1.4** (+1.1 to +1.7) | 99.5 %, +1.5 |
| standing | 41.2, 89.9 % | 53.5, 98.0 %, **+8.1** (+7.4 to +8.8) | 98.3 %, +8.4 |
| first-card | 43.8, 84.1 % | 50.0, 84.1 %, **0.0** (-0.7 to +0.7) | 87.4 %, +3.4 |
| clumsy | 47.0, 70.9 % | 44.9, 65.5 %, **-5.4** (-6.3 to -4.5) | 72.6 %, +1.8 |

Frame-perfect careful: 0.000 unavoidable tolls a fight. **On floor 1 Nine at floor 1's blow fails the clumsy row** (-5.4: the clumsy hero meets him at 0.49 of its health, and his tolls take 17.5 % of its maximum a fight; 626 of its 976 deaths in his fight are tolls); at blow 0.6 every row but the standing one passes (+1.8 clumsy, +3.4 first-card). Floor 1 is the greybox's test placement, not the climb's: N2's `choir` should play him there at blow 0.6 (`NineBlowScale`, or floor 1's levers) if the owner is to meet him on floor 1, or the greybox should place him at floor 4's tier.

### 11.8 What N2 (the scene) will need

1. **`NineService`** (or a branch of `WardenSlamService`, Myrr's way) stepping `NineCount.Advance(Time.deltaTime, enraged)` at the slam's point of the frame, frozen by the reveal: on `Marked` the ring at the hero's spot (`WardenSlamView`, radius `DownbeatRadius`), the feet flag (`MyrrRule.AtHerFeet` with `FeetReach`); on `Landed` `MyrrRule.InSnare` and `ChoirmasterRule.DownbeatDamage` through the hero's `ApplyDamage`; on `Breath` the feet flag again and the dais's swell; on `Toll` `BellClock.Ring()`. The baton's hold: `MyrrRule.HoldsHook(count.HoldsBatonFor(RecoverySeconds), free)` on his `WeaponRuntime`.
2. **`BellService` in conductor mode**: `Conduct(true)` from his reveal to his fall; his waves read with `BellClock.ReadConducted(ref memory, x, y, hushedOfTheWave, false)` for the hero and every enemy - the hero pays `ChoirmasterRule.TollDamage(max, TollShare, blowScale)`, Nine `TollOnNine`, every other enemy `TollOnEnemies`; as each of his waves ends in phase two `count.Hush(ChoirmasterRule.HushedPillar(hall, heroX, heroY))`, the hush for the next toll (capture `count.Hushed` as the wave is rung: the wave reads that one). His last wave runs on after his fall.
3. **`BellView`**: the count's ring of nine ticks round the dais (`NineCount.BeatsLit`), the breath from `BreathProgress`, the hushed pillar's shadow drawn hollow with the brass mute (`NineCount.Hushed`), and no lit chapel doors while he conducts (they shelter nothing).
4. **The prefab and the numbers**: a variant of the Warden's (Myrr's route), 300 health, walk 0.8, the Grafting Hook's 5.5 / 1.8 s; `Floor_ChoirOfGears`' gate share 3.5 and **gate weapon scale 2.5** at B0b's tier (N1b, 11.11; or 9 on floor 1 with blow 0.6, 11.7); his feet `ChoirmasterRule.FeetReach` **1.8** (N1b); `development/new-floor.txt` = `choir` plays Nine, `choir warden` the stand-in.
5. **Parity**: every product goes through the bodies above (`TollReach`, `HushedPillar`, `ShelteringPillar`, `DownbeatDamage`, `TollDamage`, `WardenRule.BlowShare`, `BellRule.Pay`); the strip's distance has no trigonometry (doubles and `Math.Sqrt`); nothing is rounded to an int. `NineCount` drops nothing between frames but the toll's remainder (kept).
6. **Telemetry** `nine_toll` (toll, hero struck / sheltered / hushed / outside, boss struck, health), `boss_move`; the barks (2.7).
7. **PlayMode**: a flow where the hero stands in the open at a toll (struck 14 %), in a shadow (sheltered), in a chapel (struck), in the hushed shadow (struck), and Nine's bar drops 3 % a toll in the open.

### 11.9 The gate, tests and checks

**The gate** (9.8's): docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe, a binary built at
`lead-integrate-47` (`bcae75cc`) and one at this step's code (`682eee4e`), each into its own folder with its own
`FOUNDRY_OUT` under `E:/agent-n1/gate/` (`FOUNDRY_PARALLEL=8`): **15 of 17 files byte-identical**, the two
`foundry-batch.md` differing only in the date line and the `Wall s` column (2 lines each).

**Tests** (CombatChecks and EditMode):

- `ChoirmasterRuleTests` (10): the numbers and the levers' refusals; the count frame by frame in both phases (2.5 / 3.6, 5.0
  / 6.1, the breath at 8.75, the toll at 11.25; phase two 2.0 / 3.1, 4.0 / 5.1, 6.5, 9.0, and 7.0 at a 2.0 s breath); no two
  of his attacks overlapping and the breath whole whatever second phase two begins; the baton's hold; `TollReach` (the open,
  a shadow, the hushed shadow, out of the hall before and at the corner, the chapels lever); `ShelteringPillar` with a skip;
  `HushedPillar` on the Choir's hall (each strip nearest itself, ties to the lowest); the validator's rows pinned (0 / 0, 7
  a pillar; 4 and 30 at a 2.0 s breath); the conductor holding the bell's clock, ringing it, reading each walker once and
  giving the clock back where it stood; a floor's wave running on as he takes the bell.
- `NineSimulationTests` (5): without the lever the stand-in at both gates (the same objects; the lever alone changes
  nothing); with it Nine at the Choir's gate only (his escort, share and scales; the Observatory keeps the stand-in; M2's
  floor 1 too, not the Observatory's); on six careful Ilya seeds floors 1-3 exactly the stand-in's, his count, tolls,
  hushes and shelters on the seeds that reach his gate (asserted over the seeds, at least three); the cohorts' habits (the
  careful pilot lets no breath pass, the auto-farmer answers none); floor 1's run repeats.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,611 passed**, none failed (1,596 at `bcae75cc`; 15
  new). `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library
  -p:NuGetAudit=false`: 0 errors, 0 warnings. Four new `.meta` files, fresh random GUIDs; the duplicate check prints nothing.

Unity's gate is the lead's (no Unity in the worktree). EditMode, the new classes and those over what changed:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.ChoirmasterRuleTests;Cryptforge.Tests.NineSimulationTests;Cryptforge.Tests.BellRuleTests;Cryptforge.Tests.ChoirOfGearsTests;Cryptforge.Tests.NewFloorsPlacedTests;Cryptforge.Tests.NewFloorsSimulationTests;Cryptforge.Tests.MyrrRuleTests"

`BellRule.cs` is a scene file (`BellService`, `BellView` read `BellClock`): its changes are additive and change nothing without
`Conduct`; PlayMode's `NewFloorsFlowTests` read it and should pass unchanged.

The reads, for the record (from the repository, a Release build; `E:/agent-n1/reads/` holds them):

    FOUNDRY_SEEDS=2000 FOUNDRY_PARALLEL=8 BOSSES_FLOORS=6 \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorBossesResearch.TheGateBosses"
    FOUNDRY_REALISM=none BOSSES_COHORTS=careful FOUNDRY_SEEDS=2000 ...                 (the unavoidable tolls)
    BOSSES_PLACEMENT=f1 BOSSES_VARIANTS="stand-in,nine,nine:blow=0.6" FOUNDRY_SEEDS=2000 ...   (floor 1)
    BOSSES_HEROES=six FOUNDRY_SEEDS=200 ...                                            (the six-hero roster)
    BOSSES_COHORTS=careful BOSSES_VARIANTS="stand-in,nine:share=3.4,nine:share=3.8" ...  (a fit)
    --filter "FullyQualifiedName~NewFloorBossesResearch.TheChoirsRowsForNine"            (R4-breath, R4-hush)

### 11.10 Doubts, and the owner's questions the numbers bear on

**Doubts.** The pilots are not humans (section 6's risk 9): the careful pilot's 99.9 % shelter is the pilot's arithmetic
(M2's race, a 0.25 s reaction), a human on a phone will read the breath less well, and the first-card row (0.98 struck a
fight) is the closer guess of a first fight. The fit was made before the "walk out of the hush" habit (11.2) and read after
it (53.5 s on 1-2000 against 55.4 s on 1-200: the habit costs the careful pilot a little damage and the seeds differ); it
sits inside the band either way. The standing pilot's +3.4 is half carried into floor 5 (health), so it would shrink on a
climb that stopped at floor 4. Nine's toll strikes him 3.9 times a fight - over section 2.6's 3.5 - but at 0.03 it takes
the 11-12 % section 2.4 meant; whether the bell strikes him at all is question 7. The six-hero read keeps the release
roster's gate shares on floors 1-3 (not g3h) and the floor-4 tier of B0b; it is 1-200 only. Floor 1's numbers (11.7) are
a greybox placement and fail the clumsy row at floor 1's blow. The breath fallback (2.5 s in both phases) makes his
phase-two count 9.0 s with a 2.5 s breath, so phase two is faster only in its downbeats and its count, not its breath.

**Section 8's questions** the numbers bear on:

1. **The ninth beat as the bell (question 1)**: built so; the careful pilot shelters 99.9 % of the tolls and the clumsy
   one 42 %, which is the read docs/52 asked for (a positional read that separates the cohorts), and it costs no cohort a
   clear (11.5). The standing pilot is the one it eases (+3.4): "kneel" would not change that (the standing pilot stands).
2. **No safe chapels (question 2)**: with the chapels struck the frame-perfect careful pilot still meets no unavoidable
   toll (0 in 3,995 fights); 0.04-0.28 of the first-card and clumsy pilots' strikes a fight are out of the hall. The
   alternative is a lever (`chapels=1`), not read here.
3. **The hush (question 3)**: it reads well in the simulation only with the 2.5 s phase-two breath (at 2.0 s, 0.09
   unavoidable tolls a fight and R4-hush's 30 cells a pillar); a human must also see it 9 s ahead (the careful pilot walks
   out of 86 % of the hushes before the breath). If the owner picks the miscount instead, the breath could go back to 2.0.
7. **The bell strikes Nine (question 7)**: it does, about 4 tolls a fight; at 0.03 it is 11 % of his health (at 0.05, 20 %).
   Immune (`onnine=0`) would lengthen his fight by about a tenth at the same share; the share that keeps it in the band would come down to about 3.1.
5. **The climb (question 5)**: Nine at B0b's floor 4 leaves the climb's completion where the stand-in had it (93.6 % careful,
   79 % first-card, 49 % clumsy), so the climb's difficulty question stays B0b's.

### 11.11 N1b: the standing easing (2026-12-10)

Section 11.5 left one row failing: Nine eased the **standing** cohort by **+3.4** points (+2.9 to +3.9), against section
2.6's "no easing past +1.0". This step found why and moved two of his numbers; the simulation only, on
`lead-integrate-48` (`8dba3f7b`), docs/56's exploration seeds (picked on 1-200, read on 1-2000). Data outside the
repository: `E:/agent-nine-standing/reads/`.

**The cause: his baton almost never swings at the hero who stands.** Paired by seed on 1-2000, the eased standing climbs
are the ones the stand-in's floor 4 sent on weakened: 137 that died on floor 5 or 6 behind the stand-in complete behind
Nine (4 the other way), and 38 that fell at the stand-in's gate fall later. The probe's new reading columns (`taken_boss`,
`taken_marks`, `fight_horde`, `health_after`) put it in the gate boss's weapon - seeds 1-200, a share of the hero's maximum
a fight:

| Cohort | Stand-in: hammer / slam / horde; health as floor 4 ends | Nine (N1): baton / downbeat / horde; health as floor 4 ends |
|---|---|---|
| careful | 5.1 / 1.2 / 3.2 %; 82.0 % | 1.4 / 0.6 / 2.8 %; 87.0 % |
| standing | **15.9** / 1.5 / 2.3 %; **70.1 %** | **2.8** / 0.7 / 2.5 %; **83.8 %** |

The marks are no cause (both pilots leave both bosses' circles; Nine's downbeats land 2 % of the time), nor is the horde.
The standing pilot does not kite: the Warden's hammer, free 57 % of its 6 s beat, strikes it about ten times a fight.
Nine's baton is held from each downbeat's mark to 1.5 s after its blow and from the breath to 1.5 s after the toll - **81 %
of his 11.25 s phase-one count and 94 % of phase two's 9 s** - unless the hero stands at his feet as the mark or the breath
begins. The standing hero never does: the traces (`d=` on `nine_downbeat_mark` and `nine_breath`) show him stopping
**1.6** from it, inside his baton's 1.7 but just outside the Regent's 1.5 feet. Between tolls the standing hero also walks
off to a shadow and Nine follows at 0.8, so he is in its reach far less than the Warden is. His baton struck the standing
pilot 2.3 times a fight.

**The levers tried** (seeds 1-200, the release roster, B0b's floor 4, typical hands; every variant paired by seed with the
stand-in; the change in the climb's completion, points; the baton's take from the standing pilot and its health as floor 4
ends; "-" a cohort not read):

| Variant (the probe's words) | Careful | Standing | First-card | Clumsy | Standing: baton; health after |
|---|---|---|---|---|---|
| N1 as built (feet 1.5, weapon scale 1) | +0.75 | **+3.75** | 0.00 | +0.25 | 2.8 %; 83.8 % |
| the feet rule: `feet=1.7` / `1.8` / `2` | +0.75 / +0.75 / +0.25 | +3.25 / +2.50 / +2.25 | 0.00 / 0.00 / -0.25 | 0.00 / 0.00 / 0.00 | 4.3 / 6.1 / 7.1 % |
| the downbeat ring at the Warden's numbers: `db=0.2:r=2.2` | +0.25 | +3.00 | - | +0.25 | 2.9 % (the ring 1.8 %) |
| the baton's recovery: `recovery=0.5` / `0` | +0.25 / +0.25 | +2.75 / +2.50 | -0.50 / -0.50 | 0.00 / 0.00 | 5.6 / 6.4 % |
| the hold: the breath only `hold=1` / never `hold=0` | +0.50 / +0.25 | +3.25 / +1.75 | - | 0.00 / -0.75 | 4.1 / 10.1 % |
| `feet=2:recovery=0`; `feet=1.7:recovery=0.5` | +0.25; +0.25 | +1.75; +2.25 | -; -0.50 | -0.25; 0.00 | 8.8; 6.5 % |
| his walk 1.0: `feet=2:walk=1`; `feet=2:weapon=1.5:walk=1` | +0.50; 0.00 | +2.25; +0.75 | - | -0.25; -0.50 | careful fights 46.2 / 45.9 s |
| the baton's weight: `weapon=2` (feet 1.5) | +0.50 | +2.75 | - | 0.00 | 5.6 % |
| `feet=2:weapon=1.5` / `1.75` / `2` | 0.00 / 0.00 / 0.00 | +0.75 / +0.25 / +0.25 | - / -1.25 / **-2.00** | -0.25 / -0.25 / -0.25 | 10.7 / 12.4 / 14.2 % |
| `feet=2:recovery=0:weapon=1.5` | 0.00 | 0.00 | - | **-1.00** | 13.2 % |
| `feet=1.7:weapon=2.5` | +0.25 | +1.25 | -0.25 | -0.50 | 10.8 %; 75.9 % |
| `feet=1.8:weapon=2` / `2.25` | +0.25 / +0.25 | +0.50 / +0.25 | 0.00 / -0.25 | -0.25 / -0.50 | 12.2 / 13.7 %; 74.7 / 73.4 % |
| **`feet=1.8:weapon=2.5` (chosen)** | **+0.25** | **-0.50** | **-0.25** | **-0.50** | **15.2 %; 72.0 %** |

- **The downbeat ring is not the lever**: the standing pilot leaves it as the careful one does, so at the Warden's 20 % and
  r 2.2 it lands a little more on everyone and the standing easing stays (+3.0).
- **No hold lever alone reaches it**: even a baton that is never held (`hold=0`) leaves +1.75, because Nine is in reach of
  the sheltering, standing hero far less than the Warden; and it costs the clumsy pilot first (it kites at 1.6, inside his
  reach).
- **His walk** brings him into reach but shortens every fight by 7 s (the careful P50 to 46 s, out of the band's middle).
- **The feet rule at 2.0 catches the first-card pilot**: it kites him at 2.0 (`FootworkRule.ThreatReach`: his 1.7 and the
  gate margin 0.3) and slips inside it at a mark; at 1.8 the first-card pilot keeps its hold (0.99 baton landings a fight
  against 2.03 at 2.0) and the standing one, stopped at 1.6, loses it.
- **The baton then needs weight**: he swings rarely - held through most of his count, out of reach while the hero shelters
  - so each swing weighs more than the hammer's. At 2.5 his baton takes from each cohort about what the stand-in's hammer
  took (seeds 1-200: careful 4.3 / 5.1 %, standing 15.2 / 15.9 %, first-card 4.6 / 6.0 %, clumsy 5.6 / 5.1 %): the parity
  the cause asks for. 2.25 left the standing pilot 3 points of health above the stand-in's and was not read further.

**The choice.** Two numbers, both Nine's: **`ChoirmasterRule.FeetReach` 1.5 -> 1.8** (a tenth past his baton's 1.7: a
hero inside his reach as a downbeat is marked or the breath begins is struck through it - the Regent's rule, sized to his
reach) and **his gate weapon scale 2.5** (`DescentSimulation.NineGateWeaponScale`: the floor's `_foundryGateWeaponScale`
for him at B0b's floor 4; `FoundryLevers.NineWeaponScale` 0 now reads it). His baton stays the Grafting Hook's 5.5 every
1.8 s; scaled, a swing weighs about 2.3 of the Warden's hammer's. The research levers stay at the rule's values
(`ChoirmasterLevers.BatonRecovery` 1.5 and `BatonHold` 2, `FoundryLevers.NineWalk` 0), with the probe's words `recovery=`,
`hold=` and `walk=`.

**The rows on seeds 1-2000** (`NewFloorBossesResearch.TheGateBosses`, `BOSSES_FLOORS=6`, the release roster, four
cohorts, typical hands, every run paired by seed with the stand-in; the stand-in's runs are N1's byte for byte, and Nine's
on 1-200 are the sweep's chosen row's):

| Row (section 2.6) | Target | N1 (11.5) | **N1b** | |
|---|---|---|---|---|
| Careful fight P50, human hands | 45-65 s each hero; half of the Vanguard's and Ilya's inside | 53.5 / 53.7 s | **Vanguard 53.5 s (50.8 % in band), Ilya 53.7 s (52.2 %)**; pooled 53.5 (P10-P90 36-75) | pass |
| Completion vs the stand-in, careful | >= -1.0, bound >= -1.5 | +0.7 (+0.4 to +1.0) | **+0.38 (+0.07 to +0.68)**: 93.3 against 93.0 % | pass |
| ... first-card | the same | -0.0 (-0.5 to +0.4) | **-0.70 (-1.15 to -0.25)**: 78.5 / 79.2 % | pass |
| ... clumsy | the same | 0.0 (-0.2 to +0.2) | **-0.53 (-0.80 to -0.25)**: 48.1 / 48.7 % | pass |
| Standing vs the stand-in | no easing past +1.0 | +3.4 (+2.9 to +3.9) | **+0.23 (-0.17 to +0.62)**: 82.8 against 82.6 % | **pass** |
| Unavoidable tolls (frame-perfect careful) | <= 0.05 a fight | 0.000 | **0.000** (none in 3,995 fights; the frame-perfect careful climb 99.9 % both) | pass |
| Careful shelters | >= 90 % of tolls | 99.9 % | **99.9 %** | pass |
| First-card struck | >= 1 a fight | 0.98 | **0.98** (0.82 open / 0.12 hushed / 0.04 out of the hall) | at the line, as before |
| Clumsy dies to his moves more than careful | - | 5 of 2,029 / 1 of 3,847 | **17 of 2,029** (6 toll, 1 downbeat, 10 baton) / **1 of 3,847** (baton) | yes |
| Tolls striking Nine | 2-3 | 3.9 careful | 3.9 careful (11.4 % of his health), 3.5 standing, 3.5 first-card, 2.6 clumsy | as before |
| Floor 4's length vs the stand-in (P50) | reported | 4:06 / 4:07 careful | careful 4:06 / 4:07; standing 4:04 / 3:59; clumsy 3:49 / 4:01 | - |

R4-breath and R4-hush are the validator's and do not read the baton: **0 / 0** cells past the races, **7** a hushed pillar
(`TheChoirsRowsForNine`, as 11.3).

The whole cell, seeds 1-2000 (P50 fight s; floor 4 cleared; the climb; the change; per fight met: the baton's take of the
hero's maximum, its landings, the hero's health as floor 4 ends; the stand-in's in brackets):

| Cohort | Fight s | Cleared floor 4 | Climb | Change (90 % CI) | Baton (hammer) | Baton landings | Health after floor 4 |
|---|---|---|---|---|---|---|---|
| careful | 53.5 (52.4) | 99.8 (99.7) % | 93.3 (93.0) % | +0.38 (+0.07 to +0.68) | 4.8 (5.2) % | 1.5 | 83.0 (80.9) % |
| standing | 53.0 (48.6) | 98.5 (98.4) % | 82.8 (82.6) % | +0.23 (-0.17 to +0.62) | 15.3 (16.0) % | 5.0 | 71.7 (69.5) % |
| first-card | 49.3 (49.6) | 99.4 (99.4) % | 78.5 (79.2) % | -0.70 (-1.15 to -0.25) | 4.6 (6.0) % | 1.0 | 75.3 (75.7) % |
| clumsy | 40.9 (50.0) | 97.7 (98.4) % | 48.1 (48.7) % | -0.53 (-0.80 to -0.25) | 5.4 (4.9) % | 1.8 | 66.9 (71.0) % |

- **The standing pilot now meets the stand-in's gate**: its floor 4 clears 98.5 % (98.4), floor 5 92.9 % (92.7), and it
  dies in his fight 43 times in 3,608 (24 to the baton) against the stand-in's 45 (33 to the hammer and the slam).
- **The clumsy pilot pays a little for it**: it kites at 1.6 (it does not kite each enemy at its own reach), inside his
  feet, so the baton finds it at a mark too; its floor 4 clears 97.7 % against 98.4 % and its climb -0.5, inside docs/56's
  bar.
- **The first-card pilot's -0.7** is mostly floor 5 (93.0 % against 93.9 %), its health out of his fight about the
  stand-in's; inside the bar. Per hero the Vanguard's first-card change is -0.9 (-1.6 to -0.3) - reported; the bar reads
  the pooled cohort.
- The probe's "Baton (feet)" column now equals the landings: it counts a landing within `ChoirmasterRule.FeetReach`,
  which at 1.8 covers his whole reach.

**Not re-read**: floor 1's greybox placement (11.7) - the feet move there too, its weapon scale stays floor 1's levers;
the six-hero roster (11.5); g3h's frame, where his weapon scale would be read again with the floor's.

**The gate** (`E:/agent-nine-standing/gate/`: section 11.9's command on 2 and 4 floors and P0a's Outworks probe; "before"
a binary built at `lead-integrate-48` `8dba3f7b` in a temporary worktree, "after" at this step's code): **15 of 17 files
byte-identical**, the two `foundry-batch.md` differing only in the date line and the `Wall s` column (2 lines each). Nine
stays behind `FoundryLevers.NewFloorBoss`, off by default.

**Tests.** `ChoirmasterRuleTests`: the feet's 1.8 (past his reach); a new `HisBatonRecoveryIsALever` (the recovery and
the hold levers, their refusals, the count's hold with each). `NineSimulationTests`: his floor's weapon scale 2.5.
CombatChecks: **1,612 passed**, none failed (1,611 at the start; 1 new). `UnityCompileCheck`: 0 errors, 0 warnings. Unity's filter for the lead:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.ChoirmasterRuleTests;Cryptforge.Tests.NineSimulationTests;Cryptforge.Tests.BellRuleTests;Cryptforge.Tests.ChoirOfGearsTests;Cryptforge.Tests.NewFloorsPlacedTests;Cryptforge.Tests.NewFloorsSimulationTests"

The reads, for the record:

    BOSSES_COHORTS=careful,standing,first-card,clumsy FOUNDRY_SEEDS=200 BOSSES_FLOORS=6 \
      BOSSES_VARIANTS="stand-in,nine:feet=1.8:weapon=2.25,nine:feet=1.8:weapon=2.5,nine:feet=1.7:weapon=2.5" \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorBossesResearch.TheGateBosses"
    FOUNDRY_SEEDS=2000 BOSSES_FLOORS=6 BOSSES_VARIANTS="stand-in,nine" ...                  (the rows)
    FOUNDRY_REALISM=none BOSSES_COHORTS=careful FOUNDRY_SEEDS=2000 BOSSES_FLOORS=6 ...      (the unavoidable tolls)
    python E:/agent-nine-standing/ana.py <csv>                                             (the paired changes, the readings)

## 12. A1 as built (2026-12-10)

Step A1 of section 3.8 on `lead-integrate-48` / main `8dba3f7b` (the owner's answers in): the Starved Astronomer's rule and
his fight in the **simulation only**, behind a research lever, his share fitted against the Warden stand-in at the same
gate, the rows of section 3.6 read on docs/56's exploration seeds (fit on 1-200, read on 1-2000; no confirmation block
spent). No scene, prefab, asset or setting changed; the default batch is byte-identical (12.9). The owner's answers are
built: **phase two is the permanent squeeze** (at half his health the ash rises over the middle terrace to y 35 and holds
until he falls) and his half-health line is "Then let it be dark." (A2's bark; nothing in the simulation says it). Data
outside the repository: `E:/agent-a1/reads/`.

### 12.1 What and where

| File | What |
|---|---|
| `Scripts/Combat/AstronomerRule.cs` (new) | `AstronomerRule` (the numbers with their sweeps; the beam's table `BeamUnitX` / `BeamUnitY` and `TableChecksum`; `BearingTenths`, `TurnRate`, `StepTenths`, `WedgeTenths`, `InBeam`, `SpotDamage`, `BeamDamage` - one never-inlined body each), `AstronomerLevers` (every number, `Check`), `LensSweep` (the beam: `Start`, `Advance(dt, phaseTwo, focusing)` returning `Flare` / `Reversed`, `Strikes(ref memory, ...)`, `Burnt`), `CalledTide` (the Starving Tide on the floor's `AshTide`: `Call`, `Release`, `CalledFrontY`, `FrontY`, `InAsh`, `Drains`, `Holds`, `Phase`) |
| `Tests/Support/DescentSimulation.Astronomer.cs` (new) | `StarvedAstronomer` (300, the Glass Rod's 5 every 1.8 s as his sextant, reach 1.7, walk 0.9), `FoundryLevers.NewFloorAstronomer` and his research levers, `AstronomerGateShare`, `AstronomerFloorOneShare`; `AstronomerAtGate` (B0's placed Observatory), `AstronomerAtFloorOne` (M2's floor 1); his fight, the called ash's drain and slow, the pilots' habits (`AstronomerHabits`) and footwork, the readings (`FoundryResult.Astro*`) |
| `Tests/Support/DescentSimulation.Foundry.cs`, `.Vaults.cs`, `.HeroSkills.cs`, `.Nine.cs`, `.NewFloors.cs`, `.NewFloorsPlaced.cs` | hooks (shared files, each a line or a word): `StepWarden` tunes the slam clock to his spot and steps his lens (`AstronomerTune`, `AstronomerPhaseTwo`, `AstronomerStep`); the killing blow names his spot; `EnemyAttack` counts his sextant; `GateBossHeld` holds his sextant (free at his feet); `MarkEscapeReach` (Nine.cs) and the skills' `BlowComing` read his spot's radius; the pilot's mark escape asks `AstronomerEscapesSpot` first; `StepAsh` drains through `AshDrainsAt` and names the called ash, `NewFloorPace` and `NewFloorRefusesSpot` read `InAshNow`; `NewFloorShelterGoal` asks his beam, then his call, then the floor's ash; `BeginNewFloor` clears the called tide; the placements call `AstronomerAtGate` / `AstronomerAtFloorOne`. Every hook returns at once without him: the run is the run it was |
| `Tests/Support/AshenObservatoryValidator.cs` | additive: `ValidateAstronomer(levers, ash)` - the rows T2-called and T5 (`AstronomerValidation`); O1's `Validate` untouched |
| `Tools/CombatChecks/NewFloorBossesResearch.Astronomer.cs` (new; `NewFloorBossesResearch` made `partial`) | the probe: `TheObservatorysGate` (variants `stand-in`, `astro`, `astro:share=...` words), `TheObservatorysRowsForTheAstronomer` (the validator's rows at his levers and the line's sweep), `OneAstronomerFightTraced` |
| `Tests/EditMode/AstronomerRuleTests.cs`, `AstronomerSimulationTests.cs` (new) | the tests (12.9) |

**The lever: a sibling of Nine's.** `FoundryLevers.NewFloorAstronomer` (off: the stand-in), not `NewFloorBoss` extended: N1's
reads (Nine on, the stand-in at floor 5) stay what they were, and the other agents' Nine work is untouched. The whole climb
with both bosses sets both (`BOSSES_NINE=1` in the probe).

### 12.2 The rule as built, and what moved

Section 3.3-3.4's Astronomer at its starting numbers; nothing in the rule moved from section 3.4 but the share (12.5):

| Number | Section 3.4 | Built | Note |
|---|---|---|---|
| Beam | reach 6.0, 1.4 wide; 14 s / 11 s a turn; wedge 25 / 35 degrees; 12 % once a pass; flare 1.0 s | the same (`BeamReach`, `BeamWidth`, `TurnSeconds`, `TurnSecondsPhaseTwo`, `WedgeDegrees`, `WedgeDegreesPhaseTwo`, `BeamShare`, `FlareSeconds`) | it turns counter-clockwise and starts pointing away from the hero (`BearingTenths` of him less the hero: the table's nearest, no trigonometry) |
| The pass | "once a pass (the walker's memory of the pass)" | a walker struck is struck again only after the beam has travelled **half a turn** (`PassTenths` 1800, either direction) | so the swing back after a reversal does not strike twice, nor does a beam that goes dark over a walker and relights |
| The focus | dark and still while the spot's telegraph runs | the same; it relights the frame the spot burns, and **the spot's burn is the pass's light for the walker it found** (`LensSweep.Burnt`) | docs/71 3.3's "two of his attacks never land together", by construction for the spot and the beam |
| Sun spot | r 1.6, 1.2 s, 10 %, 6 / 4 s | the same (the Warden's clock tuned, `MyrrRule.InSnare`) | the pilots' escape reach `MyrrRule.EscapeReach(1.6)` = 2.2 |
| Starving Tide | 3.0 s warning, 2.5 u/s from the floor's front, line y 35, drain on hold, ebb 4 u/s after his fall | the same (`CalledTide`) | the rise starts from wherever the floor's front stands as the warning ends; the floor's own tides run on under it (every one the last minute's band, the gate opening at 3:00) |
| Sextant | 5 every 1.8 s, held from the spot's mark to 1.5 s after its burn, free at his feet (1.5) | the same | `MyrrRule.HoldsHook` on the slam clock's hold |
| Body | 300, walk 0.9 | the same (`StarvedAstronomer`) | |
| Share | 2.0 at x1.4 (today's frame) | **3.4** at B0b's floor 5 (x2.1609 health, x1.520875 boss: 300 x 3.4 x 3.286 = 3,352 against the stand-in's 3.6 = 3,549) | 12.5 |

Research levers (each at the rule's value by default): `Reverses` and `Calls` (off: no reversal, no squeeze),
`DrainsWhileRising` (on: section 3.3's draining rise), `BeamFrom` (0; the beam lit only past that far from him - 12.6 reads
1.5 and rejects it).

**Parity.** The beam's angle is an int of tenths stepped by `StepTenths` (`(int)(float)(want + .5f)` with its remainder carried
as a float), its direction read from a table of 3,600 unit vectors built once by one never-inlined body from a Taylor series
in plain double operations (each its own statement; no `Math.Cos` / `Sin`, whose last bit is the runtime's), with 0, 90,
180 and 270 degrees exact by symmetry; its FNV-1a checksum `4c787dc5` is pinned in CombatChecks and EditMode. The hit is
`RegentRule.InLane` (one body). Every product the scene will share is cast to float before use; no product is rounded to
an int but the angle's step.

### 12.3 The pilots

Section 3.6's habits (`AstronomerHabits`, on the new floor's habit dice; nothing drawn without him): **careful and
standing** read every pass of the beam, **first-card** 3 passes in 4 and the call at once, **clumsy** half the passes 0.5 s
late and the call 1.0 s late (then out of the called ash a second after it stands in it, M2's), **the auto-farmer** neither.
A pass is decided once - as the beam comes, until it crosses the hero's bearing - and seen a mark reaction after.

The footwork is section 3.6's three moves - on round him in the beam's direction, out past its reach (6.6), behind its back
while it is dark - but **chosen, not fixed**. The fixed version (round inside 4.5, out beyond) met the beam 1.6 times a fight
with frame-perfect hands (seeds 1-200): the north terrace's ledge, the dome, the stairs' posts and the walls block one of
the two ways at most moments, and he walks after the hero as it goes. As built (`BeamEscape`), a second before the wedge
reaches the hero's bearing the pilot scores the points round him (its radius, a step in or out, past the reach; from 30
degrees behind to half a turn ahead; behind the dark beam's back) that it can walk to in a straight line on its own level:
each walk's slack is the least, at eight points along it and where it passes nearest him, of the seconds before the lane
(with a 0.6 margin) reaches that point less the hero's seconds to get there - the dark or the flare first - and the point
kept is the one that stays clear longest once reached (capped at 4 s) less half its walk's seconds, a point in the ash (or
under the called line while the call runs) 3 s worse, last frame's way 0.5 s better. Its sun spot is left the same way
(`AstronomerEscapesSpot`, the careful, standing and first-card pilots): round the mark to the point the relit beam reaches
last, clear of his sextant - section 3.3's "step out of the spot across it to its safe side"; the clumsy pilot leaves it the
nearest way. At the call's warning the pilot walks to the nearest stairway top north of the line (by its walk); the beam's
read comes before the call's and the floor's ash in the shelter order (its walk already prefers dry floor).

### 12.4 The validator's rows (`AshenObservatoryValidator.ValidateAstronomer`)

**T2-called** - the walk out of the called ash (a field from every dry walker node north of the line, the lattice's moves)
at the slowed 2.1 units a second, the drain off until the hold, for a hero caught at the front's edge as the rise sets out
from where the floor's front stands:

| The floor's front as the rise sets out | Rise to y 35 | Worst walk out at the edge | Drain (bar 50 %) | Anywhere in the floor's ash (reported) |
|---|---|---|---|---|
| the basin's wall (the floor dry) | 10.8 s | 27.0 units | 12 % | - |
| a tide's line (y 16) | 7.6 s | 23.2 | **21 %** | 28.0 units, 34 % |
| the last minute's band (y 23) | 4.8 s | 15.2 | 15 % | 28.0 units, **51 %** |

**Pass** (worst 21 %; section 3.6 expected about 25 %). Beside it: a hero deep in the band's ash in the basin's south-west
corner as the rise sets out pays 51 % of the call's drain on top of the floor's own (the floor's T2 bounds that one at 45 %).
A line at y 33 / 31 reads 20 / 19 % (deep 50 / 49 %); a rise at 2.0 u/s 9 % (deep 44 %); a draining rise (section 3.3's
85 %) fails at 77 % - draining on the hold is what bounds it.

**T5 - fails as asked.** The widest circle a hero walks round a point on the north terrace in phase two - every point of the
ring at the walker's margin (0.6) north of y 36, each step to the next on one level - is **3.75** (round (-12.5, 43.5); 327
walker nodes north of the break); no point holds 4.5. The stairs' posts (three cells deep, y 36-39), the telescopes in the
corners, the dome in the middle and the north wall bound it on both sides of the dome. What it means for the fight: at
radius 3.75 the beam's tip moves 2.1 units a second in phase two (2.6 at 4.5), under the dry hero's 3.5, so the hero can
still outwalk it round him on the terrace - the 4.5 was the pilot's threshold, not the beam's. If the owner wants the 4.5
circle, M3 can move the telescopes to the north wall's corners or shorten the stairs' posts to two cells; the line's sweep
(y 31-35) does not help (the ring cannot cross the ledge at y 36).

### 12.5 The fit (seeds 1-200, careful, human hands, the release roster, B0b's floor 5)

The stand-in at 3.6: **56.1 s** (Vanguard 52.8, Ilya 59.1; 47 % in 45-65 s). The Astronomer's careful fight (walk-out to
fall, P50; Vanguard / Ilya / pooled, the share in the band), the climb to floor 5 against the stand-in, per fight the beam's
strikes, the spots landed, the sextant's landings and two of his landings within a second:

| Share | Fight s | In band | Climb change (90 % CI) | Beam | Spots | Sextant (feet) | Doubles |
|---|---|---|---|---|---|---|---|
| 3.0 | 48.7 / 51.4 / 49.9 | 45 % | +0.3 (-0.5 to +1.0) | 0.55 | 0.11 of 10.0 | 5.8 (1.6) | 0.21 |
| **3.4 (built)** | **55.3 / 57.4 / 56.4** | **47 %** | **0.0 (-0.8 to +0.8)** | 0.59 | 0.07 of 11.2 | 6.6 (1.8) | 0.22 |
| 3.8 | 58.9 / 64.5 / 62.7 | 42 % | -1.0 (-2.0 to 0.0) | 0.71 | 0.12 of 12.5 | 7.4 (2.2) | 0.31 |

About +16 s a unit of share (the stand-in's 11-18 s at this tier, section 10.3). **Fitted: `AstronomerGateShare` 3.4** - the
band's middle, the stand-in's own fight length. Floor 1's greybox share (`AstronomerFloorOneShare`) is Nine's 9 as a start,
not fitted: A2 fits it if `observatory` places him on floor 1.

### 12.6 The beam the frame-perfect pilot cannot dodge (section 3.6's "unavoidable hits" row)

*A1b (12.11) answers this section's rows and T5: the light rests 0.4 s before it burns, solid cells shade the beam,
his landings come a second apart; frame-perfect 0.058 a fight, doubles 0; T5's ring read from his fight (3.7, held).*

Section 3.6 asks the frame-perfect careful pilot to meet the beam at most 0.1 times a fight. **It meets it 0.64 times a
fight** (seeds 1-2000, 12.7), and no lever inside section 3.4's sweeps brings it near the bar. How the pilot came down
(frame-perfect careful, the Vanguard and Ilya, share 3.4; seeds 1-200 for the first, 1-100 after):

| Pilot | Beam strikes a fight |
|---|---|
| section 3.6's fixed moves (round inside 4.5, out beyond), at the wedge | 1.61 |
| a second before the wedge, the walkable escape with the most time (12.3) | 1.38 |
| + the spot left to the dark beam's safe side | 0.96 |
| + the ash's cost in the score (the call's walk and the beam's no longer undo each other) | 0.73 |
| + the beam read first, last frame's way kept, the walk read at eight points and at his feet (built) | 0.63 |

and the rule's levers at the built pilot (seeds 1-100, the same seeds):

| Lever (section 3.4's sweep) | Beam strikes a fight |
|---|---|
| as built | 0.63 |
| reach 5.0 | 0.77 |
| turn 18 s / 14 s | 0.45 |
| width 1.0 | 0.54 |
| wedge 40 / 40 degrees | 0.52 |
| reach 5.0, turn 18 / 14 | 0.47 |
| the beam lit only past his feet (`BeamFrom` 1.5, outside the design) | 0.99 (the pilot stands at his feet and is caught stepping out; his sextant lands 10 times a fight) |

What the traces show (twenty frame-perfect Vanguard fights, eight strikes): half are at his feet (the hero within 1.6 of
him, where the lane is half a disc wide and his walk carries the lane over the hero), two where the hero was cornered
against a wall, a stair's post or the north terrace's ledge with no walkable point clear of the lane, one where the beam
relit on the hero the frame its spot burnt (the hero mid-way across the dark beam), one where the escape was read too late
as he walked after it. **It is the fight's shape on this map more than the pilot's hands**: typical human hands meet the beam
about as often (0.66 a fight careful). The harm is small - the careful pilot's beam takes 2.2 % of its
health a fight (the floor-5 hero's armour halves 12 %) - but it is not section 3.6's "no unavoidable damage". The lead's
choices: accept it (the row read as "the beam is the hero's to manage, not to avoid entirely"), or occlusion (risk 5: the
beam stopped by walls, which would answer the corners) or a beam that does not strike for a moment as it relights - neither
built.

### 12.7 The rows (seeds 1-2000, the release roster, B0b's tiered climb, the Astronomer at floor 5)

`NewFloorBossesResearch.TheObservatorysGate`, the six-stage climb (`NewFloorsTiered`, `BOSSES_FLOORS=6`; Nine off, the
stand-in at floor 4), four cohorts, typical (human) hands, 32,000 climbs in 144 minutes at `FOUNDRY_PARALLEL=8`; paired by
seed with the stand-in (floors 1-4 identical by construction; the change is the whole climb's); the frame-perfect careful
pilot on the same seeds (8,000 climbs to floor 5):

| Row (section 3.6) | Target | Read | |
|---|---|---|---|
| Careful fight P50, human hands | 45-65 s each hero | **Vanguard 55.0 s, Ilya 58.1 s** (pooled 56.7, P10-P90 39-82, 46 % in band); the stand-in 53.8 / 58.1 | pass |
| Climb completion vs the stand-in, careful | >= -1.0, bound >= -1.5 | **-0.1** (-0.4 to +0.2): 92.9 against 93.0 % | pass |
| ... first-card | the same | **-0.7** (-1.1 to -0.3): 78.5 / 79.2 % | pass |
| ... clumsy | the same | **-0.7** (-1.0 to -0.5): 48.0 / 48.7 % | pass |
| Standing vs the stand-in | no easing past +1.0 | **-0.5** (-0.8 to -0.2): 82.1 against 82.6 % - no easing (Nine's +3.4 has no echo here) | pass |
| Unavoidable hits (frame-perfect careful): beam strikes | <= 0.1 a fight | **0.64** (Vanguard 0.63, Ilya 0.65; 3,995 fights) | **fails** (12.6) |
| ... two of his landings within 1 s | 0 | **0.27** a fight (the beam and his sextant; the spot and the beam never, by `Burnt`) | **fails** |
| The careful pilot in the called ash | <= 1 s P50 a fight | **0.00 s** (P90 0.00, mean 0.32; he calls it in 3,807 of 3,822 fights) | pass |
| ... ash deaths in his fight | <= 1 % of runs | **5 of 3,822 fights met (0.1 %)**, all the called ash's; the stand-in's fight 20 (the floor's band) | pass |
| The rule felt: first-card struck by the beam | >= 0.5 a fight | **0.96** a fight (0.68 passes let go of 2.68) | pass |
| ... clumsy dies to him more than careful | - | deaths in his fight by his moves (spot / beam / sextant / called ash): clumsy **46 of 2,008** fights met (2.3 %), careful **68 of 3,822** (1.8 %) | yes, weakly |

The whole cell (both heroes; P50 fight s; floor 5 cleared of the runs that reached it; per fight met: the beam's strikes (in
the ash), the spots landed of marked, his sextant's landings (at his feet), two of his landings within a second, the
seconds in the called ash (mean); the deaths in his fight by spot / beam / sextant / called ash / horde):

| Cohort | Fight s (stand-in) | Cleared 5 (stand-in) | Climb (stand-in) | Change (90 % CI) | Beam (ash) | Spots | Sextant (feet) | Doubles | Called s | Deaths in his fight |
|---|---|---|---|---|---|---|---|---|---|---|
| careful | 56.7 (56.2) | 96.7 (96.8) % | 92.9 (93.0) % | -0.1 (-0.4 to +0.2) | 0.66 (0.02) | 0.11 of 11.3 | 6.7 (1.9) | 0.27 | 0.32 | 108: 3 / 13 / 47 / 5 / 40 |
| standing | 46.9 (51.8) | 92.1 (92.7) % | 82.1 (82.6) % | -0.5 (-0.8 to -0.2) | 0.30 (0.01) | 0.09 of 9.0 | 18.1 (6.2) | 0.21 | 0.10 | 238: 3 / 11 / 160 / 0 / 64 |
| first-card | 53.6 (53.4) | 93.1 (93.9) % | 78.5 (79.2) % | -0.7 (-1.1 to -0.3) | 0.96 (0.03) | 0.12 of 10.5 | 5.6 (1.5) | 0.32 | 0.41 | 191: 5 / 22 / 76 / 8 / 79 |
| clumsy | 55.3 (56.3) | 94.9 (96.3) % | 48.0 (48.7) % | -0.7 (-1.0 to -0.5) | 1.95 (0.12) | 0.03 of 11.0 | 4.6 (1.2) | 0.50 | 0.95 | 90: 0 / 15 / 24 / 7 / 40 |

The stand-in's deaths in its fight for comparison (its hammer and slam / the floor's ash / the horde): careful 104 (34 / 20 /
50), standing 217 (171 / 2 / 44), first-card 162 (68 / 29 / 65), clumsy 59 (17 / 10 / 32).

- **The Astronomer is a fair fight for the cohorts and a mild one.** Every completion row passes; no cohort pays a point
  against the stand-in, none is eased. His harm is the sextant (the careful pilot's 47 of 108 deaths in his fight; the
  standing pilot's 160 of 238, at his feet as at the Warden's), then the horde; his beam takes 2.2 % of the careful hero's
  health a fight (1.0 % standing, 4.1 % first-card, 6.3 % clumsy) and the spot 0.3 %.
- **The squeeze reads as designed for the careful pilot**: he calls the tide 31 s into the fight (P50), the hero is already
  north of the line in most fights (the fight starts at the dome's door; the walk north P90 2.8 s), and the called ash holds
  0.2 s of the careful fight on average (0.8 s clumsy). The ash kills in his fight 5 careful / 0 standing / 9 first-card / 11
  clumsy runs, against the stand-in's 20 / 2 / 29 / 10 of the floor's own band (the pilot's beam read keeps it to dry floor).
- **The standing pilot's fight is short** (46.9 s against the stand-in's 51.8): it stands at his feet and trades with the
  sextant (18 landings a fight) - the Regent's feet rule doing its work - and pays 0.5 points for it.
- **The rows that fail are the frame-perfect ones** (12.6): the beam 0.64 a fight and two of his landings within a second
  0.27 (the beam and the sextant in the same second at his feet; the spot and the beam never meet, `LensSweep.Burnt`). The
  frame-perfect careful pilot also stands in 0.12 of its 11 spots a fight - cornered, as with the beam.
- **Floor 5's length** (P50 of the runs that cleared it): careful 242.7 s against the stand-in's 245.4 (the gate holds the
  floor to 3:00; his fight is the rest).

### 12.8 What A2 (the scene) will need

1. **`AstronomerService`** (or a branch of `WardenSlamService`, Myrr's way): the slam clock tuned to `SpotEvery` /
   `SpotEveryPhaseTwo` / `SpotTelegraph`; on its mark the gold ring at the hero's spot (`WardenSlamView`, `SpotRadius`) and the
   feet flag (`MyrrRule.AtHerFeet`, `FeetReach`); on its blow `MyrrRule.InSnare` and `AstronomerRule.SpotDamage` through the
   hero's `ApplyDamage`, then `LensSweep.Burnt(ref heroMemory)` if it landed; the sextant held by `MyrrRule.HoldsHook` on the
   clock's hold.
2. **The lens**: `new LensSweep()`, `Start(AstronomerRule.BearingTenths(boss - hero))` at his reveal's end, then each frame
   (frozen by the reveal) `Advance(Time.deltaTime, enraged, clock.IsMarked)` after the slam clock, and
   `Strikes(ref heroMemory, hero, boss)` -> `AstronomerRule.BeamDamage` (the beam hits the hero only). `LensSweepView`: a quad
   from him along `UnitX` / `UnitY` to `Reach`, `HalfWidth` either side, gold `#FFE8A3`; the pale wedge `WedgeTenths` ahead in
   `Direction`; dark while `!Lit`; the ring's flare while `Flaring` (`FlareProgress`). Allocate nothing a frame.
3. **The called tide**: at phase two `new CalledTide(floorAsh)` and `Call(floorClock)`; `Release(floorClock)` at his fall;
   `AshTideService` reads `InAsh` (slow), `Drains` (the hero's one `AshExposure`), the horde's spawn refusal `InAsh`;
   `AshTideView` draws `FrontY` and, from the call, the ember line at `LineY` (`Phase` Warning onward). The bark "Then let it be
   dark." on the call (docs/71 section 8).
4. **The prefab**: a variant of the Warden's (Myrr's route), 300 health, walk 0.9, the Glass Rod's 5 / 1.8 s; the Observatory's
   gate share 3.4 at B0b's tier (floor 1: fit it); `development/new-floor.txt` = `observatory` plays him, `observatory warden`
   the stand-in.
5. **Parity**: every product through the bodies above; the beam's angle is the table's, its step `StepTenths`; the checksum
   test runs in EditMode. Nothing else is rounded to an int.
6. **Telemetry** `lens_pass` (struck / dodged, in the ash), `called_tide` (the call's second, the hero's walk north, seconds in
   the called ash, its drain), `boss_move`; `run_end.killed_by` the spot, the beam, the sextant or the called ash.
7. **PlayMode**: a flow where the hero stands in the beam's path (struck 12 % once a pass), walks ahead of it (not struck),
   stands in a spot (struck 10 %, not struck by the beam as it relights), and the ash rises to y 35 at half his health (slows,
   drains only once it holds, ebbs after his fall).

### 12.9 The gate, tests and checks

**The gate** (9.8's): docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe, a binary built at main `8dba3f7b`
(a temporary worktree) and one at this step's code (`ff36d9c8`), each into its own folder with its own `FOUNDRY_OUT` under
`E:/agent-a1/gate/`: **15 of 17 files byte-identical**, the two `foundry-batch.md` differing only in the
date line and the `Wall s` column (2 lines each).

**Tests** (CombatChecks and EditMode):

- `AstronomerRuleTests` (10): the numbers and the levers' refusals; the beam's table - its checksum pinned, the quarters
  exact, every vector within a float of the true cosine and sine; the bearing the table's nearest; the sweep in whole tenths
  (a turn in 14 s whatever the frame); the focus dark and still and striking nothing, resuming where it stopped; phase two's
  flare at a full turn (11 s) and reversal, none without the lever; the lane (square ends, past the reach, behind his lens,
  following him), a walker struck once a pass (three times in three turns), the spot's burn as the pass's light, no second
  strike on the swing back; the called tide's warning, rise from the floor's front (the wall, a rising tide), hold, drain on
  the hold only (a draining rise as research), release and ebb, the floor's own band draining on; the validator's rows pinned
  (T2-called 21 %, the band's deep 51 %; T5's 3.75 short of 4.5).
- `AstronomerSimulationTests` (5): without the lever the stand-in at both gates (the same objects; the lever alone changes
  nothing); with it the Astronomer at the Observatory's gate only (his escort, share and scales; the Choir keeps the stand-in;
  with Nine's lever both; M2's floor 1 too, not the Choir); on six careful Ilya seeds floors 1-4 exactly the stand-in's, his
  spots, the beam's passes, the call as phase two begins and the walk north after it (asserted over the seeds); the cohorts'
  habits (the careful pilot answers every pass, the auto-farmer none); floor 1's run repeats.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,626 passed**, none failed (1,611 at `8dba3f7b`; 15
  new). `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library
  -p:NuGetAudit=false`: 0 errors, 0 warnings. Four new `.meta` files, fresh random GUIDs; the duplicate check prints nothing.

Unity's gate is the lead's (no Unity in the worktree). EditMode, the new classes and those over what changed:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.AstronomerRuleTests;Cryptforge.Tests.AstronomerSimulationTests;Cryptforge.Tests.AshenObservatoryTests;Cryptforge.Tests.AshTideRuleTests;Cryptforge.Tests.NineSimulationTests;Cryptforge.Tests.NewFloorsPlacedTests;Cryptforge.Tests.NewFloorsSimulationTests;Cryptforge.Tests.FoundrySimulationTests"

`AstronomerRule.cs` is a scene file only in name (nothing in the scene reads it yet); every other change is the tests'
support. No PlayMode test reads anything this step changed.

The reads, for the record (from a Release build; `E:/agent-a1/reads/` holds them):

    FOUNDRY_SEEDS=2000 FOUNDRY_PARALLEL=8 BOSSES_FLOORS=6 BOSSES_VARIANTS="stand-in,astro" \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorBossesResearch.TheObservatorysGate"
    FOUNDRY_REALISM=none BOSSES_COHORTS=careful FOUNDRY_SEEDS=2000 ...                 (the unavoidable beam)
    BOSSES_COHORTS=careful BOSSES_VARIANTS="stand-in,astro:share=3,astro:share=3.4,astro:share=3.8" FOUNDRY_SEEDS=200 ... (the fit)
    --filter "FullyQualifiedName~NewFloorBossesResearch.TheObservatorysRowsForTheAstronomer"            (T2-called, T5)

### 12.10 Doubts

The pilots are not humans (section 6's risk 9): the beam's read is the pilot's arithmetic over the walls it knows (a
straight walk on one level), a human reads the wedge and the corners by eye - better at seeing a corner coming, worse at
the arithmetic; the frame-perfect row (12.6) is as much this pilot's limit as the fight's, though no lever inside the sweeps
moves it. The fit was made on seeds 1-200 and read on 1-2000 with the same pilot. The north terrace's circle (T5) is
measured at the walker's margin on a 0.5 grid of centres; a finer grid may find a quarter more. The called tide's rise
from the band (the floor's every tide in his fight is the last minute's) makes the deep-in-the-basin case (51 % of the
call's drain on top of the floor's) possible, though the fight is on the terraces above. The six-hero roster was not read
(the release roster only), nor floor 1's greybox share, nor the whole climb with Nine on (`BOSSES_NINE=1`): each is a
probe run away.

### 12.11 A1b: the beam's rows (2026-12-10)

Step A1 continued (the lead's calls, the owner asleep): the three rows 12.6-12.7 left failing - the beam the frame-perfect
careful pilot cannot dodge (0.64 a fight, bar 0.1), two of his landings within a second (0.27, bar 0) and the validator's
T5 (a 3.75 circle on the north terrace, not 4.5) - fixed in the rule, each a research lever with a named constant and
its sweep, one never-inlined body for the scene and the simulation. Simulation and pure rules only; no scene, prefab,
asset, map or setting changed; the default batch byte-identical (12.11.7). Data outside the repository:
`E:/agent-a1b/reads/`.

#### 12.11.1 What the traces show

Forty frame-perfect careful fights traced (seeds 1-20, the Vanguard and Ilya; the occlusion and spacing already in,
0.52 a fight on seeds 1-100), 23 beam strikes, the pilot's read of each frame before:

| Where the hero was struck | Strikes | What the pilot saw |
|---|---|---|
| at his feet, r under 0.9 (5 of them with the hero inside his body, r 0.05-0.3, where he walked over it) | 8 | the lane a half disc round him; every walkable point it scored was in the lane before the hero got there |
| on the rim of his feet, r 1.5-1.65 | 3 | the same, the lane's angle 50-60 degrees either side |
| cornered against the north wall, the dome or a telescope (y 46.5-47.1), r 2.1-5.1 | 8 | no walkable point clear of the lane: 33-35 of the 50 candidate points behind a wall, the other 15 inside the lane's margin |
| on a ledge's edge or beside the east wall | 3 | the same |
| relit on the hero after the spot | 1 | |

None had a solid cell between his lens and the hero: occlusion (section 6's risk 5) answers the shadows the map has, not
these corners - built (the beam reads wrong through the dome's porch without it), it buys 0.02-0.09 a fight. The
corners are cornered: the beam turns into a hero whose every way round him and out past the reach is walled, and the
hero is struck the frame the lane reaches it. A wider wedge (a longer warning) does not help (12.6: 40 degrees, 0.52);
a beam dark at his feet (`BeamFrom`) moves the feet cases to his sextant (12.6: 0.99, the pilot caught stepping out).
What every case lacks is a way **through** the beam: the lane is 1.4 wide (0.4 s across at the hero's 3.5 units a
second; 0.7 to its side at his feet, 0.2 s), and a hero walking back through it is struck in the first frame.

#### 12.11.2 The fixes

| Row | Fix (constant, sweep; lever) | Body (one, never inlined, the scene's and the simulation's) |
|---|---|---|
| Unavoidable beam | **the light rests before it burns**: `AstronomerRule.DwellSeconds` **0.4** (0-0.8; `AstronomerLevers.DwellSeconds`, 0 = A1). A walker is struck once it has stood in the lit lane 0.4 s without a break (its pass not spent, out of a shadow); out of the lane, in the dark or in a shadow its dwell goes back to 0. Crossing back through the lane against its turn takes 0.3 s at 3 units from him, stepping out of it at his feet 0.2 s; standing in it or walking along it is struck | `LensSweep.Strikes(ref memory, ref dwell, deltaTime, x, y, bossX, bossY, map, sinceSextant)` (the walker keeps its dwell, a float, beside its pass memory; the old five-argument `Strikes` is the same body with the dwell full) |
| ... | **the beam stopped by solid cells**: `AstronomerRule.Occluded` **true** (lever `Occluded`, off = A1): a walker whose line to his lens crosses a solid cell (the dome, the telescopes, the stairs' posts, the walls; not a ledge) is in its shadow and not struck - section 6's risk 5 | `OpenMap.SolidBetween` (a slab test against every solid cell in the line's box, every float cast; a line due along a cell edge counts with the cell north or east of it), `AstronomerRule.Shaded`, `LensSweep.Shaded` |
| Two landings in 1 s | **his landings a second apart**: `AstronomerRule.SpacingSeconds` **1.0** (0-1.5; lever, 0 = A1): the beam does not strike within it of his sextant's landing (the pass not spent: it strikes once the second is past if the hero is still in the light); his sextant is held within it of the beam's landing, of the spot's landing, and of the spot's blow on a hero standing in its ring - at his feet too (the feet rule frees the sextant through the spot's hold, not through its blow) | `AstronomerRule.Spaced`, `AstronomerRule.SextantHeld(spotHolds, free, sinceBeam, inSpot, spotDueIn, sinceSpot, spacing)`, `WardenSlamClock.BlowDueIn` / `SinceBlow` (read-only, additive) |
| T5 | **the ring read from his fight**: `AshenObservatoryValidator.CircleRadiusFor(sextantReach, beamWidth)` = his sextant's 1.7 + the beam's 1.4 + the walker's 0.6 = **3.7**, in A1's 4.5's place (`PilotCircleRadius`, reported) - 12.11.4 | the validator (tests' support) |

The spot and the beam already never met (`LensSweep.Burnt`, the focus), so with the spacing no two of his landings come
within a second - by construction for a hero that does not walk into a marked spot (the frame-perfect pilot never does;
the first-card pilot did 0.003 times a fight on seeds 1-200).

The pilot (`DescentSimulation.Astronomer.cs`), so that the frame-perfect row reads the rule and not its arithmetic:
- the beam's walk is read every 0.08 s of the walk (at least 8 points) against where the beam stands then (dark, flaring,
  then turning), its run in the light counted from the hero's own dwell; a walk is struck if the run comes within 0.1 s
  of the dwell or ends in the light; besides the points round him and past the reach (A1's), the point just behind the
  beam's back is scored whether the beam is dark or lit; walks that keep out of the light and its margin come first, then
  walks through the light or the margin that end clear (scored by how long the end stays clear, less half their walk's
  seconds and two seconds a second in the light), then the least bad; with no dwell the walk is read as A1's (the light
  no way through);
- shadows count as past the reach;
- while a spot is marked the beam's walk never comes nearer its ring (2.2) than the hero is (the beam's walk had carried
  heroes back into the ring they had just left), and the spot's own escape takes no walk still inside the ring and 0.3
  as the spot burns (it had crossed the spot to its far side too late): the frame-perfect careful pilot's spots landed
  went from 0.12 a fight (A1) to 0.00.

#### 12.11.3 The levers, frame-perfect careful (the Vanguard and Ilya, seeds 1-200 unless said)

| Variant | Beam strikes a fight (at his feet) | Doubles | Spots landed |
|---|---|---|---|
| A1 as built, A1's pilot (12.7, seeds 1-2000) | 0.64 | 0.27 | 0.12 |
| all three off (dwell 0, through walls, no spacing), this pilot | 0.95 (0.17) | 0.265 | 0.00 |
| occlusion alone | 0.93 (0.17) | 0.265 | 0.00 |
| spacing alone | 0.88 (0.11) | 0.000 | 0.00 |
| dwell 0.5 alone (pilot margin 0.2) | 0.07 (0.01) | 0.028 | 0.00 |
| dwell 0.3, with occlusion and spacing | 0.18 (0.03) | 0.000 | 0.00 |
| dwell 0.35 | 0.11 (0.01) | 0.000 | 0.00 |
| **dwell 0.4 (built)** | **0.05 (0.01)** | **0.000** | **0.00** |
| dwell 0.5 | 0.03 (0.00) | 0.000 | 0.01 |

Without the dwell this pilot meets the beam more than A1's (0.95 against 0.64): it no longer gives up spots to the
beam's walk (0.00 landed against A1's 0.12), so the walls corner it more often; the dwell is what answers both. Occlusion
alone buys 0.02 here (0.09 on seeds 1-100 with A1's pilot): the map has few shadows where he fights.

**The dwell's price is the felt beam.** First-card with human hands (seeds 1-200; its beam strikes a fight): dwell 0.3
0.60, 0.35 0.51, **0.4 0.47**, 0.5 0.38 (A1: 0.96). No dwell meets both the frame-perfect bar (0.1) and section 3.6's
"the rule felt" (first-card struck 0.5 a fight) on seeds 1-200: 0.35 misses the first by 0.01, 0.4 the second by 0.03.
Built at 0.4, the bar that row is about (no unavoidable damage) kept with margin; the felt row read on 1-2000 below.

#### 12.11.4 T5: a rule change, not a map change

T5 asked for a 4.5 circle on the north terrace because the careful pilot of section 3.6 walked round him inside 4.5 and
stepped out past the reach beyond it - the pilot's threshold, not the beam's (12.4). Read from the beam, the ring asks
for no width: the narrower the ring, the slower the beam's tip on it (in phase two 2.14 units a second on the terrace's
3.75 ring, 2.57 on 4.5, against the dry hero's 3.5 and the slowed 2.1) - on any ring the terrace holds, the hero (dry
there in phase two) outwalks the beam. What a ring must give is room from him: a hero circling clear of his sextant's reach (1.7), with a step of
the beam's width (1.4) to the lane's side as it comes round, and the walker's margin (0.6) - **3.7**. The north terrace
holds 3.75 (round (-12.5, 43.5)): **pass**, by 0.05 (`AshenObservatoryValidator.CircleRadiusFor`, the bar moving with
the beam's width: 1.0 wide 3.3, pass; 1.6 wide 3.9, fail). With the dwell the ring is no longer the hero's only way
either: a hero the beam corners crosses back through it (the frame-perfect row, 12.11.5, is read over the whole fight,
the terrace's phase two in it). No map change: moving the telescopes or shortening the stairs' posts
(12.4) stays M3's option if the owner wants the 4.5 ring for its own sake. T2-called is unchanged (21 %, pass).

#### 12.11.5 The rows (seeds 1-2000, the release roster, B0b's tiered climb, the Astronomer at floor 5)

As 12.7: `TheObservatorysGate`, the six-stage climb, four cohorts with typical (human) hands, paired by seed with the
stand-in (32,000 climbs, 58 minutes at `FOUNDRY_PARALLEL=11`); the frame-perfect careful pilot on the same seeds (8,000
climbs to floor 5). A1's reads (12.7) in brackets.

| Row (section 3.6) | Target | Read | |
|---|---|---|---|
| Careful fight P50, human hands | 45-65 s each hero | **Vanguard 54.2 s, Ilya 57.9 s** (pooled 56.1, P10-P90 39-80, 47 % in band); the stand-in 53.8 / 58.1 [55.0 / 58.1] | pass |
| Climb completion vs the stand-in, careful | >= -1.0, bound >= -1.5 | **+0.4** (+0.1 to +0.6): 93.3 against 93.0 % [-0.1] | pass |
| ... first-card | the same | **+0.4** (0.0 to +0.8): 79.6 / 79.2 % [-0.7] | pass |
| ... clumsy | the same | **-0.5** (-0.7 to -0.2): 48.2 / 48.7 % [-0.7] | pass |
| Standing vs the stand-in | no easing past +1.0 | **+0.3** (0.0 to +0.6): 82.9 against 82.6 % [-0.5] | pass |
| Unavoidable hits (frame-perfect careful): beam strikes | <= 0.1 a fight | **0.058** (90 % bound 0.064; Vanguard and Ilya 0.06; at his feet 0.007; 3,995 fights) [0.64] | **pass** |
| ... two of his landings within 1 s | 0 | **0** in 3,995 fights [0.27] | **pass** |
| The careful pilot in the called ash | <= 1 s P50 a fight | **0.00 s** (mean 0.27) [0.00 (0.32)] | pass |
| ... ash deaths in his fight | <= 1 % of runs | **0 of 3,822 fights** (none the called ash's, none the floor's) [5] | pass |
| The rule felt: first-card struck by the beam | >= 0.5 a fight | **0.40** a fight (0.71 passes let go of 2.76) [0.96] | **fails** (12.11.3: the dwell's price) |
| ... clumsy dies to him more than careful | - | deaths in his fight by his moves (spot / beam / sextant / called ash): clumsy **45 of 2,008** (2.2 %; 0 / 10 / 30 / 5), careful **39 of 3,822** (1.0 %; 0 / 2 / 37 / 0) [2.3 / 1.8 %] | yes |

The whole cell (both heroes; per fight met):

| Cohort | Fight s (stand-in) | Cleared 5 (stand-in) | Climb (stand-in) | Change (90 % CI) | Beam (ash; feet) | Spots | Sextant (feet) | Doubles | Called s | Deaths in his fight |
|---|---|---|---|---|---|---|---|---|---|---|
| careful | 56.1 (56.2) | 97.2 (96.8) % | 93.3 (93.0) % | +0.4 (+0.1 to +0.6) | 0.09 (0.01; 0.01) | 0.03 of 11.2 | 6.4 (1.8) | 0.000 | 0.27 | 90: 0 / 2 / 37 / 0 / horde 51 |
| standing | 46.5 (51.8) | 93.1 (92.7) % | 82.9 (82.6) % | +0.3 (0.0 to +0.6) | 0.02 (0.00; 0.01) | 0.04 of 8.9 | 16.8 (4.7) | 0.000 | 0.05 | 204: 1 / 2 / 145 / 0 / 56 |
| first-card | 53.2 (53.4) | 94.4 (93.9) % | 79.6 (79.2) % | +0.4 (0.0 to +0.8) | 0.40 (0.01; 0.02) | 0.04 of 10.5 | 5.4 (1.4) | 0.001 | 0.33 | 149: 1 / 8 / 59 / 5 / 75 (and 1 the floor's ash) |
| clumsy | 55.3 (56.3) | 95.4 (96.3) % | 48.2 (48.7) % | -0.5 (-0.7 to -0.2) | 1.24 (0.05; 0.07) | 0.03 of 10.9 | 4.4 (1.1) | 0.000 | 0.87 | 79: 0 / 10 / 30 / 5 / 32 (and 2) |

- **Every completion row passes and none is eased past its bar**; the careful pilot gains 0.4 points against the stand-in
  (A1: -0.1) - the beam takes 0.3 % of its health a fight (A1 2.2 %), the spot 0.1 %. His harm is now his sextant and
  the horde.
- **The standing pilot keeps the Regent's feet rule**: 16.8 sextant landings a fight at his feet (A1 18.1); a first
  build held the sextant through every spot's blow at his feet and eased it +2.3 (seeds 1-200) - the hold is now on a
  hero standing in the ring only (12.11.2).
- **The felt beam fails**: the first-card pilot meets the beam 0.40 a fight; the clumsy pilot 1.24 (A1 1.95). It is the
  dwell's price; 0.35 s would read about 0.5 and the frame-perfect row 0.11 (12.11.3). The lead's call: keep 0.4 and
  read the felt row as met in spirit (the beam still the clumsy pilot's second killer, 10 of its 45 deaths to him), or
  0.35 and the unavoidable row at the bar's edge.
- Floor 5's length (P50 of the runs that cleared it): careful 242.1 s against the stand-in's 245.4.

#### 12.11.6 What changes for A2 (12.8)

1. **The lens's strike**: each frame `Strikes(ref heroMemory, ref heroDwell, Time.deltaTime, hero, boss, observatoryMap,
   secondsSinceSextantLanded)` - the hero's dwell a float beside its memory, 0 at the fight's start; the map the floor's
   `OpenMap` (the scene's M1 machinery builds it). `LensSweepView` may show the dwell (the lit lane brightening on the
   hero, `heroDwell / DwellSeconds`) - the beam's "it must rest on you" read; not built, the owner's art call.
2. **His sextant's hold**: `AstronomerRule.SextantHeld(clock.HoldsWeapon, free, sinceBeamLanded,
   clock.IsMarked && MyrrRule.InSnare(hero, mark, SpotRadius), clock.BlowDueIn, sinceSpotLanded, SpacingSeconds)` in
   `MyrrRule.HoldsHook`'s place; the service keeps the hero's last beam and spot landing times (infinity before).
3. **The beam's quad** stops at the first solid cell along it (the view only; the strike reads `Shaded` at the hero).
4. **Parity**: `OpenMap.SolidBetween` and the dwell's sum are one body each, every float cast; nothing new is rounded to
   an int.
5. **PlayMode** (12.8's flow, added): a hero standing in the beam is struck 0.4 s after the lane reaches it, a hero
   crossing it back is not; a hero behind a stair's post is not struck; the sextant does not land within a second of the
   beam.

#### 12.11.7 The gate, tests and checks

**The gate** (9.8's): docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe, a binary built at main
`08a6a74e` (a temporary worktree under `E:/agent-a1b/`, removed) and one at this step's code (`d443b882`), each into its
own `FOUNDRY_OUT` under `E:/agent-a1b/gate/`: **15 of 17 files byte-identical**, the two `foundry-batch.md` differing only in
the date line and the `Wall s` column (2 lines each).

**Tests**:
- `AstronomerRuleTests` (13; 3 new): `TheLightMustRestOnAWalkerItsDwell` (struck on the 26th frame of 1/64 s standing,
  not crossing back through the turning lane at 3.5 a second, not stepping out at his feet, at once with no dwell, the
  dwell gone in the dark), `SolidCellsShadeTheBeam` (the north-west telescope's shadow, the dome's and a stair post's; a
  ledge and the open terrace not; the edge rule; with `Occluded` off the beam passes), `HisLandingsAreASecondApart`
  (`Spaced`, `SextantHeld`'s cases, the beam waiting for the sextant, `BlowDueIn` / `SinceBlow`); the numbers test with
  the three constants; `TheValidatorsRowsArePinned` with T5 passing (3.75 against 3.7; its tip 2.14; A1's 4.5 held
  nowhere; a 1.6 beam fails).
- `AstronomerSimulationTests`: the careful pilot's doubles 0 and the beam's feet strikes within its strikes on the six
  seeds.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,629 passed**, none failed (1,626 at A1's
  `a86b1434`; 3 new). `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library
  -p:NuGetAudit=false`: 0 errors, 0 warnings. No new files.

Unity's gate is the lead's. EditMode, the classes over what changed (`OpenMap` and `WardenSlamClock` gained a method and
two read-only properties; nothing that existed changed behaviour):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.AstronomerRuleTests;Cryptforge.Tests.AstronomerSimulationTests;Cryptforge.Tests.AshenObservatoryTests;Cryptforge.Tests.AshTideRuleTests;Cryptforge.Tests.OpenMapTests;Cryptforge.Tests.WardenRuleTests;Cryptforge.Tests.NineSimulationTests;Cryptforge.Tests.NewFloorsPlacedTests;Cryptforge.Tests.NewFloorsSimulationTests;Cryptforge.Tests.FoundrySimulationTests"

The reads (a Release build; `E:/agent-a1b/reads/`): as 12.9's, `BOSSES_VARIANTS` words `dwell=`, `occlude=`,
`spacing=` added.

#### 12.11.8 Doubts

- The dwell is a new read for the player - the lane must visibly rest on the hero before it burns - and it softens the
  beam for every cohort (the careful human hands meet it 0.09 a fight against A1's 0.66). The felt row is its price
  (12.11.3).
- The frame-perfect row is still this pilot's read (section 6's risk 9): a straight walk scored on a grid of points; a
  human sees the corner coming and crosses earlier, or later.
- The spacing's guarantee assumes the hero does not walk into a marked spot within a second of his sextant landing; the
  first-card pilot did, 0.003 times a fight.
- T5 passes by 0.05 units; the circle is measured at the walker's margin on a 0.5 grid of centres (12.10).

**The lead's call on the felt row (2026-12-10).** The dwell stays at 0.4. A beam a careful hand cannot escape is a
broken fight; a beam that strikes the first-card hand 0.40 a fight instead of 0.5 is a softer one, and it still
takes 10 of the clumsy hand's 45 deaths to him. The felt row is read again in the scene (A2), where the beam's
light and its dwell are seen; if it still reads low there, a brighter warning or a wider beam is the lever, not a
shorter dwell.

## 13. M3 as built (2026-12-10)

Step M3 of section 5 (docs/66's M3) on `lead-integrate-48` / main `8dba3f7b`, after the owner's answers (section 8: the
Choir floor 4, the Observatory floor 5, the Final Swarm after them, the finale raised with its height): the Choir of Gears
and the Ashen Observatory placed as floors 4 and 5 **in the scene**, behind a development switch, so a run climbs six
stages. The Warden stands in at both gates at B0b's shares (Choirmaster Nine and the Starved Astronomer are N2's and A2's).
The simulation is untouched (B0 / B0b's levers are its side); the default batch is byte-identical (13.5).

### 13.1 Turning it on (for later; the phone is full tonight)

A development APK (docs/23's runbook), then:

    adb shell "mkdir -p /sdcard/Android/data/com.cryptforge.prototype/files/development"
    adb shell "echo on > /sdcard/Android/data/com.cryptforge.prototype/files/development/floors-4-5.txt"

Any text but `off` turns it on; no file, an empty file or `off` is the shipped climb. To take it away:
`adb shell rm /sdcard/Android/data/com.cryptforge.prototype/files/development/floors-4-5.txt`. It is read once as a run
begins (`DevelopmentStart.FloorsFourFive`, the foundry only); a release build ignores it. It **takes precedence over
`new-floor.txt`, `open-map.txt` and `outworks.txt`**: floors 1-3 play exactly as shipped (as the simulation's placement
refuses M2's floor-1 lever). A `start-floor.txt` turns it off (the authored Descent is not the run's chain then).

What the owner sees: floors 1-3 on the court as shipped; the Gloam Gardens' checkpoint offers "Choir of Gears"; floor 4
begins on the Choir's greybox at E (the court hidden), the bell at M2's fitted numbers (2.0 s warning, 16 s, 12 u/s, 7 %),
the halls at D1-D4, the Forge at F, the altars at Y, the gate held to 3:00, the Forge Warden out of G with two Cinder
Mites; its gate is left from G's landing and floor 5 begins on the Observatory's greybox at E (the Choir's map dark), the
ash at O1's numbers with its last minute counted back from the floor's own 3:00; its gate the same; floor 6 is the Final
Swarm on the court at x1.96. The map choice shows five cards: the Choir opens once floor 3 is cleared (a start at level
53), the Observatory once floor 4 is (level 60), each worded as a locked map until then.

### 13.2 What and where

| Piece | As built | Where |
|---|---|---|
| The switch | `development/floors-4-5.txt`, any text but `off`; Editor and development builds, the foundry | `DevelopmentStart.FloorsFourFive` |
| The chain | `FloorDefinition.PlacedNextFloor`: the floor a run goes down to with the switch on (the Gardens' is the Choir); `EncounterController.NextFloorOf` / `NextFloor` the one reader (the run's validation, `DescentFloor` for a deeper start, each descent, the checkpoint's text, the map choice); `PlacesNewFloors` read once a run | `FloorDefinition`, `EncounterController.cs`, `EncounterController.NewFloor.cs`, `CombatSetup` |
| Floor assets | `Floor_ChoirOfGears` (`floor_choir_of_gears`) and `Floor_AshenObservatory` (`floor_ashen_observatory`): the Gardens' six rooms under their own names (the halls Brass Nave / Cog Aisle / Chapel Gate and Ash Basin / Lens Terrace / Star Stair, the forges, Clapper Post / Telescope Post with the Cinder Bloom, The Belfry / The Dome with the Forge Warden in Myrr's place and her two Mites), the Gardens' horde (Pollen Wraith, Grunt, Runner), no modifier, no surges or extra elites, the gate at 3:00, shares **4.6 / 3.6** with the rule's own blow and hammer (scales 0), the foundry's theme under the greybox; `_newFloorMap` `choir` / `observatory`; `_tierGrowth` 1.05 above `_tierFromFloor` 3 | `Data/Floors/` |
| The tiers | `FloorDefinition.ClimbHealthAt` / `ClimbDamageAt`: `ClimbScaling.HealthAbove` / `DamageAbove` with the floor's growth, else `ClimbScaling.Health` / `Damage` (the call the shipped floors made); `EncounterController.FloorHealthMultiplier` / `FloorDamageMultiplier` read them, the gate's `ClimbScaling.Boss` on top as in the simulation | `FloorDefinition`, `EncounterController.cs` |
| The finale raised | `Floor_FinalSwarm._authoredAtFloor` 4: played higher, its authored 1 / 0.92 are carried up by `ClimbScaling.Raised(x, floor - 4)` (`AuthoredHealthAt` / `AuthoredDamageAt`) - 1.96 / 1.8032 at floor 6, the body the simulation's `NewFloorsFinaleRaised` reads; at floor 4 (and at floor 1 under a development start) as authored | `FloorDefinition`, `Floor_FinalSwarm.asset` |
| The maps | M1's machinery on any floor whose asset names a map: `EnterFloor` builds and shows it (`EnterFloorMap`, the hero at E, `NewFloorEntered` for the walk and the camera); the descent off it hands the floor back to the court (`LeaveNewFloor`), so the Choir's map gives way to the Observatory's and that to the court for the finale; the leash, the sites, the chest spot and the altars (rebuilt as the sites change) as M1 built them | `EncounterController.NewFloor.cs`, `CombatSetup.OnFloorMapChanged` |
| The rules | `BellService` / `AshTideService` bind lazily the first frame the floor in play is their map (`Bound`; the ash's floor length its gate's 180 s and the walk's pace through it); `BellView` / `AshTideView` build on `Bound`; the services and views are added on any run with the switch, inert off their floors; the telemetry subscribes before they bind | `BellService`, `AshTideService`, `BellView`, `AshTideView`, `RunTelemetryBridge.WatchFloorRules` |
| The map choice | five cards with the switch (`DescentStart.DeepestStartOf`), each opening once the floor above it is cleared (`MapUnlock.IsOpen(floor, deepest, placed)`, `ProfileTiers.IsMapOpen(..., placed)`); arrival levels **53 / 60** (`DescentStart.CatchUpLevel(floor, placed)`, section 10.4); the cards' lines (`map.flavour_4`, `map.flavour_5`); the panel scales down to the safe area (2,560 units tall with the hero row); `StartOnMap` and the catch-up read the switch | `DescentStart`, `MapUnlock`, `ProfileTiers`, `MapChoiceView`, `CombatSetup` |
| Telemetry | `floor_complete.floor_id` names the new floors by their asset ids (as every floor's); `run_start.floors_placed` true and `run_end.floor_id` (the floor the run ended on, last) on a run with the switch only; `bell_toll` / `ash_tide` as M1 | `RunTelemetry`, `RunTelemetryContext.FloorId` |
| Words | the two floors' names and twelve rooms' (`Strings.txt`; Turkish drafts: Çarklar Korosu, Kül Gözlemevi, ...), the two cards' lines | `Resources/Localisation/Strings.txt` |

**The seams for the floors' own bosses (N2, A2).** The gate's wave is each asset's boss room (`The Belfry`, `The Dome`):
swap `Enemy_ForgeWarden` for Nine's or the Astronomer's definition there and set the floor's `_foundryGateHealthShare`
(and blow / weapon scales) to the bosses' fitted shares; their rules' services key off
`EncounterController.GateBossDefinition` on the floor in play as `WardenSlamService` does, and Nine's conducting of the bell
plugs into `BellService` (the bell's clock is per floor: `Bind` makes it fresh as the Choir's map comes into play).

### 13.3 Choices where the brief left room (each the lead's to overturn)

- *The chain is a second link on the asset* (`PlacedNextFloor`), not a second chain of assets: without the switch every
  `NextFloor` is what shipped, and the reader is one method.
- *The new floors wear the foundry's theme* (the court is hidden under the greybox; the theme tints the court and the
  enemies' palette, which therefore read as floor 1's on floors 4-5).
- *The switch wins over `new-floor.txt`, `open-map.txt` and `outworks.txt`* (floors 1-3 as shipped).
- *The profile*: clearing the Choir records floor 4 cleared and the Observatory floor 5 (`RecordFloorCleared`), as any
  floor; the finale's walk-out completes the tier as before. Because the shipped climb reads "floor 4 cleared" as the
  Descent completed (`ProfileTiers.Reconcile` on the next load), **a development profile that clears the Choir is read as
  having completed Forged** - harmless for a development switch, to be reworked when the climb ships. *Fixed in 13.7.*
- *Not supported*: the development autopilot on floors 4-5 (it routes by the court's sites, as M1), `gate-arrival.txt`.

### 13.4 Parity with the simulation

The scene reads the chain and the tiers the simulation's `NewFloorsPlaced` + `NewFloorsTiered` + `NewFloorsFinaleRaised`
define, held by `NewFloorsPlacedSceneTests` (EditMode): the six floors' ids and halls in order; each new asset is the
simulation's placed floor room for room, wave for wave and enemy for enemy (`FoundrySimulationSceneValueTests.AssertFloor`,
now internal), its map and rule, its share and scales through `LaterFloorLevers`, its tier `ClimbHealthAt(n)` ==
`FoundryFloor.ClimbHealth` and the damage tier **to the bit** (one never-inlined body each; no float is rounded to an int
here); the finale's `AuthoredHealthAt(6)` / `AuthoredDamageAt(6)` == the raised simulation floor's to the bit; the rules'
levers the defaults both sides play; the ash's floor length the simulation's 180 s. Every shipped floor's tier reads what
it read before.

### 13.5 The gate: nothing changes without the switch

Docs/65 2.5's gate as sections 9.8 and 10.7: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0
FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical`, `FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4,
and P0a's Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary
built at main `8dba3f7b` (a temporary `git worktree add`) and one built at this step's code (`ab3ad0ed`), each with its own
`FOUNDRY_OUT` under `E:/agent-m3/gate/` (the scripts `E:/bossshares-71/gate/gate.sh` / `compare.sh`, copied there with
their paths): **15 of 17 files byte-identical** (2 floors: `foundry-batch.csv` 1,096,948 bytes, `foundry-batch-floor2.csv`
137,739, `foundry-cohorts-floor2.csv` 533,288, `foundry-cohorts.md`, `foundry-gate.md`; 4 floors: the same five,
`foundry-cohorts-floor3.csv` 501,424, `foundry-finale.csv` 361,145, `foundry-finale.md`; `outworks-p0a.csv` 111,946 and
`outworks-p0a.md`), the two `foundry-batch.md` differing only in the date line and the `Wall s` column (2 lines each). The
simulation's sources are untouched (the scene's `ClimbScaling` bodies were already B0b's); the shared pure code this step
changed (`DescentStart`, `MapUnlock`, `ProfileTiers`, `RunTelemetry`) only gained overloads and keys behind the switch.

### 13.6 Tests and checks

- EditMode and CombatChecks: `NewFloorsPlacedStartTests` (3: the starts and the finale's floor with and without the
  switch against the simulation's floor numbers; the arrival levels 53 / 60 and the catch-up; the map choice's unlock rule
  and the tiers' records); `RunTelemetryTests.ARunWithTheNewFloorsPlacedNamesTheFloorItEndedOn`.
- EditMode only: `NewFloorsPlacedSceneTests` (8: the chain with and without the switch; each new floor the simulation's
  placed floor (2 cases); the shipped floors' tiers unchanged; the finale raised at floor 6; the rules' fitted numbers; the
  map choice's lines; the switch file).
- PlayMode `NewFloorsPlacedFlowTests` (8): from a deeper start on the Gardens the run descends onto the Choir (its map at
  E, its hall at the Choir's tier, the bell bound and striking 7 % in the open), through the Warden's gate (out of G, two
  Mites, B0b's 4.6 at the floor's tier) onto the Observatory (the ash bound against 180 s, the drain paid in the basin),
  through its gate (3.6) onto the court for the Final Swarm at x1.96, walked out of; `floor_complete` names both floors,
  `run_start` says `floors_placed`, `run_end` names the finale; deeper starts on floors 4 and 5 begin at E at levels 53 /
  60; the switch keeps floor 1 as shipped over the three other map switches; the map choice offers five maps, the
  Observatory locked until floor 4; without the switch nothing changes; a frame on each placed floor allocates nothing.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,615 passed**, none failed (1,611 at `8dba3f7b`; 4 new). `dotnet build
  Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`: 0 errors,
  0 warnings. Five new `.meta` files, fresh random GUIDs; the duplicate check prints nothing.

Unity's gates are the lead's (no Unity in the worktree):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "NewFloorsPlacedSceneTests;NewFloorsPlacedStartTests;NewFloorsPlacedTests;RunTelemetryTests;FoundrySimulationSceneValueTests;LocalisationTableTests;DescentCatchUpTests;MapStartFloorTests;DevelopmentSwitchTests;NewFloorTests;FloorThemeTests;ClimbFloorContentTests;FoundryFinaleTests;ClimbScalingTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "NewFloorsPlacedFlowTests;NewFloorsFlowTests;MapChoiceFlowTests;HeroAndMapChoiceFlowTests;TierChoiceFlowTests;FoundryDescentFlowTests;DescentFlowTests;MyrrFlowTests;GateBossFlowTests;GateHoldFlowTests;TelemetryFlowTests;FoundryRunEndFlowTests;OpenMapFlowTests;OutworksFlowTests"

**Risks.** *Not run here*: every Unity test above; the PlayMode flows were written against the code, not watched, and the
long climb (three floors driven in one test, a 15-minute timeout) is the likeliest to need a frame count or a wait moved.
*Not measured*: the frame on the S23 with a second greybox built mid-run (the first stays built, dark); the map choice's
five cards scaled to about 0.73 on a 16:9 phone. *Not shaped*: the room names and the Turkish words are drafts for the owner.

### 13.7 M3's follow-ups (2026-12-10)

Two of 13.3's loose ends, on `lead-integrate-49` (`5fe68d46`).

**1. The profile: the climb completed is the chain's own finale cleared.** With the switch, clearing the Choir recorded
floor 4 cleared, and the shipped climb reads a floor-4 record as the Descent completed (`ProfileTiers.Reconcile` on every
load, `ProfileMigration`'s step from version 4, the walk-out's `>= FinaleFloor`), so a development profile that cleared the
Choir would have been read as having completed Forged (Tempered opened); the other way round, a profile that completed the
shipped climb would have read as having cleared the Choir (the Observatory's card open). Now:

- *One body:* `DescentStart.CompletesClimb(floorCleared, floorsPlaced)` - floor 4 as shipped, floor 6 with the new floors
  placed (`FinaleFloorOf`). The walk-out (`CombatSetup.OnFloorCleared`), `ProfileTiers.Reconcile` and the migration ask it.
- *The shipped depth record never holds the new floors:* a clear on the placed chain writes
  `DescentStart.ShippedRecordOf(floor, true)` into `PlayerProfile.DeepestFloorCleared` and the tier's record - floors 1-3
  themselves (the same floors on both chains), the Choir and the Observatory nothing, the placed finale the shipped finale
  (4). So that record's floor 4 is always a finale, whichever chain wrote it, and every shipped reader of it (the tiers, the
  skills' floors, the result screen, telemetry's depth) reads what it always read.
- *The placed chain keeps its own record per tier* (`ProfileTiers.DeepestFloorCleared(tier, floorsPlaced)`: the placed
  record, or the shipped record's floors 1-3 when deeper - never the shipped finale, which is no clear of the Choir); the
  placed map choice reads it (`IsMapOpen(floor, tier, true)`). `RecordFloorCleared(floor, tier, floorsPlaced)` and
  `RecordDescentCompleted(tier, floorsPlaced)` on `PlayerProfile` and `ProfileTiers`; the old signatures are the `false`
  overloads, their behaviour unchanged.
- *The save:* `TierProgressSaveData.placedDeepestFloorCleared` (within version 6, as the skills' toast flags: absent in every
  earlier file it reads 0, which is right - nothing cleared on that chain). Every save now writes the key (0 on a shipped
  profile); an older build ignores it. `Restore` zeroes a negative one and drops it on a tier that is not open, as it does
  the shipped record.
- *Not repaired:* a profile written by 13.2's code on the placed chain (its Choir clear stored as a shipped 4) - no such
  profile left the Editor (the switch was never on a phone).
- *A visible difference with the switch:* clearing the Choir or the Observatory no longer raises the profile's depth record,
  so the result screen's depth line and telemetry's `deepest` stop at 3 until the placed finale (then 4).

**2. Loot at floors 4, 5 and 6.** Nothing indexed out of range: `LootRule.RollItem` clamps the floor to 1-3
(`DeepestItemFloor`, the item templates' own range), `GearCurrency.TryMaterialOfFloor` answers false past floor 3 (no
material, as the shipped finale), the armour gift is floor 1's, the heroes' unlock floors are 1-3 (`UnlockHeroesForFloor`
matches by number) and the skills' 2-3. So the Choir, the Observatory and the placed finale drop exactly what the shipped
finale drops, word for word; no code changed, and tests now hold it. Whether the new floors should drop a material of their
own is the owner's (an appended `MaterialKind`, docs/54 4.2) - not done here.

**Tests.** `NewFloorsPlacedProfileTests` (EditMode and CombatChecks, 5): the one body and the mapping; without the switch
every record and `Changed` as before (the old and the `false` overloads side by side); clearing the Choir and the
Observatory is not completing the climb, on the run and after a reload, while the placed finale is; a saved profile from each
chain (a shipped file without the new key, a shipped record through the finale not marked, one saved on the placed chain
after the Choir, one after its finale, a hand-edited placed 6, damaged placed records); the loot at floors 5-7 against floor
4's on Forged and Abyssal over 300 moments a source, and a placed run's `RunLoot` end to end. `NewFloorsPlacedStartTests`'s
Observatory check now records the Choir with the switch (a shipped floor-4 clear is the finale).
`NewFloorsPlacedSceneTests.NoUnlockNamesAFloorPastTheGardens` (EditMode only: every `HeroDefinition` asset's unlock floor
1-3, the skills' floors).

`dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,620 passed**, none failed (1,615 at 13.6; 5 new).
`dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
0 errors, 0 warnings. One new `.meta` (fresh GUID).

**The gate** (13.5's: 2 floors, 4 floors and P0a's probe; `E:/agent-m3b/gate/`, "before" from `lead-integrate-49` in a
temporary `git worktree add`, "after" from `2f76c4ad`): **15 of 17 files byte-identical** (the same sizes as 13.5's), the
two `foundry-batch.md` differing only in the date line and the `Wall s` column (2 lines each). The simulation reads none of
the changed code.

Unity's gates (the lead's):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "NewFloorsPlacedProfileTests;NewFloorsPlacedStartTests;NewFloorsPlacedSceneTests;DifficultyTierTests;ProfileStoreTests;RunLootTests;DescentCatchUpTests;MapStartFloorTests;RunTelemetryTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "NewFloorsPlacedFlowTests;TierChoiceFlowTests;MapChoiceFlowTests;HeroAndMapChoiceFlowTests;FoundryRunEndFlowTests;DescentFlowTests"

## 14. N2 as built (2026-12-10)

Step N2 of section 2.8 on `lead-integrate-51` (`ee8e6a63`: N1, N1b, A1 and M3 merged), after the owner's answers (section
8: every recommendation): **Choirmaster Nine in the scene as a greybox**, at the placed Choir's gate behind
`development/floors-4-5.txt` (section 13), in the Warden stand-in's place at the simulation's share and baton. His count,
his downbeat, his breath, his toll (the floor's bell, answered by a pillar's shadow; the chapels ring too), the hush in phase
two and the bell striking him in the open all run through the bodies N1 built and the simulation calls. No setting,
package or art-direction file changed; the simulation's sources are untouched (14.5). Data outside the repository:
`E:/agent-n2/`.

### 14.1 Turning it on

As section 13.1 (a development APK, then `floors-4-5.txt` holding `on`): floors 1-3 as shipped, the Choir as floor 4. A
start on floor 4 (the map choice's fourth card, once floor 3 is cleared) reaches his gate in one floor. What the owner sees
at the Choir's gate (The Belfry): a tall walnut-and-brass figure with a silver baton and nine ember dots on his chest walks
out of G with two Cinder Mites and says "We remember differently."; from then the floor's own 16 s bell stands and nine
ticks round the bell's dais (and nine dots over him) light one a beat, 1.25 s each; on his second and fourth beats a
red-orange ring (r 2.0, the Warden's circle a little smaller) goes down where the hero stands and lands 1.1 s later; at his
seventh beat the dais glows, the ring round it swells and his ninth tick swells ember for 2.5 s ("On the ninth beat—kneel."
with the first breath of each phase); on the ninth the bell's wave runs from the dais, broken only in the pillars' shadows
(the chapels are not safe in his fight). Below half his health he says his spawn line again, his beat quickens to 1.0 s, and
as each wave ends the pillar whose shadow lies nearest the hero turns hollow grey with a brass disc on it: it shelters
nothing at his next toll, 9 s ahead. `development/new-floor.txt` (M1's floor 1 on the Choir) is unchanged: the Warden still
stands in there (14.4).

### 14.2 What and where

| Piece | As built | Where |
|---|---|---|
| His definition | `Enemy_ChoirmasterNine` (`enemy_choirmaster_nine`): 300, the Grafting Hook (5.5 every 1.8 s, reach 1.7, Myrr's weapon asset), walk 0.8, 50 gold / 10 experience - the simulation's `ChoirmasterNine` number for number | `Data/Enemies/` |
| His prefab | `ChoirmasterNine.prefab`, a variant of `ForgeWarden.prefab` (Myrr's route: the Warden's machinery and its 50 % `EnrageBehaviour`), with the new `ChoirmasterNine` component and the greybox look: `EnemyLook.Choirmaster` (appended; `EnemyArt.DrawChoirmaster`, 31 x 60 texels: a walnut robe, a brass chest with nine ember lights, a brass head under three organ pipes, a silver baton held low, raised over his head in the attack frame), no painted set | `Prefabs/Enemies/`, `Scripts/Combat/ChoirmasterNine.cs`, `Scripts/Art/EnemyArt.cs` |
| The floor | `Floor_ChoirOfGears`: The Belfry's first enemy his definition (the two Mites kept), `_foundryGateHealthShare` **3.5** (`NineGateShare`), `_foundryGateWeaponScale` **2.5** (`NineGateWeaponScale`, N1b), blow scale 0 (the rule's own) - the simulation's floor 4 with `FoundryLevers.NewFloorBoss = Own` | `Data/Floors/` |
| His count | `WardenSlamService` keeps his `NineCount` for a gate boss carrying `ChoirmasterNine` (Myrr's way: a branch, not a new service), stepped at the slam's point of the frame (order -40), frozen by the reveal and a choice: on `Marked` the ring at the hero's spot and his feet read (`MyrrRule.AtHerFeet`, `ChoirmasterRule.FeetReach` 1.8); on `Landed` `MyrrRule.InSnare` (r 2.0) and `ChoirmasterRule.DownbeatDamage` at the floor's blow scale, him the source; on `Breath` his feet read again (`Breathed`); on `Toll` `BellService.Ring` (`Tolled`). His baton: `MyrrRule.HoldsHook(count.HoldsBatonFor(RecoverySeconds), BatonAtHisFeet)` on his `AttackController` | `Scripts/Core/WardenSlamService.cs` |
| The mark's readers | `WardenSlamService.IsMarked`, `TelegraphProgress`, `Telegraph`, `HoldsWeapon`, `MarkRadius`: his count's values for Nine, the slam clock's own (bit for bit) for every other gate boss; `WardenSlamView` (his ring at r 2.0: the Warden's mark scaled by `MarkRadius / SlamRadius`), `BossFeelView`, `BossBarkView` and the telemetry's dash hold read them | `WardenSlamView`, `BossFeelView`, `BossBarkView`, `RunTelemetryBridge` |
| The conductor | `BellService.Conduct(count)` from the frame he is the gate boss (his walk-out, before the reveal, as the simulation's `NineTune`) to his fall (`Conduct(null)`: the floor's clock runs on from where it stood); `Ring()` on his toll (the hush his count holds read into the wave, `WaveHush`); his waves (`TollIsNine`: the tolls between his taking and giving back) read by `BellClock.ReadConducted` (`ChoirmasterRule.TollReach`, no shelter out of the hall): the hero pays `ChoirmasterRule.TollDamage(max, TollShare, the floor's blow scale)` (`IsTollingHero`: run_end's killer `nine_toll` since 15.8, `bell_toll` before), Nine `TollOnNine` (0.03) of his maximum, every other enemy `TollOnEnemies`; as each of his waves ends in phase two `ChoirmasterRule.HushedPillar(hall, hero)` into `NineCount.Hush` (`Hushed`) | `Scripts/Core/BellService.cs` |
| The views | `BellView`: nine ticks round the dais (r 6.0, from the top clockwise; `NineCount.BeatsLit`), the ninth swelling ember through the breath; his breath as the warning (the dais's glow and ring from `BreathProgress`); the hushed pillar's strip drawn hollow (grey) with a brass mute on the pillar from the moment it is chosen; his wave drawn across the hushed strip. `NineView` (new): nine dots over him, lit with the count | `Scripts/UI/BellView.cs`, `Scripts/UI/NineView.cs` |
| His lines | `BossBark`: `bark.choirmaster_nine.spawn` / `.telegraph` / `.death` - section 2.7's English and Turkish drafts (Biz farklı hatırlıyoruz. / Dokuzuncu vuruşta—diz çök. / Biz... on kişiydik.) and his name (`enemy_choirmaster_nine.name`, Koro Şefi Dokuz) in `Strings.txt`; `BossBarkView` says his telegraph line with the first breath of each phase (not with a downbeat) and his spawn line again as he crosses half his health | `Scripts/Art/BossBark.cs`, `Scripts/UI/BossBarkView.cs`, `Resources/Localisation/Strings.txt` |
| Telemetry | `nine_toll` as each of his waves ends (in place of `bell_toll` for his tolls): `toll` (his n-th this fight), `phase`, `hushed` (pillar, -1), `hero` (`struck` in the open / `hushed` / `outside` / `sheltered` / `none`), `hero_paid`, `boss_struck`, `boss_paid`, `enemies_struck`, `enemies_killed`, `downbeats` and `downbeat_hits` since his last toll, `floor_clock`, the hero's health | `RunTelemetry.RecordNineToll`, `RunTelemetryBridge.WatchNine`, `CombatSetup` |

### 14.3 Parity with the simulation

Every product the scene and the simulation share goes through one never-inlined body: `ChoirmasterRule.DownbeatDamage`,
`TollDamage`, `TollReach` (through `BellClock.ReadConducted`), `HushedPillar`, `BellRule.Pay`, `WardenRule.BlowShare` and
`GateWeaponMultiplier`, `MyrrRule.InSnare` / `AtHerFeet` / `HoldsHook`; no float is rounded to an int anywhere in his
fight. The count is the same `NineCount` at the rule's defaults (`ChoirmasterLevers`, the simulation's `NineLevers` null),
stepped where the slam clock steps, before the bell's frame - as `StepWarden` runs before `StepNewFloor`: a toll rung on a
frame runs its front from that frame's bell step on both sides. `NineSceneTests` holds the assets to the simulation
(room for room through `FoundrySimulationSceneValueTests.AssertFloor`, the share and scales through `LaterFloorLevers`).

Two differences, both the scene's existing rules: the scene's bell stops when the horde goes (M1, docs/66 9.4), so his last
wave after his fall is cut where the simulation lets it run to the walls - the floor's own bell and ash stop the same way,
and the lead accepts it (the review of 2026-12-10, 15.8); and the toll on a hero is a hazard's blow with no
attacker (the floor's `IsTollingHero`), so a hero it fells was logged as `bell_toll`, the simulation's `nine toll` - since
15.8 it is logged as `nine_toll` (`BellService.NineKillerId`).

### 14.4 Choices where the brief left room (each the lead's to overturn)

- *The greybox look is a procedural `EnemyLook`* (the placeholder pixel pipeline every enemy had before its painted set),
  not a tinted Warden: it reads as a different, taller figure with a baton at phone size, flashes and bobs with the
  existing machinery, and N3's painted set replaces it with one prefab field.
- *A branch of `WardenSlamService`*, not a `NineService` (section 2.5 allowed either): every reader of a gate boss's mark
  (the ring, the body's tell, the bark's placement, the dash hold) already follows the service.
- *The count is shown twice in the world* (the dais and over him), not on the HUD.
- *Only `floors-4-5.txt` plays him.* Section 2.8's `new-floor.txt` `choir` / `choir warden` words (M1's floor-1
  placement) are not built: floor 1's rooms come from the court's floor 1 (`FoundryRooms`), so Nine there would need
  floor 1's own share (`NineFloorOneShare` 9, blow 0.6, section 11.7); M1's greybox keeps the Warden.
- *The telegraph line rides his breath*, the spawn line is said again at half health (section 2.7); his downbeats say
  nothing.

### 14.5 The gate: nothing changes without the switch

Docs/65 2.5's gate as sections 9.8, 13.5 and 13.7: docs/62 12.6's command on 2 and 4 floors and P0a's Outworks probe
(the scripts `E:/bossshares-71/gate/gate.sh` / `compare.sh` copied to `E:/agent-n2/gate/` with their paths), from a binary
built at `lead-integrate-51` (`ee8e6a63`, a temporary `git worktree add` under `E:/agent-n2/`, removed after) and one built
at this step's code (`86ea61e0`): **15 of 17 files byte-identical** (2 floors: `foundry-batch.csv` 1,096,948 bytes,
`foundry-batch-floor2.csv` 137,739, `foundry-cohorts-floor2.csv` 533,288, `foundry-cohorts.md`, `foundry-gate.md`; 4
floors: the same five, `foundry-cohorts-floor3.csv` 501,424, `foundry-finale.csv` 361,145, `foundry-finale.md`;
`outworks-p0a.csv` 111,946 and `outworks-p0a.md`), the two `foundry-batch.md` differing only in the date line and the
`Wall s` column (2 lines each). The simulation's sources are untouched; the shared pure code this step changed
(`EnemyArt`, `BossBark`, `RunTelemetry`) only gained a look, three lines and an event the simulation never reads. In the
scene, without `floors-4-5.txt` the Choir's asset is never played (the shipped chain does not reach it), `BellService` and
`NineView` are not added, and every other gate boss reads the slam clock's own values through the service's new
properties.

### 14.6 Tests and checks

- EditMode (new): `NineSceneTests` (5): the Choir's gate holds his definition at the simulation's share and baton (the
  whole floor through `AssertFloor`); his definition is the simulation's body; his prefab is a greybox variant of the
  Warden's carrying `ChoirmasterNine`, the 50 % enrage and `EnemyLook.Choirmaster`, no painted set; the scene plays the
  rule's numbers, the simulation's defaults; only the Choir names him.
- PlayMode (new): `NineFlowTests` (3): with `floors-4-5.txt` a run from floor 4 reaching the Choir's gate meets him (out of G
  with two Mites at 3.5; the bell conducted from his walk-out, its own clock standing; his count frozen through the reveal;
  his spawn line; the first downbeat's ring at the hero's spot on his second beat's end, his baton held; the count on the
  dais and over him; his telegraph line with the first breath; the breath's glow); his tolls strike the hero in the open
  lane for `TollDamage` (14 %), spare it in the first pillar's shadow, strike it in the east chapel, strike him in the open
  for 0.03 of his maximum; in phase two the wave's end hushes the pillar the hero shelters behind (hollow, the mute shown,
  more than 5 s ahead) and his next toll strikes it there; `nine_toll` logged with `hushed`, `outside` and `boss_struck`; a
  frame of his fight - his count, the conducted bell, the dais, the ring, the lights over him - allocates nothing with a
  mark down, through his breath and while his wave runs.
- Changed: `NewFloorsPlacedSceneTests.ANewFloorIsTheSimulationsPlacedFloor` (the Choir against the simulation with Nine;
  the Observatory's stand-in unchanged), `NewFloorsPlacedFlowTests` (the climb meets Nine at the Choir's gate at 3.5, the
  bell conducted), `EnemyArtTests` and `EnemySpriteCacheTests` (the seventh look: 44 sprites), `BossBarkRuleTests` (his
  three lines, 12 in all).
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,641 passed**, none failed (no new CombatChecks
  test: `BossBarkRuleTests` gained his lines; the new tests are EditMode's and PlayMode's). `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj
  -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`: 0 errors, 0 warnings. `EnemyArtTests` (EditMode only) was
  also run once through CombatChecks with a temporary compile line (its 7 passed, the seventh look among them), then the line taken out. Six new `.meta`
  files, fresh random GUIDs.

Unity's gates (the lead's; no Unity in the worktree):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "NineSceneTests;NewFloorsPlacedSceneTests;NewFloorsPlacedTests;NineSimulationTests;ChoirmasterRuleTests;BellRuleTests;EnemyArtTests;BossBarkRuleTests;LocalisationTableTests;LocalisationTests;RunTelemetryTests;FoundrySimulationSceneValueTests;ClimbFloorContentTests;FloorThemeTests;WardenRuleTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "NineFlowTests;NewFloorsPlacedFlowTests;NewFloorsFlowTests;EnemySpriteCacheTests;BossBarkFlowTests;BossFeelTests;WardenLookTests;GateBossFlowTests;GateHoldFlowTests;WardenFlowTests;MyrrFlowTests;GlassRegentFlowTests;RiftbladeFlowTests;TelemetryFlowTests;FoundryRunEndFlowTests"

### 14.7 Doubts

- *Not run here*: every Unity test above. The flows were written against the code, not watched; `NineFlowTests` drives
  his count in real frames (a count is 675 frames), so the second flow (seven tolls) is long, and its tolls in the open lane
  rely on him walking into the open lane after the hero (he is asserted struck at least once in up to four tolls there).
- The prefab variant was written by hand from Myrr's (the same local file ids, which Unity derives from the base's), with
  `_look` set to the appended value 6 and `_paintedArt` cleared; Unity has not imported it here.
- The em dash in "On the ninth beat—kneel." is the first in the string table; the HUD font's glyph for it is not checked
  here (`BossBarkFlowTests.EveryLineFitsItsPlateInTurkish` lays every line, his included).
- The scene's bell stops with the horde, so his last wave after his fall does not run on (14.3, accepted by the lead); the
  hero's toll death was logged as `bell_toll` (`nine_toll` since 15.8).
- The greybox's dots over him and on the dais are flat discs, not art; N3's model carries the chest lights.

## 15. A2 as built (2026-12-10)

Step A2 of section 3.8 on `lead-integrate-52` (`8945fde9`: N2 and A1b merged), after the owner's answers (section 8: every
recommendation, the permanent squeeze, "Then let it be dark."): **the Starved Astronomer in the scene as a greybox**, at
the placed Observatory's gate behind `development/floors-4-5.txt` (section 13), in the Warden stand-in's place at the
simulation's share. His sun spot, his lens (its turn, the focus, the dwell, the walls' shadows, the spacing of his
landings, phase two's flare and reversal), his sextant's hold and the called tide run through the bodies A1 and A1b built
and the simulation calls. No setting, package or art-direction file changed; the simulation's sources are untouched
(15.5). Data outside the repository: `E:/agent-a2/`.

### 15.1 Turning it on

As section 13.1 (a development APK, then `floors-4-5.txt` holding `on`): floors 1-3 as shipped, the Choir as floor 4, the
Observatory as floor 5. A start on floor 5 (the map choice's fifth card, once floor 4 is cleared) reaches his gate in one
floor. What the owner sees at the Observatory's gate (The Dome): a gaunt grey-robed figure with a brass telescope rising
over his head to a great lens walks out of G with two Cinder Mites and says "Do not look at the sun."; from then a
white-gold beam 6 long and 1.4 wide turns round him counter-clockwise (14 s a turn of turning time), a pale wedge with a
bright leading edge a second ahead of it. Standing in the light, the hero sees the beam brighten and widen and a gold disc
swell under its feet: 0.4 s after the light first rests on it, it burns (12 %); crossing it, the disc only flickers. Walls
(the dome, the stairs' posts, the telescopes) cut the drawn beam short, and a hero behind them is not struck. Every 6 s
(4 s in phase two) a gold ring (r 1.6) goes down where the hero stands and burns 1.2 s later (10 %); while it is down the
beam is a dim grey outline, still (the focus), and his first ring of each phase says "The lens has found you.". His
sextant (the Glass Rod's 5 every 1.8 s) is held from each ring to 1.5 s after its burn - never for a hero within 1.5 of him
as the ring went down (the Regent's violet feet ring round him pulses then) - and never within a second of the beam or the
ring landing. At half his health he says "Then let it be dark.", the floor's dashed line jumps to the called line at
y 35 and beats ember for 3 s, then the ash rises from wherever the floor's front stands at 2.5 units a second over the
middle terrace and holds: the hero below the line walks at 60 % and, once it holds, pays the floor's drain; the north
terrace stays dry. In phase two the beam turns faster (11 s), flares at each full turn (a ring round his lens, 1 s) and
turns back. As he falls ("It was bright... before we fed it.") the called line goes and the ash ebbs off the floor at
4 units a second, slowing but never draining. `development/new-floor.txt` (M1's floor 1 on the Observatory) is unchanged:
the Warden still stands in there (15.4).

### 15.2 What and where

| Piece | As built | Where |
|---|---|---|
| His definition | `Enemy_StarvedAstronomer` (`enemy_starved_astronomer`): 300, the Glass Rod (5 every 1.8 s, reach 1.7, initial delay 1 - the Glass Regent's weapon asset), walk 0.9, 50 gold / 10 experience - the simulation's `StarvedAstronomer` number for number | `Data/Enemies/` |
| His prefab | `StarvedAstronomer.prefab`, a variant of `ForgeWarden.prefab` (Myrr's and Nine's route: the Warden's machinery and its 50 % `EnrageBehaviour`), with the new `StarvedAstronomer` component and the greybox look: `EnemyLook.Astronomer` (appended, 7; `EnemyArt.DrawAstronomer`, 27 x 62 texels: a narrow grey star-chart robe with a few white stars, an ash-grey eye cloth with the light leaking through, long thin arms, a brass telescope from his back to a great lens over his head; the attack frame raises his right hand to the lens and the glass blazes), no painted set | `Prefabs/Enemies/`, `Scripts/Combat/StarvedAstronomer.cs`, `Scripts/Art/EnemyArt.cs` |
| The floor | `Floor_AshenObservatory`: The Dome's first enemy his definition (the two Mites kept), `_foundryGateHealthShare` **3.4** (`AstronomerGateShare`), blow and weapon scales 0 (the rule's own) - the simulation's floor 5 with `FoundryLevers.NewFloorAstronomer` | `Data/Floors/` |
| His fight | `WardenSlamService` (made `partial`; `WardenSlamService.Astronomer.cs`) keeps his fight for a gate boss carrying `StarvedAstronomer` (a branch, as Myrr's and Nine's): the Warden's clock tuned to `SpotEvery` / `SpotEveryPhaseTwo` / `SpotTelegraph`; his lens made once (`new LensSweep()`) and started each fight at `AstronomerRule.BearingTenths(him - hero)`; each running frame (frozen by the reveal and a choice), the simulation's `AstronomerStep` in its order: on `Marked` the ring at the hero's spot and his feet read (`MyrrRule.AtHerFeet`, `FeetReach` 1.5: `SextantFree`); on `Slammed` `MyrrRule.InSnare` (r 1.6) and `AstronomerRule.SpotDamage` at the floor's blow scale, him the source, then `LensSweep.Burnt`; `LensSweep.Advance(dt, phase two, the clock marked)`; `LensSweep.Strikes(ref memory, ref dwell, dt, hero, him, the floor's OpenMap, seconds since his sextant landed)` -> `AstronomerRule.BeamDamage` with no attacker (`IsBeamingHero`); his sextant `AstronomerRule.SextantHeld(clock.HoldsWeapon, SextantFree, since the beam, in the marked ring, clock.BlowDueIn, since the spot, SpacingSeconds)` on his `AttackController`. His sextant's landings are read off the hero's `Damaged` (him the source, not the spot's blow). `MarkRadius` is the spot's 1.6 for every reader of the mark | `Scripts/Core/WardenSlamService.cs`, `WardenSlamService.Astronomer.cs` |
| The called tide | `AshTideService`: as he walks out `PrepareCall` (a `CalledTide` on the floor's `AshTide`; the view builds then); at half his health `CallTide` at the floor's clock as the service last read it (the simulation's rule clock as `StepWarden` reads it); from the call the slow is `CalledTide.InAsh` and the drain `CalledTide.Drains` through the hero's one `AshExposure` (the floor's own ash always, the called ash only once it holds); at his fall (or the run's end) `ReleaseTide`: the called front ebbs on a clock of its own from the floor's last reading (the floor's horde and clock go with him), slowing, draining nothing. `CalledPhase`, `CalledFrontY`, `HeroInCalledAsh`, `IsCalledDrain` (run_end's `called_ash`) | `Scripts/Core/AshTideService.cs` |
| The views | `LensSweepView` (new): the beam a strip in his lens's white-gold (`#FFE8A3`) along `LensSweep.UnitX` / `UnitY` to its reach, `HalfWidth` either side, each vertex at its ground's height, stopped at the first solid cell (`OpenMap.SolidBetween`; view only), a dim grey outline while dark; the dwell as the beam widening (up to x1.35) and brightening and a gold disc swelling under the hero (`HeroDwell / DwellSeconds`); the wedge (`WedgeTenths` in `NextDirection`, a fan from the table's units) with a bright leading edge; the flare ring round his lens (`Flaring`, `FlareProgress`). `AshTideView`: the called line (ember, beating through the call's warning, the floor's lines hidden) and the called ash's cells from the floor's farthest reach to y 35, drawn to `CalledFrontY` through the rise, the hold and the ebb. `WardenSlamView`: his ring at r 1.6 in white-gold; the Regent's feet ring round him, pulsing through a beat that found the hero at his feet (no windup raised then) | `Scripts/UI/LensSweepView.cs`, `AshTideView.cs`, `WardenSlamView.cs` |
| His lines | `BossBark`: `bark.starved_astronomer.spawn` / `.telegraph` / `.death` / `.phase_two` - section 3.7's English and Turkish drafts (Güneşe bakma. / Mercek seni buldu. / Parlaktı... biz onu beslemeden önce.) and section 8's half-health line "Then let it be dark." (O hâlde karanlık olsun., a draft); his name (`enemy_starved_astronomer.name`, Aç Gökbilimci) in `Strings.txt`. `BarkMoment.PhaseTwo` appended (his alone; `BossBarkMemory` says it once); `BossBarkView` says it as he crosses half his health; the telegraph line rides the first spot of each phase as the Warden's does | `Scripts/Art/BossBark.cs`, `Scripts/UI/BossBarkView.cs`, `Resources/Localisation/Strings.txt` |
| Telemetry | `lens_pass` as each pass of the lit beam over the hero closes: `pass` (its number in his fight), `phase`, `outcome` (`struck` / `escaped`: in the light, left before the dwell / `shaded`: every frame behind a wall / `spent`: its pass already spent), `dwell` (the longest), `in_ash`, `hero_paid`, `floor_clock`, the hero's health. `called_tide` as his fight ends with the tide called: `called_at`, `walk_north` (seconds from the call to the hero north of the line, -1 never), `hero_seconds` and `held_seconds` in the called ash alone, `ticks`, `drained`. `astronomer_fight` as his fight ends: `fell`, `seconds`, `phase_two_at`, `spots`, `spot_hits`, `feet_spots`, `passes`, `beam_hits`, `beam_escapes`, `beam_shaded`, `sextant_hits`, `sextant_feet_hits`, `reversals`, `called`. `run_end.killed_by`: `lens_beam` for the beam, `called_ash` for the called ash's drain (the floor's own stays `ash_tide`), his id for the spot and the sextant | `RunTelemetry.RecordLensPass` / `RecordCalledTide` / `RecordAstronomerFight`, `RunTelemetryBridge.WatchAstronomer`, `CombatSetup` |

### 15.3 Parity with the simulation

Every number is `AstronomerRule`'s at the default `AstronomerLevers` (the simulation's `FoundryLevers.AstronomerLevers`
null), through the one never-inlined body each the simulation calls: `BearingTenths`, `TurnRate` / `StepTenths` (the
angle in whole tenths, its remainder carried), the table's `BeamUnitX` / `BeamUnitY` (built once, its checksum
`4c787dc5` asserted in EditMode by `AstronomerSceneTests` as well as `AstronomerRuleTests`), `InBeam` (`RegentRule.InLane`),
`Shaded` (`OpenMap.SolidBetween`), `Spaced`, `SextantHeld`, `SpotDamage`, `BeamDamage`, `MyrrRule.InSnare` / `AtHerFeet`,
`WardenRule.BlowShare`, and `CalledTide`'s `InAsh`, `Drains`, `CalledFrontY`, `Phase`. No float is rounded to an int in his
fight but the beam's step inside `StepTenths` (`(int)(float)(want + .5f)`). The clock, the lens and the strike are stepped
where the slam service steps (order -40, after the encounter, before every attacker), as `StepWarden` runs before the
simulation's enemies; the call reads the floor's clock as the ash service last read it, as `AstronomerPhaseTwo` reads
the rule clock before `StepNewFloor` adds the frame. `AstronomerSceneTests` holds the assets to the simulation (room for
room through `FoundrySimulationSceneValueTests.AssertFloor`, the share and scales through `LaterFloorLevers`).

Three differences, each the scene's: the dwell and the spacing are summed in scaled frame seconds (`Time.deltaTime`,
`Time.time`) where the simulation sums its fixed step; the called ash's ebb after his fall runs on the service's own clock
(the scene's floor clock stops with the horde at his fall, the simulation's rule clock runs on) - it drains nothing either
way; and his sextant's landing was read off the hero's damage (him the source) where the simulation counts its
`EnemyAttack` - since 15.8 it is read off his own attacker's `Struck`, every swing at the hero, as the simulation's.

### 15.4 Choices where the brief left room (each the lead's to overturn)

- *"Then let it be dark." is his half-health line*, said as he calls the ash (section 8's answer 6 and 12.8 item 3 say
  half health; the brief named it his fall line). His fall keeps section 3.7's "It was bright... before we fed it.".
  Moving it to his fall is one line in `BossBarkView` and the table's note.
- *A branch of `WardenSlamService`* (in a partial file of its own), not an `AstronomerService` (section 3.5 allowed
  either): every reader of a gate boss's mark already follows the service, as for Myrr and Nine.
- *The dwell is drawn twice*: the beam brightening and widening, and a disc under the hero. Both are the greybox's; A3's
  art may keep one.
- *The beam's quad stops at the first solid cell* (12.11.6 item 3) by a bisection of `OpenMap.SolidBetween` from his lens
  (six steps, a fiftieth of the reach): the view's, not the rule's.
- *The called ash slows during its ebb* (the hall's full width under the ebbing front), drains nothing; the floor's own
  tides stop with the horde at his fall as they do for the stand-in.
- *Only `floors-4-5.txt` plays him.* Section 3.8's `new-floor.txt` `observatory` / `observatory warden` words (M1's floor-1
  placement) are not built, as N2 did not build Nine's: floor 1's rooms come from the court's floor 1, so he would need
  floor 1's own share (`AstronomerFloorOneShare` 9, unfitted).
- *Telemetry*: `lens_pass`, `called_tide` and an `astronomer_fight` summary (the spots and the sextant), not section 4's
  per-move `boss_move`.

### 15.5 The gate: nothing changes without the switch

Docs/65 2.5's gate as sections 9.8, 13.5, 13.7 and 14.5: docs/62 12.6's command on 2 and 4 floors and P0a's Outworks
probe (the scripts `E:/agent-n2/gate/gate.sh` / `compare.sh` copied to `E:/agent-a2/gate/` with their paths), from a
binary built at `lead-integrate-52` (`8945fde9`; its sources exported with `git archive` to `E:/agent-a2/before/`, removed
after - the same sources a temporary worktree would hold, without its checkout) and one built at this step's code
(`9b2d4ccc`): **15 of 17 files byte-identical** (2 floors: `foundry-batch.csv` 1,096,948 bytes, `foundry-batch-floor2.csv`
137,739, `foundry-cohorts-floor2.csv` 533,288, `foundry-cohorts.md`, `foundry-gate.md`; 4 floors: the same five,
`foundry-cohorts-floor3.csv` 501,424, `foundry-finale.csv` 361,145, `foundry-finale.md`; `outworks-p0a.csv` 111,946 and
`outworks-p0a.md`), the two `foundry-batch.md` differing only in the date line and the `Wall s` column (2 lines each).
The simulation's sources are untouched; the shared pure code this step changed (`EnemyArt`, `BossBark`, `RunTelemetry`)
only gained a look, four lines, a bark moment and three events the simulation never reads. In the scene, without
`floors-4-5.txt` the Observatory's asset is never played (the shipped chain does not reach it), `AshTideService` and
`LensSweepView` are not added, and every other gate boss reads what it read: the service's new branch keys on the
`StarvedAstronomer` component, the ash service's on a called tide only he makes ready, the killers' new ids on flags only
his fight raises.

### 15.6 Tests and checks

- EditMode (new): `AstronomerSceneTests` (6): the Observatory's gate holds his definition at the simulation's share with the
  rule's own blow and sextant (the whole floor through `AssertFloor`, `LaterFloorLevers`, the spot's and beam's pay); his
  definition is the simulation's body; his prefab is a greybox variant of the Warden's carrying `StarvedAstronomer`, the
  50 % enrage and `EnemyLook.Astronomer` (7), no painted set; the scene plays the rule's numbers, the simulation's
  defaults, the beam's table to its checksum and the called tide's on the floor's ash; the view's beam stops at the
  north-west telescope's face; only the Observatory names him.
- PlayMode (new): `AstronomerFlowTests` (4): with `floors-4-5.txt` a run from floor 5 reaching the Observatory's gate meets
  him (out of G with two Mites at 3.4; his clock the spot's, his lens pointing away from the hero and still through the
  reveal, the called tide made ready; his spawn line; the first spot's ring at the hero's spot, the lens dark, his sextant
  held, his telegraph line; out of the ring nothing burns and the lens relights where it stopped, its wedge shown); the
  beam spares a hero crossing it back (0.29 s in the light, the pass logged `escaped`), never strikes a hero standing in
  its lane behind a wall (40 frames, the dwell held at 0, the light drawn short of the hero), strikes a hero standing in it
  once its light has rested 0.4 s, for 12 %; at half health his line, the called line ember through the warning (the
  floor's lines hidden), the ash rising and holding at y 35 (drawn to it over the middle terrace), the hero there slowed
  and drained, the north terrace dry; at his fall it ebbs off the floor draining nothing (`called_tide`,
  `astronomer_fight` logged); a frame of his fight - the clock, the lens and its strike, the beam's view, the spot's ring,
  the ash's frame and view - allocates nothing with the beam sweeping, its light resting on the hero, a spot down and the
  called tide rising.
- Changed: `NewFloorsPlacedSceneTests.ANewFloorIsTheSimulationsPlacedFloor` (the Observatory against the simulation with
  the Astronomer), `NewFloorsPlacedFlowTests` (the climb meets him at the Observatory's gate at 3.4, his lens turning),
  `NineSceneTests.OnlyTheChoirNamesNine` (the Observatory's gate names its own boss), `EnemyArtTests` (the eighth look's
  size and materials) and `EnemySpriteCacheTests` (eight looks: 50 sprites), `BossBarkRuleTests` (his four lines, 16 in
  all; `PhaseTwo` his alone and said once).
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,644 passed**, none failed (no new CombatChecks
  test: `BossBarkRuleTests` and `EnemyArtTests`, both compiled there, gained his lines and look). `dotnet build
  Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`: 0 errors,
  0 warnings (and so on `lead-integrate-52` untouched, before this step). Seven new `.meta` files, fresh random GUIDs, each
  found once.

Unity's gates (the lead's; no Unity in the worktree):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "AstronomerSceneTests;AstronomerRuleTests;AstronomerSimulationTests;NineSceneTests;NewFloorsPlacedSceneTests;NewFloorsPlacedTests;EnemyArtTests;BossBarkRuleTests;LocalisationTableTests;LocalisationTests;RunTelemetryTests;FoundrySimulationSceneValueTests;AshTideRuleTests;AshenObservatoryTests;OpenMapTests;WardenRuleTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "AbilityFlowTests;AstronomerFlowTests;NewFloorsPlacedFlowTests;NewFloorsFlowTests;NineFlowTests;EnemySpriteCacheTests;BossBarkFlowTests;BossFeelTests;WardenLookTests;GateBossFlowTests;GateHoldFlowTests;WardenFlowTests;MyrrFlowTests;GlassRegentFlowTests;RiftbladeFlowTests;TelemetryFlowTests;FoundryRunEndFlowTests"

### 15.7 Doubts

- *Not run here*: every Unity test above. The flows were written against the code, not watched. `AstronomerFlowTests`'
  beam flow places the hero each frame relative to where he stands and where the beam points; its wall part searches each
  frame for a point in the lit lane behind a solid cell within the reach, parking the hero in the centre stairway between
  the stairs' posts (he follows it there) - it relies on him and the beam coming round to a post or the dome inside its
  two minutes of real time.
- The prefab variant was written by hand from Nine's (the same local file ids), with `_look` 7 and `_paintedArt` cleared;
  Unity has not imported it here.
- The called tide is called at the floor's clock as the ash service last read it (a frame behind the encounter's), as the
  simulation reads its rule clock; a call refused because the floor's clock is not running that frame (no horde) would
  leave him without a squeeze for the fight.
- The felt row (12.11.5: first-card struck 0.40 a fight) is the lead's to read again on the phone with the beam and its
  dwell drawn; the greybox's wedge (25 degrees, pale) and the dwell's disc are the levers the lead named, not a shorter
  dwell.
- The Turkish half-health line "O hâlde karanlık olsun." is a draft for the owner.

### 15.8 The review's fixes (2026-12-10)

A read-only review of N2 and A2 found five faults in the two gate bosses' scene code; each was checked against the code
and fixed on `bd93422c` (A2 on N2). With the development switches off nothing of play changes: the new hook closes only
accounts that the frame after would have closed, the sextant's branch keys on the Astronomer, the new killer id on his
toll, and the views' new condition on a run already over.

1. **A death to either boss lost his telemetry.** The hero's death ends the run inside the blow (`CombatSetup.OnHeroDied`,
   `Run.End`), and `RunTelemetry` closes on `Run.Ended`; the Astronomer's fight (`lens_pass`, `called_tide`,
   `astronomer_fight`), the running bell wave's account (`bell_toll`, `nine_toll`) and the open ash tide (`ash_tide`) were
   closed on the next frame, after the log had stopped. Now `RunState.Ending` is raised once, before the outcome is set
   and before `Ended` (an `End` called from inside it is ignored), and `CombatSetup.CloseRunningAccounts` closes, in this
   order, the Astronomer's fight (`WardenSlamService.CloseOnRunEnding`: the open pass, the called tide's release, the
   fight's account), the bell's running wave (`BellService.CloseOnRunEnding`: `Tolled`) and the ash's open tide
   (`AshTideService.CloseOnRunEnding`: `TideEnded`) - each then finds nothing to close on the next frame, so nothing is
   logged twice, and `run_end` stays the run's last line. So that the account a death closes is whole, the killing blow's
   own share is written before it lands: the beam's pass (`WatchPass` before the strike, so a felling pass reads
   `struck`), the toll's `HeroPaid` (both the floor's and his), the drain's tick into `TideDamage` / `CalledTicks` /
   `CalledDrained`. Enemies a felling wave strikes later in the same frame are not in its account. A run that ends in
   victory or extraction with a wave or a tide running now logs it too. The floor's own bell and ash gaining their last
   record at a death is intended.
2. **The sextant's spacing counted landed damage in the scene, every swing in the simulation.** The landing was heard on
   the hero's `Health.Damaged`, which a hit turned by the Phase Dash guard or wholly absorbed by a ward never raises; the
   simulation marks it on every swing of its `EnemyAttack`. Now `WardenSlamService` hears his own attacker's
   `AttackController.Struck` (subscribed as he becomes the gate boss, given up as the gate boss changes and in
   `OnDestroy`); `AstroSextantHits` (`astronomer_fight.sextant_hits`) counts his swings that reached the hero, turned or
   warded ones included, as the simulation's count does. `SextantLandedAt` exposes the landing the beam's spacing reads.
   A swing that fells the hero is heard after the run has ended (`Struck` follows the blow), so it is not in the fight's
   count.
3. **Nine's toll kills were logged as `bell_toll`.** `CombatSetup.OnHeroDamaged` names `BellService.NineKillerId`
   (`nine_toll`) when the toll on the hero is his (`Bell.TollIsNine`), as `lens_beam` and `called_ash` name the
   Astronomer's. The killer ids live on the services (`RunTelemetry` has no list of them; no test listed them).
4. **The lens and Nine's count stayed drawn behind the result screen.** `LensSweepView` and `NineView` hide when the run
   has ended (`WardenSlamService.RunEnded`), as the service withdraws the mark.
5. **Nine's body raised its windup through a free beat.** `WardenSlamView.OnMarked` raises no windup for Nine when his
   baton is free (`KeepsCount && BatonAtHisFeet`), as for the Astronomer's free sextant.

Not fixed, by the lead's decision: Nine's last wave is cut short after his fall in the scene (14.3).

Tests (written for the lead to run; no Unity in the worktree):

- EditMode: `RunEndTests.EndingIsRaisedOnceBeforeTheOutcomeAndBeforeEnded` (also in CombatChecks).
- PlayMode: `AstronomerFlowTests.TheBeamThatFellsTheHeroLogsHisFightBeforeTheRunsEnd` (in phase two, the hero left a
  hundredth of a point the frame before the beam's dwell is full: `lens_pass` (struck), `called_tide`,
  `astronomer_fight` (fell false), `run_end` (killed_by:lens_beam) in that order; the lens hidden behind the result);
  `AstronomerFlowTests.ADashTurnedSextantSwingStillSpacesTheBeam` (guarded at his feet: his swings land nothing, each is
  counted and `SextantLandedAt` is the swing's time); `NineFlowTests.HisTollThatFellsTheHeroIsLoggedAsHisBeforeTheRunsEnd`
  (the frame before his wave's front reaches the hero in the open lane: `nine_toll` (struck) before `run_end`
  (killed_by:nine_toll); his count hidden behind the result); `NewFloorsFlowTests.TheBellsTollThatFellsTheHeroIsLoggedBeforeTheRunsEnd`
  (M1's Choir: `bell_toll` (struck) before `run_end` (killed_by:bell_toll)).
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,645 passed** (1,644 before; the new `RunEndTests` test is compiled there); `dotnet build
  Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`: 0 errors,
  0 warnings.

Unity's gates:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "RunEndTests;RunTelemetryTests;AstronomerSceneTests;NineSceneTests;NewFloorsPlacedSceneTests;FoundrySimulationSceneValueTests;AstronomerSimulationTests;NineSimulationTests"
    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "AbilityFlowTests;AstronomerFlowTests;NineFlowTests;NewFloorsFlowTests;NewFloorsPlacedFlowTests;TelemetryFlowTests;FoundryRunEndFlowTests;RunResultTests;GateBossFlowTests;WardenFlowTests;MyrrFlowTests;GlassRegentFlowTests;RiftbladeFlowTests;BossFeelTests;WardenLookTests;PitEruptionFlowTests"

Doubts: the three death flows lower the hero's health a frame or two before the blow (a sourceless wound, through its
armour), so a horde enemy's bite in that window would name another killer; the Mites beside the boss are felled first.

## 16. N3 as built: Choirmaster Nine's painted set (2026-12-12)

The owner's design sheets (ChatGPT, `ArtDirection/2026-12-12/choirmaster-nine-01` and `scatter-and-turnarounds-01`) became
a script-built, rigged toon model, made by the owner's ChatGPT in two rounds to the lead's briefs (`TASK.md`, `TASK-2.md` in
`ArtDirection/2026-12-12/choirmaster-nine-blender-01`, untracked; the script also at `Tools/ArtReview/BuildBlenderChoirmaster.py`).

- **The set.** `Art/Characters/ChoirmasterNine`, 66 sprites on the Warden's contract: ten poses in both facings and both
  phases, 20 flashes, a fall of four beats (struck, knee, topple, down). Phase two lights the pipes, the nine mouths and the
  board seams; the silhouette does not move. Packed by `Tools/ArtReview/PackBossSprites.py --boss nine`, which takes finished
  sprites and adds the rects, the fall's contact shadows, the .metas and the `EnemyArtSet`. Android 5.33 MiB (he is the
  widest boss: the pipes, both arms, the baton).
- **The prefab.** One field: `ChoirmasterNine.prefab`'s `_paintedArt`. `EnemyLook.Choirmaster` stays under it.
- **The count over him** (`NineView`) stands `Clearance` past the set's `VisualTop`, over the taller figure's bar.
- **Checks.** `DeliveredBossArtSetTests` (the contract, the scale, no #FF5A3C, the import and the budget); `NineFlowTests`.
  Stills: `Run-NewFloorBossProof.ps1 -Boss Nine` (TestResults/new-floor-boss).
- **Open.** Not played on a phone. The Choir itself is still the greybox floor, so he stands on a grid.

## 17. A3 as built: the Starved Astronomer's painted set; both bosses' own light (2026-12-12)

Made as Nine's (section 16), in one round to the lead's brief (`TASK.md` in
`ArtDirection/2026-12-12/starved-astronomer-blender-01`, untracked; the script also at
`Tools/ArtReview/BuildBlenderAstronomer.py`). The folder came without its REPORT.md, so the lead measured the delivery: 46
frames, nothing cut off (24 px to the nearest edge), phase two on the same silhouette, no #FF5A3C, the front idle's mean
luminance 0.365 (asked 0.30-0.36; the test's ceiling is 0.38).

- **The set.** `Art/Characters/StarvedAstronomer`, 66 sprites on the Warden's contract, packed by
  `Tools/ArtReview/PackBossSprites.py --boss astronomer`; Android 4.71 MiB, `VisualTop` 2.471. The robe is layered panels on
  their own bones. Phase two lights the lens, the joints and the robe's stars.
- **The prefab.** One field: `StarvedAstronomer.prefab`'s `_paintedArt`. `EnemyLook.Astronomer` stays under it.
- **Their own light.** `BossFeelView` laid the Warden's ember over both new bosses through every tell, phase two and the fall:
  it turned the indigo robe brown-orange, next to the telegraph's colour (on Nine's brass it passed unseen). `LightOf` gives
  Nine lamplight brass and the Astronomer a pale starlight with white-gold sparks; the Warden, the Regent and Myrr keep theirs.
- **Stills.** `NewFloorBossCapture` now frames the phone's zoom; before, it kept the test window's, which cut the bosses off.
- **Checks.** `DeliveredBossArtSetTests` (both bosses, and `HisTellGlowsInHisOwnLightNotTheWardensEmber`), `AstronomerSceneTests`.
- **The second delivery, the same evening.** The set above was packed from a build ChatGPT had not finished. The final one came
  with its REPORT.md and replaces it: the dark lens has a glass highlight, the lit one blooms a little less, and the sextant is
  turned in the strike so its arc shows from behind (it was edge-on). 28 of the 66 sprites changed; `VisualTop` and the walk did
  not. Android 4.68 MiB, the front idle 0.355.
- **Open.** Not played on a phone. The Observatory is still the greybox floor. The beam is drawn on the floor from his feet,
  not from the painted lens.

## 18. The rule clock follows the horde (docs/73 task 49, 2026-12-17)

docs/80 d1 found the simulation's new-floor rule ahead of the scene's. Its clock (the bell, the ash, the Husher's due time, the
Astronomer's call) stepped on every frame but a choice and the reveal, so it also ran through the Forge, the descent and the walk out of
the gate. The scene's `BellService` and `AshTideService` step on `EncounterController.FloorClockSeconds`, the horde's clock, which stands
still there. **`FoundryLevers.RuleClockFollowsHorde` is now on by default**: the simulation steps the rule only on the frames the horde's
clock steps. Off, it is the rule clock every reading on this page before today was taken with. The default batch never meets the lever:
it is read only on a floor that plays a new floor's rule.

**The read.** `NewFloorsPlacedResearch`, `kept` (section 9) and `tiered` (section 10), the release roster, the four cohorts with typical
hands, seeds 1-400 (6,400 six-stage climbs a side). Before: a binary at main `0dc0a7b4`. After: this change. Paired by seed; 90 % CI from
10,000 resamples of seeds, both heroes of a seed together.

    FOUNDRY_SEEDS=400 FOUNDRY_PARALLEL=6 PLACED_VARIANTS=kept,tiered \
      dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorsPlacedResearch.TheSixStageClimb"

Floors 1-3 are the same run for run (3,200 of 3,200 a variant, every field of the CSV), so every change is floors 4-6's.

| Variant | Cohort | Climbs completed, of 800: before / after | Change, points (90 % CI) | Floor 4 / floor 5 cleared of reaching | The stand-in's fight, floor 4 ; 5 (the cohort's P50 s) | Floor 5's deaths to the rule (the ash) |
|---|---|---|---|---|---|---|
| kept | careful | 301 / 308 | +0.88 (-0.88 to +2.62) | 95.8 -> 97.0 % / 41.0 -> 41.4 % | 55.3 -> 57.5 ; 56.9 -> 56.6 | 32 -> 26 |
| kept | standing | 157 / 154 | -0.38 (-1.50 to +0.75) | 90.8 -> 91.0 % / 23.7 -> 23.2 % | 51.2 -> 52.1 ; 48.3 -> 48.2 | 0 -> 3 |
| kept | first-card | 162 / 156 | -0.75 (-2.38 to +0.75) | 95.2 -> 94.2 % / 24.8 -> 24.2 % | 52.1 -> 53.0 ; 52.3 -> 51.9 | 24 -> 24 |
| kept | clumsy | 160 / 168 | +1.00 (-0.12 to +2.12) | 90.2 -> 89.9 % / 44.8 -> 47.2 % | 52.8 -> 53.0 ; 57.3 -> 59.2 | 8 -> 17 |
| tiered | careful | 741 / 742 | +0.12 (-0.38 to +0.62) | 99.7 -> 99.7 % / 96.9 -> 97.0 % | 53.1 -> 54.6 ; 57.7 -> 57.4 | 5 -> 2 |
| tiered | standing | 665 / 663 | -0.25 (-1.12 to +0.62) | 98.6 -> 99.2 % / 92.4 -> 91.6 % | 49.6 -> 49.9 ; 52.3 -> 52.4 | 2 -> 1 |
| tiered | first-card | 641 / 645 | +0.50 (-0.50 to +1.50) | 99.9 -> 99.6 % / 93.7 -> 94.6 % | 50.2 -> 51.8 ; 54.1 -> 53.4 | 5 -> 8 |
| tiered | clumsy | 369 / 370 | +0.12 (-0.50 to +0.75) | 97.2 -> 98.0 % / 95.8 -> 95.4 % | 50.8 -> 51.3 ; 56.6 -> 56.8 | 3 -> 5 |

- **No cohort's completion moves measurably** on either variant: every CI holds 0. The largest points are the low-completing `kept`
  cohorts (+0.9 careful, +1.0 clumsy, -0.8 first-card), which carry the widest intervals. The floors' lengths move by 0-2 s.
- **The floor-4 gate fight is 0.3-2.2 s longer** in every cohort; floor 5's move -0.7 to +1.9 s. The likely cause is the bell: its clock
  no longer runs through the descent and the Forge, so its tolls fall at other moments of the fight, and a toll chips the stand-in
  (`BellRule.BossShare`). Not traced.
- **The ash's deaths on floor 5** move in both directions, all of them small counts.
- **The lead's earlier read** on seeds 1-400 (careful -0.12, clumsy +0.25 points) sits inside these intervals. This read is on main
  `0dc0a7b4`'s code.
- **Not re-read**: M2's floor-1 greybox (`FoundryLevers.NewFloor`, `NewFloorsResearch`), which reads the lever too; the whole climb
  (docs/77), whose re-read with the lever on is docs/82's "today".

**Tests** (`Tools/CombatChecks/CodeReviewCoreTests.cs`):
- `TheBellsClockIsTheHordesWithTheLever` now pins the default (on) and reads the Choir's first toll at the default.
- `WithoutTheLeverTheRuleClockRunsAhead` turns the lever off by name, so the old reading stays one switch away.

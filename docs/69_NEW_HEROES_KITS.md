# 69 - Three new heroes: the Bastion, the Voltwright and the Beaconkeeper (kits designed and measured, 2026-12-06)

The owner asked for characters for the three weapons without one ("Diğer silahların da karakterlerini yapalım"): the
brief and the approved look are `docs/research/2026-12-06_yeni_karakterler_chatgpt_TR.md`. This document designs their
gameplay kits and measures them in the foundry simulation, as docs/46 did for Nix Vane:

- **the Bastion, Orr Bramm** (docs/44 section 2.4), the Cinder Saw: the tank who stands in the crowd and grinds it with
  its halo;
- **the Voltwright, Tess Coil** (docs/44 section 2.5), the Magma Mortar: the artillerist who breaks crowds from range;
- **the Beaconkeeper, Sable Quill** (new), the Forge Bow: the hunter who picks off elites and bosses from range.

**Status 2026-12-06: pure rules and the simulation only.** Nothing in the scene plays them: no asset, no roster entry, no
scene code. Their rules are pure bodies in `Scripts/Combat` (`BastionRule` and `RetortState`, `VoltwrightRule`,
`BeaconkeeperRule` and `KindleState`), and the foundry simulation plays them through those bodies behind research levers
(`DescentSimulation.NewHeroes.cs`); a later agent wires the scene (section 8), three others build the Blender art. The
default batch is byte-identical (section 7). Every number is on docs/56's exploration seeds; no confirmation block was
read.

**Status 2026-12-07: built in the scene behind a development switch each** (section 11, "Built in the scene"):
`development/bastion.txt`, `voltwright.txt` and `beaconkeeper.txt` put Orr Bramm, Tess Coil and Sable Quill on the phone's
roster with skill 1 and the passive, their own art (docs/68) and a greybox look for the kits. The Bastion's plate is 11
armour there (25 above; the lead's call, section 11.4). Without the files every run is as shipped.

**Status 2026-12-08: the Bastion's and the Beaconkeeper's skills 2 and 3 built** (section 12): Groundbreak and Halo Cast,
Piercing Volley and Scatter Shot in the scene and the simulation through shared bodies, behind the hero's file and docs/57's
`development/skills.txt`; the default batch byte-identical.

**Status 2026-12-08: Tess's skill 2 designed and measured, research only** (section 13): the **Barrage** - three of the
Mortar's own shells at once on the densest point within its reach, every 12 s (`BarrageRule`, the research's `barrage`
word) - with Coil Anchor moved to skill 3: on seeds 1-2000 the clumsy climb +7.15 (today's roster) and +9.05 (all six)
points, the careful gate fights within a second; recommended for the scene build. The default batch byte-identical.

**Status 2026-12-09: Tess's skills 2 and 3 built** (section 14): the Barrage and Coil Anchor in the scene and the
simulation through shared bodies (`BarrageRule.Densest`, `SigilZone`, `SkillFootwork.Anchors`), behind
`development/voltwright.txt` and docs/57's `development/skills.txt`; Ground Out dropped; the default batch byte-identical.

## 0. The short version

| | The Bastion, Orr Bramm | The Voltwright, Tess Coil | The Beaconkeeper, Sable Quill |
|---|---|---|---|
| Signature | Cinder Saw (aura, 8 every 0.2 s within 2) | Magma Mortar (34 every 1.8 s at 4, blast 2.5) | Forge Bow (25 every 1.2 s at 5, every 4th x2) |
| Body | **130** health, walk **0.85**, plate **25** armour (**11** in the scene build, section 11.4) | **80** health | **90** health |
| Passive (on the signature alone) | **Retort**: what armour keeps off is banked; at **4** the Saw's next strike flares the bank **x8** onto every enemy in its circle | **Conductive**: every shell arcs to **2** more enemies within **3** of the blast's struck, **50 %** each | **Beacon**: the Bow aims at an elite or the boss in reach first; each shot on the same target **+15 %**, up to **4** stacks |
| Skill 1 | **Molten Guard**: +200 armour 3 s / 12 s (`Guard`) | **Overclock**: every weapon 60 % faster and +2 arcs, 4 s / 16 s (kind 7) | **Signal Flare**: 25 on the heaviest within 7, 10 round it, marked +30 % from her weapons 5 s / 12 s (kind 8) |
| A gate boss | takes half the flare; the pilot kites it | takes half an arc | takes half the kindling and the mark |
| Skills 2 ; 3 (proposals, measured 5.8) | Groundbreak (slam, daze, the bank cashed) ; Halo Cast (the halo thrown 5 units) - identity, little value | Coil Anchor (a slowing, shocking coil) ; Ground Out (a leap) failed - the Anchor proposed for skill 3 | Piercing Volley (an arrow through the line) ; Scatter Shot (a slowing ring) - Scatter Shot covers the crowd: clumsy climb 37 -> 59, both 76 |
| Unlock (proposal) | clear The Foundry after a Warden slam landed | clear the Vaults with five strikes that each fell three | clear the Gardens, its elite felled within 10 s (three elites until 2026-12-23) |
| Careful, the climb (fp ; hh) | 200 ; 200 | 200 ; 200 | 198 ; 189 |
| Clumsy, the climb (fp ; hh) | 200 ; 189 - the kindest | 183 ; 135 | 94 ; 37 - with Nix, the hardest |
| Careful gate fights, hh (s) | 39 ; 41 ; 37 | 36 ; 37 ; 36 | 35 ; 38 ; 36 |
| R_skill on the bosses | 1.00x | 1.10-1.18x | 1.05-1.11x |
| Weakness, where it shows | slow, no reach (and the plate is its kindness) | dies at the boss and up close in weaker hands | dies in the halls in weaker hands |

Beside them (same seeds, today's roster): the Vanguard's careful climb 200 ; 190 and clumsy 154 ; 63, its gate fights
42 ; 45 ; 44 s; Ilya 200 ; 200 and 176 ; 139, 39 ; 44 ; 42 s; Nix 200 ; 156 and 106 ; 40, 49 ; 55 ; 48 s.

- **Met:** careful clears at the Vanguard's or above; a clear weakness each, where the brief asked (5.5); the clumsy order
  sensible - the tank kindest, the hunter as hard as Nix (5.1); the elite quest (every elite within 30 s, none one-shot);
  the passive on the signature alone, measured against every weapon (5.7); the default batch byte-identical (7).
- **Not met: the gate's band.** Every new hero's careful fight is 35-41 s (the Vanguard's 42-45, Ilya's 39-44). On today's
  roster the loadout (three shared weapons, no weaker signature) costs the Saw's and the Mortar's heroes 3-4 s; Tess's
  Overclock takes 5 s more, Sable's aim and kindling 6-9 s; with every passive off the bosses they would still sit at
  38-42 s (5.2, 5.7). With all six on the roster the fights run long instead (6).
- **Flagged: the pool (section 6).** With all six on the roster the pool is empty: the Vanguard, Nix and Sable clear
  nothing (0 of 200 in every cohort), Ilya and Tess clear but fight the bosses 72-91 s. The next step's shared weapons are
  needed before the six ship together.

## 1. How the kits were built and read

**The lead's calls this design relies on** (the brief): each passive rides on its hero's signature weapon alone (as
Quicksilver Stride rides on the Daggers); three skills a hero in docs/57's pattern - skill 1 from the start, skill 2 opened
by floor 2's first clear, skill 3 by floor 3's; an unlock a hero in docs/44 section 6's spirit, proposed, not built.

**Identity, each against the three that exist.** The Vanguard is melee and armour that kites, Ilya the burning crowd
caster, Nix the fragile crit-and-bleed duellist with a dash. So:
- the Bastion is the one who does not kite: big, slow and armoured, it stands in the crowd, and what its armour keeps off
  comes back through the halo - more for a player who takes more hits;
- the Voltwright is the crowd breaker from range: the Mortar's blast already holds a crowd; her current carries it past
  the blast's edge, and her one button makes everything she carries fire faster; light and fragile when it closes in;
- the Beaconkeeper is the single-target hunter: her Bow finds the elite or the boss in a crowd and grows hotter the
  longer it stays on one target; she marks it for every weapon she carries; the crowd is what she is bad at.

**The rules, kept everywhere.** Pure bodies, one never-inlined body each where float arithmetic is shared (the stamina
lesson, docs/21): `BastionRule.Walk`, `Prevented`, `FlareDamage`, `OnGateBoss`; `VoltwrightRule.ArcDamage`,
`OverclockStep`, `OnGateBoss`; `BeaconkeeperRule.KindleExtra`, `MarkedDamage`, `OnGateBoss`. Nothing draws, nothing raises
to a power, and no float product is rounded to an integer anywhere. Enums are appended: `HeroPassive.Retort` 3,
`Conductive` 4, `Beacon` 5; `AbilityKind.Overclock` 7, `Flare` 8 (`AbilityRuntime.Skill` takes them; the Bastion's skill 1
is a `Guard`, docs/57's Iron Resolve body). A gate boss takes half of every passive's extra and of the flare's mark, as
docs/57's skills give it half their slow and heat (`SkillRule.GateBossSlowShare`, `GateBossHeatShare`): the boss's fight
stays the gate's.

**The simulation** (`DescentSimulation.NewHeroes.cs`): a `NewHeroKit` on `FoundryHero` and hooks in the frame that read
it, null for the Vanguard, Ilya and Nix, whose runs it leaves as they were. A passive's extra damage lands after its
weapon's strike as that weapon's work but no landing of its own (`KitLand`, as a wound's tick), so the weapon tables count
it with its weapon and the gate's landings do not move. The pilot presses each skill 1 by its own rule, every cohort that
uses the ability (the auto-farmer never), a reaction late with human hands (`PilotRealism`), never while the boss's reveal
holds the fight.

**The read** (`Tools/CombatChecks/NewHeroesResearch`, explicit): seeds 1-200 a hero, the whole climb (four floors: the
Forge Warden, the Glass Regent, Rootmother Myrr, the finale), every cohort - careful, standing, first-card, clumsy,
auto-farmer - and the careful pilot less its skill 1 (careful-no-ability, R_skill's denominator), frame-perfect and with
`typical` hands ("human hands"). Two rosters (section 6): **today's** - the roster `development/nix.txt` puts on the phone
(the Vanguard, Ilya, Nix: the Sword, the Staff and the Daggers are signatures) with the new hero joining it alone, so its
own weapon is a signature and its cards draw from the other two new weapons; and **all six**, where the pool is empty.
Read differences under about 10 of 200 as noise (docs/41).

## 2. The Bastion, Orr Bramm (the Cinder Saw)

"I can still hold." A half-living guardian built to protect workers, ordered later to protect the tower. Bell-shaped,
huge and heavy; its halo is the Cinder Saw.

### 2.1 The kit

| Part | As designed (`BastionRule`) | Swept (section 5.7) |
|---|---|---|
| Health | **130** (the Vanguard 100, Ilya 90, Nix 85): the most of the six | 120, 140 |
| Walk | **0.85** of the foundry's 3.5 units a second (2.98, `BastionRule.Walk`): the slowest; a Runner (3.0) catches it | 1.0 |
| Plate | **25 armour** on `HeroStats`' pool (a fifth off every hit bare, under the cards' and the gear's armour) | 0 |
| Passive - **Retort**, on the Cinder Saw alone | whatever the hero's armour keeps off a hit (the plate, the cards', the gear's, Molten Guard's; `Prevented`) is banked in the halo (`RetortState`); once **4** is banked, the Saw's next strike **flares**: every enemy inside its circle (2.0) takes the bank **x 8** on top of the strike (`FlareDamage`), the bank emptied; a gate boss half (`RetortBossShare`) | 6 x 4; on every weapon |
| Skill 1 - **Molten Guard** (`AbilityKind.Guard`) | **+200 armour for 3 s, every 12 s** (on the bare plate 225 armour: 69 % off), the Iron Resolve body (`HeroStats.SetGuardArmor`); what it keeps off feeds the retort like the plate's. The pilot presses it with **3** enemies within 2, after a blow that left it under **70 %**, or as the gate boss's blow comes due on it within the guard (`GuardsNow`) | +100 |
| The pilot | **holds its ground in the crowd** - no kite - while its health is at least **50 %** and no gate boss stands (`HoldsGround`); the gate boss it kites as every hero does | kites always; holds at the gate boss too |

**Why this shape.**
- **The passive reads the hero's own identity**, not the weapon's: the Saw already strikes every enemy in its circle five
  times a second. What only the Bastion has is the plate and the guard, so the retort turns hits taken into halo damage:
  the more the crowd presses, the more the halo returns (docs/40's "per 20 prevented, 12 retaliation"; docs/44's
  retaliation when it prevents damage). It grows with the hits taken: 1.2 % of the careful Bastion's damage, 3.3 % of the
  clumsy one's (5.7). The retort is the identity; the plate itself is what makes the Bastion kind (5.7's sweep).
- **On the Saw alone**: the flare lands on the halo's circle, the crowd the Bastion stands in. On every weapon it would
  burst on the Mortar's blast and the Bow's target too (section 5.7).
- **Molten Guard as skill 1, not Groundbreak**: the bible lists Molten Guard first, and the guard is what makes standing in
  the crowd survivable - and it feeds the passive. It is docs/57's Iron Resolve body (no new mechanic for the scene) with
  bigger, shorter, more frequent numbers: the tank's button, pressed in nearly every fight.
- **The slowness is the weakness**, with the halo's 2.0 circle: it cannot walk away from a Runner and cannot reach what
  stands off. Skill 3 answers it (2.3).
- **It kites the gate boss**: held at the boss's feet the Saw strikes it five times a second and every fight is 3 s
  shorter (36 ; 38 ; 36 s, section 5.7's "holds at the gate boss too"); the band is the gate's. In the first probe, holding
  everywhere, the fights were 37 s.

### 2.2 Skill 2 - Groundbreak (proposal, opens at floor 2's first clear)

- **Role and fantasy:** the halo driven into the floor - the crowd it holds is knocked flat, and everything the plate has
  banked goes out at once. It deepens the identity: the crowd in reach, the retort cashed at will.
- **Numbers:** every enemy within **2.5** takes **15 (scaled by the Saw's build, `SkillRule.Scaled`) plus the retort's
  whole bank x 8**, and is **dazed 1 s** (an elite too - the bible's "interrupt a Captain"; a gate boss never), **every 16
  s**. Built, it is the Forge Burst's circle with `SlowState.Daze` (the Rush's daze) and `RetortState.Cash`.
- **The autopilot:** timing cohorts with 3 enemies or an elite within 2.5; the clumsy on cooldown with any in reach.

### 2.3 Skill 3 - Halo Cast (proposal, opens at floor 3's first clear)

- **Role and fantasy:** the halo thrown along a line and back - the one reach the slow Bastion has. It covers the weakness.
- **Numbers:** **32 (the Saw's 8 x 4, scaled)** to every enemy within **0.9** of a **5**-unit line toward the heaviest elite
  or gate boss beyond the halo's circle (one capsule at the press, `SkillRule.OnPath`, as the Rush's strike; no projectile
  object, docs/42), **every 14 s**.
- **The autopilot:** timing cohorts on an elite or the gate boss between 2.0 and 5 units; the clumsy toward the nearest
  within 5.

### 2.4 Unlock (proposal, not built)

**"Not everything behind the shield is an enemy." - clear The Foundry after a Warden slam has landed on you.** docs/44
section 6 asked a slam survived and the Captain's Post shield plate inspected; the plate does not exist, and a slam taken on
the way to a clear is the same lesson ("I can still hold"). Checkable today: floor 1 cleared with `slam_hits` at least 1.
It needs no weapon: under the roster with the Bastion on it no one else carries the Saw (docs/63 section 19.3's lesson for
Nix's Daggers).

## 3. The Voltwright, Tess Coil (the Magma Mortar)

"Bad wiring. Worse intentions." The tower's impatient, brilliant electrical engineer, a coil pack on her back with a
short mortar barrel on top, and Pip, a spark, on the coil's tip.

### 3.1 The kit

| Part | As designed (`VoltwrightRule`) | Swept (section 5.7) |
|---|---|---|
| Health | **80**: the most fragile of the six | 70, 90 |
| Walk | the foundry's (3.5) | - |
| Passive - **Conductive**, on the Magma Mortar alone | every shell's target and every enemy its blast struck **conduct**; **2** arcs jump to the living enemy nearest any conductor within **3** units - never one already struck, each joining the conductors - each dealing **50 %** of the shell's landing (`ArcDamage`); a gate boss half (`ArcBossShare`) | 1 and 3 jumps; 70 %; on every weapon |
| Skill 1 - **Overclock** (`AbilityKind.Overclock`, 7) | for **4 s** every weapon Tess carries readies **60 % faster** (its cooldown ticks x 1.6, `OverclockStep`) and every shell arcs **2 more**, **every 16 s**. The pilot presses it with **3** enemies within the Mortar's reach, or the gate boss within it (`OverclocksNow`) | +40 %, +80 % |

**Why this shape.**
- **The arcs carry the blast past its edge**: the Mortar's 2.5 blast already holds the middle of a crowd; the current takes
  the stragglers and the next pack's front - the crowd breaker's reach. The bible's Conductive (a charge that chains) is
  the same idea with no status to show and track: the conductors are the blast's own enemies. Measured first as a chain
  from the shell's target alone (each link within 3 of the last), the arcs found an enemy in one shell of ten (0.9 % of
  her damage): the blast had struck everything that near.
- **On the Mortar alone**: on every weapon the Saw's five strikes a second would arc too (section 5.7).
- **Overclock as skill 1** (the bible's): a burst window for everything she carries, timed to a crowd - the artillerist's
  "fire for effect". It scales with the build by construction (a share of every weapon's rate).
- **Fragile up close**: 80 health and nothing in the kit that stops a crowd at her feet; skill 3 answers it (3.3).

### 3.2 Skill 2 - Coil Anchor (proposal, opens at floor 2's first clear)

- **Role and fantasy:** a coil spike driven into the floor; the crowd that walks over it is shocked and dragged. Crowd
  control from range, deepened (the bible's anchor that shocks).
- **Numbers:** a zone of **2.5** at her feet for **5 s**: every enemy inside walks **35 % slower** (a gate boss half) and
  takes **4 (scaled by the Mortar's build)** every 0.5 s, **every 20 s**. Built, it is docs/57's Flame Sigil body
  (`SigilZone`, `SlowState`), shocks in place of heat - a slow, never a pull (docs/57 3.2: `PackMotion`'s invariant).
- **The autopilot:** timing cohorts with 3 enemies or the gate boss within 2.5; the clumsy on cooldown with any in reach.

### 3.3 Skill 3 - Ground Out (proposal, opens at floor 3's first clear)

- **Role and fantasy:** she earths the coil and leaps clear; what stood at her side is left twitching. It covers the
  weakness: up close.
- **Numbers:** a leap of **3.5** units in **0.25 s** along the kite's heading (`HeroDash`, the Rush's body, no guard); every
  enemy within **1.8** of where she stood is **dazed 0.8 s** and shocked for **8 (scaled)**, **every 14 s**.
- **The autopilot:** timing cohorts out of a surround (`SkillFootwork.Surrounded`: 5 within 1.5 and under 60 %); the
  clumsy away from the nearest whenever one stands within 1.5.
- **Measured (5.8): it fails as proposed** - never pressed by the careful pilot, harmful in clumsy hands. Coil Anchor moves
  to skill 3 in its place, and skill 2 is left to design (5.8).

### 3.4 Unlock (proposal, not built)

**"Follow the current nobody wants to trace." - clear the Quicksilver Vaults, and in that run let five strikes each fell
three or more enemies.** docs/44 asked broken coils on floor 2 and five chain triggers with a Shock item; neither exists,
and a strike that fells three is the chain's lesson with any area weapon (the Staff, the Saw, the Mortar while it is
shared). Checkable from the kill log (kills sharing a strike). Floor 2's clear puts it beside Nix's.

## 4. The Beaconkeeper, Sable Quill (the Forge Bow)

"Someone has to light the way." The keeper of the tower's warning beacons, who lit them with fire arrows until the strike
night's order left them dark. She writes a lost worker's name on each arrow's feather.

### 4.1 The kit

| Part | As designed (`BeaconkeeperRule`) | Swept (section 5.7) |
|---|---|---|
| Health | **90** | 80, 100 |
| Walk | the foundry's (3.5) | - |
| Passive - **Beacon**, on the Forge Bow alone | **the aim:** while an elite or the gate boss stands within the Bow's 5 units, the Bow shoots it (the heaviest of them, the nearest on a tie, `Heavier`), else the nearest as every weapon does; **the kindling:** every shot on the target of the last kindles it, **+15 %** a stack up to **4** (+60 %; `KindleState`, `KindleExtra`), a new target starts over; a gate boss half (`BossShare`) | the nearest; the heaviest of any kind; 6 stacks; on every weapon |
| Skill 1 - **Signal Flare** (`AbilityKind.Flare`, 8) | a flare on the heaviest enemy within **7**: **25 (scaled by the Bow's build)** on it and **10 (scaled)** on every enemy within **2** of it, all the ability's; it is **marked 5 s** - every landing of Sable's weapons on it deals **30 %** more (`MarkedDamage`; the extra the ability's work, as Sever's was; a gate boss half), **every 12 s**. The pilot presses it with an elite or the gate boss within 7, or 3 enemies within it (`FlaresNow`) | mark 50 %; the gate boss's share 0 |

**Why this shape.**
- **The aim is the identity**: in a crowd the Bow finds the Captain, the Sentry, the Bloom, the boss - what the other
  heroes' weapons reach last. The first probe (seeds 1-100, frame-perfect) aimed at the heaviest of any kind and the
  careful pilot cleared floor 1 91 times of 100 (99 with the elites and the boss alone), so the design aims at those alone.
  The full read with human hands found the heaviest of any kind the softer of the two in the crowd (the clumsy climb 84
  against 37, section 5.7): it is the lever if Sable is to be easier (question 5).
- **The kindling rewards staying on one target** - an elite, a boss - and gives nothing against a horde that dies in one or
  two shots: weak in the crowd by construction.
- **Signal Flare** is the beacon itself: light the target, and everything she carries hits it harder; it scales with the
  build through the Bow. Sever's mark (docs/46) measured as damage that saves no one; here damage is the hunter's identity,
  and her weakness is answered by skill 3.
- **Weak in the crowd**: one target every 1.2 s at the start of a run; the crowd-weapon guarantee (docs/63's C1) hands her
  a crowd weapon first, and section 6 shows what she is without one.

### 4.2 Skill 2 - Piercing Volley (proposal, opens at floor 2's first clear)

- **Role and fantasy:** a heavy arrow through the whole line, the beacon's shaft - the hunter's big shot.
- **Numbers:** **62.5 (the Bow's 25 x 2.5, scaled)** to every enemy within **0.6** of a **7**-unit line toward the heaviest
  elite or gate boss within 7, **every 14 s** (one capsule at the press, no projectile object).
- **The autopilot:** timing cohorts on an elite or the gate boss within 7; the clumsy toward the nearest within 7.

### 4.3 Skill 3 - Scatter Shot (proposal, opens at floor 3's first clear)

- **Role and fantasy:** a ring of arrows loosed round her, the crowd staggered back. It covers the weakness: the crowd.
- **Numbers:** every enemy within **3** takes **25 (scaled)** and walks **50 % slower for 2 s** (a gate boss 25 %), **every
  16 s**.
- **The autopilot:** timing cohorts with 4 enemies within 3 or out of a surround; the clumsy on cooldown with any in reach.

### 4.4 Unlock (proposal, not built)

**As changed 2026-12-23: the Gardens cleared, and that floor's own elite felled within 10 s of its walking in.** A floor has one
elite, so three asked for a run from floor 1, which neither her card nor the goals said, and a run begun on floor 3 could never
open her. The lead's decision; from floor 1 she opened on nearly every clear under the old rule too (100 seeds). As first proposed:

**"Light the way." - clear the Gloam Gardens, and in that run fell three elites each within 10 s of its walking in.** The
third floor's first clear - Myrr's garden, where the beacons failed - and the hunter's lesson: focus the elite. Checkable
from the kill log (the elite leaders' `Lifetime`).

## 5. Measured (seeds 1-200, the whole climb, both hands, every cohort)

`NewHeroesResearch.TheNewHeroesOverASeedBatch`, today's roster (section 1), seeds 1-200 a hero, four floors, every
cohort and careful-no-ability, frame-perfect and with `typical` hands; the binary of `995143bf`, `FOUNDRY_PARALLEL=11`
(`E:/newheroes-69/reads/main-*`). The Vanguard, Ilya and Nix are the same harness's runs on the same roster (they draw
from the Mortar, the Bow and the Saw; Nix's Daggers are its own). Cells: frame-perfect ; human hands unless a table says
otherwise. Orr is the Bastion, Tess the Voltwright, Sable the Beaconkeeper.

### 5.1 The clears

Of 200: floor 1 / the whole climb (the finale walked out of).

| Hero | careful | standing | first-card | clumsy | auto-farmer |
|---|---|---|---|---|---|
| Vanguard | 200 / 200 ; 195 / 190 | 195 / 191 ; 184 / 179 | 197 / 197 ; 181 / 169 | 177 / 154 ; 93 / 63 | 5 / 3 ; 11 / 6 |
| Ilya | 200 / 200 ; 200 / 200 | 200 / 200 ; 198 / 196 | 200 / 200 ; 200 / 200 | 191 / 176 ; 175 / 139 | 42 / 24 ; 39 / 24 |
| Nix | 200 / 200 ; 168 / 156 | 170 / 155 ; 155 / 145 | 196 / 195 ; 134 / 119 | 126 / 106 ; 49 / 40 | 12 / 9 ; 9 / 6 |
| **Orr** | 200 / 200 ; 200 / 200 | 200 / 200 ; 200 / 200 | 200 / 200 ; 200 / 200 | 200 / 200 ; 196 / 189 | 108 / 64 ; 113 / 71 |
| **Tess** | 200 / 200 ; 200 / 200 | 200 / 200 ; 199 / 197 | 200 / 200 ; 199 / 199 | 189 / 183 ; 146 / 135 | 19 / 15 ; 14 / 9 |
| **Sable** | 198 / 198 ; 194 / 189 | 147 / 141 ; 133 / 128 | 173 / 173 ; 120 / 118 | 100 / 94 ; 49 / 37 | 11 / 8 ; 7 / 7 |

Careful-no-ability, the climb: Orr 200 ; 200, Tess 200 ; 198, Sable 195 ; 174 (the Vanguard 200 ; 177, Ilya 200 ; 200,
Nix 200 ; 158).

- **The careful clears are the Vanguard's or better** for all three (the climb 200, 200 and 198 / 189 against the
  Vanguard's 200 / 190).
- **The clumsy cohort's order** with human hands, the climb: Orr 189, Ilya 139, Tess 135, the Vanguard 63, Nix 40, Sable 37
  - the tank kindest, the hunter and the duellist hardest, the artillerist with Ilya. Frame-perfect: Orr 200, Tess 183,
  Ilya 176, the Vanguard 154, Nix 106, Sable 94.
- **The auto-farmer** clears the climb with Orr 64 / 71 times, against 3-24 for every other hero: the plate, 130 health and
  a halo that strikes whatever comes close need no dodge (its runs end at the Warden's slam, 5.5; question 4).

### 5.2 The gate bosses

The careful cohort's felled fights, P50 (P90), the boss's own; the gate's band is 45-65 s.

| Hero | the Forge Warden | the Glass Regent | Rootmother Myrr | Died at the boss, floors 1 ; 2 ; 3 (fp , hh) |
|---|---|---|---|---|
| Vanguard | 44 (54) ; 42 (53) | 44 (54) ; 45 (55) | 45 (59) ; 44 (56) | 0 ; 0 ; 0 , 5 ; 4 ; 0 |
| Ilya | 40 (50) ; 39 (48) | 44 (56) ; 44 (56) | 45 (58) ; 42 (53) | 0 ; 0 ; 0 , 0 ; 0 ; 0 |
| Nix | 53 (69) ; 49 (63) | 56 (72) ; 55 (68) | 51 (72) ; 48 (60) | 0 ; 0 ; 0 , 23 ; 5 ; 1 |
| **Orr** | 40 (53) ; 39 (49) | 41 (53) ; 41 (51) | 40 (53) ; 37 (47) | 0 ; 0 ; 0 , 0 ; 0 ; 0 |
| **Tess** | 37 (48) ; 36 (46) | 37 (47) ; 37 (47) | 36 (49) ; 36 (45) | 0 ; 0 ; 0 , 0 ; 0 ; 0 |
| **Sable** | 35 (43) ; 35 (42) | 36 (47) ; 38 (46) | 34 (44) ; 36 (43) | 0 ; 0 ; 0 , 3 ; 1 ; 0 |

The clumsy cohort's, hh: Orr 42 / 47 / 46, Tess 43 / 46 / 47, Sable 39 / 44 / 43 (the Vanguard 47 / 50 / 53). The
shortest careful fight is 21 s (Sable's Myrr), and no fight of any cell fell within the gate's 5 s.

**Not met: every new hero's careful fight is under the band**, Orr by 4-8 s, Tess by 8-9, Sable by 7-11 - as Ilya's is on
the Warden (40 ; 39) on today's roster, and the Vanguard's own sits at its floor (42-45). Section 5.7 decomposes it. **The
loadout costs the Saw's and the Mortar's heroes 3-4 s**: a new hero holds the three shared weapons, which out-deal the Sword
and the Staff on a gate boss (the Saw 46-52 a second, the Bow 37-55, the Mortar 31-35, the Sword 33-34, the Staff 25), and no
weaker signature. **The kits take Orr's nowhere, Tess's 5 s (Overclock) and Sable's 6-9 s** (the aim and the kindling: the
hunter's identity, at half on the boss). With all six on the roster the same heroes' fights run long instead (section 6).
The band is the roster's question as much as the kits' (section 10, question 3).

### 5.3 R_skill

The careful cohort with skill 1 over careful-no-ability, the hero's own damage a second on the gate boss (every weapon,
burn, bleed, ability, skill; the pit apart), P50 with / without (the paired seeds' median in brackets). docs/40 4.2's
targets: the Vanguard 1.05-1.15x, the Bastion 1.15-1.30x, Ilya 1.35-1.6x, the Voltwright 1.30-1.55x, the Riftblade
1.6-2.0x.

| Hero | the Forge Warden, fp ; hh | the Glass Regent, fp ; hh | Rootmother Myrr, fp ; hh |
|---|---|---|---|
| Vanguard (Forge Burst) | 1.02x ; 1.02x | 1.02x ; 1.02x | 1.05x ; 1.01x |
| Ilya (Crucible Vent) | 1.02x ; 1.00x | 1.03x ; 0.99x | 0.98x ; 1.03x |
| Nix (Phase Dash) | 1.06x ; 1.02x | 0.95x ; 0.94x | 1.11x ; 1.07x |
| **Orr (Molten Guard)** | 0.99x (1.00x) ; 1.00x (1.00x) | 1.06x (1.00x) ; 1.01x (1.00x) | 1.00x (1.00x) ; 1.01x (1.00x) |
| **Tess (Overclock)** | 1.10x (1.11x) ; 1.14x (1.14x) | 1.13x (1.13x) ; 1.18x (1.15x) | 1.13x (1.10x) ; 1.16x (1.13x) |
| **Sable (Signal Flare)** | 1.09x (1.07x) ; 1.09x (1.06x) | 1.05x (1.09x) ; 1.09x (1.09x) | 1.09x (1.06x) ; 1.11x (1.08x) |

The climb's own damage a second is 1.00-1.01x for every hero. **Tess's Overclock is the first skill 1 the harness can tell
apart on a boss** (1.10-1.18x, with either hands), Sable's flare next (1.05-1.11x); Molten Guard is a guard and adds no
damage (1.00x), as docs/57 found the guards' value in deaths, not damage.

### 5.4 The elites

Each floor's elite leader, the careful cohort, hh: walking in to falling P50 (under fire P50). Every elite of every cell
fell within docs/40 13.1's 30 s, and none within a frame of its first damage.

| Hero | Grunt Captain | Mirror Sentry | Cinder Bloom |
|---|---|---|---|
| Vanguard | 5.9 (2.9) | 3.3 (3.0) | 8.9 (8.3) |
| Ilya | 5.1 (3.6) | 3.0 (2.6) | 7.3 (7.2) |
| Nix | 1.5 (1.2) | 2.3 (2.0) | 4.8 (4.6) |
| **Orr** | 5.2 (3.2) | 2.6 (2.3) | 5.7 (5.5) |
| **Tess** | 5.0 (3.0) | 2.5 (2.3) | 5.0 (4.8) |
| **Sable** | 3.3 (2.9) | 2.7 (2.5) | 5.2 (5.1) |

The elite job is Nix's (the Daggers' x2 on the elites) and next Sable's: the Beacon's aim finds the Captain in its pack
(3.3 s against 5-6 for the others).

### 5.5 Deaths, and where

Of 200, floor 1: halls / elite room / the gate's wait / the boss, human hands (floors 2 and 3 in brackets: their sums).

| Hero | careful | clumsy | auto-farmer |
|---|---|---|---|
| Vanguard | 0 / 0 / 0 / 5 (5, 0) | 47 / 1 / 12 / 47 (27, 3) | 102 / 0 / 1 / 86 (3, 2) |
| Ilya | 0 / 0 / 0 / 0 (0, 0) | 0 / 0 / 2 / 23 (29, 7) | 3 / 0 / 1 / 157 (9, 6) |
| Nix | 6 / 0 / 3 / 23 (10, 2) | 117 / 1 / 9 / 24 (8, 1) | 114 / 0 / 3 / 74 (2, 1) |
| **Orr** | 0 / 0 / 0 / 0 (0, 0) | 0 / 0 / 1 / 3 (7, 0) | 0 / 0 / 0 / 87 (24, 18) |
| **Tess** | 0 / 0 / 0 / 0 (0, 0) | 20 / 0 / 1 / 33 (9, 2) | 40 / 1 / 6 / 139 (4, 1) |
| **Sable** | 3 / 0 / 0 / 3 (5, 0) | 132 / 0 / 2 / 17 (11, 1) | 134 / 0 / 2 / 57 (0, 0) |

**Each weakness shows where it should.** Sable's weaker cohorts die in the halls - the crowd (132 and 134 of 200 with human
hands, Nix's 117 and 114 its peers, the Vanguard's 47 and 102). Tess's die at the boss and in the halls up close (33 and 20
clumsy, 139 and 40 auto-farmer: fragile under the Warden's blows and a crowd at her feet). Orr dies almost nowhere: its
auto-farmer runs end at the Warden (87), where nothing dodges the slam.

### 5.6 Damage by job and by weapon

The careful cohort, every floor, human hands: each weapon's own damage a second, P50 of the floors that held it - the horde
/ the elite leaders / the gate boss; then the gate bosses' health by what took it (a passive's extra is its weapon's).

| Hero | Signature | Magma Mortar | Forge Bow | Cinder Saw | The bosses' health |
|---|---|---|---|---|---|
| Vanguard | Sword 11.9 / 13.6 / 34.2 | 36.1 / 20.5 / 31.4 | 15.5 / 20.1 / 29.8 | 18.8 / 32.7 / 46.2 | Sword 26 %, Mortar 19, Bow 11, Saw 25, pit 17 |
| Ilya | Staff 25.4 / 16.1 / 25.9 | 27.7 / 21.4 / 32.8 | 15.2 / 24.4 / 36.6 | 10.6 / 33.1 / 47.1 | Staff 19 %, Mortar 16, Bow 19, Saw 20, burn 7, pit 17 |
| **Orr** | (the Saw) | 31.6 / 22.9 / 31.8 | 15.1 / 25.7 / 36.9 | 13.7 / 39.1 / 52.4 | Mortar 23 %, Bow 26, **Saw 37**, pit 14 |
| **Tess** | (the Mortar) | 34.7 / 27.3 / 35.4 | 16.3 / 29.7 / 42.6 | 9.5 / 36.4 / 51.9 | Mortar 23 %, Bow 28, Saw 34, pit 14 |
| **Sable** | (the Bow) | 30.0 / 17.4 / 27.1 | 14.5 / 37.0 / 53.4 | 13.7 / 23.9 / 42.1 | Mortar 18 %, **Bow 36**, Saw 27, ability 6, pit 14 |

Every new hero ends a careful run holding the Saw, the Mortar and the Bow (in either order after its own). The signature
leads where the kit points it: Orr's Saw takes the most of the bosses (37 %), Sable's Bow the elites (37 a second against
the others' 20-30) and the bosses (36 %), Tess's Mortar the horde with its arcs.

### 5.7 The kits at work, and the sweeps

**Readings**, every floor played, hh (fp alike within a few tenths): what armour kept off a minute (Molten Guard's part), a
passive's share of the hero's damage, skill 1's presses a floor.

| Hero | careful | clumsy | auto-farmer |
|---|---|---|---|
| **Orr**: kept off / min (guard's); flares / min, retort's share; Molten Guard / floor | 21.8 (1.9); 1.8, 1.2 %; 2.6 | 51.4 (2.8); 4.4, 3.3 %; 5.1 | 31.5; 3.3, 2.2 %; - |
| **Tess**: arc jumps / min, arcs' share; their kills / floor; Overclock / floor (s) | 18.1, 6.6 %; 40; 6.2 (25 s) | 25.1, 9.3 %; 57; 7.8 (31 s) | 21.3, 8.9 %; 54; - |
| **Sable**: kindled shots / min, kindling's share; flare + mark share; marked kills / floor; flares / floor | 6.4, 1.8 %; 3.0 + 1.2 %; 5.2; 14.7 | 6.4, 2.2 %; 3.7 + 1.2 %; 3.7; 11.9 | 3.8, 1.2 %; -; -; - |

**The sweeps** (`E:/newheroes-69/reads/sweep-*`): seeds 1-200, human hands, the careful and the clumsy cohorts, each kit
with one number moved; "plain" is the hero with neither its passive nor its skill 1 (the Bastion also at 100 health, the
foundry's walk, no plate and kiting) - its loadout alone. Clears of 200: floor 1 / the climb; the careful cohort's fights
P50: Warden ; Regent ; Myrr.

| Variant | careful | clumsy | careful fights (s) | Reading |
|---|---|---|---|---|
| **Orr as designed** | 200 / 200 | 196 / 189 | 39 ; 41 ; 37 | retort 1.2 % ; 3.3 % of the damage |
| health 120 ; 140 | 200 / 200 ; 200 / 200 | 194 / 183 ; 197 / 186 | 39 ; 41 ; 37 both | health barely moves it |
| walk 1.0 | 200 / 200 | 197 / 185 | 38 ; 41 ; 38 | the slowness costs nothing measured |
| armour 0 | 199 / 199 | 179 / 151 | 39 ; 42 ; 39 | **the plate carries its kindness** (-38 clumsy climbs) |
| retort 6 x 4 | 200 / 200 | 192 / 182 | 38 ; 42 ; 40 | retort 0.8 % ; 2.1 % |
| kites (no hold) | 200 / 200 | 196 / 186 | 38 ; 42 ; 38 | the hold is identity, not survival |
| holds at the gate boss too | 200 / 200 | 196 / 188 | **36 ; 38 ; 36** | the Saw on the boss: 3 s shorter |
| Molten Guard +100 | 200 / 200 | 191 / 181 | 39 ; 42 ; 37 | the guard's +200 is worth 8 clumsy climbs |
| the passive on every weapon | 200 / 200 | 198 / 187 | 38 ; 42 ; 38 | nothing gained |
| plain | 195 / 193 | 126 / 110 | 39 ; 42 ; 41 | the kit: +79 clumsy climbs |
| **Tess as designed** | 200 / 200 | 146 / 135 | 36 ; 37 ; 36 | arcs 6.6 % ; 9.3 % |
| health 70 ; 90 | 200 / 199 ; 200 / 200 | 132 / 124 ; 152 / 138 | 36 ; 37 ; 36 both | fragility in the clumsy hands |
| 1 arc ; 3 arcs | 200 / 200 both | 143 / 132 ; 143 / 137 | 36 ; 38 ; 36 , 35 ; 37 ; 36 | arcs 4.8 % ; 7.6 % careful |
| arcs at 70 % | 200 / 200 | 151 / 136 | 36 ; 37 ; 37 | arcs 7.4 % |
| Overclock +40 % ; +80 % | 198 / 197 ; 200 / 200 | 134 / 125 ; 147 / 134 | 37 ; 39 ; 37 , 35 ; 36 ; 35 | Overclock's speed is the boss's clock |
| the passive on every weapon | 200 / 200 | 169 / 161 | 36 ; 38 ; 36 | arcs 18.7 %: the Saw's strikes arc too |
| plain | 190 / 188 | 79 / 67 | 41 ; 42 ; 41 | the kit: +68 clumsy climbs, 5 s off the bosses |
| **Sable as designed** | 194 / 189 | 49 / 37 | 35 ; 38 ; 36 | kindling 1.8 %, flare 3.0 % + mark 1.2 % |
| health 80 ; 100 | 185 / 179 ; 195 / 190 | 37 / 28 ; 51 / 41 | 35 ; 39 ; 36 , 35 ; 38 ; 35 | |
| aims at the nearest | 191 / 186 | 40 / 33 | **40 ; 41 ; 40** | the aim is 4 s of every boss |
| aims at the heaviest of any kind | 196 / 195 | **99 / 84** | 34 ; 38 ; 35 | softer in the crowd; the first probe (seeds 1-100, frame-perfect) had it cost the careful pilot 9 floor-1 clears of 100 |
| 6 stacks | 195 / 192 | 51 / 41 | 34 ; 38 ; 35 | |
| mark 50 % | 193 / 187 | 54 / 38 | 34 ; 38 ; 35 | |
| the gate boss's share 0 | 192 / 189 | 42 / 34 | **38 ; 42 ; 39** | the passive off the bosses: 3 s back |
| the passive on every weapon | 191 / 188 | 50 / 46 | **31 ; 35 ; 33** | kindling 4.7 %: every weapon on the boss |
| plain | 173 / 169 | 19 / 16 | 44 ; 44 ; 42 | the kit: +20 careful and +21 clumsy climbs |

- **The passives belong on the signatures.** On every weapon the Bastion gains nothing, Tess's arcs triple their share
  (the Saw's five strikes a second arc), and Sable's bosses fall at 31-35 s. As Nix's stride, the signature alone keeps the
  roles - the halo's crowd, the Mortar's crowd, the Bow's target - the hero's own.
- **The gate bosses: the loadout and the kits.** Plain, the three heroes' careful fights are the loadout's: 39-42 s for the
  Saw's and the Mortar's, 42-44 s for the Bow's (the Vanguard 42 ; 45 ; 44 with human hands). The kits take Orr's nowhere
  (it kites the boss; held at its feet it would take 3 s), Tess's 5 s shorter (Overclock), Sable's 6-9 s (the aim 4 s, the
  passive's half 3 s). Even with every passive off the bosses the three sit at 38-42 s on today's roster: the band cannot be
  met by the kits alone (sections 6 and 10, question 3).
- **Each weakness has a lever**: the Bastion's kindness is its plate (armour 0: -38 clumsy climbs), Tess's fragility her
  health, Sable's crowd its aim (the heaviest of any kind doubles the clumsy climbs).

### 5.8 Skills 2 and 3, the proposals measured

`NewHeroKit.Skill2` and `Skill3` (research levers; the words `s2`, `s3`), played from the run's start as if forged - as
docs/57's phase 2 and docs/46's Nix read theirs, the unlock's timing not modelled - seeds 1-200, human hands, the four
cohorts that press skills (`E:/newheroes-69/reads/skills-*`). The climb of 200, careful / standing / first-card / clumsy;
the careful fights; the skills' share of the hero's damage, careful ; clumsy.

| Hero | The climb | Careful fights (s) | Skills' share | Presses a floor, careful ; clumsy |
|---|---|---|---|---|
| Orr (skill 1 alone) | 200 / 200 / 200 / 189 | 39 ; 41 ; 37 | - | - |
| + Groundbreak | 200 / 200 / 200 / 190 | 38 ; 42 ; 38 | 0.6 % ; 1.0 % | 3.1 ; 8.2 |
| + Halo Cast | 200 / 200 / 200 / 187 | 38 ; 41 ; 38 | 0.6 % ; 2.2 % | 2.1 ; 14.0 |
| + both | 199 / 200 / 200 / 193 | 37 ; 41 ; 37 | 1.1 % ; 3.1 % | |
| Tess (skill 1 alone) | 200 / 197 / 199 / 135 | 36 ; 37 ; 36 | - | - |
| + Coil Anchor | 200 / 199 / 200 / 142 | 35 ; 37 ; 36 | 0.6 % ; 2.1 % | 1.6 ; 6.7 |
| + Ground Out | 200 / 197 / 199 / **124** | 36 ; 37 ; 36 | 0.0 % ; 0.3 % | **0.0** ; 4.2 |
| + both | 200 / 199 / 200 / 145 | 35 ; 37 ; 36 | 0.6 % ; 2.4 % | |
| Sable (skill 1 alone) | 189 / 128 / 118 / 37 | 35 ; 38 ; 36 | - | - |
| + Piercing Volley | 190 / 127 / 120 / 44 | 34 ; 38 ; 35 | 1.3 % ; 2.9 % | 2.5 ; 11.2 |
| + Scatter Shot | 195 / **176** / **145** / **59** | 34 ; 37 ; 35 | 0.7 % ; 2.1 % | 1.7 ; 9.2 |
| + both | 196 / 173 / 147 / **76** | 32 ; 37 ; 34 | 2.0 % ; 4.7 % | |

- **Sable's Scatter Shot is the one that covers a weakness**: the standing cohort finishes the climb 176 times against 128,
  first-card 145 against 118, clumsy 59 against 37 - and with Piercing Volley beside it 76, about Nix's skill-1 level (40)
  doubled. The careful bosses move a second or two.
- **The Bastion needs nothing more**: Groundbreak and Halo Cast are 1-3 % of its damage and move no cohort past noise; it
  is the kindest hero with skill 1 alone. They are identity (the slam, the throw), as docs/57's damage skills were.
- **Tess's Ground Out fails as proposed**: the careful pilot is never surrounded enough to leap (no press in 200 runs), and
  the clumsy one's leaps cost it 11 climbs (124 against 135) - a leap away from the nearest lands in the next pack. Coil
  Anchor helps the clumsy a little (+7). **Proposed instead**: Coil Anchor as skill 3 (the coil at her feet is what keeps a
  crowd off the fragile artillerist), and a skill 2 that deepens the artillery rather than moves her - for example a
  "Barrage", three shells at once on the densest point within the Mortar's reach - to be designed and measured with the
  scene's step.
- With every skill, no careful fight falls under 32 s and none within 5 s; the skills' damage scales with the signature's
  build (`SkillRule.Scaled`), as docs/57 asks.

### 5.9 The brief's targets, row by row

| Target | Measured (fp ; hh) | Verdict |
|---|---|---|
| Careful clears near the Vanguard's | the climb: Orr 200 ; 200, Tess 200 ; 200, Sable 198 ; 189 - the Vanguard 200 ; 190 | met |
| A clear weakness each | Orr: slow, no reach - read in no cohort's clears (walk 1.0 moves nothing), its fights the slowest of the three; Tess: the clumsy cohort's deaths at the boss and in the halls (33 and 20 of 200, hh), 80 health its lever; Sable: the weaker cohorts die in the halls (clumsy 132 of 200, hh) | met for Tess and Sable; the Bastion's is a feel (no ranged enemy yet), its measured trait is its kindness |
| No hero trivialises a boss (no careful fight under 45 s) | careful P50 35-41 s, P90 42-53 s, the shortest 21 s; the Vanguard 42-45, Ilya 39-44 | not met (5.2, 5.7; question 3) |
| The clumsy cohort's order sensible, a tank kinder than Nix | the climb, hh: Orr 189, Ilya 139, Tess 135, the Vanguard 63, Nix 40, Sable 37 | met |
| The elite quest (an elite within 30 s, none one-shot) | every elite leader of every cell within 30 s; no one-shot; Sable's Captain 3.3 s, second to Nix's 1.5 | met |
| R_skill (reported) | Orr 1.00x, Tess 1.10-1.18x, Sable 1.05-1.11x (docs/40: 1.15-1.30, 1.30-1.55, -) | reported: Tess's the first skill 1 the harness separates |
| The passive on the signature alone | on every weapon: Orr nothing, Tess's arcs 3x, Sable's bosses 31-35 s | kept on the signature |
| No regression | the default batch, 15 of 17 files byte-identical, 2 time-only; CombatChecks 1,492 green | met |

## 6. The roster and the pool (flagged)

**docs/63's rule makes every starting weapon of a roster hero a signature** (`WeaponRoster.Signatures`, one body for the
scene and the simulation). With the three new heroes on the roster beside the Vanguard, Ilya and Nix, the Cinder Saw, the
Magma Mortar and the Forge Bow become signatures as the Daggers did with Nix, and **the shared pool is empty**: no hero is
ever offered a second weapon. Each carries its own weapon alone for the whole run; the new-weapon cards' share goes to the
other kinds (`OfferWeights`, the full-slot rule's path). The simulation plays it (`FoundryLevers.NewHeroesOnRoster` with
all three, the research's `HEROES_ROSTER=six`; `NewHeroesSimulationTests.WithAllSixOnTheRosterThePoolIsEmpty`).

**The loadouts, careful, at a run's end:**

| Roster | Vanguard | Ilya | Nix | Orr | Tess | Sable |
|---|---|---|---|---|---|---|
| today's + the new hero alone (section 5) | Sword + two of Mortar, Bow, Saw | Staff + two of them | Daggers + two of them | **Saw + Mortar + Bow** | **Mortar + Bow + Saw** | **Bow + Mortar + Saw** |
| all six (the pool empty) | **Sword alone** | **Staff alone** | **Daggers alone** | **Saw alone** | **Mortar alone** | **Bow alone** |

**All six on the roster, seeds 1-200, human hands, the whole climb** (`E:/newheroes-69/reads/six-*`). Clears of 200,
floor 1 / the climb:

| Hero | careful | standing | first-card | clumsy | auto-farmer | Careful fights: Warden ; Regent ; Myrr P50 |
|---|---|---|---|---|---|---|
| Vanguard (the Sword) | **0 / 0** | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | - |
| Ilya (the Staff) | 195 / 182 | 157 / 132 | 182 / 164 | 123 / 75 | 0 / 0 | 72 ; 91 ; 88 s |
| Nix (the Daggers) | **0 / 0** | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | - |
| Orr (the Saw) | 200 / 196 | 200 / 196 | 199 / 197 | 192 / 176 | 68 / 53 | 51 ; 70 ; 67 s |
| Tess (the Mortar) | 160 / 155 | 107 / 94 | 134 / 118 | 78 / 52 | 0 / 0 | 72 ; 91 ; 83 s |
| Sable (the Bow) | **0 / 0** | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | - |

- **The three heroes whose signature strikes one target cannot clear floor 1** - every run of every cohort dies in its
  halls (the Vanguard 193-200, Nix 200, Sable 200 of 200): nothing they carry holds a crowd, and the crowd-weapon guarantee
  has nothing to give. docs/63 found the Vanguard lives on a crowd weapon; with the pool empty no one can hand it one.
- **The three crowd signatures clear**, Orr best; their gate fights run long - Ilya's and Tess's 72-91 s, past the band's
  65 - since the one weapon is all the damage there is, and Orr's Saw alone holds the boss at 51-70 s.
- **So the six cannot ship together on today's pool.** The next step's shared weapons (docs/63 3.4: Gravity Anvil, Ember
  Mines; docs/40 5.2's others) must refill it, and docs/63's lesson binds them: the single-target signatures need a crowd
  weapon within reach of their first cards. Until then the new heroes can ship one at a time - each takes one weapon from
  the pool and leaves two for two slots - and only that state is what section 5 measured.
- **The gate bosses' shares** (docs/63's C4 for the Warden, C5a for the Regent, set so the roster's Vanguard fights 44-47 s)
  are a property of the roster's loadouts: section 5.2 reads the new heroes under the band on today's roster, this table
  reads Ilya and Tess far over it with one weapon. They should be read again (docs/63 section 17's cost-neutral method)
  once the six-hero pool is designed - the roster's question, not the kits'.

## 7. The gate: the default batch byte-identical

Every hook the kits add reads `_kit` (or the new lever `FoundryLevers.NewHeroesOnRoster`), null for the Vanguard, Ilya
and Nix; the scene's code is untouched but for two appended enums and `AbilityRuntime.Skill` taking the two new kinds.
Checked as docs/65 section 2.5 and docs/46's "The gate" did: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0
FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4,
and P0a's Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`,
`OutworksResearch.TheOutworksProbe`), from a binary built at `lead-integrate-39`'s tip (`cc0e3f9f`) and one built at this
branch's simulation (`995143bf`; the later commits change tests and docs only), each in its own folder with a
`FOUNDRY_OUT` of its own (`E:/newheroes-69/bin-before`, `bin-after`, `out-before-*`, `out-after-*`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |

15 of 17 files byte-identical, the other two differing in time only.

## 8. What the scene build will need

The rules are in `Scripts/Combat` as pure bodies, compiled by the CombatChecks and by Unity, and the simulation plays them;
nothing below is built in the scene. docs/46's "Built in the scene" is the pattern for each step. (Built on
2026-12-07: section 11, with the files named bastion.txt, voltwright.txt and beaconkeeper.txt.)

**For all three.**
- **Switches and roster.** A development file each (`development/bastion.txt`, `tess.txt`, `sable.txt`, as `nix.txt`) read
  through `DevelopmentStart`'s one gate; on, `CombatSetup.Heroes` appends the hero's asset from
  `Resources/DevelopmentHeroes`, so the roster, `ChooseHero`, the unlocks, the weapon roster's signatures
  (`WeaponRoster.Signatures`) and every view read it; a release build ignores the files. Section 6 binds here: each file
  takes a weapon out of everyone else's cards, and all three take the whole pool.
- **`HeroDefinition`**: two new fields, a walk factor (1 by default; the Bastion's 0.85 through `BastionRule.Walk` in
  `HeroMovementInput`) and a base armour (0 by default; the Bastion's 25 as the `armor` argument `HeroStats` already takes).
  `HeroPassive.Retort` 3, `Conductive` 4 and `Beacon` 5 and `AbilityKind.Overclock` 7 and `Flare` 8 are appended (this
  step); `AbilityRuntime.Skill` takes the two kinds.
- **Assets**: `Hero_Bastion` (`hero_bastion`, Bastion / Orr Bramm, 130, `Weapon_CinderSaw`, `Ability_MoltenGuard`, Retort),
  `Hero_Voltwright` (`hero_voltwright`, Voltwright / Tess Coil, 80, `Weapon_MagmaMortar`, `Ability_Overclock`,
  Conductive), `Hero_Beaconkeeper` (`hero_beaconkeeper`, Beaconkeeper / Sable Quill, 90, `Weapon_ForgeBow`,
  `Ability_SignalFlare`, Beacon); the abilities at sections 2-4's numbers (`DescentSimulation.MoltenGuard()`, `Overclock()`
  and `SignalFlare()` restate them; a `FoundrySimulationSceneValueTests` pin each to its asset, as
  `TheRiftbladeIsItsAssets`). Skills 2 and 3 empty (locked), as Nix's.
- **The frame's order** as the simulation runs it: the walk at the walk step; in `AttackController` the Overclocked tick,
  the Bow's aim, and each passive right after its weapon's strike (`StruckWith`); the Bastion's bank inside the hero's
  `Health` before `HealthState.ApplyDamage`; skill 1's effect ending at the ability's place.
- **A passive's extra is its weapon's damage but no landing of its own** (the gate's roles and the weapon tables count it
  with the weapon, as Nix's bleed): a `DamageContext` with the hero as source, after the strike.
- **The autopilot** (`DevelopmentAutopilot`, one body with the simulation's pilot): `BastionRule.HoldsGround` and
  `GuardsNow`, `VoltwrightRule.OverclocksNow`, `BeaconkeeperRule.FlaresNow`; every cohort that uses the ability, a reaction
  late with human hands; the auto-farmer never.
- **Telemetry** (`run_end`, last and only for the passive's hero, as Nix's keys): the Bastion's `armor_prevented`,
  `retort_flares`, `retort_dealt`; the Voltwright's `arc_jumps`, `arc_dealt`, `overclock_sec`; the Beaconkeeper's
  `kindled_shots`, `kindle_dealt`, `flare_dealt`, `mark_dealt`, `marked_kills` (the simulation's `FoundryResult` fields).
  They are the signals docs/44's achievements need (A Proper Shield, Not a Doorstop, Reflected Heat, Someone to Protect;
  Jump Start, A Closed Circuit, Over My Head, No Loose Ends) and the unlocks' (section 2.4, 3.4, 4.4).
- **Words** (docs/60, English and Turkish): each hero's name, subtitle, role and unlock hint; each ability's name and
  description. Turkish working names from the brief: Kor Testeresi, Magma Havanı, Ocak Yayı; Ateşçi for the Beaconkeeper.

**The Bastion.**
- *Retort*: the hero's `Health` reads `BastionRule.Prevented(context.Amount, state.DamageReduction)` before
  `HealthState.ApplyDamage` (unguarded) into a `RetortState`; on `StruckWith` for the Saw's slot a ready bank is released
  and `FlareDamage(bank, RetortShare)` lands on the strike's target and every enemy of the aura's circle (the list
  `AttackController` gathered for that strike), `OnGateBoss` on the gate boss. Look: an ember ring flashing out of the halo
  (the Saw's ring sprite, pooled) and the halo's glow growing with `RetortState.Bank`.
- *Molten Guard*: `Ability_MoltenGuard` (kind Guard, `_amount` 200, `_duration` 3, `_cooldown` 12, `_radius` 2) in skill 1's
  slot. `AbilityController` already drives a Guard in slots 2 and 3 (`SetGuardArmor` on, off as `IsActive` ends); slot 1
  needs the same branch. Look: the plate glowing molten for the 3 s.

**The Voltwright.**
- *Conductive*: on `StruckWith` for the Mortar's slot, the arcs as `DescentSimulation.Arcs` picks them - the conductors are
  the target where it stood as it was struck and the blast's list; each jump takes the living enemy nearest any conductor
  within `ArcReach` (`WithinArc`), never one already struck; `ArcDamage(LastLanding, ArcShare)` each, `OnGateBoss` on the
  gate boss. Look: a cyan arc between the two bodies (a pooled line, 0.15 s).
- *Overclock*: `AbilityKind.Overclock` in `AbilityController` (no damage; `IsActive` for its Duration), read by
  `AttackController`, which ticks every weapon by `OverclockStep(deltaTime, ability.Amount)` while it holds, and the arcs
  `OverclockJumps` more. Look: the coil and Pip flaring cyan.

**The Beaconkeeper.**
- *Beacon*: `AttackController`'s acquire for the Bow's slot - the heaviest elite or gate boss within its reach (`Heavier`
  over `EncounterController.Elites` and `GateBoss`), else `Targeting.Acquire`; a `KindleState` for the slot; after each
  strike `KindleExtra(LastLanding, stacks, KindleShare)` on the target, `OnGateBoss` on the gate boss. Look: the string's
  glow by `Stacks`.
- *Signal Flare*: `AbilityKind.Flare` in `AbilityController`: the heaviest within `Radius`, `SkillRule.Scaled(Damage, slot
  0's damage, its base)` on it and the splash scaled within `FlareSplash`; then a mark on it for `Duration` whose share
  (`MarkedDamage`, `OnGateBoss`) every landing of the hero's weapons takes in the one damage path (where
  `WardenRule.DamageOn` and `EliteRule.DamageOn` are read: `WeaponRuntime.LandingOn` or the enemy's `Health` with the hero
  as source). The simulation applies it to weapon landings only - never a burn, a bleed or the ability. Look: an ochre
  flare arcing up and a beacon ring over the marked enemy for its 5 s.

## 9. Tests, checks, and what Unity must run

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,492 passed**, none failed (lead-integrate-39's 1,476
  and 16 new). New: `NewHeroRuleTests` (9: docs/69's numbers; the Bastion's walk; prevented is the hit times the
  reduction, the plate a fifth; the halo banks, flares at its threshold and empties, `Cash`; the hold and the guard's
  moments, the gate boss kited and its half share; the arc's and Overclock's bodies, the arc's reach; the Bow's kindling
  and its cap, `KindleExtra` and `MarkedDamage`; the Beacon's aim; the three skill 1s as `AbilityRuntime`s, none a dash, a
  flare that deals nothing refused) and `NewHeroesSimulationTests` (7: the three kits as designed and no other hero carrying
  one; the Vanguard, Ilya and Nix reaching none of their paths on two floors; each passive riding on its signature and
  landing as that weapon's work, each skill 1 pressed, the flare's damage and its mark's extra the ability's; a passive off
  landing nothing; the Bastion holding the crowd, kiting the gate boss and banking more held; the roster - a new hero's
  weapon a signature, the Vanguard losing the Saw to the Bastion, all six leaving every hero its own weapon alone and the
  default reading the shipped signatures' very array; the proposed skills 2 and 3 pressed as if forged).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library
  -p:NuGetAudit=false`: 0 errors, 0 warnings.
- Six new `.meta` files with fresh GUIDs (the three rules, the simulation's file, the two test classes); no asset, scene,
  prefab, setting or package changed.
- The research itself is explicit: `dotnet test Tools/CombatChecks -c Release --filter
  "FullyQualifiedName~NewHeroesResearch"` with section 1's environment (`HEROES_ROSTER`, `HEROES_LIST`, `HEROES_TAG`); the
  data of this document are in `E:/newheroes-69/` (outside the repository: `reads/main-*`, `six-*`, `sweep-*`, `skills-*`,
  the probes, the gate's folders).

**Unity's suites are the lead's** (no Unity in the worktree). EditMode, the classes added and those over what this step
touched (the appended enums, `AbilityRuntime.Skill`, the simulation's frame and roster):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.NewHeroRuleTests;Cryptforge.Tests.NewHeroesSimulationTests;Cryptforge.Tests.HeroSkillRuleTests;Cryptforge.Tests.AbilityTests;Cryptforge.Tests.RiftbladeSimulationTests;Cryptforge.Tests.PhaseDashTests;Cryptforge.Tests.WeaponRosterTests;Cryptforge.Tests.FoundrySimulationTests;Cryptforge.Tests.FoundrySimulationSceneValueTests;Cryptforge.Tests.FoundrySkillsTests;Cryptforge.Tests.FoundryCohortTests;Cryptforge.Tests.WeaponBehaviorTests;Cryptforge.Tests.CombatStateTests"

No PlayMode flow reads anything this step changed (the scene's code is untouched but for the two enums and
`AbilityRuntime.Skill`'s accepted kinds); `AbilityFlowTests` and `HeroSkillsFlowTests` are the ones to run if the lead wants
the ability path read in the scene.

## 10. Questions for the owner, in order

1. **The names** - Orr Bramm and Tess Coil as the bible has them, Sable Quill for the new one; the English class
   "Beaconkeeper" (the brief's Turkish "Ateşçi"). The ids (`hero_bastion`, `hero_voltwright`, `hero_beaconkeeper`) do not
   change with them.
2. **The pool (section 6).** With all six on the roster the pool is empty and the Vanguard, Nix and Sable clear nothing.
   Ship the new heroes one at a time (each takes one weapon out of the pool, two stay for two slots), or wait for the next
   step's shared weapons and ship them together? Either way the new pool needs crowd weapons for the single-target heroes.
3. **The gate band (sections 5.2, 6).** On today's roster the new heroes' careful boss fights run 35-41 s, mostly from the
   loadout (the three shared weapons, no weaker signature); with all six on the roster Tess's run 72-91 s. Re-read the
   gate bosses' shares once the six-hero pool is designed (docs/63 section 17's method), or bind the new heroes to the band
   now - which would take their passives off the bosses and still leave them about 3 s short (section 5.7's "plain")?
4. **The Bastion's kindness (5.1, 5.7).** Standing in the crowd with 130 health, a plate and Molten Guard, it lets the clumsy
   cohort finish the climb 189 times of 200 with human hands and the auto-farmer 71 (the Vanguard 63 and 6). docs/40 gives
   it skill dependence 2, "enough in most situations"; is it meant to be the idle player's hero? The sweep's levers are its
   health, its plate and its hold (5.7).
5. **Sable's hardness (5.1, 5.5).** The clumsy cohort finishes the climb with Sable 37 times of 200 with human hands, Nix
   40, dying in the halls: weak in the crowd as asked, and as hard as the skill-4 Nix. Keep it, or soften it (health 100,
   Scatter Shot as skill 2 rather than 3)?
6. **Skills 2 and 3** (sections 2.2-2.3, 3.2-3.3, 4.2-4.3, measured in 5.8): Sable's Piercing Volley and Scatter Shot as
   proposed (Scatter Shot is the strongest answer to a weakness measured here); the Bastion's two as identity (it needs no
   more help); Tess's Coil Anchor as skill 3 and a new skill 2 (Ground Out failed) - or the owner's own idea for her.
7. **The unlocks** (2.4, 3.4, 4.4): a Warden slam taken on a Foundry clear; five three-kill strikes on a Vaults clear;
   three elites felled within 10 s on a Gardens clear.
8. **The looks of the kits**: the halo's flare (ember), the arcs (cyan, Pip's), the kindled string and the beacon's mark
   (ochre) - each from the approved P1's palette.

## 11. Built in the scene (2026-12-07)

The three heroes are playable in a development build, each behind a file of its own, as docs/46's Nix was ("Built in the
scene"). The lead took section 10's questions 1, 2, 6, 7 and 8 and the scene build's own calls (the owner reviews on the
phone):

- **The names** (question 1): Orr Bramm the Bastion, Tess Coil the Voltwright, Sable Quill the Beaconkeeper - Turkish class
  name **Fener Bekçisi** for the Beaconkeeper (the Bastion and the Voltwright stay proper names, as the Vanguard); English
  and Turkish rows per docs/60.
- **One switch per hero** (question 2): `development/bastion.txt`, `voltwright.txt`, `beaconkeeper.txt`, with nix.txt's rules
  - any text but `off` turns it on, a release build ignores it. A switched-on hero joins the roster, so its signature
  leaves the shared pool (`WeaponRoster.Signatures`): the owner tries one at a time until the new shared weapons exist
  (another agent designs them now). Without the files the game is as shipped.
- **Skill 1 alone** (Molten Guard, Overclock, Signal Flare) and the passive (Retort, Conductive, Beacon); skills 2 and 3
  stay research (section 5.8, question 6 open), as Nix's did.
- **The Bastion's plate trimmed** so the clumsy cohort's climb lands near 170 of 200 (question 4's lever): **11 armour**,
  health 130 (11.4).
- **The unlocks as proposed** (question 7; sections 2.4, 3.4, 4.4); a development build opens every hero anyway.
- **The looks at greybox level** (question 8), readable on the phone, on the existing effect patterns (no new art pipeline).
- **Telemetry** per hero on `run_end`, for that hero alone, as Nix's keys.

### 11.1 Turning a hero on on the phone

A development APK (docs/23's runbook), then, from a folder holding the file - the Bastion:

    echo on> bastion.txt
    adb shell "mkdir -p /sdcard/Android/data/com.cryptforge.prototype/files/development"
    adb push bastion.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/

The Voltwright and the Beaconkeeper the same way with their own file:

    echo on> voltwright.txt
    adb push voltwright.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/
    echo on> beaconkeeper.txt
    adb push beaconkeeper.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/

Any text but `off` turns a hero on; an empty file or `off` leaves the roster as shipped. The files are read as the scene
loads (each run's start), so restart the app or start a run after pushing. The hero is then the next card of the map choice's
hero row and of the forge's chooser, after the Vanguard, Ilya and (with `nix.txt`) Nix. To start every run with it whatever
the profile chose, push a `hero.txt` naming it the same way (`echo hero_bastion> hero.txt`, `hero_voltwright`,
`hero_beaconkeeper`). To take one away:

    adb shell rm /sdcard/Android/data/com.cryptforge.prototype/files/development/bastion.txt

(and `hero.txt` if pushed). **One at a time**: each file takes its hero's weapon out of every other hero's cards - with
`nix.txt` and one new hero, the Vanguard and Ilya draw from the other two new weapons alone; with all three the shared pool
is empty (section 6). With `autopilot.txt` the development autopilot presses each skill 1 by its hero's rule and the Bastion
holds its ground, as the simulation's pilot does.

### 11.2 What is built

| Piece | As built | Where |
|---|---|---|
| The switches and the roster | `DevelopmentStart.Bastion`, `Voltwright`, `Beaconkeeper` (the one gate; `DevelopmentHeroResourcePaths` names the four development heroes in the roster's order: the Riftblade, the Bastion, the Voltwright, the Beaconkeeper). `CombatSetup.Roster` appends each switched-on hero, loaded from `Resources/DevelopmentHeroes` only then, so the map choice, the forge's chooser, `hero.txt`, the unlocks and `RosterSignatures` read it. A hero's own weapon may be a roster weapon now (`ChooseHero` reads `AllWeapons`). No scene or prefab edited | `DevelopmentStart`, `CombatSetup.Roster`, `ChooseHero` |
| The heroes | `Hero_Bastion` (`hero_bastion`, Bastion / Orr Bramm, 130, the Cinder Saw, `Ability_MoltenGuard`, Retort, walk 0.85, plate 11, footprint 1.35), `Hero_Voltwright` (`hero_voltwright`, Voltwright / Tess Coil, 80, the Magma Mortar, `Ability_Overclock`, Conductive), `Hero_Beaconkeeper` (`hero_beaconkeeper`, Beaconkeeper / Sable Quill, 90, the Forge Bow, `Ability_SignalFlare`, Beacon); docs/68's sets and their south-idle portraits; skills 2 and 3 empty (locked); the bible's lines (Sable's death and victory lines are working lines, the owner's to settle). `HeroDefinition` gains `WalkFactor` (1), `BaseArmor` (0), `Footprint` (0) and `UnlockFeat` (None): every earlier hero reads as before | `Resources/DevelopmentHeroes`, `Data/Abilities`, `HeroDefinition` |
| The kits | `HeroKits.cs` (scene): `IHeroKit` on `AttackController.Kit`, null on every enemy's and every other hero's attacker - each weapon's step (`WeaponStep`), the Bow's target (`Aim`), and after each strike of the signature the passive (`Struck`), landed as that weapon's work with the hero as source, before anything hears of the strike (the simulation's `KitStruck` order); once a frame `Frame`. `BastionKit`, `VoltwrightKit`, `BeaconkeeperKit` call `BastionRule`/`RetortState`, `VoltwrightRule`, `BeaconkeeperRule`/`KindleState` - the simulation's bodies | `Scripts/Combat/HeroKits.cs`, `AttackController` |
| Retort | The Bastion's `Health.ArmourKept`: before a hit lands, `BastionRule.Prevented(amount, DamageReduction)` (none while Phase Dash guards, once fallen, or for a hit the jump's guard zeroed) is banked after it (`BastionKit.Kept`); on the Saw's next strike with the bank at 4 the flare is `FlareDamage(bank, 8)` on the target and every enemy of the aura's circle (the strike's own list), a gate boss half | `Health`, `BastionKit` |
| Molten Guard | `Ability_MoltenGuard`: kind Guard, `_amount` 200, `_duration` 3, `_cooldown` 12, `_radius` 2. `AbilityController` now ends slot 1's effect as its seconds run out (as skills 2 and 3's): the armour on the sheet (`HeroStats.SetGuardArmor`) at the press, off after 3 s; what it keeps off feeds the bank | `AbilityController`, `CombatSetup.StartHeroKit` |
| Conductive | After each Mortar shell: the conductors are the shell's target where it stood and every enemy its blast struck; each of `ArcJumps` (2) jumps takes the living candidate nearest any conductor within `ArcReach` (`WithinArc`), never one struck, for `ArcDamage(LastLanding, 0.5)`, a gate boss half | `VoltwrightKit` |
| Overclock | `Ability_Overclock`: kind 7, `_amount` 0.6, `_duration` 4, `_cooldown` 16, `_radius` 4. It strikes nothing; while it holds every weapon ticks `OverclockStep(deltaTime, 0.6)` and each shell arcs 2 more; its seconds count while the attacker fires | `VoltwrightKit`, `AttackController` |
| Beacon | The Bow's aim: the heaviest (`Heavier`) of the living candidates that are an elite room's enemy or the gate boss standing (`EncounterController.IsHeavy`, the simulation's `Foe.Elite`/`GateBoss`) within its reach, else the nearest as every weapon. `KindleState` on its shots: a stack a shot on the same target up to 4, `KindleExtra(LastLanding, stacks, 0.15)` landed after the shot (a gate boss half), and a mark on the target takes its share of it too, as the simulation's | `BeaconkeeperKit`, `AttackController` |
| Signal Flare | `Ability_SignalFlare`: kind 8, `_damage` 25, `_radius` 7, `_duration` 5, `_amount` 0.3, `_cooldown` 12. `AbilityController`: the heaviest within 7 (`Targeting.Heaviest`) takes 25 scaled by the first weapon (`SkillRule.Scaled`), every enemy within 2 of it 10 scaled (`BeaconkeeperRule.Splash`, a new never-inlined body the simulation's `Flare` now calls too), then the mark for 5 s (`AbilityController.Mark` to `BeaconkeeperKit.Mark`; one at a time, on the run's clock). Every weapon of the Beaconkeeper carries the kit as `WeaponRuntime.Mark` (`IStrikeMark`): every landing on the marked - strike, splash, burst, splinter, pulse - deals `MarkedDamage(landing, 0.3)` (a gate boss half), after `LastLanding` is read; null on every other weapon, the simulation's included | `AbilityController`, `WeaponRuntime`, `BeaconkeeperKit` |
| The body | The Bastion's walk `BastionRule.Walk(pace, 0.85)` and plate (11) on `HeroStats` from the run's start; its contact shadow widened to 1.35 units (the family's 0.78; `ContactShadowView.Width`, `HeroLookView`) | `CombatSetup`, `HeroLookView`, `ContactShadowView` |
| The autopilot | `DevelopmentAutopilot` presses skill 1 by `BastionRule.GuardsNow` (3 within 2, a blow under 70 %, the boss's blow due within 3 s), `VoltwrightRule.OverclocksNow` (3 within the Mortar's reach, or the gate boss) and `BeaconkeeperRule.FlaresNow` (an elite or the gate boss within 7, or 3 enemies), and the Bastion holds its ground while `HoldsGround` (no kite at half health or more without a gate boss) | `DevelopmentAutopilot` |
| The unlocks | `HeroUnlockFeat` (None, WardenSlamTaken, ThreeKillStrikes, SwiftElites) and `HeroUnlock.FeatDone`; `CombatSetup.UnlockHeroesForFloor` unlocks a feat hero on its floor's clear with its feat done in the run (no weapon asked): the Bastion on The Foundry after a Warden slam landed on it there, the Voltwright on the Vaults with five strikes whose own landings each felled three (`AttackController.LastStrikeFelled`, counted only with `CountsFelled`), the Beaconkeeper on the Gardens with three elite leaders each felled within 10 s of their wave walking in. Counted only while a locked hero on the roster asks the feat | `PlayerProfile.cs` (`HeroUnlock`), `CombatSetup.WatchUnlockFeats` |
| Telemetry | `run_end` ends, last and only for the kit's hero: the Bastion's `armor_prevented`, `retort_flares`, `retort_dealt`; the Voltwright's `arc_jumps`, `arc_dealt`, `overclock_sec`; the Beaconkeeper's `kindled_shots`, `kindle_dealt`, `flare_marks`, `flare_dealt`, `mark_dealt`, `marked_kills`; and `passive_kills` (enemies the passive's extra landings felled). `run_start`'s `hero_id`, `ability_id` and `skill_1_uses` were there already | `RunTelemetryContext.HeroKitKeys`, `CombatSetup.HeroKitKeys` |
| Words | docs/60's rows, English and Turkish: each hero's name, subtitle, role and unlock hint; Molten Guard (Erimiş Kalkan), Overclock (Hız Aşımı), Signal Flare (İşaret Fişeği), each name and description (working Turkish names; the owner reviews the tr column) | `Resources/Localisation/Strings.txt` |

### 11.3 The looks (greybox) and docs/68's checks

Painted since 2026-12-23, at the same times and radii: `Tools/ArtReview/build_shared_weapon_vfx.py` paints every ring, bolt,
throw and flame of `HeroKitView` (and docs/70's shared weapons) onto one 1024 sheet, `VFX_Skill_Kits.png`, which `SkillEffectArtSet`
hands over (`HasHeroKits`). A burst ring is stored as its right half and drawn twice, once mirrored (`HalvedRing`);
`PaintedKitEffectTests` measures that its bright edge stands at the rule's radius. What follows is the greybox it replaced.

`HeroKitView` (added by `CombatSetup` for a kit's hero alone; code-drawn sprites - a floor ring, a jagged line, a pip -
tinted from the approved P1 palettes; pooled, placed after every Update, nothing allocated a frame):

- **The Bastion**: an ember ring on the floor round it, brighter as the halo's bank fills toward its flare; the flare an
  ember ring bursting out to the Saw's circle (0.3 s); Molten Guard a wider white-hot molten ring for its 3 s.
- **The Voltwright**: each arc a cyan jagged line from the conductor it left to the enemy it struck (0.15 s); Overclock a
  cyan ring pulsing round it while it holds.
- **The Beaconkeeper**: the kindled target's stacks as ochre pips over its body; the flare an ochre burst over its target;
  the mark an ochre beacon ring under the marked enemy for its 5 s.
- Skill 1 draws no Forge Burst ring for these kinds (`CombatEffectsView.OnAbilityUsed`); the button's icons are stand-ins
  (Molten Guard wears Iron Resolve's, Overclock the Forge Burst's, Signal Flare the Flame Sigil's). Each press plays the
  hero's rendered Cast clip (`AbilityController.Used`) - for the Bastion that is docs/68's Groundbreak slam, so Molten Guard
  shows the bell slammed down (a mismatch to see on the phone; the clip belongs to skill 2). Put right on 2026-12-22:
  Molten Guard has its own cast, the slam plays for Groundbreak and Halo Cast has its throw (docs/68 "Bastion").

docs/68's checks, as decided here and what is left for the phone:
- **The Bastion's halo against the Cinder Saw's circling blade**: the blade is hidden for the Bastion (`CombatEffectsView.
  WearsTheSaw`) - its rendered halo is the saw; the aura's faint edge ring every fifth strike stays, to show the reach.
- **Its contact shadow and ring**: the shadow 1.35 units (the bell's hem is 1.18 across, the fists 1.44); the ability's ring
  is Molten Guard's 2-unit reach. Left for the phone: the 64-texel sprites beside the 100-texel family, the giant's top
  against the HUD, the sorting against the Foundry's props.
- **Tess's halos against the Mortar's effects** and **Sable's strike flash against the Bow's tracer**: not changed here (the
  Mortar's shell and blast and the Bow's tracer are `CombatEffectsView`'s, drawn from the hero's body height); whether they
  read as one shot is the phone's check.

### 11.4 The Bastion's plate, re-read

`NewHeroesResearch` on today's roster (Nix on it, the Bastion joining alone), `typical` hands, the whole climb, the
binary of `lead-integrate-40`'s tip with the research's `armor A` word (`E:/heroscene-a4bf/reads/sweep-armor*`). Clears of
the climb, the clumsy cohort:

| Plate | 0 | 3 | 5 | 6 | 7 | 8 | 10 | 11 | 12 | 15 | 18 | 25 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Seeds 1-200 | 151 | 163 | 170 | 169 | 175 | 173 | 175 | - | 178 | 183 | 177 | 189 |
| Seeds 1-1000 (a 200) | - | - | 813 (163) | 814 (163) | - | 838 (168) | 841 (168) | **850 (170.0)** | 863 (173) | 881 (176) | - | 922 (184) |

The 200-seed reads move about 8 either way (docs/41), so the plate was set on 1000 seeds: **11 armour** lands the clumsy
climb on 170.0 a 200 (the 25 of section 2.1 on 184.4 there; seeds 1-200 alone read 189); the careful cohort clears the climb
997 of 1000. The plate takes 11/111, about a tenth, off a bare hit. Health stays 130. With the thinner plate the held
Bastion's health dips under the hold's half more often, so it kites more than at 25 (`NewHeroesSimulationTests` reads about
70 % of the kiting Bastion's seconds on two seeds, under half at 25). No other number moved; `BastionRule.PlateArmor`,
`Hero_Bastion`'s base armour and the simulation's `NewHeroKit.ForBastion` read the one constant.

### 11.5 The gate: the default batch byte-identical

Every scene path the kits add reads a kit, a switch or a hook that is null without them (`AttackController.Kit`,
`Health.ArmourKept`, `WeaponRuntime.Mark`, `RunTelemetryContext.HeroKitKeys`, `CombatSetup.Kit`); the code the simulation
compiles changed in four places - `WeaponRuntime`'s landings read `Mark` (null there), `BeaconkeeperRule.Splash` (the new
body the research's `Flare` calls), `HeroUnlock`'s feats and `RunTelemetry`'s last keys - and the Bastion's plate, which only
the research plays. Checked as section 7 did: docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) on 2 floors and on 4, and P0a's Outworks
probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`,
`OutworksResearch.TheOutworksProbe`), from a binary built at `lead-integrate-40`'s tip (`a613a9a1`) and one built at this
build's last simulation code (`9092eb09`, the plate's trim; the later commits change tests and docs only), each in its own
folder with a `FOUNDRY_OUT` of its own (`E:/heroscene-a4bf/bin-before`, `bin-after`, `gate/out-before-*`,
`gate/out-after-*`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |

15 of 17 files byte-identical, the other two differing in time only - the same files and sizes as section 7's.

### 11.6 Tests and checks

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,533 passed**, none failed (lead-integrate-40's
  1,530 and 3 new: `NewHeroRuleTests.TheNewHeroesUnlockByTheirFeats` and `TheFlaresSplashIsItsBody`,
  `RunTelemetryTests.ANewHerosRunEndsWithItsKitsKeysLast`); `NewHeroRuleTests.TheNumbersAreDocs69s` and
  `PreventedIsTheHitTimesTheReduction` read the plate's 11,
  `NewHeroesSimulationTests.TheBastionHoldsTheCrowdAndKitesTheGateBoss` its new hold (11.4).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings (and with `Tools/ArtReview/HeroMotionCapture.cs` copied into the PlayMode tests for the check, then
  removed).
- New `.meta` files with fresh GUIDs: the two scene scripts (`HeroKits.cs`, `HeroKitView.cs`), the three abilities, the three
  heroes, the two test classes; `git ls-files -z '*.meta' | xargs -0 grep -h '^guid:' | sort | uniq -d` prints nothing. No
  scene, prefab, setting or package changed; the art sets of docs/68 are referenced, not changed.
- EditMode (Unity's): `DevelopmentSwitchTests` (`EachNewHerosFilePutsItOnTheRoster`: each file, any text but `off`, that hero
  alone, its definition in Resources; the release-build test with the three files ignored),
  `FoundrySimulationSceneValueTests.TheNewHeroesAreTheirAssets` (each asset the simulation's hero and docs/68's look; every
  earlier hero's new fields at their defaults), `NewHeroKitTests` (5: the halo's bank and flare on the Saw alone and a gate
  boss's half; Overclock's step and seconds; the Bow's kindling, its cap, a new target, the Saw kindling nothing; Signal
  Flare's mark on the marked alone, one at a time, a gate boss's half; the aim with nothing heavy).
- PlayMode, `NewHeroesFlowTests` (10 cases in 8 tests): each switch starts a run with its health, signature, rendered set,
  portrait and kit, and skill 1 plays its own Cast clip; the Bastion walks at 0.85 of the Vanguard; without the files (or
  `off`) the hero choice is unchanged; the map choice shows all six with their portraits and every weapon a signature; Molten
  Guard blocks and feeds the halo, then comes off; the retort flares after banked blows, once; Overclock readies the Mortar
  60 % faster and arcs four, two without it; Signal Flare strikes the heaviest, splashes and marks, the Bow aims at the elite
  and kindles a stack a shot; five strikes that each fell three unlock the Voltwright on the Vaults' clear and not The
  Foundry's; a frame of each kit and its view allocates nothing.

**Unity's suites are the lead's** (no Unity in the worktree). EditMode - the new classes and those over what this step
touched (the switches, the assets, the localisation, the telemetry, the abilities, the weapons' landing path, the art sets
now worn):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.NewHeroKitTests;Cryptforge.Tests.NewHeroRuleTests;Cryptforge.Tests.NewHeroesSimulationTests;Cryptforge.Tests.DevelopmentSwitchTests;Cryptforge.Tests.FoundrySimulationSceneValueTests;Cryptforge.Tests.LocalisationAssetTests;Cryptforge.Tests.LocalisationTableTests;Cryptforge.Tests.RunTelemetryTests;Cryptforge.Tests.AbilityTests;Cryptforge.Tests.WeaponBehaviorTests;Cryptforge.Tests.CombatStateTests;Cryptforge.Tests.WeaponRosterTests;Cryptforge.Tests.WeaponForgeTests;Cryptforge.Tests.HeroStatsTests;Cryptforge.Tests.BastionArtSetTests;Cryptforge.Tests.VoltwrightArtSetTests;Cryptforge.Tests.BeaconkeeperArtSetTests;Cryptforge.Tests.RenderedCharacterArtTests"

PlayMode - the new flows and those through the changed scene paths (the roster and both choosers, the attacker's and the
ability controller's frames, the hero's health, the effects and the contact shadow, telemetry, the parity runs):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "NewHeroesFlowTests;RiftbladeFlowTests;RiftbladeAnimationTests;CinderArcanistTests;HeroAndMapChoiceFlowTests;MapChoiceFlowTests;PaintedScreensFlowTests;WeaponRosterFlowTests;WeaponLoadoutFlowTests;AbilityFlowTests;HeroSkillsFlowTests;SkillButtonsFlowTests;PaintedHeroSkillEffectFlowTests;GateBossFlowTests;WardenFlowTests;MirrorSentryFlowTests;EliteStepInFlowTests;TelemetryFlowTests;SkillTelemetryFlowTests;CombatSceneTests;SimulationParityTests;HeroFeelTests;FoundryActorDepthTests;HordeBodyPoolTests;BurnEffectsTests;StaffSplashTests"

Captures: `pwsh -File Tools/ArtReview/Run-HeroMotionCapture.ps1 -Only bastion,voltwright,beaconkeeper` (the new setups write
the hero's switch and `hero.txt`; the Bastion framed 1.6 high round 0.9 over its feet, the Beaconkeeper 1.45 round 0.7):
each hero's stance, walks, strikes on the move and skill 1 in the Foundry.

### 11.7 What is left

- **Skills 2 and 3** (sections 2.2-2.3, 3.2-3.3, 4.2-4.3, 5.8; question 6): the Bastion's and the Beaconkeeper's built
  2026-12-08 behind their switches and `skills.txt` (section 12); the Voltwright's research only, Tess's skill 2 still to
  design (Ground Out failed).
- **The shared pool** (section 6): each new hero takes its weapon out of the pool; all three together empty it. The new
  shared weapons (another agent's step) must refill it before the six ship together; then the gate bosses' shares want a
  re-read (question 3). Built 2026-12-07: docs/70's three refill it in the scene behind `development/shared-weapons.txt`
  (docs/70 section 13, its adb commands with the three heroes' files).
- **The art the kits still borrow**: the three icons, the greybox rings, lines and pips, and Molten Guard playing the
  Bastion's Groundbreak cast (its own since 2026-12-22, docs/68 "Bastion"). docs/68's phone checks (11.3).
- **For the owner**: questions 3 (the gate band), 4 (now answered by the plate's trim, for the owner to feel), 5 (Sable's
  hardness) and 6 (skills 2 and 3); the Turkish working names; Sable's death and victory lines.
- **For the lead**: the Unity suites above, the captures, and docs/23's APK for the phone.

## 12. Skills 2 and 3 built (2026-12-08)

The Bastion's **Groundbreak** and **Halo Cast** and the Beaconkeeper's **Piercing Volley** and **Scatter Shot** (sections
2.2-2.3, 4.2-4.3) are built in the scene and the simulation through shared bodies, behind development switches, as docs/57
section 13.1's phase 1 built the Vanguard's and Ilya's. The Voltwright's two stay research (Ground Out failed, 5.8; Tess's
skill 2 is still to design). Nothing changes without the switches: a release build ignores every development file, and the
default batch is byte-identical (12.4).

### 12.1 The switches

- **On the phone**: the hero's own file (`development/bastion.txt` or `beaconkeeper.txt`, section 11.1) and
  `development/skills.txt` with `2` (skill 2) or `3` (skills 2 and 3), docs/57's file - for example:

      echo on> bastion.txt
      echo 3> skills.txt
      adb push bastion.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/
      adb push skills.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/

  The Forge's Skills tab can also forge them for a switched-on hero, as docs/57's phase 4 opens any hero's skills 2 and 3
  (first clear of floors 2 and 3, then the Forge): `Hero_Bastion` and `Hero_Beaconkeeper` now carry them, so a run of either
  hero carries what the profile forged. Without the hero's file neither hero is on the roster, so nothing reaches them.
  With `autopilot.txt` the development autopilot presses them at the simulation's moments.
- **In the simulation**: `FoundryLevers.Skills` (2 or 3) and `SkillTwoOff`, docs/57's levers (`SkillsOf` names the
  Bastion's and the Beaconkeeper's two now). `NewHeroesResearch`'s `s2` / `s3` words map onto them for these two heroes
  (s2: Skills 2; s3: Skills 3 with skill 2 off; both: Skills 3); for the Voltwright they still set its kit's research skills.

### 12.2 What is built, and where

| Piece | As built | Where |
|---|---|---|
| The kinds | `AbilityKind.Groundbreak` 9, `HaloCast` 10, `PiercingVolley` 11, `ScatterShot` 12 (appended); `AbilityRuntime.Skill` takes them: each must deal damage (`Strikes`), the two throws act at once (duration 0 allowed, nothing held), Groundbreak's daze and Scatter Shot's slow hold their seconds, the slow under 1 | `AbilityRuntime` |
| The assets | `Ability_Groundbreak` (damage 15, radius 2.5, cooldown 16, duration 1 = the daze, amount 8 = the bank's share), `Ability_HaloCast` (32, half-width 0.9, 14, duration 0, amount 5 = the length), `Ability_PiercingVolley` (62.5, 0.6, 14, 0, 7), `Ability_ScatterShot` (25, radius 3, 16, duration 2, amount 0.5 = the slow), each with a tap hint; skills 2 and 3 of `Hero_Bastion` and `Hero_Beaconkeeper`. Stand-in icons: Groundbreak the Forge Burst's, the throws the Shield Rush's, Scatter Shot the Flame Sigil's. docs/60 rows, English and working Turkish (Yer Kıran, Hale Atışı, Delen Ok, Dağınık Atış; the owner reviews the tr column) | `Data/Abilities`, `Resources/DevelopmentHeroes`, `Strings.txt` |
| The numbers | `BastionRule.Groundbreak*`, `HaloCast*`; `BeaconkeeperRule.Volley*`, `Scatter*` (docs/69's, unchanged); the simulation's `Groundbreak()`, `HaloCast()`, `PiercingVolley()`, `ScatterShot()` restate them, `FoundrySimulationSceneValueTests.TheNewHeroesAreTheirAssets` pins each to its asset | `BastionRule`, `BeaconkeeperRule` |
| The shared bodies (never inlined; the research's arithmetic moved here) | `BastionRule.GroundbreakStrike` (scaled damage + bank x share), `RetortState.Cash`; `SkillRule.Heading` (the research's `Normalize`, none = (0, -1)), `LineEnd`, `WithinBand` (each squared radius cast to float), `OnPath`, `Scaled`, `SlowOn`, `IsAimed`; `SkillFootwork.Groundbreaks` (3 within its reach or an elite), `Scatters` (4 within its reach or out of a surround), `ThrowInner` (Halo Cast beyond the first weapon's reach), `ReachOf` (the slam's and the ring's radius, a throw's length) | `BastionRule`, `SkillRule`, `SkillFootwork` |
| The scene's strike | `AbilityController` slots 2 and 3: **Groundbreak** cashes the halo's bank (`RetortCash`, the Bastion's kit; `RetortCashed` counts it), strikes every living enemy within 2.5 for `GroundbreakStrike` and dazes all but the gate boss (`SlowStatus`); **Scatter Shot** strikes every enemy within 3 and slows it (the gate boss half); **Halo Cast / Piercing Volley** strike every enemy on one capsule from the hero (`OnPath`), aimed along the autopilot's heading, else at the heaviest elite or gate boss in the throw's band (`IsHeavy` = `EncounterController.IsHeavy`, `BeaconkeeperRule.Heavier`), else along the stick, else at the nearest within the length, else the last facing; `Thrown` tells the view. Each returns what it struck, so a press on nothing is `Wasted` (docs/57 5.3). `KitSkillDealt` sums their damage | `AbilityController`, `CombatSetup` (`IsHeavy` in `StartSkills`, `RetortCash` in `StartHeroKit`) |
| The autopilot | `DevelopmentAutopilot.Timed`: `Groundbreaks`, `Scatters`, the throws at `HeavyBeyond` (the simulation's); the clumsy cohort on cooldown with an enemy in `ReachOf`, the throws toward the nearest (`SkillRule.IsAimed`) | `DevelopmentAutopilot` |
| The simulation | The research's `KitSkill` bodies for the four moved onto docs/57's path: `SkillsOf`, `BuildSkills`, `PilotSkills` (`Timed` / `OnCooldown`), `UseSkill` -> `Slam`, `Scatter`, `Throw` (`DescentSimulation.NewHeroes.cs`), the same bodies the scene calls. `KitSkillKind` keeps the Voltwright's two. `FoundryResult.RetortCashed` is new (the bank Groundbreak cashed) | `DescentSimulation.HeroSkills.cs`, `.NewHeroes.cs`, `NewHeroesResearch` |
| The look (greybox) | `HeroKitView`: Groundbreak a molten ring bursting out to its reach round the Bastion, Scatter Shot an ochre one round the Beaconkeeper, each throw its line along the floor for 0.25 s (ember for Halo Cast, ochre for the volley) | `HeroKitView` |

**One difference from the research, on purpose: the pilot's order.** The research pressed a kit hero's skills 2 and 3
before skill 1 in the frame (`PilotKit`); the scene's autopilot presses skill 1 first, then skills 2 and 3
(`DevelopmentAutopilot.Update`: `TryAbility`, then `TrySkills`), and docs/57's path does the same (`PilotAbility`, then
`PilotSkills`), so the built simulation now follows the scene. Checked that this is the only difference: a binary built
with the research's order put back on the new path (`E:/agent-skills-sb/bin-order`) replays lead-integrate-43's research
**byte for byte** (`newheroes-runs.csv`, `newheroes.csv` and `newheroes.md`, seeds 1-40, careful and clumsy, `bastion s2 s3`,
`sable s2 s3`, `bastion s3`, `sable s2`).

### 12.3 Measured: 5.8's table again

`NewHeroesResearch` as 5.8 read it (seeds 1-200, `typical` hands, the whole climb, roster `today`, the four cohorts that
press skills), on a binary built at lead-integrate-43 (the research levers, `E:/agent-skills-sb/reads/before`) and on this
branch (the built skills, `reads/after`). The climb of 200, careful / standing / first-card / clumsy; the careful fights
(P50, the three gate bosses); the skills' share of the hero's damage, careful ; clumsy; presses a floor of skill 2 ; 3,
careful / clumsy.

| Hero | The climb (before) | The climb (built) | Careful fights (s), built | Skills' share, built | Presses, built |
|---|---|---|---|---|---|
| Orr (skill 1 alone) | 199 / 198 / 200 / 174 | 199 / 198 / 200 / 174 | 38 ; 42 ; 38 | - | - |
| + Groundbreak | 200 / 199 / 199 / 179 | 200 / 199 / 199 / 179 | 38 ; 41 ; 38 | 0.6 % ; 1.0 % | 3.0 / 8.4 |
| + Halo Cast | 200 / 198 / 198 / 179 | 200 / 198 / 198 / 179 | 38 ; 41 ; 38 | 0.6 % ; 2.2 % | 2.1 / 14.1 |
| + both | 200 / 200 / 200 / 183 | 200 / 200 / 200 / 183 | 37 ; 41 ; 37 | 1.1 % ; 3.1 % | 3.0 ; 2.1 / 8.1 ; 14.0 |
| Sable (skill 1 alone) | 189 / 128 / 118 / 37 | 189 / 128 / 118 / 37 | 35 ; 38 ; 36 | - | - |
| + Piercing Volley | 190 / 127 / 120 / 44 | 190 / 127 / 120 / **41** | 34 ; 38 ; 35 | 1.3 % ; 2.9 % | 2.5 / 11.2 |
| + Scatter Shot | 195 / 176 / 145 / 59 | 195 / 176 / 145 / 59 | 34 ; 37 ; 35 | 0.7 % ; 2.1 % | 1.6 / 9.2 |
| + both | 196 / 173 / 147 / 76 | 196 / 173 / 147 / **81** | 32 ; 37 ; 34 | 2.0 % ; 4.6 % | 2.5 ; 1.6 / 12.5 ; 9.3 |

- **Sable matches 5.8 to the run** before the build (5.8's own rows: 189 / 128 / 118 / 37, 190 / 127 / 120 / 44,
  195 / 176 / 145 / 59, 196 / 173 / 147 / 76; the same fights and shares). **The Bastion's climb differs from 5.8's** (its
  clumsy 174-183 against 5.8's 187-193) because its plate is 11 now, not 25 (section 11.4); its skills' shares and presses
  are 5.8's (0.6 % ; 1.0 %, 3.1 / 8.2 there).
- **Built against before**: the skill-1-alone rows are the same 1,600 runs to the byte; of the 4,800 runs with a skill 2
  or 3, 4,680 are identical, and the 120 that move are the pilot's order (12.2) - the Bastion's 4, Sable's 116, mostly
  the clumsy one's (its Scatter Shot and Piercing Volley now pressed after a Signal Flare of the same frame). The clumsy
  climb moves 44 -> 41 with the volley alone and 76 -> 81 with both, inside a 200-seed read's noise (about 8 either way,
  docs/41); every other number is the same or a tenth away.
- 5.8's conclusions stand: **Scatter Shot is the answer to Sable's crowd weakness** (standing 128 -> 176, first-card
  118 -> 145, clumsy 37 -> 59; with both skills 81); **the Bastion needs nothing more** (its skills 1-3 % of its damage).
  No careful gate fight's P50 falls under 32 s.
- Exploration seeds only (docs/56); no confirmation block was spent, as nothing shipped by default changes.

### 12.4 The gate: the default batch byte-identical

docs/65 2.5's gate, as section 11.5 ran it: docs/62 12.6's command on 2 and 4 floors (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0
FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) and P0a's Outworks probe
(`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary built at
lead-integrate-43 (`9b8d06b0`; its later `b0e24c1e` changes a test only) and one built at this branch's simulation, each
with its own `FOUNDRY_OUT` (`E:/agent-skills-sb/gate/out-before-*`, `out-final-*`; `gate.sh`, `compare.sh`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |

15 of 17 files byte-identical, the other two in time only. Why: every path the build adds reads a run carrying skills 2 or
3 (`FoundryLevers.Skills` above 1, never in a batch) or a new kind; the moved bodies compute what the research's inline
code did (the same float operations, .NET being strict about float), and the new `SkillRule` / `SkillFootwork` bodies are
called by nothing a shipped run reaches but `HeavyBeyond`'s band test (the Beacon's aim, the Beaconkeeper's alone).

### 12.5 Tests and checks

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,563 passed**, none failed (1,554 at the start, 9
  new in `NewHeroSkillsTests`: docs/69's numbers and the simulation's copies; the kinds appended, each a skill that strikes,
  the throws instant, the slow under 1; `GroundbreakStrike` and `Cash`; the heading, the line's end and the band; the
  moments and reaches; at Skills 1 the two heroes' runs field for field and line for line whatever the levers beside it;
  at Skills 3 each skill pressed and striking for the careful and the clumsy cohort, Groundbreak dazing, Scatter Shot
  slowing, a seed replaying line for line; Skills 2 and `SkillTwoOff` carrying one each; Groundbreak cashing the halo).
  `NewHeroesSimulationTests.TheProposedSkillsArePressedAsIfForged` now presses the two heroes' built skills through
  `Skills` 3.
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings (the PlayMode tests included).
- Six new `.meta` files with fresh GUIDs (the four abilities, the two test classes);
  `git ls-files -z '*.meta' | xargs -0 grep -h '^guid:' | sort | uniq -d` prints nothing. No scene, prefab, setting or
  package changed.

**For the lead, in Unity** (no Unity in the worktree; the PlayMode tests were written, not run - expect small timing or
precondition fixes, as handoff section 8 warns). EditMode - the new class, the assets' pins, the localisation, the
abilities and the simulation's neighbours:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.NewHeroSkillsTests;Cryptforge.Tests.FoundrySimulationSceneValueTests;Cryptforge.Tests.NewHeroesSimulationTests;Cryptforge.Tests.NewHeroRuleTests;Cryptforge.Tests.NewHeroKitTests;Cryptforge.Tests.HeroSkillRuleTests;Cryptforge.Tests.FoundrySkillsTests;Cryptforge.Tests.LocalisationAssetTests;Cryptforge.Tests.LocalisationTableTests;Cryptforge.Tests.AbilityTests;Cryptforge.Tests.DevelopmentSwitchTests"

PlayMode - `NewHeroSkillsFlowTests` (new, 7 tests, 9 cases: without `skills.txt` the two heroes carry skill 1 alone;
Groundbreak cashes the bank into its slam and dazes all but the gate boss, its burst shown; Halo Cast aims at the heaviest
beyond the halo, not a heavier one inside it, and strikes its line; Piercing Volley strikes through its line at the
heaviest, and along the autopilot's heading when given one; Scatter Shot strikes and slows the ring, the gate boss half;
a press on nothing is wasted) and the flows through the touched paths:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "NewHeroSkillsFlowTests;NewHeroesFlowTests;HeroSkillsFlowTests;SkillButtonsFlowTests;SkillForgeFlowTests;SkillNoticeFlowTests;SkillTelemetryFlowTests;PaintedHeroSkillEffectFlowTests;AbilityFlowTests;GateBossFlowTests"

On the phone (docs/23's development APK): the two files of 12.1, then each hero's skills 2 and 3 by hand and with
`autopilot.txt`.

### 12.6 Open

- **The art**: the four icons are stand-ins and the looks greybox rings and lines; the Bastion's rendered Cast clip (docs/68's
  Groundbreak slam) still plays for Molten Guard (skill 1), not for Groundbreak - skills 2 and 3 play no cast clip yet.
  2026-12-22: the Bastion's three skills each play their own pose (docs/68 "Bastion"); not yet seen in Unity.
- **The Turkish names** are working names, for the owner.
- **The throw's aim with a finger down**: a player's press aims at the heaviest elite or gate boss in the band first and
  only then along the stick; whether the stick should win (as the Shield Rush's does) is the phone's call.
- **The Voltwright's skills 2 and 3** (question 6) and **the unlock's timing** - the simulation plays the skills from the
  run's start as if forged, as docs/57 phase 2 and 5.8 did.

## 13. Tess's skill 2: the Barrage (2026-12-08)

Section 5.8 found the Voltwright's proposed skill 3, Ground Out, failing (the careful pilot never leapt; the clumsy one's
leaps cost it 11 climbs) and proposed Coil Anchor for skill 3 and a new skill 2 that deepens the artillery rather than moves
her. This section designs that skill 2 - **the Barrage** - adds it to the simulation as a research skill beside her others,
and measures it. **Research only**: no `AbilityKind`, asset or scene code carries it; nothing a release build or the default
batch plays changes (13.5). Exploration seeds only (docs/56: 1-2000); no confirmation block was read.

### 13.1 The design

- **Role and fantasy:** Tess plants the coil and the Mortar fires three shells at once onto the thickest part of the crowd
  within its reach - "fire for effect" as a button. It deepens the crowd artillerist (docs/57 3.0: skill 2 deepens the
  identity), asks for no aim and moves nothing: she stays put, fragile, and the crowd that reaches her is thinner.
- **Aim (no aim asked, docs/57 3.0):** every living enemy within the Mortar's reach (its `TargetReach`, 4 and whatever the
  Reach tome adds) is a candidate centre; its count is the living enemies within the Mortar's blast of it (its
  `SplashRadius`, 2.5 and the area line), itself included. The densest is the candidate with the most, the nearer to Tess
  on a tie, the earlier in Targeting's order on a second (`BarrageRule.Denser`, `InBlast`).
- **Numbers (as designed, `BarrageRule`):** **3 shells**, each **34 scaled by the Mortar's build** (`SkillRule.Scaled` over
  the Mortar's damage and base: the Mortar's base is 34, so each shell lands what one of her Mortar's shells of that build
  lands), each striking every living enemy within the Mortar's blast of the centre, **a gate boss half** (`OnGateBoss`, as
  Conductive's arcs), **every 12 s**. The shells land at once as instant hits (docs/57 3.0: no projectile objects); each
  gathers its blast anew, so what the first fells the next finds gone. Its blast and reach grow with the Mortar's area and
  reach lines, its damage with the Mortar's damage lines and the Force tome - the build scaling of docs/57 3.0, read from
  the Mortar rather than "the first weapon" (the same weapon for Tess, whose slot 1 is always her Mortar).
- **The pilot** (`FiresNow`): the timing cohorts (careful, standing, first-card) fire when the densest point holds **4** or
  more (docs/57's Flame Sigil crowd); the clumsy one on cooldown with any enemy within the Mortar's reach; the auto-farmer
  never. A realistic pilot presses a reaction after the moment came; never while the boss's reveal holds the fight.
- **Coil Anchor as skill 3** (5.8's proposal): unchanged, docs/69 3.2's numbers, in skill 3's slot (the research's
  `anchor3` word). The coil at her feet is what keeps a crowd off the fragile artillerist; it covers the weakness, as
  docs/57 3.0 asks of skill 3.

**The variants read** (the research's words after `barrage`):

| Variant | What differs | Words |
|---|---|---|
| **Salvo** (as designed) | every shell on the densest point | `barrage` |
| Salvo, lighter | 3 x 20 a shell (the first draft) | `barrage shells 3 20 12` |
| Spread | each next shell on the densest point of the enemies no shell has struck | `spread` |
| Shells arc | each shell arcs as the Mortar's own (Conductive's 2 jumps at 50 %, Overclock's 2 more), the arcs the skill's work | `shellarcs` |
| Crowd 3 | the timing pilot fires at 3 in the blast | `crowd 3` |

### 13.2 The probes (seeds 1-200, then 1-400)

`NewHeroesResearch`, `typical` hands, the whole climb, the four cohorts that press skills, `FOUNDRY_PARALLEL=6`; each
variant against **Tess with skill 1 and Coil Anchor as skill 3** on the same seeds (the base). The climb, careful / standing
/ first-card / clumsy, and the clumsy cohort's paired change in points (90 % CI, 10,000 resamples of seeds); the careful
fights' P50 (Warden ; Regent ; Myrr); the Barrage's share of Tess's damage, careful ; clumsy
(`E:/agent-tess/reads/p1*`, `p2*`; binary of the branch's first commit, the variant named by words).

**Round 1, seeds 1-200** (the lighter salvo, 3 x 20 / 12 s, was the design then):

| Roster | Variant | The climb (of 200) | Clumsy change | Careful fights (s) | Barrage's share |
|---|---|---|---|---|---|
| today | skill 1 alone | 200 / 197 / 199 / 135 | -3.5 | 36 ; 37 ; 36 | - |
| today | **base** (+ Coil Anchor as skill 3) | 200 / 199 / 200 / 142 | - | 35 ; 37 ; 36 | - |
| today | salvo 3 x 20 | 200 / 199 / 199 / 155 | +6.5 (+0.5 to +12.5) | 35 ; 36 ; 36 | 4.8 % ; 5.3 % |
| today | spread 3 x 20 | 200 / 200 / 198 / 157 | +7.5 (+2.0 to +13.0) | 35 ; 36 ; 36 | 5.2 % ; 5.8 % |
| today | shells arc 3 x 20 | 200 / 200 / 199 / 158 | +8.0 (+2.5 to +13.5) | 36 ; 36 ; 36 | 5.5 % ; 5.9 % |
| today | **salvo 3 x 34** | 200 / 198 / 200 / 166 | **+12.0** (+6.5 to +17.5) | 35 ; 37 ; 35 | 5.2 % ; 5.8 % |
| today | crowd 3 (3 x 20) | 200 / 199 / 200 / 155 | +6.5 (+0.5 to +12.5) | 36 ; 36 ; 35 | 5.2 % ; 5.3 % |
| six | skill 1 alone | 199 / 192 / 195 / 126 | +3.5 | 39 ; 43 ; 38 | - |
| six | **base** | 199 / 197 / 195 / 119 | - | 38 ; 42 ; 38 | - |
| six | salvo 3 x 20 | 200 / 197 / 199 / 137 | +9.0 (+3.0 to +15.5) | 38 ; 41 ; 37 | 3.5 % ; 5.1 % |
| six | spread 3 x 20 | 200 / 198 / 199 / 140 | +10.5 (+5.5 to +16.0) | 38 ; 41 ; 38 | 3.6 % ; 5.4 % |
| six | shells arc 3 x 20 | 198 / 198 / 199 / 147 | +14.0 (+8.5 to +19.5) | 38 ; 42 ; 37 | 3.7 % ; 5.3 % |
| six | **salvo 3 x 34** | 199 / 197 / 198 / 146 | **+13.5** (+7.5 to +19.5) | 37 ; 41 ; 37 | 3.8 % ; 5.6 % |
| six | crowd 3 (3 x 20) | 200 / 195 / 200 / 137 | +9.0 (+3.0 to +15.0) | 38 ; 41 ; 37 | 4.2 % ; 5.1 % |

**Round 2, seeds 1-400**, the Mortar's own shell (3 x 34 / 12 s) as the salvo, alone and with the levers:

| Roster | Variant | The climb (of 400) | First-card change | Clumsy change | Careful fights (s) | Barrage's share |
|---|---|---|---|---|---|---|
| today | **base** | 400 / 398 / 395 / 281 | - | - | 35.9 ; 36.8 ; 36.0 | - |
| today | **salvo 3 x 34** | 400 / 397 / 397 / 321 | +0.50 (0.00 to +1.25) | **+10.00** (+6.00 to +14.00) | 34.7 ; 36.5 ; 35.4 | 5.3 % ; 5.9 % |
| today | salvo, shells arc | 400 / 400 / 399 / 308 | +1.00 (+0.25 to +2.00) | +6.75 (+2.75 to +11.00) | 35.5 ; 36.5 ; 36.1 | 6.0 % ; 6.5 % |
| today | spread, shells arc | 400 / 399 / 398 / 321 | +0.75 (-0.25 to +1.75) | +10.00 (+6.00 to +14.25) | 34.8 ; 36.5 ; 34.8 | 6.5 % ; 7.2 % |
| six | **base** | 399 / 392 / 387 / 237 | - | - | 38.4 ; 42.1 ; 38.4 | - |
| six | **salvo 3 x 34** | 399 / 396 / 395 / 294 | +2.00 (+0.50 to +3.50) | **+14.25** (+10.00 to +18.50) | 37.7 ; 41.5 ; 37.6 | 3.8 % ; 5.6 % |
| six | salvo, shells arc | 398 / 393 / 394 / 294 | +1.75 (+0.25 to +3.25) | +14.25 (+9.75 to +18.75) | 37.2 ; 41.2 ; 37.8 | 4.2 % ; 6.1 % |
| six | spread, shells arc | 400 / 391 / 395 / 300 | +2.00 (+0.50 to +3.50) | +15.75 (+11.50 to +20.00) | 37.1 ; 41.0 ; 37.6 | 4.5 % ; 6.6 % |

What the probes found:
- **The Barrage helps the cohort it should and leaves the gate alone.** The clumsy climb rises 6.5-16 points in every variant
  on both rosters, every CI above zero; the careful, standing and first-card cohorts are at or near their ceiling and move
  0-2 points; the careful gate fights move under a second (its shells take half on a gate boss, and the timing pilot's
  crowd of 4 seldom stands at the boss).
- **The heavier shell is what pays**: 3 x 34 against 3 x 20 is +12 against +6.5 (today) and +13.5 against +9 (six) at 200
  seeds, for about the same share of her damage (5.2 % against 4.8 %). With 34 a shell, one shell fells what 20 left
  standing; a lighter salvo spends its later shells on what its first already took.
- **The spread and the shells' arcs add nothing the probes can separate** (+10.00 / +14.25 for the plain salvo, +6.75 to
  +15.75 with the levers, every pair of CIs overlapping): the salvo's first shell fells most of its blast, and what is
  left for a second point is thin. The salvo is kept for being the simplest to build and to read on the phone (three
  impacts on one place), and the arcs stay the Mortar's own weapon's.
- **Where it saves the clumsy Tess** (seeds 1-400, today): her floor-1 deaths at the boss fall 65 -> 45 of the runs that
  reached it, in the halls 27 -> 18 - the clumsy pilot fires on cooldown into whatever stands within 4, the crowd round the
  Warden and the packs that reach her.
- The salvo's later shells often strike nothing in clumsy hands (its enemies a shell: 1.0 clumsy, 1.9 careful): it fires on
  cooldown into a thin crowd. Crowd 3 for the timing pilot presses more (9.2 against 7.2 a floor, today) for the same climbs.

### 13.3 The read: seeds 1-2000

The salvo as designed (`barrage`: 3 x 34 / 12 s, crowd 4) against the base (`anchor3`: skill 1 and Coil Anchor as skill 3)
on the same seeds, `NewHeroesResearch`, seeds 1-2000, `typical` hands, the four cohorts that press skills, the whole climb,
the final binary (`870ed799`, `E:/agent-tess/bin-after`; `reads/r2000today-*`, `r2000six-*`; about 38 and 28 minutes on 6
threads). The climb of 2000 and the paired change in points (90 % CI, 10,000 resamples of seeds, `E:/agent-tess/tess.py`):

| Roster | Cohort | Base | Barrage | Change, points (90 % CI) |
|---|---|---|---|---|
| today | careful | 2000 | 2000 | 0.00 |
| today | standing | 1991 | 1995 | +0.20 (-0.10 to +0.50) |
| today | first-card | 1973 | 1987 | +0.70 (+0.30 to +1.10) |
| today | **clumsy** | 1476 | **1619** | **+7.15** (+5.45 to +8.85) |
| six | careful | 1997 | 1997 | 0.00 (-0.15 to +0.15) |
| six | standing | 1961 | 1972 | +0.55 (0.00 to +1.10) |
| six | first-card | 1945 | 1972 | +1.35 (+0.70 to +2.00) |
| six | **clumsy** | 1300 | **1481** | **+9.05** (+7.20 to +10.90) |

The careful gate fights, P50 (P90) of the felled fights - the Forge Warden ; the Glass Regent ; Rootmother Myrr - and the
share inside the band's 45-65 s:

| Roster | Base | Barrage |
|---|---|---|
| today | 35.5 (44) ; 36.8 (46) ; 35.9 (46) - 8 / 13 / 12 % in the band | 34.8 (44) ; 36.3 (45) ; 35.4 (45) - 6 / 11 / 9 % |
| six | 37.7 (47) ; 41.3 (51) ; 38.0 (49) - 16 / 33 / 20 % | 37.3 (46) ; 40.5 (51) ; 37.4 (48) - 14 / 29 / 18 % |

The skills at work, every floor played: presses a floor of skill 2 ; skill 3; the Barrage's share of Tess's damage; all
skills' share (the base's, Coil Anchor alone); the enemies a shell struck:

| Roster | Cohort | Presses (Barrage ; Coil Anchor) | Barrage's share | Skills' share (base's) | Struck / shell |
|---|---|---|---|---|---|
| today | careful | 7.2 ; 1.5 | 5.2 % | 5.7 % (0.6 %) | 1.9 |
| today | standing | 7.1 ; 1.4 | 5.2 % | 5.7 % (0.6 %) | 1.9 |
| today | first-card | 7.4 ; 1.5 | 5.3 % | 5.9 % (0.6 %) | 1.9 |
| today | clumsy | 14.7 ; 6.6 | 5.9 % | 7.9 % (2.2 %) | 1.0 |
| six | careful | 5.0 ; 1.6 | 3.7 % | 4.3 % (0.6 %) | 1.9 |
| six | standing | 5.0 ; 1.5 | 3.8 % | 4.3 % (0.6 %) | 1.9 |
| six | first-card | 5.1 ; 1.7 | 3.7 % | 4.3 % (0.7 %) | 1.8 |
| six | clumsy | 14.7 ; 7.2 | 5.5 % | 7.5 % (2.1 %) | 1.0 |

- **The clumsy Tess is the one it carries**: +7.15 points on today's roster and +9.05 with all six, both CIs far above zero
  (+5.45 and +7.20 at their lower ends) - 143 and 181 more climbs of 2000. Where: floor 1's deaths at the boss 280 -> 229
  and in the halls 122 -> 84 of 2000 (today); 372 -> 293 and 118 -> 79 (six). The 200- and 400-seed probes read it higher
  (+10 to +14); 2000 seeds settle it at 7-9 points.
- **The timing cohorts gain a little, the careful one nothing** (at its ceiling): first-card +0.70 and +1.35, both CIs above
  zero; standing +0.20 and +0.55.
- **The gate stays the gate**: the careful fights' P50 moves 0.4-0.8 s shorter, every one 35-41 s - over docs/57 3.0's
  "no careful fight under ~32 s", and as far under the 45-65 band as without it (sections 5.2 and 6: the roster's question,
  not the skill's). The shortest careful fight is 19 s (today's Myrr) against the base's 21.
- **Within docs/57's share rule** (a new damage skill under 8 % of the hero's damage): the Barrage is 3.7-5.9 % in every
  cell; with Coil Anchor the skills are 4.3-7.9 %. The timing pilot fires 5-7 times a floor, the clumsy one on every
  cooldown (14.7).
- **What the phone would see**: the timing pilot's salvo lands on a crowd of four or more and its three shells strike 1.9
  enemies each on average - the first takes most of the blast, the next two what survived it; in clumsy hands it fires
  into whatever stands within 4, one enemy a shell.

### 13.4 Recommendation

**Build the Barrage as Tess's skill 2 and Coil Anchor as her skill 3**, at the numbers of 13.1 (the salvo: three of the
Mortar's own shells, 34 each scaled by its build, on the densest point within its reach, a gate boss half, every 12 s;
the timing pilot at a crowd of 4). Why:
- it is the only proposal for her that moves a cohort past noise on 2000 seeds (clumsy +7.15 / +9.05, first-card +0.70 /
  +1.35), where Ground Out cost the clumsy climb and Coil Anchor alone added about 7 of 200 (5.8);
- it keeps her identity - crowd artillery, no movement, the fragile body unchanged - and the gate boss's fight (under a
  second at P50, half a shell on the boss);
- it is cheap to build: an instant strike through two pure bodies, no zone, no projectile, no dash, read from the Mortar
  the scene already holds.

Not recommended: the spread and the shells' arcs (13.2: no read separates them from the salvo, and each costs the scene
more to show), and a lighter shell (3 x 20 helped the clumsy pilot about half as much). If the phone shows the salvo's
three impacts as one, the spread is the lever to try (`spread`, a research word now). This answers question 6 for Tess
unless the owner has an idea of her own.

### 13.5 The gate: the default batch byte-identical

docs/65 2.5's gate, as 11.5 and 12.4 ran it: docs/62 12.6's command on 2 and 4 floors (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0
FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) and P0a's Outworks probe
(`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary built at lead-integrate-43
(`8ce67df0`, section 12's merge) and one built at this branch's simulation (`870ed799`), each with its own `FOUNDRY_OUT`
(`E:/agent-tess/bin-before`, `bin-after`, `gate/out-before-*`, `gate/out-after-*`; `gate/gate.sh`, `compare.sh`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |

15 of 17 files byte-identical, the other two in time only. Why: every path the Barrage adds is reached only through a kit
carrying `KitSkillKind.Barrage` in its `Skill2` (`KitTimed`, `KitOnCooldown`, `UseKitSkill`), which no batch hero carries;
`BarrageRule` is called by nothing else.

**The rebase onto section 12.** The probes (13.2) ran on a binary built before section 12's merge reworked the skills'
path; Tess's research skills ride on her kit as before (`PilotKitSkills`, unchanged), and a check confirmed it: the probe
binary and the final one, the same words (`tess anchor3`, `tess anchor3 barrage shells 3 34 12`), seeds 1-40, the four
cohorts, replay `newheroes-runs.csv` and `newheroes.csv` byte for byte (`E:/agent-tess/reads/rb-old-*`, `rb-new-*`). The
2000-seed read (13.3) is on the final binary.

### 13.6 What the scene build would need

As section 12 built the Bastion's and the Beaconkeeper's (the pattern: an `AbilityKind`, an asset, `AbilityController`'s
strike, the autopilot, the view, docs/57's path in the simulation):

- **The kind and the asset**: `AbilityKind.Barrage` appended (13 after section 12's 12); `AbilityRuntime.Skill` takes it
  (it must deal damage, acts at once: duration 0). `Ability_Barrage`: damage 34 (`BarrageRule.ShellDamage`), cooldown 12,
  amount 3 (the shells), radius 0 (the Mortar's own blast and reach, read at the press); skill 2 of `Hero_Voltwright`;
  Coil Anchor's asset (`Ability_CoilAnchor`, docs/57's Flame Sigil body: `SigilZone`, shocks for heat, `SlowState`) as its
  skill 3. Words (docs/60): the name and a tap hint, English and Turkish.
- **The strike** (`AbilityController`, slots 2 and 3): find the hero's own weapon's runtime (the Mortar; `WeaponLoadout`
  by the hero's weapon id), read its `TargetReach`, `SplashRadius`, `Damage` and `BaseDamage` at the press; the densest
  centre over the encounter's living targets through `BarrageRule.Denser` and `InBlast` (the simulation's `Densest`); then
  each shell: every living target within `InBlast` of the centre struck for `SkillRule.Scaled(34, damage, base)`,
  `BarrageRule.OnGateBoss(…, gateBoss, .5)`, with the hero as source. A press with nothing within the reach is `Wasted`
  (docs/57 5.3). Nothing moves the hero; no projectile object.
- **The autopilot** (`DevelopmentAutopilot.Timed`, one body with the simulation): `BarrageRule.FiresNow(densest, Crowd)`;
  the clumsy cohort on cooldown with an enemy within the Mortar's reach (`SkillFootwork.ReachOf` taking the kind).
- **The simulation**: when built, move the research skill onto docs/57's path as section 12 did (`SkillsOf` naming the
  Voltwright's two, `UseSkill` calling the strike) - and note the pilot's order changes with it (skill 1 first, section
  12.2), so the built read will differ from 13.3 in the runs where Overclock and the Barrage come due in the same frame.
- **The look** (greybox, `HeroKitView`): three cyan-and-ember impacts landing on the centre at once - a ring of the
  Mortar's blast and a short flash, Pip's cyan for the coil's charge; the Mortar's own lob art could be borrowed for the
  three shells' arc. The icon is a stand-in until the owner's.
- **Telemetry** (`run_end`, the Voltwright's keys): `barrage_shells`, `barrage_hits`, `barrage_dealt` (the simulation's
  `FoundryResult.BarrageShells`, `BarrageHits`, `BarrageDealt`).
- **No float product is rounded to an integer** anywhere in the Barrage; the shell count is an integer constant.

### 13.7 Tests and checks

- `BarrageTests` (6, EditMode and CombatChecks): the numbers (`BarrageRule` and the simulation's `Barrage()`); a shell whole
  and a gate boss's share, the blast's edge; the densest point (most, then nearest, a tie keeps the earlier) and the
  pilot's crowd; Tess with the Barrage and Coil Anchor as skill 3, careful and clumsy, salvo and spread: both pressed, every
  press its three shells, the first on its centre, the timing pilot's on a crowd, the shells skill 2's work, the arcs only
  with the lever; off, no hero reads any of it, and a gate boss's share 0 lands nothing on the boss; the shell scaled by the
  Mortar's build.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,569 passed**, none failed (lead-integrate-43's 1,563
  and 6 new).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings.
- Three new `.meta` files with fresh GUIDs (`BarrageRule.cs`, `DescentSimulation.Barrage.cs`, `BarrageTests.cs`); the
  duplicate-GUID check prints nothing. No asset, scene, prefab, setting or package changed.
- For the lead in Unity (EditMode): `Cryptforge.Tests.BarrageTests;Cryptforge.Tests.NewHeroesSimulationTests;Cryptforge.Tests.NewHeroRuleTests`.
- The research: `NewHeroesResearch` with `HEROES_LIST="tess anchor3;tess anchor3 barrage"` (13.3's environment); the data
  are in `E:/agent-tess/` (outside the repository).

## 14. Tess's skills 2 and 3 built (2026-12-09)

Section 13.4's recommendation built: the Voltwright's **Barrage** (skill 2) and **Coil Anchor** (skill 3) in the scene and
the simulation through shared bodies, behind development switches, as section 12 built the Bastion's and the
Beaconkeeper's and docs/46 section 9 the Riftblade's. **Ground Out is dropped** (5.8): it stays a research skill on the
simulation's kit, behind `NewHeroesResearch`'s `groundout` word, for the record. Nothing changes without the switches: a
release build ignores every development file, and the default batch is byte-identical (14.4).

### 14.1 The switches

- **On the phone**: `development/voltwright.txt` (section 11.1) and `development/skills.txt` with `2` (the Barrage) or `3`
  (the Barrage and Coil Anchor), docs/57's file:

      echo on> voltwright.txt
      echo 3> skills.txt
      adb push voltwright.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/
      adb push skills.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/

  The Forge's Skills tab can forge them too (docs/57 phase 4: first clear of floors 2 and 3, then the Forge):
  `Hero_Voltwright` now carries them, so a run of Tess carries what the profile forged. With `autopilot.txt` the
  development autopilot presses them at the simulation's moments.
- **In the simulation**: `FoundryLevers.Skills` (2 or 3) and `SkillTwoOff`, docs/57's levers (`SkillsOf` names Tess's two
  now). `NewHeroesResearch`'s words for Tess (the change is documented in its header):

  | Word | Before (section 13) | Now |
  |---|---|---|
  | `s2` | Coil Anchor in skill 2's slot on the kit (5.8's reading) | the Barrage: `Skills` 2 |
  | `s3` | Ground Out in skill 3's slot on the kit | Coil Anchor: `Skills` 3 with `SkillTwoOff` (both with `s2`: `Skills` 3) |
  | `barrage` | the Barrage in skill 2's slot on the kit | an alias of `s2` |
  | `anchor3` | Coil Anchor in skill 3's slot on the kit | an alias of `s3` |
  | `shells N DAMAGE COOLDOWN` | the kit's Barrage retuned | the asset's numbers retuned through `FoundryLevers.TuneSkill` (Amount, Damage, Cooldown) |
  | `spread`, `shellarcs`, `crowd N`, `shellboss S` | the kit's Barrage's fields | `FoundryLevers.BarrageSpread`, `BarrageArcs`, `BarrageCrowd`, `BarrageBossShare` (research levers of the simulation alone; the scene plays the salvo at `BarrageRule`'s numbers) |
  | `groundout` | - | Ground Out in skill 3's slot on the kit (5.8's failed proposal) |

  So section 13's commands (`tess anchor3`, `tess anchor3 barrage`, `... shells 3 34 12`, `... spread shellarcs`) still
  run and read the built skills; 5.8's `tess s2 s3` now reads the Barrage and Coil Anchor rather than Coil Anchor and Ground
  Out.

### 14.2 What is built, and where

| Piece | As built | Where |
|---|---|---|
| The kinds | `AbilityKind.Barrage` 15 and `CoilAnchor` 16, appended after the Riftblade's 13 and 14 (13.6 named 13 before docs/46 section 9 took 13 and 14). `AbilityRuntime.Skill` takes both: the Barrage strikes at the press (`Strikes`), acts at once (duration 0), its amount the shells (positive); the coil deals damage on its ticks, holds its seconds, its slow a share under 1 | `AbilityRuntime` |
| The assets | `Ability_Barrage` (damage 34, radius 4 = the Mortar's authored reach, the Forge's words - the press reads the Mortar's own reach and blast, cooldown 12, duration 0, amount 3 = the shells) and `Ability_CoilAnchor` (4, 2.5, 20, 5, 0.35), each with a tap hint; skills 2 and 3 of `Hero_Voltwright`. Stand-in icons: the Barrage the Crucible Vent's, the coil the Flame Sigil's. docs/60 rows, English and working Turkish (**Yaylım Ateşi**, **Bobin Çapası**; the owner reviews the tr column) | `Data/Abilities`, `Resources/DevelopmentHeroes`, `Strings.txt` |
| The numbers | `BarrageRule` (section 13's, unchanged; `MortarReach` 4 and `ShellsOf` new), `VoltwrightRule.CoilAnchor*` (docs/69 3.2's, which the research's `CoilAnchor()` held inline); the simulation's `Barrage()` and `CoilAnchor()` restate them, `FoundrySimulationSceneValueTests.TheNewHeroesAreTheirAssets` pins each to its asset | `BarrageRule`, `VoltwrightRule` |
| The shared bodies (never inlined where they compute) | `BarrageRule.Densest` - the research's densest point moved here: over the living enemies' floor points in the caller's order, every one within the Mortar's reach a candidate centre, its count the enemies within the blast (`InBlast`), less the research's spread marks; `Denser`, `InBlast`, `OnGateBoss`, `FiresNow`, `ShellsOf`; `SkillRule.Scaled` (each shell scaled by the Mortar's build), `SkillRule.SlowOn` and `SigilZone` (the coil); `SkillFootwork.Anchors` (3 within its reach or the gate boss) and `ReachOf(skill, weaponReach)` (the Barrage's clumsy press reads the Mortar's reach as the run has grown it, as Quicksilver Flurry reads the Daggers') | `BarrageRule`, `SkillFootwork` |
| The scene's strike | `AbilityController` slots 2 and 3: the **Barrage** reads the Mortar (`Mortar`, handed over by `CombatSetup.StartHeroKit` as the Voltwright kit's `Signature`, the starting Mortar or a runtime of it a card hands over; else the first weapon: `BarrageWeapon`) - its `TargetReach`, `SplashRadius`, `Damage` and `BaseDamage` at the press - finds the densest point over Targeting's living candidates, then fires `ShellsOf(3)` shells onto it at once, each gathering its blast anew (`CollectWithin`, then `InBlast`) and striking every living enemy in it, the gate boss half; a press with nothing within the reach is `Wasted`; `Barraged` tells the view. The **Coil Anchor** lays a `SigilZone` (`Anchor`) at the hero's feet; its ticks (BurnRule's 0.5 s, ten in its 5 s, held through the reveal) slow every enemy inside 35 % (the gate boss half, `SlowStatus`) to the next tick and shock it for 4 scaled by the first weapon at the press; wasted, as the glyph, if no tick found an enemy; out as the run leaves the floor (`LeaveFloor`). `KitSkillDealt` sums both; `BarrageShells`, `BarrageHits`, `BarrageDealt`, `AnchorDealt` count them | `AbilityController`, `CombatSetup` |
| The autopilot | `DevelopmentAutopilot.Timed`: the Barrage at `FiresNow(Densest, 4)` over the encounter's living enemies and the Mortar's reach and blast, the coil at `SkillFootwork.Anchors`; the clumsy cohort on cooldown with an enemy within `ReachOf` (the Mortar's reach; the coil's 2.5) | `DevelopmentAutopilot` |
| Telemetry | `run_end`'s Voltwright keys, on a run that carries them: `barrage_shells`, `barrage_hits`, `barrage_dealt` (the simulation's `FoundryResult.BarrageShells`, `BarrageHits`, `BarrageDealt`) and `anchor_dealt` | `CombatSetup.HeroKitKeys` |
| The simulation | The research's `KitSkillKind.Barrage` and `CoilAnchor` bodies moved onto docs/57's path: `SkillsOf` (the Barrage, Coil Anchor), `Timed` / `OnCooldown`, `UseSkill` -> `FireBarrage` and `LayAnchor`, the coil ticking in `TickSkills` and going out in `SkillsLeaveFloor` (`DescentSimulation.Barrage.cs`, `.HeroSkills.cs`). The shells read the Mortar for the damage too (the research scaled by the first weapon - the Mortar for Tess, always, so nothing moves). `KitSkillKind` keeps Ground Out alone | `DescentSimulation.Barrage.cs`, `.HeroSkills.cs`, `.NewHeroes.cs`, `NewHeroesResearch` |
| The look (greybox) | `HeroKitView`: the Barrage's three impacts landing at once on its centre - rings of the Mortar's ember, the coil's cyan and ember again, bursting out to the Mortar's blast for 0.35 s; the coil as a cyan ring on the floor where it was laid, its reach, flickering while it lives | `HeroKitView` |

**On purpose, as section 12.2: the pilot's order.** The research pressed a kit hero's skills 2 and 3 before skill 1 in the
frame (`PilotKit`); the built path presses Overclock first, then skills 2 and 3, as the scene's autopilot does. And the
coil's tick moved from the kit's clock (`TickKit`, which ticked the touched enemies' slows after the coil's tick) to
`TickSkills` (the slows stepped before the glyph's and the coil's ticks), as the glyph's always was: a fresh slow keeps its
whole 0.55 s for the frame. Both move a few runs (14.3).

### 14.3 Measured: section 13's reads again, research against built

`NewHeroesResearch` as section 13.2 read it: seeds 1-200, `typical` hands, the four cohorts that press skills, the whole
climb, rosters `today` and `six`, `HEROES_LIST="tess;tess anchor3;tess anchor3 barrage"` - on a binary built at
lead-integrate-44 (`df323d8f`, the research levers: `E:/agent-tess2/bin-before`, `reads/b200*`) and on this branch (the
built skills, the same words now aliases: `bin-after`, `reads/a200*`; `E:/agent-tess2/compare.py`). The climb of 200,
careful / standing / first-card / clumsy, and the runs identical row for row (the runs CSV, every column):

| Roster | Tess | Research (lead-integrate-44) | Built | Runs identical |
|---|---|---|---|---|
| today | skill 1 alone | 200 / 197 / 199 / 135 | 200 / 197 / 199 / 135 | 800 of 800 |
| today | base (+ Coil Anchor as skill 3) | 200 / 199 / 200 / 142 | 200 / 198 / 199 / 147 | 81 of 800 |
| today | + the Barrage | 200 / 198 / 200 / 166 | 200 / 199 / 200 / 159 | 43 of 800 |
| six | skill 1 alone | 199 / 192 / 195 / 126 | 199 / 192 / 195 / 126 | 800 of 800 |
| six | base (+ Coil Anchor as skill 3) | 199 / 197 / 195 / 119 | 200 / 194 / 195 / 131 | 104 of 800 |
| six | + the Barrage | 199 / 197 / 198 / 146 | 199 / 196 / 200 / 140 | 54 of 800 |

The research column is section 13.2's round 1 to the run (its base 200 / 199 / 200 / 142 and 199 / 197 / 195 / 119, its
salvo 3 x 34 200 / 198 / 200 / 166 and 199 / 197 / 198 / 146): lead-integrate-44 replays the probes' binary.

The clumsy cohort's paired change, the Barrage against the base (Tess with skill 1 and Coil Anchor as skill 3), points
(90 % CI, 10,000 resamples of seeds), and the skills at work (careful ; clumsy):

| Roster | Clumsy: Barrage - base, research | Built | Careful fights (s), built: base ; Barrage | Barrage's share, careful ; clumsy, built (research) | Presses a floor, Barrage ; coil, careful / clumsy, built (research) |
|---|---|---|---|---|---|
| today | +12.00 (+6.50 to +17.50) | +6.00 (+0.50 to +11.50) | 35 ; 37 ; 36 - 35 ; 37 ; 35 | 5.1 % ; 5.8 % (5.2 % ; 5.8 %) | 7.2 ; 1.5 / 14.6 ; 6.5 (7.2 ; 1.5 / 14.5 ; 6.4) |
| six | +13.50 (+7.50 to +19.50) | +4.50 (-1.00 to +10.00) | 38 ; 42 ; 38 - 37 ; 41 ; 37 | 3.7 % ; 5.6 % (3.8 % ; 5.6 %) | 5.0 ; 1.6 / 14.7 ; 7.3 (5.1 ; 1.6 / 14.7 ; 7.3) |

Struck a shell, built: 1.9 careful, 1.0 / 0.9 clumsy (13.3's 1.9 and 1.0).

**The 200-seed read moves, so the 2000 seeds settle it.** The built clumsy gain reads +6.00 (today) and +4.50 (six) on
seeds 1-200 against the research's +12.00 and +13.50: almost every switched-on run differs from the research's, because
the two orders of 14.2 move a frame here and there and a run's chaos does the rest. That these two orders are the only
difference was checked as section 12.2 checked its own: a binary built with both put back on the new path
(`E:/agent-tess2/bin-order`, never committed: a kit hero's skills pressed before skill 1, the coil's tick before the slows
step) replays lead-integrate-44's research **byte for byte** (`newheroes-runs.csv` and `newheroes.csv`, seeds 1-40, the
four cohorts, `tess anchor3`, `tess anchor3 barrage`, `tess anchor3 barrage spread shellarcs`; `reads/o40*`). The built
skills, seeds **1-2000**, the same words (`reads/a2000today-*`, `a2000six-*`; about 25 and 20 minutes on 6 threads),
against section 13.3's research read (`E:/agent-tess/reads/r2000*`):

| Roster | Cohort | Base, research ; built | Barrage, research ; built | Barrage - base, research (13.3) | Built |
|---|---|---|---|---|---|
| today | careful | 2000 ; 2000 | 2000 ; 2000 | 0.00 | 0.00 |
| today | standing | 1991 ; 1991 | 1995 ; 1993 | +0.20 (-0.10 to +0.50) | +0.10 (-0.20 to +0.45) |
| today | first-card | 1973 ; 1974 | 1987 ; 1985 | +0.70 (+0.30 to +1.10) | +0.55 (+0.10 to +1.00) |
| today | **clumsy** | 1476 ; 1483 | 1619 ; 1627 | **+7.15** (+5.45 to +8.85) | **+7.20** (+5.50 to +8.90) |
| six | careful | 1997 ; 1998 | 1997 ; 1998 | 0.00 (-0.15 to +0.15) | 0.00 (-0.15 to +0.15) |
| six | standing | 1961 ; 1963 | 1972 ; 1972 | +0.55 (0.00 to +1.10) | +0.45 (-0.10 to +1.00) |
| six | first-card | 1945 ; 1940 | 1972 ; 1969 | +1.35 (+0.70 to +2.00) | +1.45 (+0.80 to +2.10) |
| six | **clumsy** | 1300 ; 1303 | 1481 ; 1475 | **+9.05** (+7.20 to +10.90) | **+8.60** (+6.75 to +10.45) |

- **The build reproduces section 13.3.** The clumsy gain is +7.20 and +8.60 built against +7.15 and +9.05 researched, every
  CI far above zero; the built-minus-research change of each cell's clumsy climb is +0.35 / +0.40 (today) and +0.15 /
  -0.30 (six) points, every CI across zero (about -1.9 to +2.0). The 200-seed reads' wider gaps are the noise docs/41 warns
  of (about 8 points either way).
- **The careful gate fights** (P50 (P90), the Warden ; the Regent ; Myrr), built: today 36 (44) ; 37 (46) ; 36 (46) base,
  35 (44) ; 36 (45) ; 36 (45) with the Barrage; six 38 (47) ; 41 (51) ; 38 (49) base, 37 (46) ; 41 (51) ; 37 (48) - within
  a second of 13.3's, none under 32 s.
- **The skills at work, built** (2000 seeds, every floor): the Barrage pressed 7.1 / 7.1 / 7.4 / 14.7 times a floor (today,
  careful / standing / first-card / clumsy) and 5.0 / 5.0 / 5.1 / 14.7 (six), 1.9 enemies a shell for the timing pilots and
  1.0 / 0.9 for the clumsy one, its share of Tess's damage 5.1-5.9 % (today) and 3.7-5.5 % (six) - 13.3's 7.2 ; 14.7
  presses, 1.9 ; 1.0 struck and 3.7-5.9 %. Coil Anchor 1.4-1.7 a floor timed, 6.6-7.3 clumsy; all skills 4.3-7.9 % of her
  damage, within docs/57's 8 %.

### 14.4 The gate: the default batch byte-identical

docs/65 2.5's gate, as 12.4 and 13.5 ran it: docs/62 12.6's command on 2 and 4 floors (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0
FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` at an empty folder) and P0a's Outworks probe
(`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`), from a binary built at lead-integrate-44
(`df323d8f`) and one built at this branch's simulation (`da4b1661`), each with its own `FOUNDRY_OUT`
(`E:/agent-tess2/gate/out-before-*`, `out-after-*`; `gate/gate.sh`, `compare.sh`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |

15 of 17 files byte-identical, the other two in time only.

Why: every path the build adds reads a run carrying skills 2 or 3 (`FoundryLevers.Skills` above 1, never in a batch) or
the new kinds; `BarrageRule.Densest` is called by those paths alone, and the research's kit path for the Barrage and the
coil is gone, which no batch hero carried.

### 14.5 Tests and checks

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,586 passed**, none failed (1,577 at
  lead-integrate-44 and 9 new: `TessSkillsTests` 8 - the numbers and the simulation's copies; the kinds appended, the
  Barrage striking at once, the coil dealing damage and holding its seconds, its slow under 1, nothing past 16; the coil's
  moment and both reaches; the coil's ten ticks on the glyph's clock, held through the reveal; at Skills 1 Tess's runs field
  for field and line for line whatever the Barrage levers beside it; at Skills 3 each pressed and dealing for the careful
  and the clumsy cohort, three shells a press, a seed replaying line for line; Skills 2 and `SkillTwoOff` one each; the
  shells retuned through `TuneSkill` - and `BarrageTests.TheDensestBodyFindsThePackWithinReach`). `BarrageTests` now
  reads the built path (Skills 3, the spread and arcs through their levers); `NewHeroSkillsTests`,
  `NewHeroesSimulationTests` and `FoundrySimulationSceneValueTests` read the Voltwright's built skills.
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings (the PlayMode tests included).
- Four new `.meta` files with fresh GUIDs (the two abilities, the two test classes);
  `git ls-files -z '*.meta' | xargs -0 grep -h '^guid:' | sort | uniq -d` prints nothing. No scene, prefab, setting or
  package changed.

**For the lead, in Unity** (no Unity in the worktree; the PlayMode tests were written, not run - expect small timing or
precondition fixes, as handoff section 8 warns). EditMode:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.TessSkillsTests;Cryptforge.Tests.BarrageTests;Cryptforge.Tests.NewHeroSkillsTests;Cryptforge.Tests.FoundrySimulationSceneValueTests;Cryptforge.Tests.NewHeroesSimulationTests;Cryptforge.Tests.NewHeroRuleTests;Cryptforge.Tests.NewHeroKitTests;Cryptforge.Tests.HeroSkillRuleTests;Cryptforge.Tests.RiftbladeSkillsTests;Cryptforge.Tests.FoundrySkillsTests;Cryptforge.Tests.LocalisationAssetTests;Cryptforge.Tests.LocalisationTableTests;Cryptforge.Tests.AbilityTests;Cryptforge.Tests.DevelopmentSwitchTests"

PlayMode - `TessSkillsFlowTests` (new, 4 tests: without `skills.txt` Tess carries skill 1 alone, the asset carrying both;
the Barrage's three shells on the pack's member nearest the hero, the gate boss half, the lone enemy and one beyond the
reach untouched, three impacts shown, then cooling down; the coil's first tick shocking and slowing what stands in it, the
gate boss half, ten ticks in its 5 s, then gone; each wasted with nothing in reach - the Barrage at the press, the coil as it
goes out) and the flows through the touched paths:

    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "TessSkillsFlowTests;NewHeroSkillsFlowTests;NewHeroesFlowTests;RiftbladeSkillsFlowTests;HeroSkillsFlowTests;SkillButtonsFlowTests;SkillForgeFlowTests;SkillNoticeFlowTests;SkillTelemetryFlowTests;PaintedHeroSkillEffectFlowTests;AbilityFlowTests;GateBossFlowTests"

On the phone (docs/23's development APK): the two files of 14.1, then the Barrage and the coil by hand and with
`autopilot.txt`.

### 14.6 Open

- **The art**: the icons are stand-ins and the looks greybox rings; the Voltwright's rendered Cast clip plays for Overclock
  (skill 1), not for skills 2 and 3. 13.6's idea of borrowing the Mortar's lob for the three shells' arc is not built: the
  shells land at once.
- **The Turkish names** (Yaylım Ateşi, Bobin Çapası) are working names, for the owner.
- **Whether the phone reads three impacts as three**: the salvo puts all three on one point (the rings are staggered in
  size to show three); if it reads as one, the spread is the lever to try (13.4).
- **The unlock's timing**: the simulation plays the skills from the run's start as if forged, as docs/57 phase 2 and 5.8
  did.

## The painted skill icons (2026-12-12)

The twelve skills of Nix, the Bastion, the Voltwright and the Beaconkeeper show icons of their own
(`Art/UI/UI_Icon_<Skill>_v1.png`), from the owner's masters in `ArtDirection/2026-12-12` (untracked), placed by
`Tools/ArtReview/import_painted_skill_icons.py`: each glyph centred on its enclosing circle and scaled into the button's
round well. The stand-ins named above are gone; `ItemIconTests.EveryHeroSkillShowsItsOwnIcon` keeps it so.

# 70 - Three new shared weapons: the Gravity Anvil, Ember Mines and the Searing Lance (2026-12-07)

With docs/69's three new heroes on the roster beside the Vanguard, Ilya and Nix, every weapon the game has is a signature
- the Sword, the Staff, the Daggers, the Cinder Saw, the Magma Mortar, the Forge Bow - and docs/63's shared pool is empty:
each hero carries its own weapon alone the whole run, and the Vanguard, Nix and the Beaconkeeper clear floor 1 in 0 of 200
runs in every cohort (docs/69 section 6). This document designs three new shared weapons that refill the pool, builds them
as pure rules, assets and simulation paths, and measures all six heroes with them.

**Status 2026-12-07: built in the scene behind `development/shared-weapons.txt`** (section 13: with the three heroes' files,
the six-hero roster on the phone; the pool decided by one body for both engines, `SharedWeaponPool`). Before it:

**Status: pure rules, assets and the simulation, behind a research lever.** `FoundryLevers.SharedWeapons` puts the three in
the roster's pool exactly when all three new heroes stand on the roster (`NewHeroesOnRoster`), which nothing the game ships
or the default batch plays sets. No scene catalogue holds them (`CombatSetup._rosterWeapons` is unchanged); the assets,
their lines and their strings exist so the scene step can wire them (section 8). The default batch is byte-identical
(section 10). Every number is on docs/56's exploration seeds; no confirmation block was read.

## 0. The short version

| | Gravity Anvil | Ember Mines | Searing Lance |
|---|---|---|---|
| Role | the pool's crowd weapon: the Staff's and the Mortar's place | area denial round the hero: the Cinder Saw's place as the close-in crowd answer | the single-target and elite weapon for the crowd heroes |
| Behaviour | `Area` (existing): an anvil falls on the nearest enemy within 3.5, the full blow to every enemy within 2.75 of it, each pinned (dazed) 0.8 s - an elite 0.4 s, a gate boss never | `Mines` (appended, 5): while an enemy is within 5, a mine every 1.0 s flung to a ring 1.6 round the hero; it arms in 0.3 s, lies 8 s, bursts when an enemy steps within 0.8 - the full burst on every enemy within 2.2; at most 8 lie at once | `Pierce` (appended, 4): a thrust at the nearest enemy within 4, and half of it to every enemy within 0.6 of the line behind it out to its reach; x1.5 on elites |
| Base | 48 every 1.8 s | 34 a burst | 40 every 1.6 s |
| Lines (green; x1.25 / 1.5 / 2) | +7 damage, +12 % area, +8 % attack speed | +5 damage, +15 % area, +8 % attack speed | +6 damage, +8 % attack speed, +0.4 reach |
| Holds a crowd (the guarantee hands it) | yes | yes | no |
| Evolution proposal (docs/63 16's pattern) | **Collapse** with Tempo: its kills burst (KillBurst) | **Chain Mines** with Reach: a burst's kills burst (KillBurst) | **Brand** with Precision: its crits splinter (CritSplash) |

- **All six on the roster, seeds 1-200, human hands** (section 5), the whole climb of 200:

  | | Vanguard | Ilya | Nix | Bastion | Voltwright | Beaconkeeper |
  |---|---|---|---|---|---|---|
  | careful (frame-perfect) | **198** (200) | **200** (200) | **168** (200) | **200** (200) | **199** (200) | **189** (198) |
  | standing | 182 | 189 | 144 | 200 | 192 | 121 |
  | first-card | 167 | 198 | 91 | 200 | 195 | 96 |
  | clumsy | 70 | 125 | 26 | 190 | 126 | 40 |
  | auto-farmer | 2 | 13 | 1 | 63 | 2 | 2 |
  | docs/69's empty pool, careful ; clumsy | 0 ; 0 | 182 ; 75 | 0 ; 0 | 196 ; 176 | 155 ; 52 | 0 ; 0 |
  | careful gate fights P50, s (Warden ; Regent ; Myrr) | 44 ; 47 ; 44 | 41 ; 46 ; 44 | 51 ; 58 ; 51 | 37 ; 41 ; 37 | 38 ; 43 ; 38 | 37 ; 41 ; 36 |

- **Met:** no hero at 0 (the three single-target heroes 0 -> 198, 168, 189 careful); five of six careful at today's
  Vanguard's 190 (the Beaconkeeper 189); every new weapon picked by every hero in some runs and by none in all (the Anvil
  and the Mines 68-80 %, the Lance 46-63 %), a crowd answer always held by the single-target heroes once they take a weapon;
  the clumsy order docs/69's (the Bastion 190, the Voltwright 126, Ilya 125, the Vanguard 70, the Beaconkeeper 40, Nix 26);
  every loadout of two carrying the Vanguard 98-100 %; the default batch byte-identical (section 10).
- **Not met: Nix's careful climb**, 168 - 22 under 190 but 12 over its 156 on today's roster: its careful runs die at the
  gate bosses, whose fights it draws out to 51-58 s with Daggers that deal 7-10 a second on a boss. The pool cannot lift it
  further without making the other five trivial (section 4's probes). Below today's roster too: Nix's first-card and
  clumsy and the Beaconkeeper's first-card (the Cinder Saw that circled them is the Bastion's now), and Ilya's clumsy.
- **Today's roster with the three added** (section 6, reported, not proposed): little changes - for a release build's two
  heroes the Vanguard's first-card climb +16 of 200 and the rest within the noise; on docs/69's today roster the clumsy
  cohort eases 4.2 points (CI +1.3 to +7.0).
- **The gate bosses** (section 7): the careful fights run 36-58 s, the Bastion, the Voltwright and the Beaconkeeper under the
  band on every boss; and Nix's fight is 1.42 times the Beaconkeeper's on each, the band's whole width. **Proposed, not
  applied: the Warden at 15, the Regent at 13.5 and Myrr at 7.2** (from 10, 11 and 4.7), each boss's blow and own weapon
  scaled down to hold the fight's harm (x0.40, x0.36, x0.46: docs/63 18's C5c way) - every careful fight with human hands in
  45-65 s for all six (Nix's at the top edge, the Beaconkeeper's at the bottom); careful +0.17 and first-card +0.75 points,
  the clumsy cohort -1.00 (CI to -2.17, on docs/56's bar), standing +4.00. With the blow and weapon scaled by the share
  ratio alone (docs/63 17's way) the clumsy cohort pays 3.00. A probe on 200 seeds, not ready for a block (section 7).

## 1. The problem

docs/63 learned it on the Vanguard and docs/69 section 6 measured it on all six: **on the horde floor a hero must hold a
crowd weapon, and three of the six signatures hold none** - the Sword cleaves one neighbour, the Daggers and the Forge Bow
strike one target. Today the shared pool hands them one (the Magma Mortar or the Cinder Saw, by docs/63's crowd-weapon
guarantee); with all six on the roster those two are the Voltwright's and the Bastion's own, the guarantee has nothing to
give, and the three clear nothing. The crowd heroes - Ilya's Staff, the Voltwright's Mortar, the Bastion's Saw - clear,
but alone with one weapon their gate fights run 51-91 s, past docs/41's 45-65 s band.

So the new pool needs, in docs/63's and docs/69's words: **crowd weapons within reach of the single-target heroes' first
cards** (the guarantee does the reaching once the pool holds them), **a single-target weapon for the crowd heroes**, and
enough of a choice that no one weapon is a must-pick. Three weapons for two free slots, as the pool had before.

The empty pool (docs/69's read, seeds 1-200, human hands, the whole climb of 200): careful - the Vanguard 0, Ilya 182, Nix
0, the Bastion 196, the Voltwright 155, the Beaconkeeper 0.

## 2. The three weapons

Each is a pure rule in `Scripts/Combat` with every number a named constant beside the probe that set it, a
`WeaponDefinition` in `Data/Weapons` with its three lines in `Data/Upgrades/WeaponLines`, its rows in `Strings.txt`
(English and Turkish working names), and a `HeroWeapon` in the simulation built from the rule's constants
(`DescentSimulation.SharedWeapons.cs`; `WeaponContentTests` holds the assets to it, Unity only). The simulation plays each
through the existing weapon machinery (section 2.4).

### 2.1 The Gravity Anvil (`weapon_gravity_anvil`, "Gravity Anvil" / "Çekim Örsü")

- **The fantasy:** a forge anvil dropped out of the dark onto the nearest enemy; everything round it is crushed and pinned
  to the floor for a moment.
- **The rule (`GravityAnvilRule`):** `WeaponBehavior.Area`, fraction 1 - the Staff's and the Mortar's path, so the scene's
  `AttackController` and the simulation already strike it. After a strike, every enemy it struck (its target and its ring)
  is **dazed** `DazeSeconds` (`SlowState.Daze`: no walk, no swing, the weapon's clock running on - docs/57's Shield Rush
  daze), an elite `EliteDazeShare` of that, a gate boss never (`DazeOn`, one non-inlined body). By id, as the Sword's gate
  share is (`DazeOf`). docs/40's "knockback" is the daze: no weapon and no skill moves an enemy (docs/57 section 3.2,
  `PackMotion`'s invariant).
- **Why these numbers:** docs/40 5.2's 42 every 2.0 s within reach 3 and a 2.5 ring left the single-target heroes short -
  their careful climbs 54 / 29 / 36 of 60 (the Vanguard, Nix, the Beaconkeeper) - because the pool's one ranged crowd weapon
  now stands where the Staff and the Mortar stood for them. 48 every 1.8 s in a 2.75 ring lifted them (section 4), and a
  reach of 3.5 kept the clumsy Vanguard and Beaconkeeper alive longer (23 -> 30 and 12 -> 20 climbs of 100). The pin barely
  moves a clear (0.8 and 1.2 s read alike): it is the weapon's identity and its feel, cheap to keep.
- **Lines:** `line_gravity_anvil_damage` +7 flat (docs/40's common), `_area` +12 % (docs/40's "+12 % size": the ring it
  crushes and pins), `_attack_speed` +8 % (docs/40's "+10 % knockback" has no stat).
- **Evolution proposal - Collapse (with Tempo):** the Anvil at level 5 with Tempo at level 2 makes its kills burst
  (`KillBurst`, Cinder Nova's 0.4 / 0.6 / 1.0 / 1.33): what it crushes caves into the ring round it. Tempo, so a
  single-target hero's likely three - its own, the Anvil and the Mines - evolve with three tomes, not two: the Sword's Force,
  the Daggers' or the Bow's Precision, the Mines' Reach (docs/63 16.4's reason for the Mortar's Reach). Built in the
  simulation behind `FoundryLevers.RosterEvolutions` (`GravityAnvilEvolution`, `SharedEvolutionTomes`), not read here.

### 2.2 Ember Mines (`weapon_ember_mines`, "Ember Mines" / "Kor Mayınları")

- **The fantasy:** the hero scatters glowing slag mines round its feet; whatever closes in steps on one.
- **The rule (`EmberMineRule`, `EmberMineField`):** a new behaviour, `WeaponBehavior.Mines` (appended, 5). While an enemy
  stands within `LayReach` (the weapon's Range) a ready weapon lays a mine (`WeaponRuntime.TryLay`: the cadence and the
  attack count, nothing struck) at a spot on a ring of `RingRadius` round the hero (`Spot`: the eight compass points taken
  135 degrees apart in turn, no dice, so four mines in a row stand on four sides; a spot off the floor falls at the hero's
  feet). A mine arms after `ArmSeconds`, lies `LifeSeconds`, and bursts when an enemy steps within `TriggerRadius`
  (`Triggers`): every enemy within the weapon's `SplashRadius` (`BlastRadius` x Area, `InBlast`) takes its damage
  (`WeaponRuntime.Blast`, through the gate boss's and the elites' shares like every landing; never critical). At most `Cap`
  lie at once; a mine laid past the cap takes the oldest one's place. The field ages on combat time and holds with the
  boss's reveal; a floor's end clears it.
- **It holds a crowd:** a burst strikes every enemy in a circle, so `AttackPattern.HoldsACrowd` counts the Mines (appended
  after the Area and the Aura: every older weapon reads as it did), and the crowd-weapon guarantee hands a single-target hero
  the Anvil or the Mines, whichever its first new-weapon card shows.
- **Why these numbers:** docs/40's 28 every 1.5 s, a 2.0 burst and a slow, sparse field (6 mines, armed in 0.5 s, triggered
  within 0.7, on a ring of 1.8) left the runs that held the Mines and the Lance without the Anvil at 10 / 6 / 8 of 13-14
  careful climbs (section 4): the Mines stand in for the Cinder Saw, which strikes 40 a second round the hero, as the close-in
  answer for a hero who lets the crowd come. 34 every 1.0 s, a 2.2 burst, 8 mines armed in 0.3 s and triggered within 0.8 on
  a ring of 1.6 - just outside the 1.5-1.7 an enemy strikes the hero from, so an enemy closing on a hero that stands steps on
  the ring - brought those runs level with the others. Half to three fifths of the mines laid burst (50-61 % careful); a
  burst reaches 2.0-2.3 enemies (section 5.6).
- **Lines:** `line_ember_mines_damage` +5 flat (docs/40's common), `_area` +15 % (the burst), `_attack_speed` +8 % (a mine
  laid sooner; docs/40's "+12 % duration" has no stat).
- **Evolution proposal - Chain Mines (with Reach):** a burst's kills burst in turn (`KillBurst`, the same tiers), widening
  with the field's own tome; `WeaponRuntime.Blast` already notes a burst's kills for it. Built behind `RosterEvolutions`, not
  read.
- **docs/42's "no projectile objects in V0.1":** written as a mobile-performance guard for V0.1's three instant-hit weapons,
  and docs/63 section 7.3 asked that the first weapon with objects come with its exception argued. **It does not bind the
  Mines as a projectile rule - nothing flies - but its intent is kept:** a mine is a point on the floor in a fixed pool of 8
  a hero, with no collider, no physics and no update of its own, stepped by the hero's attacker (8 squared-distance checks
  against the living enemies a frame, at most 8 x 40); the simulation follows it because its damage lands later than the lay.
  The exception is the lead's to grant (section 12, question 3).

### 2.3 The Searing Lance (`weapon_searing_lance`, "Searing Lance" / "Kızgın Mızrak")

- **The fantasy:** a white-hot forged lance thrust through the nearest enemy and on through the line behind it; it brands
  the Captain through its pack.
- **The rule (`SearingLanceRule`):** a new behaviour, `WeaponBehavior.Pierce` (appended, 4): the strike lands as an area
  strike does (`WeaponRuntime.TryAttack`'s splash path, unchanged), but the splash the caller gathers is a line - every enemy
  within `LineHalfWidth` of the segment from the hero through its target out to the lance's reach (`LineEnd`, one
  non-inlined body with its square root; `OnLine`, `SkillRule.OnPath`'s capsule) - for `PierceFraction`. On an elite it lands
  `EliteShare` (`EliteRule.EliteShareOf`, beside the Daggers' x2; its card says "+50% damage to elites"). It holds no crowd,
  so the guarantee never hands it to a hero that has none.
- **Why these numbers:** a heavy single blow, the Forge Bow's 25 every 1.2 s made slower and harder (40 every 1.6 s, 25 a
  second) at the Mortar's reach of 4. A harder thrust (48) moved no single-target hero's climb (section 4): its job is the
  crowd heroes' elites and bosses, where it deals 32-41 a second on the elite leaders and 36-45 on the gate bosses for Ilya,
  the Voltwright and the Bastion (section 5.5).
- **Lines:** `line_searing_lance_damage` +6 flat, `_attack_speed` +8 %, `_range` +0.4 (the line's length with it).
- **Evolution proposal - Brand (with Precision):** its crits splinter onto the pack its target stands in (`CritSplash`, Rift
  Echo's tiers); the Lance has no crit rhythm of its own, so Precision's chance is all of it - the Daggers' and the Bow's
  pairing, for a third weapon that strikes one target hard. Built behind `RosterEvolutions`, not read.

### 2.4 What changed in the code, and the one-body rule

- `WeaponBehavior.Pierce` (4) and `Mines` (5), appended; `AttackPattern` accepts both (a radius and a fraction as an Area),
  adds `StrikesAlongLine` and `LaysMines`, and `HoldsACrowd` reads the Mines too.
- `WeaponRuntime.TryLay()` and `Blast(caught, ...)` (the mines' lay and burst; counters `MinesLaid`, `MinesBurst`, reset by
  `Restore`). `TryAttack` is unchanged.
- `EliteRule.EliteShareOf` names the Lance. `WardenRule.GateBossShareOf` is unchanged: no new weapon has a gate share.
- `GravityAnvilRule`, `EmberMineRule` with `EmberMineField`, `SearingLanceRule`: every float the scene and the simulation must
  take alike is one never-inlined body (`DazeOn`, `Spot`, `Triggers`, `InBlast`, `LineEnd`; a radius squared into a float
  as the targeting squares it). No float product is rounded to an integer anywhere.
- **The simulation** (`DescentSimulation.SharedWeapons.cs`, hooks in `DescentSimulation.Foundry.cs`): in `HeroAttacks`, a
  weapon that lays mines has its slot stepped by `MinesSlot` (the field ages, every armed mine an enemy stands on bursts as the
  weapon's strike and work, then a ready weapon lays); a Pierce weapon gathers its line (`CollectAlongLine`) where an area
  weapon gathers its circle; after a crowd weapon's strike `PinStruck` dazes what the Anvil struck. The pinned enemies' clocks
  step at the ability's place in the frame where no skill steps them (`TickWeaponTouches`, `TickSkills`' loop), and the
  descent clears the mines (`SharedWeaponsLeaveFloor`). Every hook reads a weapon the default batch never holds.

## 3. The pool and the lever

- **`FoundryLevers.SharedWeapons`** (`SharedPool`): `WithTheNewHeroes` (the default) puts the three after the shipped six in
  the roster's pool exactly when all three of docs/69's new heroes stand on the roster; `Never` keeps docs/69's empty pool;
  `Always` puts them in any roster's pool (section 6). `CatalogueFor` hands `RosterCatalogue` nothing new otherwise
  (`SharedPoolFor` is null), so the shipped path is the very call it was.
- **The rule is docs/63's:** a weapon is shared exactly when no roster hero starts with it (`WeaponRoster`), so with all six
  on the roster each hero's cards are its own weapon, then the Anvil, the Mines and the Lance; the guarantee hands the
  Vanguard, Nix and the Beaconkeeper the Anvil or the Mines first.
- **`RosterEvolutions`** gives the three their proposed evolutions too (`WithRosterEvolutions`); off, as shipped.
- **The research** (`NewHeroesResearch`, explicit): `HEROES_POOL` (`default`, `new`, `none`), `POOL_TUNE` (each weapon's
  numbers in place of its rule's, for the probes: "anvil D I REACH RADIUS DAZE; mines D I REACH BURST TRIGGER ARM LIFE CAP
  RING; lance D I REACH HALFWIDTH FRACTION"), `GATE_SHARES` (the gate bosses' shares, "f1=S:blow:weapon" scaled by the
  measured share over the new one or "f1=S:blow=B:weapon=W" by a scale named, the runs then climbing `GloamChain`; section 7),
  `HEROES_EVO=1` (the research evolutions), `HEROES_ROSTER=shipped` (the Vanguard and Ilya with the Daggers shared); two new
  tables - each weapon's pick rate with the crowd answer held, and the new weapons at work.
- **How to rerun** (exploration seeds only; about 13 minutes a six-hero read with every cohort on 12 threads):

  ```text
  FOUNDRY_SEEDS=200 FOUNDRY_FLOORS=4 HEROES_ROSTER=six HEROES_REALISM=typical HEROES_LIST="vanguard;ilya;nix;bastion;tess;sable" \
    FOUNDRY_OUT=<out> HEROES_TAG=six- dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewHeroesResearch"
  # section 6: HEROES_ROSTER=today (or shipped) HEROES_POOL=new, and HEROES_POOL=default for the base
  # section 7: GATE_SHARES="f1=15:blow=0.4:weapon=0.4;f2=13.5:blow=0.36:weapon=0.36;f3=7.2:blow=0.46:weapon=0.46"
  ```

  The data of this document are in `E:/sharedweapons-70/` (outside the repository): `reads/` (the probes p1-p4a, `six`,
  `six-fp`, `today`, `todayb`, `ship`, `shipb`, `g1`-`g3`, `g3all`, `g3fp`, `g3h`), the gate's `out-*` folders, and the
  scripts that read them (`clears.py`, `bosses.py`, `loadouts.py`, `pairs.py`).

## 4. How the numbers were found (probes, human hands)

Each probe: all six heroes on the roster, the careful and clumsy cohorts, the whole climb (`E:/sharedweapons-70/reads`,
outside the repository). Climbs of the seeds:

| Probe | Seeds | Anvil | Mines | Lance | careful: Vanguard / Ilya / Nix / Bastion / Voltwright / Beaconkeeper | clumsy |
|---|---|---|---|---|---|---|
| p1 (docs/40's numbers) | 1-60 | 42 / 2.0 s, reach 3, ring 2.5, pin 0.6 | 28 / 1.5 s, burst 2.0, trigger 0.7, arm 0.5, cap 6, ring 1.8 | 40 / 1.6 s | 54 / 60 / 29 / 60 / 59 / 36 | 5 / 24 / 1 / 54 / 27 / 1 |
| p2a | 1-60 | 48 / 1.8 s, ring 2.75, pin 0.8 | p1's | p1's | 55 / 60 / 39 / 60 / 60 / 49 | 7 / 24 / 2 / 54 / 29 / 3 |
| p2b | 1-60 | p1's | 34 / 1.0 s, burst 2.2, trigger 0.8, arm 0.3, cap 8, ring 1.6 | p1's | 60 / 60 / 44 / 60 / 60 / 51 | 8 / 32 / 3 / 56 / 32 / 3 |
| p2c | 1-60 | p2a's | p2b's | p1's | 60 / 60 / 51 / 60 / 60 / 58 | 10 / 32 / 4 / 56 / 34 / 5 |
| docs/69's today (for scale) | 1-60 | - | - | - | 59 / 60 / 48 / 60 / 60 / 57 | 20 / 40 / 12 / 56 / 39 / 10 |

On seeds 1-100, the single-target heroes (careful / clumsy, the Vanguard, Nix, the Beaconkeeper):

| Probe | From p2c | careful | clumsy |
|---|---|---|---|
| p3base | - | 100 / 85 / 96 | 23 / 12 / 12 |
| p3ring | the Mines on a ring of 1.4, triggered within 1.0 | 100 / 88 / 93 | 28 / 13 / 13 |
| p3reach | the Anvil's reach 3.5 | 100 / 89 / 97 | 30 / 12 / 20 |
| p3daze | the pin 1.2 s | 99 / 84 / 97 | 23 / 13 / 15 |
| p3lance | the Lance 48 | 100 / 81 / 97 | 23 / 12 / 12 |
| docs/69's today (1-100) | - | 97 / 77 / 95 | 34 / 20 / 20 |

p3reach is the design (section 2). On seeds 1-100 with the four docs/56 cohorts (p4a) it read careful 100 / 100 / 89 / 100
/ 100 / 97, standing 91 / 95 / 71 / 100 / 96 / 59, first-card 83 / 98 / 45 / 100 / 96 / 47 and clumsy 30 / 62 / 12 / 94 /
58 / 20, against today's roster on the same seeds 97 / 100 / 77 / 100 / 100 / 95, 91 / 98 / 70 / 100 / 100 / 62, 80 / 100 /
53 / 100 / 100 / 55 and 34 / 67 / 20 / 95 / 64 / 20.

## 5. Measured: all six on the roster with the new pool (seeds 1-200)

`NewHeroesResearch.TheNewHeroesOverASeedBatch`, `HEROES_ROSTER=six` (the pool by the lever's default: the three), seeds
1-200 a hero, four floors, every cohort with human hands (`typical`) and the careful pilot frame-perfect, the read binary
built from this branch's code (`E:/sharedweapons-70/reads/six-*`, `six-fp-*`; `FOUNDRY_PARALLEL=12`). Read differences
under about 10 of 200 as noise (docs/41).

### 5.1 The clears

Of 200, the whole climb (the finale walked out of); floor 1 in brackets; human hands unless named.

| Hero | careful | careful, frame-perfect | standing | first-card | clumsy | auto-farmer | docs/69's empty pool: careful ; clumsy | docs/69's today (one new hero joining): careful ; clumsy |
|---|---|---|---|---|---|---|---|---|
| Vanguard | **198** (199) | 200 | 182 (193) | 167 (185) | 70 (87) | 2 (6) | 0 ; 0 | 190 ; 63 |
| Ilya | **200** (200) | 200 | 189 (197) | 198 (200) | 125 (156) | 13 (20) | 182 ; 75 | 200 ; 139 |
| Nix | **168** (182) | 200 | 144 (160) | 91 (115) | 26 (35) | 1 (3) | 0 ; 0 | 156 ; 40 |
| Bastion | **200** (200) | 200 | 200 (200) | 200 (200) | 190 (192) | 63 (106) | 196 ; 176 | 200 ; 189 |
| Voltwright | **199** (200) | 200 | 192 (197) | 195 (196) | 126 (142) | 2 (6) | 155 ; 52 | 200 ; 135 |
| Beaconkeeper | **189** (192) | 198 | 121 (128) | 96 (107) | 40 (50) | 2 (3) | 0 ; 0 | 189 ; 37 |

- **No hero is at 0**: the three single-target heroes go from 0 to 198, 168 and 189 careful climbs.
- **The careful climb is at today's Vanguard's (190) for five of six** - 198, 200, 200, 199 and the Beaconkeeper's 189 -
  and Nix's 168 is 22 short of it, 12 above
  Nix's own 156 on today's roster: Nix is the hardest hero to carry (docs/69, its skill dependence 4), and its careful runs
  die at the gate bosses (section 5.3). Frame-perfect, all six clear 198-200.
- **The clumsy order is docs/69's**: the Bastion 190, the Voltwright 126 and Ilya 125, the Vanguard 70, the Beaconkeeper
  40, Nix 26 - the tank kindest, the duellist and the hunter hardest (today 189; 135, 139; 63; 37; 40).
- **Against today's roster** (docs/69's, where each hero draws from the Mortar, the Bow and the Saw but its own), most cells
  sit within the noise; the Vanguard's clumsy climb is 7 above it and Nix's careful 12. Four are clearly below: Nix's
  first-card (91 against 119) and clumsy (26 against 40), the Beaconkeeper's first-card (96 against 118) and Ilya's clumsy
  (125 against 139). Nix and the Beaconkeeper lived on the Cinder Saw circling them, now the Bastion's own; Ilya's clumsy
  runs lose the Saw's and the Bow's damage at the Forge Warden (5.3).

### 5.2 The gate bosses

The careful cohort's felled fights, P50 (P90) s, the boss's own; the gate's band is 45-65 s.

| Hero | the Forge Warden | the Glass Regent | Rootmother Myrr | Frame-perfect P50: Warden ; Regent ; Myrr | Died at the boss, floors 1 ; 2 ; 3 |
|---|---|---|---|---|---|
| Vanguard | 44 (52) | 47 (58) | 44 (55) | 44 ; 46 ; 45 | 1 ; 1 ; 0 |
| Ilya | 41 (52) | 46 (59) | 44 (55) | 42 ; 47 ; 45 | 0 ; 0 ; 0 |
| Nix | 51 (62) | 58 (72) | 51 (63) | 54 ; 58 ; 52 | 13 ; 8 ; 2 |
| Bastion | 37 (46) | 41 (51) | 37 (47) | 39 ; 40 ; 39 | 0 ; 0 ; 0 |
| Voltwright | 38 (48) | 43 (52) | 38 (51) | 39 ; 43 ; 40 | 0 ; 1 ; 0 |
| Beaconkeeper | 37 (45) | 41 (50) | 36 (46) | 36 ; 40 ; 35 | 5 ; 0 ; 0 |

The three crowd heroes' fights went from 51-91 s alone with their weapon (docs/69's empty pool) to 37-46 s; the three
single-target heroes' are new. **Only the Vanguard, Ilya and Nix stand in the band, on some bosses**;
the Bastion, the Voltwright and the Beaconkeeper fight every boss in 36-43 s, as docs/69 section 5.2 found them on today's
roster (35-41 s). Their boss damage is their signatures' - the Saw, the Mortar, the Bow deal 37-54 a second on a boss
(section 5.5) - and the loadout of two strong shared weapons beside them. Section 7 proposes the shares.

### 5.3 Deaths, and where

Of 200, floor 1: halls / elite room / the gate's wait / the boss, human hands; floors 2 and 3 their sums.

| Hero | careful | standing | first-card | clumsy |
|---|---|---|---|---|
| Vanguard | 0 / 0 / 0 / 1 (1, 0) | 0 / 0 / 0 / 7 (11, 0) | 9 / 0 / 0 / 6 (15, 3) | 39 / 0 / 13 / 61 (15, 2) |
| Ilya | 0 / 0 / 0 / 0 (0, 0) | 0 / 0 / 0 / 3 (8, 0) | 0 / 0 / 0 / 0 (1, 1) | 6 / 0 / 2 / 36 (24, 7) |
| Nix | 4 / 0 / 1 / 13 (11, 3) | 10 / 0 / 2 / 28 (13, 3) | 41 / 0 / 7 / 37 (21, 3) | 124 / 0 / 8 / 33 (7, 2) |
| Bastion | 0 / 0 / 0 / 0 (0, 0) | 0 / 0 / 0 / 0 (0, 0) | 0 / 0 / 0 / 0 (0, 0) | 0 / 0 / 0 / 8 (2, 0) |
| Voltwright | 0 / 0 / 0 / 0 (1, 0) | 0 / 0 / 0 / 3 (5, 0) | 1 / 0 / 1 / 2 (1, 0) | 14 / 0 / 2 / 42 (15, 1) |
| Beaconkeeper | 3 / 0 / 0 / 5 (2, 1) | 64 / 0 / 0 / 8 (6, 1) | 73 / 0 / 2 / 18 (9, 2) | 129 / 0 / 4 / 17 (9, 1) |

Each weakness shows where docs/69 put it: the Beaconkeeper's weaker cohorts die in floor 1's halls, the crowd (64-129 of
200), often before a second weapon - 11-23 % of her standing, first-card and clumsy runs never take one (5.4); Nix's die in the
halls in clumsy hands and at the bosses in careful ones (its long fights, 51-58 s); the Voltwright's and Ilya's clumsy runs
at the Forge Warden (36-42). The finale took no run.

### 5.4 Weapons picked, and the crowd answer

The share of runs that held each new weapon on any floor (careful; clumsy in brackets), the runs holding a crowd weapon on
floor 1, and the commonest loadouts at the run's end (careful):

| Hero | Gravity Anvil | Ember Mines | Searing Lance | A crowd answer on floor 1 | Careful loadouts at the run's end: Anvil + Mines / Anvil + Lance / Mines + Lance, the climb of each |
|---|---|---|---|---|---|
| Vanguard | 79 % (54 %) | 75 % (62 %) | 47 % (20 %) | 100 % (100 %) | 107 / 50 / 43: 100 / 98 / 98 % |
| Ilya | 69 % (48 %) | 69 % (60 %) | 63 % (56 %) | her Staff | 75 / 63 / 62: 100 % each |
| Nix | 79 % (54 %) | 75 % (54 %) | 46 % (6 %) | 100 % (100 %) | 107 / 50 / 42: 88 / 88 / 71 % |
| Bastion | 69 % (64 %) | 68 % (68 %) | 63 % (63 %) | its Saw | 74 / 64 / 62: 100 % each |
| Voltwright | 70 % (48 %) | 68 % (61 %) | 63 % (55 %) | her Mortar | 75 / 64 / 61: 100 / 100 / 98 % |
| Beaconkeeper | 80 % (49 %) | 72 % (50 %) | 48 % (11 %) | 100 % (89 %) | 103 / 56 / 40: 98 / 93 / 90 % |

- **No must-pick, and each weapon is picked by every hero in some runs and by none in all**: the careful pilot takes the
  first new weapon an offer shows (`AutopilotCohort.Pick`), so its pick rates are the offers' order - the Anvil and the Mines
  at 68-80 % for every hero, the Lance at 46-48 % for the single-target heroes (the guarantee hands them a crowd weapon
  first, so the Lance can only be their second) and 63 % for the crowd heroes, whose three picks are even.
- **A crowd answer is always held** by the single-target heroes once they take a weapon: 100 % of the Vanguard's and Nix's
  careful and clumsy runs on floor 1; the Beaconkeeper's 11 % without one in clumsy hands are runs that died before any new
  weapon (0 of them climb).
- **Every loadout carries**: the Vanguard's careful runs climb 98-100 % with any two of the three, the crowd heroes' 98-100 %.
  The one weak pair is Nix's Mines and Lance (71 %, 30 of 42): the duellist without the Anvil's reach dies at the bosses.

### 5.5 Damage by job and by weapon (careful, every floor)

Each weapon's own damage a second, P50 of the floors that held it: the horde / the elite leaders / the gate boss; and the
gate bosses' health by what took it.

| Hero | Signature | Gravity Anvil | Ember Mines | Searing Lance | The bosses' health |
|---|---|---|---|---|---|
| Vanguard | Sword 11.3 / 12.3 / 32.9 | 29.4 / 28.3 / 41.4 | 31.1 / 15.3 / 31.8 | 15.9 / 30.0 / 31.1 | Sword 26 %, Anvil 25, Mines 19, Lance 11, pit 18 |
| Ilya | Staff 22.6 / 14.4 / 25.9 | 24.3 / 28.1 / 41.8 | 24.6 / 13.3 / 27.8 | 14.3 / 32.0 / 36.8 | Staff 20 %, Anvil 22, Mines 15, Lance 17, burn 7, pit 18 |
| Nix | Daggers 7.3 / 51.6 / 9.6 | 31.4 / 30.4 / 41.2 | 32.5 / 14.6 / 31.8 | 15.7 / 33.5 / 29.9 | Daggers 7 %, Anvil 31, Mines 23, Lance 13, bleed 3, pit 23 |
| Bastion | Saw 13.9 / 26.9 / 50.8 | 25.5 / 25.0 / 39.7 | 28.1 / 17.7 / 29.4 | 14.7 / 34.0 / 36.2 | Saw 36 %, Anvil 20, Mines 15, Lance 16, pit 14 |
| Voltwright | Mortar 27.5 / 23.6 / 37.1 | 16.4 / 30.7 / 48.4 | 22.8 / 13.2 / 29.8 | 13.0 / 41.4 / 44.5 | Mortar 26 %, Anvil 24, Mines 15, Lance 19, pit 16 |
| Beaconkeeper | Bow 14.8 / 37.9 / 53.5 | 23.1 / 24.6 / 36.1 | 24.2 / 12.1 / 28.9 | 13.9 / 20.2 / 23.5 | Bow 37 %, Anvil 19, Mines 15, Lance 8, ability 6, pit 15 |

- **The jobs split as designed**: the Anvil and the Mines take the horde (16-33 a second, the Mines the most for the heroes
  that kite into their trail), the Lance the elite leaders (30-41 a second for every hero but the Beaconkeeper, whose Bow
  already aims at them) and a fair share of the bosses for the crowd heroes (16-19 % of their health); no new weapon
  out-deals a hero's signature where the signature leads (the Saw's 51 and the Bow's 54 a second on a boss; Nix's Daggers
  on the elite leaders, 52).
- **The signatures keep their place**: the Staff and the Mortar 20 and 26 % of the bosses' health, the Saw and the Bow 36-37 %
  - beside two shared weapons that out-deal each other by little. The Vanguard's Sword keeps a quarter of the bosses (26 %),
  as it did beside the Mortar and the Saw (docs/69 5.6: 26 %).
- The elite leaders all fall within docs/40 13.1's 30 s (P50 1.7-10.1 s); 8 Grunt Captains of about 1,190 careful ones fell
  within a frame of their first damage (two weapons' landings on one frame) - docs/69's read had none; the Mirror Sentries and
  the Cinder Blooms none.

### 5.6 The new weapons at work

Every floor played, the floors that held the weapon, careful (clumsy): the Anvil pins 2.7-4.7 enemies a minute (4.1-7.4) -
most of what it crushes dies under it, so the pin falls on the survivors, the Tanks, the elites and the later floors' Grunts;
the Mines are laid 56-67 times a minute and burst 31-41 (50-61 % of the laid; 52-67 % clumsy), each burst reaching 2.0-2.3
enemies; the Lance reaches 2.6-6.4 enemies a minute past its target. The whole climb's P50 stays inside docs/40's 13-16
minutes: 13.7-14.5 careful (today's roster 13.7-14.3).

## 6. Today's roster with the three added (reported, not proposed)

The same harness with `HEROES_POOL=new` (`SharedPool.Always`): docs/69's "today" roster - the Vanguard, Ilya and Nix on it,
each new hero joining alone - with the three after the shared pool, so a Vanguard's cards draw from the Mortar, the Bow, the
Saw, the Anvil, the Mines and the Lance (six shared weapons for two slots); and the roster a release build plays
(`HEROES_ROSTER=shipped`: the Vanguard and Ilya, the Daggers shared, seven shared weapons). Against the same rosters without
them (`todayb`, `shipb`), each read on this binary; `todayb` is docs/69's main read run for run (6,000 of 6,000 runs). Seeds
1-200, human hands, the whole climb of 200.

| Roster, hero | careful | standing | first-card | clumsy | auto-farmer |
|---|---|---|---|---|---|
| today: Vanguard | 190 -> 193 | 179 -> 177 | 169 -> 176 | 63 -> **77** | 6 -> 5 |
| today: Ilya | 200 -> 199 | 196 -> 190 | 200 -> 197 | 139 -> 147 | 24 -> 12 |
| today: Nix | 156 -> **166** | 145 -> **157** | 119 -> 119 | 40 -> 46 | 6 -> 8 |
| today: Bastion | 200 -> 200 | 200 -> 199 | 200 -> 199 | 189 -> 190 | 71 -> 70 |
| today: Voltwright | 200 -> 198 | 197 -> 193 | 199 -> 197 | 135 -> 141 | 9 -> 3 |
| today: Beaconkeeper | 189 -> 189 | 128 -> 122 | 118 -> 115 | 37 -> **52** | 7 -> 3 |
| shipped: Vanguard | 184 -> 187 | 174 -> 180 | 155 -> **171** | 75 -> 75 | 5 -> 7 |
| shipped: Ilya | 199 -> 198 | 191 -> 188 | 193 -> 195 | 134 -> 135 | 16 -> 15 |

- **For today's players (the shipped roster) the three change little**: the Vanguard's first-card climb +16, the rest within
  the 10-of-200 noise. With seven shared weapons for two slots each is held in 12-43 % of runs (the Vanguard careful: the
  Anvil 43 %, the Mines 35 %, the Lance 12 %, beside the Daggers 14 %, the Mortar 36 %, the Bow 19 %, the Saw 43 %).
- **On docs/69's today roster** the clumsy Vanguard and Beaconkeeper gain 14 and 15 climbs and Nix's careful and standing
  10 and 12 - more crowd weapons in the pool for the guarantee to hand them - while Ilya's and the Voltwright's
  auto-farmers lose 12 and 6 (more choice dilutes their best picks, docs/63 9.3's lesson).
- So the three are not needed today and would not unbalance it; **this read does not propose shipping them before the six
  heroes** (section 12, question 2).

## 7. The gate bosses with the full pool, and the proposed shares (not applied)

> 2026-12-23: g3h's shares are built into the game with docs/82 section 9.7. "Today's" gate numbers below (10, 11, 4.7 and their
> scales) are the ones before it.

**The fights** (section 5.2): with all six on the roster and the new pool the careful fights (human hands, P50) run 37-51 s
on the Forge Warden, 41-58 s on the Glass Regent and 36-51 s on Rootmother Myrr - the Vanguard, Ilya and Nix in the band on
some bosses, the Bastion, the Voltwright and the Beaconkeeper under it on all three. The spread between the heroes is the
whole band: on every boss Nix's fight is about 1.42 times the Beaconkeeper's (51 / 36.5 s on the Warden, 57.8 / 40.7 on the
Regent, 50.8 / 36.3 on Myrr), and the band's 65 / 45 is 1.44. **So one share a boss can put all six inside only with no room
at either edge.**

**The method** is docs/63 section 17's cost-neutral fight: each boss's health share up, its blow and its own weapon scaled
by the measured share over the new one (`:blow:weapon`, the floor knobs `_foundryGateHealthShare`,
`_foundryGateBlowScale`, `_foundryGateWeaponScale` that C4 and C5a ship through), read with `NewHeroesResearch`'s
`GATE_SHARES` (section 3), seeds 1-200, the careful cohort with human hands (`E:/sharedweapons-70/reads/g1-*` to `g3-*`).
Today's floors ship the Warden at 10 (x0.85), the Regent at 11 (x7 / 11) and Myrr at 4.7.

| Shares: Warden / Regent / Myrr (each with its blow and weapon x measured / new) | Careful P50 s, Vanguard / Ilya / Nix / Bastion / Voltwright / Beaconkeeper: the Warden ; the Regent ; Myrr | Careful climbs vs section 5 (points, 90 % CI) |
|---|---|---|
| today's 10 / 11 / 4.7 (section 5) | 44 / 41 / 51 / 37 / 38 / 37 ; 47 / 46 / 58 / 41 / 43 / 41 ; 44 / 44 / 51 / 38 / 38 / 36 | - |
| g1: 13 / 12.5 / 6.4 | 51 / 48 / 59 / 44 / 45 / 42 ; 51 / 51 / 63 / 44 / 46 / 44 ; 53 / 52 / 60 / 44 / 46 / 43 | -0.08 (-0.92 to +0.67) |
| g2: 14 / 13 / 6.8 | 53 / 51 / 62 / 46 / 48 / 44 ; 52 / 51 / 65 / 45 / 47 / 44 ; 54 / 55 / 62 / 46 / 48 / 45 | -0.17 (-0.92 to +0.58) |
| **g3: 15 / 13.5 / 7.2** | **55 / 52 / 65.0 / 48 / 50 / 46 ; 53 / 53 / 64.5 / 46 / 47 / 45.3 ; 57 / 55 / 64.7 / 48 / 49 / 46** | -0.42 (-1.17 to +0.33) |

**g3 puts every careful fight with human hands inside 45-65 s** - Nix's three at the band's top (65.0, 64.5, 64.7 s) and the
Beaconkeeper's at its bottom (45.3-46.1 s). The share needed is 1.5 times today's on the Warden (15 for 10), 1.23 on the
Regent (13.5 for 11) and 1.53 on Myrr (7.2 for 4.7); the fights grow by 1.1-1.3 for it, as docs/63 16.3 found them grow
slower than the health.

**Read with every cohort** (g3, `g3all-*`; and the careful pilot frame-perfect, `g3fp-*`), the change against section 5 on
the same seeds, points of the six heroes' climbs together (90 % CI, 10,000 resamples of seeds, the heroes of a seed
together), and each hero's climbs:

| Cohort | Change | Vanguard / Ilya / Nix / Bastion / Voltwright / Beaconkeeper |
|---|---|---|
| careful | -0.42 (-1.17 to +0.33) | 198 -> 198, 200 -> 200, 168 -> 164, 200 -> 200, 199 -> 199, 189 -> 188 |
| standing | +0.75 (-0.50 to +1.92) | 182 -> 183, 189 -> 190, 144 -> 148, 200 -> 200, 192 -> 195, 121 -> 121 |
| first-card | -0.17 (-1.08 to +0.75) | 167 -> 168, 198 -> 198, 91 -> 84, 200 -> 200, 195 -> 196, 96 -> 99 |
| clumsy | **-3.00 (-4.33 to -1.75)** | 70 -> 65, 125 -> 113, 26 -> 22, 190 -> 187, 126 -> 113, 40 -> 41 |
| careful, frame-perfect | -0.08 (-0.25 to +0.00) | 200 -> 200, 200 -> 199, 200 -> 200, 200 -> 200, 200 -> 200, 198 -> 198 |

- **The careful, first-card and standing cohorts hold** (each inside docs/56's bar: the point above -1.0, the bound above
  -1.5). **The clumsy cohort pays 3 points** (its bound -4.33): the longer fights' horde and pit, which docs/63 sections 17-18
  found the boss's own scaling cannot buy back (Ilya's and the Voltwright's clumsy runs die at the Forge Warden, section 5.3).
- **The frame-perfect careful pilot's fights sit wider**: Nix 70.7 / 65.6 / 67.5 s, over the band; the Beaconkeeper's Regent
  43.0 s, under it. The V0.1 gate's own row reads the frame-perfect Vanguard (57.9 s on the Warden): met.

**g3h: the same shares with the bosses' harm held over the whole fight** (docs/63 section 18's C5c way, its reason
docs/63 17's: what the longer fight adds is the floor's horde and pit, which the boss can only pay back out of its own
blow and weapon): each boss's blow and own weapon at about 0.7 of the share ratio - the Warden x0.40 (ratio 0.567), the
Regent x0.36 (0.519), Myrr x0.46 (0.653); `GATE_SHARES="f1=15:blow=0.4:weapon=0.4;f2=13.5:blow=0.36:weapon=0.36;f3=7.2:blow=0.46:weapon=0.46"`,
the four docs/56 cohorts (`g3h-*`). The fights are g3's to a tenth of a second (the scales do not move a fight's length):

| Cohort | Change against section 5 | Vanguard / Ilya / Nix / Bastion / Voltwright / Beaconkeeper |
|---|---|---|
| careful | +0.17 (-0.67 to +0.92) | 198 -> 199, 200 -> 200, 168 -> 168, 200 -> 200, 199 -> 199, 189 -> 190 |
| standing | **+4.00 (+2.83 to +5.25)**: an easing | 182 -> 195, 189 -> 197, 144 -> 158, 200 -> 200, 192 -> 199, 121 -> 127 |
| first-card | +0.75 (-0.17 to +1.67) | 167 -> 171, 198 -> 199, 91 -> 88, 200 -> 200, 195 -> 196, 96 -> 102 |
| clumsy | **-1.00 (-2.17 to +0.25)** | 70 -> 66, 125 -> 122, 26 -> 22, 190 -> 187, 126 -> 125, 40 -> 43 |

**The proposal: g3h's shares and scales** - the Forge Warden at share 15 with its slam and hammer x0.40, the Glass Regent at
13.5 with its lane and rod x0.36, Rootmother Myrr at 7.2 with her roots and hook x0.46 (`Floor_EmberHalls`,
`Floor_QuicksilverVaults` and `Floor_GloamGardens`' three knobs each; no code changes, the knobs ship C4 and C5a today). It
puts every careful fight with human hands in the band for all six heroes (Nix's at its top, the Beaconkeeper's at its
bottom) and holds careful and first-card; the clumsy cohort's point sits on docs/56's bar (-1.00) with its bound under it
(-2.17), and the standing hero - struck at the bosses' feet - eases by 4 points, more than C5c's 1.80 that docs/63 18.4
flagged. **It is not ready for a confirmation block as read**: 200 seeds are a probe (docs/56 asks a whole-Descent change to
stand a little inside the bar on the exploration seeds 1-2000), and the shares are the six heroes' - they should be read
again once the six-hero roster's own balance is settled (the new heroes' kits, docs/69's questions) and before the six ship
together. The frame-perfect careful Nix still fights 65-71 s; no single share a boss holds both Nix's fight and the
Beaconkeeper's inside with room, since the heroes' spread is the band's width - narrowing it is a matter for Nix's boss
damage or the Beaconkeeper's Beacon on the bosses (docs/69 section 5.7's levers), not the shares.

What a player would meet (g3h): every gate boss stands about 10 s longer (the careful pilot's 45-65 s), its marks read
the same and land at 0.36-0.46 of their weight, its own weapon strikes softer; the fights cost a careful hero what they cost
now, a clumsy one a little more, a hero who stands in the boss's reach less.

## 8. What the scene build will need (nothing of it built)

The assets, their lines and their strings exist; no scene catalogue holds them, and the scene's code does not play two of
the three behaviours yet. In the order the scene step would take them:

- **The pool.** `CombatSetup.AllWeapons` (the shared pool, `_rosterWeapons` today) gains the three after the shipped six
  when all three new heroes stand on the scene's roster - the simulation's `SharedPoolFor` - by a serialized array or by
  `Resources` behind the new heroes' development files, as the Riftblade's hero is loaded. The other agent's hero wiring
  (`development/bastion.txt`, `tess.txt`, `sable.txt`) is what turns it on; a `FoundrySimulationSceneValueTests` line holds
  the scene's pool to `SharedPoolFor` with all six on.
- **The Gravity Anvil** plays today through `AttackController`'s Area path; the pin is `StruckWith` for the Anvil's slot:
  `SlowStatus.On(enemy, FightHold).State.Daze(GravityAnvilRule.DazeOn(GravityAnvilRule.DazeOf(id), gateBoss, elite))` on the
  target and the gathered ring (`AttackController.Slow` already holds a dazed enemy's swing; `PackMotion.SetSlow` its walk).
- **The Searing Lance** needs the line gathered in `AttackController.Fire` where an Area gathers its circle: a
  `Targeting.CollectAlong(from, end, halfWidth)` over `SearingLanceRule.LineEnd` and `OnLine`, the simulation's
  `CollectAlongLine` in Targeting's order. Until then a Pierce weapon in the scene would splash a small circle round its target.
- **Ember Mines** need `AttackController.Fire` to branch on `Pattern.LaysMines` - `TryLay`, `EmberMineRule.Spot` through the
  floor's map, an `EmberMineField` owned by the attacker, stepped every frame with the fight's hold, each armed mine checked
  against the targeting's candidates (`Triggers`), a burst gathered by `InBlast` and landed by `WeaponRuntime.Blast` - and the
  field cleared on the descent (`CombatSetup.OnCheckpointChosen`). **Until it exists the Mines must stay out of any scene
  catalogue:** without the branch a Mines weapon would strike its target as an area weapon.
- **The look** (`CombatEffectsView`, `EffectArt.StrikeFor(id, behaviour)`, the strike pool's 24 slots): the Anvil - a dark
  iron anvil sprite dropping onto the target over 0.15 s and a pale steel-blue ring at its 2.75 (the Staff's ring sprite
  tinted; the pinned enemies a small dust puff); the Mines - a pooled sprite per live mine (8 a hero), dim until armed, a
  straw-amber glow when armed, and the Saw's ring sprite at the burst's radius on a burst; the Lance - the Bow's tracer
  (`EffectArt.TracerFrames`) stretched to the line's end, white-hot to straw, the crit star on a crit. Keep every new colour
  out of the telegraphs' red-orange (#FF5A3C, docs/52 2.1 rule 3: what hurts the hero on a timer).
- **Icons:** the card icon and the socket icon of each weapon and of its three lines (`build_upgrade_icons.py`, appended so
  every existing sprite keeps its id), from section 9's prompts; `UpgradeIconSetTests`' counts follow the scene's pool.
- **Telemetry:** `run_end`'s weapon lists carry the ids already; the Mines' laid and burst counts and the Anvil's pins are
  the research's (`FoundryResult`), worth a key each if the owner wants the weapons' feel read on the phone.
- **Words:** done (docs/60): `weapon_<id>.name` and `.description` and each line's, English and Turkish working names
  (Çekim Örsü, Kor Mayınları, Kızgın Mızrak) for the owner's review.

## 9. Icons: prompts for ChatGPT

The game's weapon and line icons are pixel-art glyphs on a 96-cell grid, one bold object lit from the upper left on a flat
dark navy field (#0C1123) with a soft glow of what the object emits, shown at 144 pixels on the cards and cropped to 56 in
the loadout's sockets (`build_upgrade_icons.py`). Send each prompt alone; the build script places the chosen image on the
grid and makes the three line icons from it (the weapon small with the stat's mark), as it did for the Cinder Saw. Every
prompt keeps the telegraphs' red-orange and Nix's crimson out.

**W1 - Gravity Anvil**

```
Pixel-art weapon icon for a dark fantasy mobile roguelite, a 96x96 pixel grid, crisp square pixels, no anti-aliasing inside
the sprite, on a flat dark navy background (#0C1123) with a soft glow round the object, matching a set where every weapon
is one bold object lit from the upper left. The object: a heavy black-iron blacksmith's anvil falling point-down, seen from
slightly above, with two short motion streaks above it; under it a flat ring of pale steel-blue pressure (#7FA7D9 to
#CFE0F5) pressing three small stone shards flat to the ground. The iron in dark steel greys (#2B2F3A to #8A93A6) with a thin
warm brass edge highlight on the anvil's face; the only glow is the steel-blue ring. Bold silhouette readable at 56 pixels.
No text, no frame, no border, no red.
```

**W2 - Ember Mines**

```
Pixel-art weapon icon for a dark fantasy mobile roguelite, a 96x96 pixel grid, crisp square pixels, no anti-aliasing inside
the sprite, on a flat dark navy background (#0C1123) with a soft glow round the objects, matching a set where every weapon
is a bold object lit from the upper left. The objects: one squat round mine of riveted dark iron (#3B404C) in front, three
short stubby spikes on its rim and a glowing slag vent on top in straw-amber heat (#FFB347 to #FFE9A8, never red); a second,
smaller mine behind it to its upper right, its vent dimmer; a few amber embers on the floor between them. Bold silhouette
readable at 56 pixels. No text, no frame, no border, no red or crimson.
```

**W3 - Searing Lance**

```
Pixel-art weapon icon for a dark fantasy mobile roguelite, a 96x96 pixel grid, crisp square pixels, no anti-aliasing inside
the sprite, on a flat dark navy background (#0C1123) with a soft glow round the object, matching a set where every weapon is
one bold object lit from the upper left. The object: a long forged lance pointing diagonally up and to the right across the
whole icon, a dark iron shaft (#2B2F3A to #6E7686) with two brass bands near the grip, its long narrow blade white-hot at the
tip fading to straw (#FFFBEC to #FFD95A) towards the socket, a thin heat shimmer trailing behind the point, and a small
cracked stone fragment pierced on the blade. Bold silhouette readable at 56 pixels. No text, no frame, no border, no red.
```

If the evolutions are taken up (section 12, question 4), the same prompt with the evolved look: **Collapse** - the anvil
cracked open with a dark gravity well beneath it and stone shards pulled inward; **Chain Mines** - three mines linked by
thin amber fuse lines, the middle one bursting; **Brand** - the lance's tip branding a glowing rune into the stone, sparks
splintering outward.

## 10. The gate: the default batch byte-identical

Every path this step adds reads a weapon no default run holds (the Mines' slot, the Lance's line, the Anvil's pin) or a
lever the default leaves at `WithTheNewHeroes` with no new hero on the roster; `CatalogueFor` hands `RosterCatalogue` the
very `null` it did. Checked as docs/65 section 2.5 and docs/69 section 7 did: docs/62 12.6's command (`FOUNDRY_SEEDS=200
FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`, `FOUNDRY_EDITOR` an empty folder) on 2
floors and on 4, and P0a's Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a FOUNDRY_REALISM=typical
FOUNDRY_FLOORS=4`, `OutworksResearch.TheOutworksProbe`), from a binary built at `lead-integrate-40`'s tip (a613a9a1) and one
built from this branch's code (the read binary of sections 5-7: the code of ffc91d45), each in its own folder with a
`FOUNDRY_OUT` of its own (`E:/sharedweapons-70/bin-before`, `bin-read`, `out-before-*`, `out-read-*`):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |

15 of 17 files byte-identical, the other two differing in time only. An earlier build of the same paths with the weapons'
first numbers (section 4's p1) read the same 15 of 17. Section 7's g3h ran on a later build that adds only the research's
named scales to `GATE_SHARES` (`bin-read2`); nothing a default run reads changed with it.

Two more reads of the same kind: `NewHeroesResearch` with docs/69's today roster and the pool as the lever leaves it
(`todayb`) reads docs/69's main read run for run (6,000 of 6,000 runs, human hands), and `GATE_SHARES` at the shipped values
(`f1=10:blow:weapon;f2=11:blow:weapon`) plays the default chain run for run (seeds 1-20, four floors).

## 11. Tests, checks, and what Unity must run

- **New: `SharedWeaponsTests`** (11, in CombatChecks and Unity's EditMode): the three as the rules' numbers, their lines
  (Damage Flat) and no evolution; `Pierce` and `Mines` appended (4, 5), `HoldsACrowd` for the Area, the Aura and the Mines and
  not for the Pierce, `StrikesAlongLine`, `LaysMines`, their validation; the Anvil's pin by id and its shares (an elite half,
  a gate boss none); the mines' ring (every spot on it, eight turns, four in a row on four sides), `Triggers` and `InBlast` at
  the squared radius; the field (arming, ageing, held with the fight, the cap replacing the oldest, a burst keeping the
  order, expiry, clearing); `TryLay` spending the cadence and `Blast` landing through the gate boss's share; the Lance's line
  (`LineEnd`, `OnLine`) and its strike (the target the full thrust, the line the fraction, an elite x1.5), every other weapon's
  elite share as it was; the pool (none of the three at the default levers or with one new hero; with all six each hero's
  own then the three; `Never` docs/69's, `Always` the shipped six then the three); the game's runs reaching none of the new
  paths; each new weapon played in the foundry as its weapon's work (the Anvil pins, the Mines lay, burst and reach enemies
  with a burst the weapon's strike, the Lance's line reaches past its target); the guarantee handing the Vanguard, Nix and the
  Beaconkeeper the Anvil or the Mines first.
- **Changed:** `NewHeroesSimulationTests.WithAllSixOnTheRosterThePoolIsEmpty` reads docs/69's empty pool with
  `SharedPool.Never` (by default the three refill it); `WeaponContentTests` (Unity only) holds the three assets to the
  simulation - their lines, bases, patterns and ids, the Lance's elite share and its card's "+50% damage to elites", 27 weapon
  lines.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,541 passed**, none failed (lead-integrate-40's 1,530
  and the 11 new).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings.
- New `.meta` files with fresh GUIDs: the three rules, the simulation's file, the test class, the three weapon assets and the
  nine line assets (17); no GUID duplicated. No scene, prefab, setting or package changed.

**What Unity must run** (not run here: no Unity in a worktree). EditMode - the classes added and those over what this step
touched (the appended behaviours, `AttackPattern`, `WeaponRuntime`, `EliteRule`, the weapon assets and their strings, the
simulation's roster):

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.SharedWeaponsTests;Cryptforge.Tests.WeaponContentTests;Cryptforge.Tests.NewHeroesSimulationTests;Cryptforge.Tests.NewHeroRuleTests;Cryptforge.Tests.WeaponRosterTests;Cryptforge.Tests.WeaponBehaviorTests;Cryptforge.Tests.WeaponLoadoutTests;Cryptforge.Tests.WeaponEvolutionTests;Cryptforge.Tests.KillBurstTests;Cryptforge.Tests.EliteRuleTests;Cryptforge.Tests.PackTests;Cryptforge.Tests.OfferCategoryTests;Cryptforge.Tests.FullSlotRuleTests;Cryptforge.Tests.UpgradeIconSetTests;Cryptforge.Tests.LocalisationAssetTests;Cryptforge.Tests.LocalisationTableTests;Cryptforge.Tests.FoundrySimulationTests;Cryptforge.Tests.FoundrySimulationSceneValueTests;Cryptforge.Tests.CombatStateTests"
```

No scene code changed (`AttackController`, `CombatSetup` and the views are untouched), so no PlayMode flow reads anything
new; `SimulationParityTests` and `StaffSplashTests` are the ones to run if the lead wants `WeaponRuntime`'s strike path
read in the scene after its two new methods.

## 12. Questions for the owner

1. **The names** - Gravity Anvil / Çekim Örsü, Ember Mines / Kor Mayınları, Searing Lance / Kızgın Mızrak (working names;
   the ids do not change with them).
2. **When the three ship.** As built they join the pool only with all six heroes on the roster - the state they were
   designed and measured for. Section 6 shows today's roster would take them without harm (and little change: the
   Vanguard's first-card climb +16 of 200, the rest within the noise). Ship them with the six heroes only, or into today's
   pool earlier?
3. **Ember Mines and docs/42's "no projectile objects".** The mines are the first damage that waits on the floor: a fixed
   pool of at most 8 points a hero, no collider, no physics, stepped by the hero's attacker. Grant the exception docs/63
   section 7.3 asked for, or keep docs/42's rule and drop the Mines for another crowd weapon (a chain arc round the hero)?
4. **Evolutions** for the three (Collapse with Tempo, Chain Mines with Reach, Brand with Precision; built in the simulation
   behind `RosterEvolutions`, not read): with docs/63 16.4's three for the Mortar, the Bow and the Saw in one design round,
   or after the six-hero roster's balance is settled (docs/63 12.6's precedent)?
5. **The gate band with six heroes** (section 7): the Warden at 15, the Regent at 13.5 and Myrr at 7.2 with their blows and
   weapons lightened put every careful fight in 45-65 s with human hands, Nix's at the band's top edge, for a clumsy cost on
   docs/56's bar and an easier standing hero. Read them on seeds 1-2000 and then a fresh block when the six ship, or read the
   band as the roster's shape (docs/63 15.7) - with six heroes as different as these, one share a boss leaves no room?
6. **Nix stays the hardest careful hero** - 168 of 200 careful climbs with the new pool, 156 today - and its careful runs die
   at the bosses' long fights; the gap is its own kit (docs/69's skill dependence 4), not the pool. Accept, or look at Nix's
   boss damage (its Daggers deal 7-10 a second on a gate boss)?
7. **The clumsy duellist and hunter** are a little harder than on today's roster (Nix 26 against 40 climbs, the
   Beaconkeeper's first-card 96 against 118): the Cinder Saw that circled them is the Bastion's own now. Keep, or make the
   Mines protect a hero who stands still more (a wider trigger, a closer ring - section 4's p3ring read no clear gain)?
8. **The looks and the icons** (sections 8-9): the Anvil's steel-blue pin, the Mines' straw-amber vents, the Lance's
   white-hot blade - and section 9's three prompts for ChatGPT.

## 13. Built in the scene (2026-12-07)

The three are playable in a development build behind one file, so the owner can play docs/69's six-hero roster on the
phone: `development/shared-weapons.txt` (any text but `off`; a release build ignores it, as every development switch)
puts the Gravity Anvil, Ember Mines and the Searing Lance in the scene's shared pool after the shipped weapons. With it
and the three heroes' files (docs/69 11.1) every hero draws its own weapon, then the three - the six-hero roster sections
5-7 measured. Without it the scene's catalogue is as shipped (with the three heroes' files, docs/69's empty pool).

### 13.1 Turning it on on the phone

A development APK (docs/23's runbook), then, from a folder holding the files - the three weapons with the six heroes:

    echo on> shared-weapons.txt
    echo on> nix.txt
    echo on> bastion.txt
    echo on> voltwright.txt
    echo on> beaconkeeper.txt
    adb shell "mkdir -p /sdcard/Android/data/com.cryptforge.prototype/files/development"
    adb push shared-weapons.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/
    adb push nix.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/
    adb push bastion.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/
    adb push voltwright.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/
    adb push beaconkeeper.txt /sdcard/Android/data/com.cryptforge.prototype/files/development/

The files are read as the scene loads (each run's start): restart the app or start a run after pushing. `shared-weapons.txt`
alone (no hero file) adds the three to today's pool - section 6's "today's roster with the three added": the Vanguard's
cards are its Sword, the Daggers, the Mortar, the Bow, the Saw, then the three. To start a run holding one of them (a
quick look at its effect), push a `start-weapon.txt` naming it the same way (`echo weapon_gravity_anvil> start-weapon.txt`,
`weapon_ember_mines`, `weapon_searing_lance`); it names nothing without `shared-weapons.txt`. To take the three away:

    adb shell rm /sdcard/Android/data/com.cryptforge.prototype/files/development/shared-weapons.txt

### 13.2 What is built

| Piece | As built | Where |
|---|---|---|
| The switch and the pool | `DevelopmentStart.SharedWeapons` (the one gate) and `SharedWeaponsWhen`: `Always` while the file is on, `Never` without it. **One body decides the pool for both engines**: `SharedWeaponPool.Joins(when, rosterHeroIds)` (`Always`, `Never`, `WithTheNewHeroes`: all three new heroes on the roster) and `SharedWeaponPool.Pool(shipped, shared)` (the shipped pool in its order, then the three) - the scene's `CombatSetup.AllWeapons` over `_weapons`, `_rosterWeapons` and the new `_sharedWeapons` (the three assets, the Gameplay scene's one change), the simulation's `SharedWeaponsIn` and `SharedPoolFor` (whose enum `SharedPool` is now `SharedWeaponsJoin`, the pure one). `WeaponRoster.Catalogue` then keeps every hero's own weapon and every weapon no roster hero starts with, as before. `start-weapon.txt` can name one of the three only with the switch (it reads `AllWeapons`) | `Scripts/Progression/SharedWeaponPool.cs`, `DevelopmentStart`, `CombatSetup.AllWeapons`, `SharedWeaponsJoined`, `Gameplay.unity` |
| The kit | `SharedWeaponsKit` on `AttackController.Shared`, set by `CombatSetup.StartSharedWeapons` with the switch alone (null on every enemy's attacker and on the hero's without it): the weapon's id (`CombatSetup.WeaponIdOf`, the loadout's slot), the gate boss (`EncounterController.GateBoss`), an elite room's enemy (`IsHeavy` off the gate: the simulation's `Foe.Elite`), the fight's hold, the floor of the moment for a mine's spot (`ArenaView.Geometry.IsOnPlatform`: the court's `IFloorMap.Contains(x, y, 0)`, the simulation's `Ground.Contains`); its counters and its events for the look | `Scripts/Combat/SharedWeaponsKit.cs` |
| The Gravity Anvil | An Area weapon, struck by `AttackController`'s existing path. After its strike (after the kit's passive, as the simulation's `PinStruck` follows `KitStruck`), its target and every enemy of its ring are dazed `GravityAnvilRule.DazeOn(DazeOf(id), gateBoss, elite)` through `SlowStatus.On(enemy, FightHold).State.Daze` - docs/57's daze: `PackMotion.SetSlow` stops the walk, `AttackController.Slow` holds the swing, the reveal holds its seconds. An elite 0.4 s, a gate boss never | `SharedWeaponsKit.Struck` |
| The Searing Lance | `WeaponBehavior.Pierce`: `AttackController.Fire` gathers its line where an area weapon gathers its circle - `SearingLanceRule.LineEnd` from the hero through the target at the weapon's reach, `Targeting.CollectAlong` (every living candidate within the line's half-width, `SearingLanceRule.OnLine`, in the candidates' order, the target among them: the simulation's `CollectAlongLine`) - and `WeaponRuntime.TryAttack` lands it unchanged: the target the thrust, the line `PierceFraction`. Its x1.5 on an elite is the loadout's (`EliteRule.EliteShareOf`, `WeaponLoadout.HandShares`) | `AttackController.CollectAlongLine`, `Targeting.CollectAlong` |
| Ember Mines | `WeaponBehavior.Mines`: `AttackController.Fire` branches before the ready check (the simulation's `MinesSlot`): the attacker's `EmberMineField` (made the first time, a fixed pool of 8) ages on the frame's step - `Update` runs only while the fight is not held, so the reveal holds it - every armed mine an enemy stands on bursts oldest first (`Targeting.SteppingOn`, `EmberMineRule.Triggers`; the burst's enemies `Targeting.CollectInBlast`, `EmberMineRule.InBlast` at the weapon's `SplashRadius`, into a kept list of 64; `WeaponRuntime.Blast`), then a ready weapon with an enemy within its reach lays (`TryLay`) at `EmberMineRule.Spot` on the ring, at the hero's feet off the floor. A burst is the weapon's strike: `StruckWith` on the enemy that set it off (Ember Memory lights it, as the simulation's `Ignite`), `LastStrikeFelled` its kills; a lay of a first-slot Mines is the hero's swing. The descent clears the field (`CombatSetup.OnCheckpointChosen`, the simulation's `SharedWeaponsLeaveFloor`), and so do the open map's swap and the new floor's exit. No collider, no physics, nothing allocated a frame | `AttackController.FireMines`, `BurstMine`, `ClearMines`, `Targeting.SteppingOn`, `CollectInBlast` |
| The look (greybox; painted since 2026-12-23 at the same times and radii: `Tools/ArtReview/build_shared_weapon_vfx.py`, `SkillEffectArtSet.HasSharedWeapons`) | `SharedWeaponsView`, added by `StartSharedWeapons` alone, on `HeroKitView`'s pattern (code-drawn sprites made once, pooled renderers placed in `LateUpdate`): the Anvil - a dark iron anvil with a brass face dropping onto its target over 0.15 s and a steel-blue ring bursting out to its `SplashRadius` (0.3 s); a steel-blue daze mark (three pips) over every pinned enemy's head while the pin holds; the Lance - a white-hot streak from the hero's chest to the line's end fading to straw (0.15 s); the Mines - an iron stud per live mine (8), dim while it arms, a slow straw-amber glow once armed, and a straw-amber ring at the burst's radius. `EffectArt.StrikeFor` names the three `StrikeEffect.SharedWeapon` (appended), so `CombatEffectsView` draws only a crit's star at their targets. No colour is the telegraphs' red-orange | `Scripts/UI/SharedWeaponsView.cs`, `EffectArt`, `CombatEffectsView` |
| The icons | Painted by the owner (2026-12-13, section 9's prompts): `Tools/ArtReview/shared_weapon_icons` holds the three on the 96-cell grid, cut from their painted glow; `build_upgrade_icons.py` places each on its card and socket and makes its three line cards with the stats' marks. Appended: the 46 card icons and 14 socket icons before them keep their ids and texels; the sheet goes from 1020x1020 to 1020x1312 (1.28 MiB as ASTC). `PlaceholderWeaponIcons`, the tinted icons they borrowed until then, is gone | `UpgradeIconSet.asset`, `UpgradeIconSetTests.TheSharedWeaponsSwitchsThreeHaveIconsOfTheirOwn` |
| The words | section 8's rows (English and Turkish, docs/60) were there; the cards and the badges read them | `Resources/Localisation/Strings.txt` |
| Telemetry | `run_end`'s weapon lists carry the three's ids already. With the switch, `run_end` ends with `anvil_dazed`, `anvil_daze_sec`, `lance_pierced`, `mines_laid`, `mines_burst`, `mine_caught` (after docs/69's kit keys; through the context's `HeroKitKeys` hook, so `RunTelemetry` is unchanged) - the simulation's `FoundryResult` counters | `CombatSetup.SharedWeaponKeys` |

Every float the scene and the simulation take alike goes through the rules' never-inlined bodies (`DazeOn`, `Spot`,
`Triggers`, `InBlast`, `LineEnd`, `OnLine`); nothing rounds a float product to an integer.

### 13.3 The gate: the default batch byte-identical

The simulation's code changed in two places - `SharedWeaponsIn` and `SharedPoolFor` call `SharedWeaponPool` (the pool's one
body) - and `EffectArt` and the new `PlaceholderWeaponIcons` compile into it but are read by no run. Checked as section 10:
docs/62 12.6's command (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`,
`FOUNDRY_EDITOR` an empty folder) on 2 floors and on 4, and P0a's Outworks probe (`FOUNDRY_SEEDS=40 OUTWORKS_VARIANTS=p0a
FOUNDRY_REALISM=typical FOUNDRY_FLOORS=4`, `OutworksResearch.TheOutworksProbe`), from a binary built at `lead-integrate-41`'s
tip (`eca76630`) and one built from this step's code, each in its own folder with a `FOUNDRY_OUT` of its own
(`E:/sharedscene-a15279/bin-before`, `bin-after`, `out-before-*`, `out-after-*`, outside the repository):

| Report | Before / after |
|---|---|
| 2 floors: `foundry-batch.csv` (1,096,948 bytes), `foundry-batch-floor2.csv` (137,739), `foundry-cohorts-floor2.csv` (533,288), `foundry-cohorts.md` (8,116), `foundry-gate.md` (11,947) | byte-identical |
| 4 floors: the same five (`foundry-cohorts.md` 18,918 bytes there), `foundry-cohorts-floor3.csv` (501,424), `foundry-finale.csv` (361,145), `foundry-finale.md` (8,036) | byte-identical |
| P0a: `outworks-p0a.csv` (111,946) and `outworks-p0a.md` (7,554) | byte-identical |
| `foundry-batch.md`, 2 and 4 floors | identical but its date line and the batch table's `Wall s` column |

15 of 17 files byte-identical, the other two differing in time only - the same files and sizes as section 10's. The
scene's code (the switch, the kit, the attacker, the targeting, the views) is not compiled into the simulation.

### 13.4 Tests, checks, and what Unity must run

- **New: `SharedWeaponPoolTests`** (6, in CombatChecks and Unity's EditMode): the three and the new heroes are the
  simulation's; `Joins` for each mode (`WithTheNewHeroes` asks all three heroes, in any order); `Pool`'s order, once each,
  its nulls; the simulation's `SharedPoolFor` is the body's (null at the default levers; the shipped six then the three
  with the six heroes or `Always`; none with `Never`), and the Vanguard's catalogue with the six heroes, with and without
  `nix.txt`; the three strike as `StrikeEffect.SharedWeapon`, every other weapon as before; each of the three and its lines
  borrows an offered icon with a light tint that is not the telegraphs' red-orange, and nothing else borrows.
- **Changed:** `SharedWeaponsTests` and `NewHeroesSimulationTests` name `SharedWeaponsJoin` (was `DescentSimulation.SharedPool`),
  `NewHeroesResearch` too; `DevelopmentSwitchTests.AReleaseBuildIgnoresEveryDevelopmentFileTheGateArrivalIncluded` reads
  `shared-weapons.txt`, and `TheSharedWeaponsFilePutsTheThreeInThePool` (5 cases) holds the file (any text but `off`; the
  six heroes' files alone leave the shipped pool; a release build ignores it); `UpgradeIconSetTests.
  TheSharedWeaponsSwitchsThreeBorrowIconsTheSetHolds` reads the scene's `_sharedWeapons` (the simulation's three, in its
  order, in no shipped catalogue) and holds every card and socket icon they borrow to the set.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,550 passed**, none failed (the 6 of
  `SharedWeaponPoolTests` new).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings.
- New `.meta` files with fresh GUIDs: `SharedWeaponPool.cs`, `SharedWeaponsKit.cs`, `SharedWeaponsView.cs`,
  `PlaceholderWeaponIcons.cs`, `SharedWeaponPoolTests.cs`, `SharedWeaponsFlowTests.cs`; no GUID duplicated. The Gameplay
  scene gains `CombatSetup._sharedWeapons` (the three assets); no prefab, setting or package changed.
- **PlayMode, `SharedWeaponsFlowTests`** (6 tests, 10 cases): without the file (or `off`), with and without the six heroes,
  the catalogue is the shipped one (the simulation's with `Never`), nothing is wired and `start-weapon.txt` cannot name the
  Anvil; with it the cards are the simulation's catalogue with `Always` (today's roster and the six-hero one), and a new
  weapon taken from the six-hero roster's offers is the Anvil or the Mines (the guarantee) and joins the attack; the Anvil
  crushes its ring and pins it (0.8 s, an elite 0.4, the gate boss none, its drop, ring and marks drawn); the Lance
  pierces two on its line (x1.5 on the elite), nothing off it or past its reach, its streak drawn; a mine laid on the ring
  arms and bursts on the enemy that steps on it, the bystander outside the blast untouched; a frame with eight mines (the
  attacker's step and the view) allocates nothing.

**Unity's suites are the lead's** (no Unity in the worktree). EditMode - the new class and those over what this step
touched (the switch, the pool, the simulation's roster, the weapons' assets and icons, the effects' art):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.SharedWeaponPoolTests;Cryptforge.Tests.SharedWeaponsTests;Cryptforge.Tests.DevelopmentSwitchTests;Cryptforge.Tests.UpgradeIconSetTests;Cryptforge.Tests.WeaponContentTests;Cryptforge.Tests.NewHeroesSimulationTests;Cryptforge.Tests.WeaponRosterTests;Cryptforge.Tests.EffectArtTests;Cryptforge.Tests.FoundrySimulationSceneValueTests;Cryptforge.Tests.LocalisationAssetTests;Cryptforge.Tests.RunTelemetryTests;Cryptforge.Tests.CombatStateTests"

PlayMode - the new flow and those through the changed scene paths (the catalogue and the offers, the attacker's frame and
its targeting, the effects, the cards' and the sockets' icons, telemetry, the parity runs):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "SharedWeaponsFlowTests;WeaponRosterFlowTests;NewHeroesFlowTests;RiftbladeFlowTests;WeaponLoadoutFlowTests;UpgradeIconFlowTests;UpgradeFlowTests;CombatSceneTests;SimulationParityTests;StaffSplashTests;HeroFeelTests;TelemetryFlowTests;HordeBodyPoolTests;AbilityFlowTests;HeroSkillsFlowTests"

### 13.5 What is left

- **The owner on the phone**: the three in play with the six heroes (and with today's two); the anvil's drop and pin, the
  lance's streak, the mines' studs and bursts at greybox level; the working names (section 12, question 1).
- **The icons**: painted and in the set since 2026-12-13 (13.2).
- **docs/42's exception for the Mines** (section 12, question 3) stands as asked: the scene's mines are a fixed pool of 8
  points on the attacker, no collider, no physics, no update of their own.
- **The gate bosses' shares** (section 7) are still proposed, not applied: with the switch the bosses are today's.
- **For the lead**: the Unity suites above, and docs/23's APK for the phone.

## 14. g3h on the exploration seeds 1-2000 (2026-12-08)

Section 7 read g3h on 200 seeds and asked for seeds 1-2000 before a confirmation block. Read: `NewHeroesResearch`,
`HEROES_ROSTER=six` (the new pool), four floors, the four docs/56 cohorts with human hands (`typical`), seeds 1-2000 a hero,
a binary built from main `42c1aea6` (no code change), base (today's shares) against g3h's
`GATE_SHARES="f1=15:blow=0.4:weapon=0.4;f2=13.5:blow=0.36:weapon=0.36;f3=7.2:blow=0.46:weapon=0.46"`; 24,000 runs each,
about 45 minutes a read on 12 threads. Data and script outside the repository: `E:/bossshares-71/` (`reads.sh`,
`reads/base-*`, `reads/g3h-*`), read with `E:/sharedweapons-70/pairs.py` and `bosses.py`.

**Climbs** (g3h against today's shares, points of the six heroes' climbs together, 90 % CI from 10,000 resamples of seeds):

| Cohort | Change | Vanguard / Ilya / Nix / Bastion / Voltwright / Beaconkeeper (climbs of 2,000) |
|---|---|---|
| careful | **+0.62** (+0.40 to +0.85) | 1948 -> 1965, 1998 -> 2000, 1667 -> 1701, 2000 -> 2000, 1995 -> 1998, 1858 -> 1877 |
| standing | **+3.40** (+3.06 to +3.75): an easing | 1810 -> 1918, 1880 -> 1982, 1512 -> 1629, 1995 -> 2000, 1948 -> 1989, 1209 -> 1244 |
| first-card | **+1.01** (+0.68 to +1.32) | 1568 -> 1607, 1947 -> 1972, 814 -> 830, 1999 -> 1998, 1919 -> 1947, 972 -> 986 |
| clumsy | **+0.53** (+0.10 to +0.97) | 551 -> 559, 1289 -> 1358, 221 -> 203, 1780 -> 1777, 1216 -> 1225, 340 -> 339 |

**The careful fights** (human hands, P50 of the felled fights in seconds, and the share of fights inside 45-65 s):

| Boss | Today: Vanguard / Ilya / Nix / Bastion / Voltwright / Beaconkeeper | g3h |
|---|---|---|
| Forge Warden | 43.2 (38 %) / 40.4 (28 %) / 51.1 (65 %) / 37.3 (13 %) / 38.2 (20 %) / 36.3 (8 %) | 55.0 (75 %) / 51.8 (68 %) / 65.1 (47 %) / 48.0 (60 %) / 49.4 (63 %) / 45.9 (53 %) |
| Glass Regent | 47.0 (59 %) / 46.3 (54 %) / 58.2 (67 %) / 40.8 (29 %) / 41.9 (34 %) / 40.0 (25 %) | 52.6 (76 %) / 52.2 (67 %) / 64.7 (51 %) / 45.8 (53 %) / 47.2 (58 %) / 45.1 (50 %) |
| Rootmother Myrr | 44.0 (44 %) / 43.5 (43 %) / 50.5 (64 %) / 37.2 (14 %) / 38.1 (22 %) / 36.1 (11 %) | 55.9 (70 %) / 55.0 (69 %) / 64.7 (49 %) / 48.1 (60 %) / 49.5 (62 %) / 46.0 (52 %) |

- **On 2,000 seeds g3h costs no cohort anything**: every change is positive with its bound above zero. Section 7's clumsy
  -1.00 (-2.17 to +0.25) on 200 seeds was noise; the clumsy Nix alone loses (221 -> 203) and Ilya gains (1289 -> 1358).
- **The standing hero eases by 3.4 points** (section 7 read 4.0): the lighter blows pay the hero who stands in the boss's
  reach. The largest effect of the change, and a design question, not a cost.
- **The careful P50s all sit in the band, at both edges**: Nix's at the top (64.7-65.1 s), the Beaconkeeper's at the bottom
  (45.1-46.0 s), so only about half of those two heroes' fights land inside (47-53 %), against 53-76 % for the rest. Section
  7's reading holds: the shares fix the level, the spread between Nix and the Beaconkeeper is the heroes' own (docs/69 5.7).
- **The clumsy fights run long under g3h** (P50 49-73 s; Nix's Warden 73.5 s): the clumsy pilot hits less, so the extra
  health shows most there - and still climbs a little more often, since the bosses hit softer.
- **Ready for a confirmation block** by docs/56's rule (each cohort's point and bound above the bar on the exploration
  seeds), when the six heroes ship together. Not applied; the floors' knobs are today's.

## 15. The spread between Nix and the Beaconkeeper: the Daggers' reach (2026-12-08)

Section 14 left every careful P50 in the band under g3h, Nix's at the top edge (64.7-65.1 s) and the Beaconkeeper's at the
bottom (45.1-46.0 s), about half of each hero's fights inside. The question: which lever narrows it. All reads under g3h's
shares, all six on the roster, the four docs/56 cohorts with human hands; probes on seeds 1-400, the candidates on seeds
1-2000 against section 14's g3h rows (paired by seed, the hero alone, 90 % CI from 10,000 resamples). New research words in
`NewHeroesResearch` (no simulation code changed): `daggersboss S` (`FoundryLevers.DaggersWardenDamage`), `daggersreach R`
(`FoundryLevers.DaggersReach`), `closein` (`RiftbladeKit.HoldsWhileReady`). Data and scripts: `E:/bossshares-71/`
(`probe1-3.sh`, `read-r1.sh`, `spread.py`).

**The probes** (seeds 1-400; careful fights' P50 Warden / Regent / Myrr; climbs change in points against the plain hero):

| Variant | careful fights (s) | careful | standing | first-card | clumsy |
|---|---|---|---|---|---|
| Nix as built | 65.1 / 65.0 / 65.4 | - | - | - | - |
| the wound on a gate boss 0.9 ; 1.2 ; 1.8 (0.6 as built; a probe-only kit field, not kept) | 65.1 / 65.4 / 63.8 ; 64.2 / 64.2 / 64.0 ; 62.1 / 63.1 / 62.9 | 0 ; 0 ; 0 | +0.2 ; +2.2 ; +1.2 | 0 ; +0.5 ; +0.5 | +0.5 ; +1.0 ; +1.2 |
| the Daggers on a gate boss x1.15 ; x1.3 ; x1.45 | 65.1 / 65.0 / 63.8 ; 65.1 / 65.1 / 64.1 ; 64.6 / 64.2 / 63.4 | within noise | | | |
| closes in while the dash is ready | 63.2 / 61.0 / 63.8 | 0 | -0.2 | +1.2 | +1.0 |
| **the Daggers' reach 2.5 ; 3.0** (1.8 as built) | **52.3 / 50.6 / 56.3 ; 50.5 / 48.3 / 52.8** | +11.5 ; +12.5 | +13.5 ; +17.2 | +35.0 ; +47.0 | +29.2 ; +44.0 |
| Beaconkeeper as built | 46.0 / 45.4 / 46.0 | - | - | - | - |
| the Beacon on a gate boss 0.25 ; 0 (0.5 as built) | 48.4 / 47.1 / 48.0 ; 51.0 / 49.7 / 50.9 | -0.5 ; -0.8 | -0.5 ; -1.2 | -1.8 ; **-4.0** | -1.5 ; **-3.2** |

**Why damage does not move Nix and reach does.** Nix's own damage on a gate boss is 67 / 96 / 112 a second on the three
floors against the Beaconkeeper's 104 / 159 / 164, and almost none of it is the Daggers': x1.45 on their boss landings lifts
the whole from 66.8 to 69.4. The pilot kites a gate boss just past its reach (`FootworkRule.GateKiteMargin`, 0.3) and every
other enemy just past its own (0.15), and the Daggers' 1.8 reaches nothing it kites (docs/46 section 2's "the reach binds,
not the damage"). Nix fights the bosses with its two shared weapons. **Caveat**: this is the pilot's footwork; a human
steps in. The owner's one Nix run on the phone (2026-12-06, today's roster and shares,
`TestResults/device-play-20261206-1913`) felled the Warden in 33.6 s, the Regent in 48.9 s and Myrr in 80.9 s - one run,
against the simulation's careful 51 / 58 / 50 s on today's shares; it does not settle the question.

**The candidates on seeds 1-2000** (Nix alone; climbs of 2,000 with the change in points):

| Nix | careful | standing | first-card | clumsy | careful fights (s), share in 45-65 s |
|---|---|---|---|---|---|
| as built (section 14) | 1701 | 1629 | 830 | 203 | 65.1 (47 %) / 64.7 (51 %) / 64.7 (49 %) |
| **reach 2.2** | 1898, **+9.8** (+8.7 to +11.1) | 1794, +8.2 (+6.8 to +9.7) | 1274, +22.2 (+20.4 to +23.9) | 455, +12.6 (+11.2 to +14.1) | **53.8 (67 %) / 51.8 (69 %) / 58.9 (62 %)** |
| reach 2.5 | 1944, +12.2 (+10.9 to +13.4) | 1884, +12.8 (+11.3 to +14.2) | 1501, +33.5 (+31.8 to +35.4) | 729, +26.3 (+24.6 to +28.0) | 51.5 (68 %) / 50.0 (67 %) / 56.2 (64 %) |
| the Vanguard, for scale | 1965 | 1918 | 1607 | 559 | 55.0 (75 %) / 52.6 (76 %) / 55.9 (70 %) |

- **Reach 2.2 is the proposal.** It takes Nix's fights from the band's edge to its middle (52-59 s, two thirds inside) and
  leaves Nix a little harder than the Vanguard in every cohort, as docs/46 designed it ("it sits above skill 1"); 2.5
  makes the clumsy Nix easier than the clumsy Vanguard (729 against 559). Note that 2.2 passes the Sword's 2.1: the
  Daggers would no longer be the shortest blade, a design point for the owner (docs/46 gave the Sword the Warden).
- **The Beaconkeeper stays as built.** Taking the Beacon off the bosses lengthens her fights 2-5 s but costs the
  first-card and clumsy cohorts 2-4 points: the Beacon is what carries the weak hands through the boss. 45-46 s is inside
  the band; with Nix at 52-59 the spread is 1.2 times, not 1.42.
- **To ship it as Nix's alone**: the Daggers are shared on the shipped roster (the Vanguard and Ilya draw them, section 6),
  so the reach belongs in Nix's kit (the Riftblade's Daggers reach 2.2; any other hero's 1.8), which needs a per-hero
  weapon reach in the scene and the simulation (one body), and a confirmation block when the six ship. Not built.
- Checks: `dotnet test Tools/CombatChecks -c Release`: 1,553 passed. Only `NewHeroesResearch.cs` changed (explicit,
  research words): nothing a default run reads, nothing Unity compiles.

## 16. The six-hero roster with every hero's skills 2 and 3 (2026-12-09)

With every hero's skills 2 and 3 built (docs/57 for the Vanguard and Ilya; docs/69 12 and 14; docs/46 9), the roster is
read with each hero carrying all three against skill 1 alone: `NewHeroesResearch`, `HEROES_ROSTER=six`, g3h's shares
(section 7), the four cohorts with human hands, seeds 1-1000 a hero, main `4dfffea5`'s code (Nix's reach 2.2 in).
Skills are played from the run's start as if forged (the unlocks are not modelled). Data: `E:/bossshares-71/roster.sh`,
`reads/roster-*`, read with `spread.py` (paired by seed, 90 % CI).

| Hero | careful | standing | first-card | clumsy | careful fights (s), Warden / Regent / Myrr |
|---|---|---|---|---|---|
| Vanguard: skill 1 ; skills 1-3 | 985 ; 993 (+0.8) | 964 ; 979 (+1.5) | 826 ; 851 (+2.5) | 283 ; **419 (+13.6)** | 55.3 / 52.7 / 56.6 ; 55.7 / 52.9 / 56.1 |
| Ilya | 1000 ; 1000 | 990 ; 996 (+0.6) | 990 ; 994 (+0.4) | 656 ; **803 (+14.7)** | 51.9 / 52.4 / 55.3 ; 51.6 / 52.1 / 54.8 |
| Nix | 944 ; 958 (+1.4) | 899 ; 924 (+2.5) | 637 ; 695 (+5.8) | 245 ; **380 (+13.5)** | 54.1 / 52.2 / 59.2 ; 53.0 / 51.2 / 58.2 |
| Orr (Bastion) | 1000 ; 1000 | 1000 ; 1000 | 999 ; 999 | 882 ; 924 (+4.2) | 48.1 / 45.9 / 48.2 ; 47.2 / 45.9 / 47.6 |
| Tess (Voltwright) | 998 ; 999 (+0.1) | 992 ; 994 (+0.2) | 974 ; 988 (+1.4) | 614 ; **740 (+12.6)** | 49.8 / 47.5 / 49.7 ; 48.1 / 45.8 / 48.5 |
| Sable (Beaconkeeper) | 940 ; 976 (+3.6) | 615 ; **897 (+28.2)** | 492 ; **670 (+17.8)** | 168 ; **356 (+18.8)** | 46.4 / 45.1 / 46.3 ; **44.0 / 42.8 / 43.8** |

- **Nix stays a little harder than the Vanguard** with every hero carrying its skills (clumsy 380 against 419, first-card
  695 against 851): docs/46's "above skill 1" holds. docs/46 section 9's worry (the clumsy Nix with skills out-climbing the
  Vanguard with skill 1 alone) was a comparison across different loadouts.
- **Sable gains the most** (Scatter Shot, as docs/69 5.8 found): the standing hero +28 points, every cohort's bound well
  above zero. She is still the hardest hero for the standing, first-card and clumsy players.
- **Sable's careful fights fall under the band** with her skills (42.8-44.0 s, 39-43 % inside): Piercing Volley and Scatter
  Shot add boss damage. With Nix at 51-58 s the spread is about 1.3 times. If the six ship with their skills, the
  Beaconkeeper's skills' share on a gate boss (half today, as her Beacon's) is the lever to look at first; the shares
  (g3h) need not move.
- **The Bastion needs nothing**: its skills move only the clumsy cohort (+4.2); it is the kindest hero with or without them.
- Read on 1,000 seeds (exploration); a change to ship would need its own read on 1-2000 and a confirmation block.

## 17. Sable's gate fights with skills (2026-12-10)

> 2026-12-23: docs/82 section 9.7 took another way. The game has one share for all three of her skills,
> `BeaconkeeperRule.SkillsBossShare` (0.75), and one for the Bow, `SignatureBossShare` (0.75). `VolleyBossShare` and
> `ScatterBossShare` are gone from the rule; as research levers they stay, and replace that share where named.

Section 16 left the Beaconkeeper's careful gate fights under the band with her skills 2 and 3 (42.8-44.0 s on seeds 1-1000)
and asked whether to lower her skills' share on a gate boss first. (A correction to section 16: as built her skills strike a
gate boss in full - only the Beacon's kindling and Signal Flare's mark take half.) Measured here: that lever, the kindling
and the mark on a gate boss apart, and their mixes. All reads: `NewHeroesResearch`, `HEROES_ROSTER=six`, g3h's shares
(section 7), the four cohorts with human hands, skills 2 and 3 played from the run's start as if forged; the levers picked on
seeds 1-200, the chosen one read on seeds 1-2000 against today's Sable with skills on the same seeds (paired by seed, Sable
alone, 90 % CI from 10,000 resamples). Data and scripts outside the repository: `E:/agent-sable-band/` (`probe.sh`,
`band.py`, `reads/p1-*`, `p2-*`, `b2k-*`, `r2k-*`). Nothing shipped changes.

**The cause.** Her skills take 4-5 % of each gate boss's health (Piercing Volley most: the timing pilot aims it at the boss),
and without them she already sat at the band's floor (45.1-46.0 s, section 14) - so a few seconds less puts her under.
Taking the skills' damage off a gate boss altogether gives back only about a second (45.0 / 43.7 / 44.3 on seeds 1-200),
short of her skill-1 fights: the skills also clear the boss's company, so the Bow - whose kindling holds only while it stays
on one target - stays on the boss longer. The kindling on a gate boss (half of +15 % a stack, up to 4) takes about 7 % of the
boss's health: the larger lever.

**The levers** (2026-12-23: the first two constants are the one `SkillsBossShare` now, docs/82 section 9.7; research, each at that
day's value; one body for the scene and the simulation, `BeaconkeeperRule.OnGateBoss`):

| Constant (today) | Simulation lever, research word | Read by the scene in |
|---|---|---|
| `BeaconkeeperRule.VolleyBossShare` (1) | `FoundryLevers.VolleyBossShare`, `volleyboss S` | `AbilityController.Throw` (Piercing Volley only) |
| `BeaconkeeperRule.ScatterBossShare` (1) | `FoundryLevers.ScatterBossShare`, `scatterboss S` | `AbilityController.Scatter` |
| `BeaconkeeperRule.KindleBossShare` (= `BossShare`, 0.5) | the kit's `BossShare`, `kindleboss S` | `BeaconkeeperKit.Struck` |
| `BeaconkeeperRule.MarkBossShare` (= `BossShare`, 0.5) | the kit's `MarkBossShare`, `markboss S` | `BeaconkeeperKit.On` |

`skillboss S` sets both skills' shares; `boss S` (section 15's word) still sets the kindling's and the mark's together.

**The sweep** (seeds 1-200; careful fights' P50 Warden / Regent / Myrr in seconds; climbs of 200 as the change in points
against today's Sable with skills - on 200 seeds nearly every variant reads -4 to -5 for first-card, the baseline's luck on
these seeds, docs/56 section 1):

| Sable with skills 2-3 | careful fights (s) | careful | standing | first-card | clumsy |
|---|---|---|---|---|---|
| skill 1 alone, for scale (climbs of 200) | 46.0 / 45.3 / 46.1 | 190 | 127 | 102 | 43 |
| **as built** (climbs of 200) | **43.8 / 43.0 / 43.5** | 194 | 181 | 151 | 79 |
| skills' share 0.5 ; 0.25 ; 0 | 44.2 / 43.4 / 44.7 ; 44.3 / 44.4 / 43.7 ; 45.0 / 43.7 / 44.3 | 0 ; -0.5 ; -0.5 | -0.5 ; +0.5 ; -1.5 | -4.0 ; -4.5 ; -4.5 | +2.5 ; +0.5 ; +2.5 |
| the volley's share 0.5 ; 0 | 44.1 / 43.4 / 44.4 ; 44.9 / 43.8 / 45.0 | 0 ; -0.5 | 0 ; 0 | -4.5 ; -3.5 | +2.0 ; +1.5 |
| Scatter Shot's share 0 | 43.8 / 43.2 / 43.1 | 0 | 0 | -2.0 | +2.0 |
| the mark's share 0.25 ; 0 | 44.1 / 43.3 / 43.2 ; 44.9 / 44.3 / 44.7 | 0 ; -0.5 | -1.0 ; 0 | -3.0 ; -5.0 | +2.0 ; -0.5 |
| the kindling's share 0.25 ; 0.125 ; 0 | 44.6 / 43.6 / 45.6 ; 45.4 / 45.0 / 45.1 ; 46.2 / 46.0 / 46.1 | -1.0 ; -0.5 ; -1.0 | -0.5 ; -0.5 ; -1.0 | -4.0 ; -4.5 ; -5.0 | +3.0 ; -1.5 ; 0 |
| kindling and mark 0.25 ; 0 | 45.5 / 45.1 / 44.7 ; 47.8 / 46.9 / 48.1 | -0.5 ; +0.5 | +0.5 ; -3.5 | -4.0 ; -4.5 | 0 ; +1.0 |
| kindling 0.25 with skills 0.5 ; skills 0 ; the volley 0 | 45.5 / 45.9 / 45.4 ; 46.5 / 46.2 / 46.2 ; 46.0 / 45.8 / 46.0 | -0.5 ; -0.5 ; 0 | -1.5 ; -3.5 ; -1.0 | -4.5 ; -5.0 ; -5.5 | -0.5 ; -0.5 ; -2.5 |
| **kindling 0 with skills 0.5** | **46.7 / 46.3 / 47.7** | 0 | -3.5 | -5.0 | +1.5 |
| kindling 0 with skills 0 ; the volley 0 | 48.7 / 48.2 / 47.4 ; 48.4 / 47.6 / 48.2 | +0.5 ; -0.5 | -4.0 ; -3.0 | -5.0 ; -4.0 | -2.5 ; -2.5 |

- **The question first: the skills' share on a gate boss alone does not bring her back.** At 0.5 (half, as the Barrage and
  every kit's passive take) the fights gain under half a second; even at 0 the Regent stays at 43.7 s.
- **The kindling's share is the lever**: at 0 alone it puts her fights back where they were without skills (46.2 / 46.0 /
  46.1). The mark is weaker (Signal Flare marks for 5 s of every 12); Scatter Shot's share does nothing (it barely reaches a
  gate boss: at 0 the skills still take 4 % of its health, the volley's).
- **The pick** (made before the 1-2000 read): every careful P50 at least 46 s - a second above the band's floor, where her
  fights sat without skills - with the fewest and most familiar levers, no cohort's skill gain undone. **The kindling's share
  on a gate boss 0 and her skills' share 0.5**: 46.7 / 46.3 / 47.7. It answers the question in its own terms (her skills halve
  on a gate boss, as other kits' do) and adds the lever that does the work. The mixes that go further (kindling 0 with skills
  0; kindling and mark 0) cost the clumsy or the standing cohort more for a margin the band does not need.

**On seeds 1-2000** (Sable alone, 8,000 runs a row; climbs of 2,000 with the change in points against today's Sable with
skills on the same seeds, 90 % CI; the careful fights' P50 and the share inside 45-65 s), with the question's lever and the
kindling alone read beside the pick:

| Sable | careful | standing | first-card | clumsy | careful fights (s), share in 45-65 s |
|---|---|---|---|---|---|
| skill 1 alone (section 14's row, the same runs) | 1877 | 1244 | 986 | 339 | 45.9 (53 %) / 45.1 (50 %) / 46.0 (52 %) |
| **skills 2-3 as built (today; section 16)** | 1951 | 1788 | 1345 | 729 | **43.9 (40 %) / 42.8 (39 %) / 43.7 (43 %)** |
| skills' share 0.5 (the question) | 1943, -0.4 (-0.8 to -0.1) | 1771, -0.8 (-1.4 to -0.3) | 1341, -0.2 (-0.9 to +0.6) | 717, -0.6 (-1.6 to +0.3) | 44.2 (45 %) / 43.5 (42 %) / 44.5 (46 %) |
| the kindling's share 0 | 1939, -0.6 (-1.0 to -0.2) | 1773, -0.8 (-1.4 to -0.2) | 1319, -1.3 (-2.1 to -0.6) | 688, -2.0 (-3.1 to -1.0) | 46.1 (55 %) / 45.4 (50 %) / 46.9 (53 %) |
| **the kindling's share 0, skills' share 0.5 (proposed)** | 1936, **-0.8** (-1.2 to -0.2) | 1755, **-1.6** (-2.3 to -1.0) | 1308, **-1.9** (-2.6 to -1.1) | 681, **-2.4** (-3.5 to -1.3) | **47.0 (58 %) / 46.4 (55 %) / 47.4 (58 %)** |

What her skills still give with the proposal, against skill 1 alone: careful +3.0 (+2.0 to +3.9), standing **+25.6** (+23.8
to +27.3), first-card **+16.1** (+14.4 to +17.8), clumsy **+17.1** (+15.3 to +18.9) - against today's +3.7, +27.2, +17.9 and
+19.5: about nine tenths of each cohort's gain kept.

- **Every careful P50 back in the band**, a second and more above its floor, and more of her fights inside than without
  skills (55-58 % against 50-53 %). The 200-seed read carried over (46.7 / 46.3 / 47.7 there).
- **The price is the boss itself**: longer gate fights cost the hands that die at the gate - clumsy -2.4, first-card -1.9,
  standing -1.6 points. Against docs/56's bar for a new creature (-1.0 and a bound of -1.5) that fails for first-card and
  clumsy; but it is a hardening on purpose (her fights are short because she is strong on a boss), and she stays far above
  her skill-1 self in every cohort. The kindling alone costs less (clumsy -2.0, first-card -1.3) but leaves the Regent at
  45.4 s with half the fights inside - the cheaper alternative if the band's edge is enough.
- **The question's lever on 2,000 seeds**: halving her skills on a gate boss costs almost nothing (-0.2 to -0.8) and moves the
  fights 0.3-0.8 s - right as a convention, not enough alone.
- **The other five heroes are untouched**: the levers sit in the Beaconkeeper's skills and kit alone
  (`SableGateFightTests.TheOtherHeroesAreUntouched`: every other hero carrying its skills 2 and 3 plays the same run line for
  line with both skill shares at 0); section 16's rows for them stand.
- **To apply** (2026-12-23: not applied, docs/82 section 9.7's `SkillsBossShare` came instead; the owner's yes; then a confirmation block when the six ship, docs/56): `BeaconkeeperRule.KindleBossShare`
  0.5 -> 0, `VolleyBossShare` and `ScatterBossShare` 1 -> 0.5; the scene and the simulation read the same constants. The
  kindling's share is the Beacon's own, so it also lengthens her fights without skills 2-3 (not read here; section 15's
  kindling and mark at 0 on skill 1 alone: 51.0 / 49.7 / 50.9 s, first-card -4.0, clumsy -3.2): it belongs with the decision
  to ship her with her skills.

**The gate: the default batch byte-identical.** Section 10's gate (docs/65 2.5: 2 and 4 floors, `FOUNDRY_SEEDS=200
FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical`, and P0a's Outworks probe on 40 seeds) from a binary built at
lead-integrate-48 (`8dba3f7b`, in a temporary worktree) and one built at this branch: **15 of 17 files byte-identical**, the
two `foundry-batch.md` differing only in their date line and the `Wall s` column (`E:/agent-sable-band/gate/`).

**Checks.** `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **1,616 passed**, none failed (1,611 at the start; 5 new in
`SableGateFightTests`: the defaults as built, `OnGateBoss` exact at x1, a Sable run at the written defaults line for line,
share 0 sparing the gate boss, the other heroes untouched). `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj
-p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`: 0 errors, 0 warnings. One new `.meta` with a fresh GUID. In
Unity (the scene reads the new constants at today's values - x1 and x0.5 as before - so no flow should move):

    pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "Cryptforge.Tests.SableGateFightTests;Cryptforge.Tests.NewHeroSkillsTests;Cryptforge.Tests.NewHeroKitTests;Cryptforge.Tests.NewHeroRuleTests;Cryptforge.Tests.NewHeroesSimulationTests"

PlayMode, the flows through the touched scene paths (Scatter, Throw, the kindling, the mark):
`NewHeroSkillsFlowTests;NewHeroesFlowTests`.

> **Sahibe soru:** Sable'ın becerilerinin boss payını yarıya indirmek tek başına dövüşleri banda döndürmüyor; Beacon'ın
> boss'taki yığın (kindling) bonusunu kaldırıp becerileri boss'ta yarıya indirelim mi (dövüşler 47 / 46 / 47 sn; zayıf
> oyuncular 1.6-2.4 puan kaybeder ama becerilerin kazancının onda dokuzu kalır)?

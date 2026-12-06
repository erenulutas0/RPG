# 63 - The weapon roster: each hero its own weapon, a shared pool, three slots (2026-11-23)

Phase 1 of the owner's weapon request. Built and on by default: the full-slot rule's tests (section 4), the forge's
weapon rack removed (section 5) and Ilya's unlock rule (section 6). Built **behind a research lever that is off by
default** (`FoundryLevers.WeaponRoster` in the simulation, `development/weapon-roster.txt` in the scene): the roster of
sections 2-3 and the two shared weapons of section 7. With the lever off, everything a player meets is today's game and
the default batch is byte-identical. Section 9 holds the measurement on the exploration seeds 1-2000 (docs/56 rule 1);
section 10 why no candidate is ready for a confirmation read, and the next round's two. **Phase 2 (section 13,
2026-11-23)** built both - the Cinder Saw, an aura round the hero, and the crowd-weapon guarantee - and measured them:
neither passes both docs/56's bar and Ilya's guard, no block was spent, and section 13.6 proposes the next candidate.
Section 14's confirmation read passed `p3-saw8`. **Section 15 (2026-11-25) is the switch, prepared on its own branch and
waiting for the owner's word:** on that branch the roster and its guarantee are on for every player and the simulation's
default, `development/weapon-roster.txt` "off" brings back today's catalogue, and the default batch changes (section
15.4). Where the sections before say "the lever off" or "today's catalogue", read the off file or the research's
`legacy` after the switch. **Section 16 (2026-11-25), on the switch's branch, measures the gate bosses' fights under the
roster** (6-18 s shorter for the careful pilot; the Warden and the Regent under docs/41's band), reads the share changes
that would bring them back (each fails docs/56's bar on the exploration seeds, so no block is spent), and **builds an
evolution for each shared weapon behind a research lever that is off** (the gate's synergy row met again; the harder
world fails the bar, and the Mortar's evolution breaks Ilya's guard). **Section 17 (2026-11-26) builds the cost-neutral gate
fight** - two floor knobs, the gate boss's blow and its own weapon scaled down as its share goes up, both 0 (off) on every
shipped floor, the default batch byte-identical - and reads it: with both scaled (C3: the Warden 11.5, the Regent 11) every
gate fight is inside docs/41's band and the V0.1 gate's fight row is met; careful, first-card and standing pass or ease,
but the clumsy cohort's lower bound falls under docs/56's bar on the exploration seeds (C3 -0.93, CI to -1.85; the Warden
at 10 with its slam alone, C2, -0.65 to -1.52), so no block is spent and 17.6 names the next candidate. **Section 18
(2026-12-04) puts the Glass Regent's fight in the band on top of C4** (17.8's confirmed Warden, which would ship with the
roster), read against C4: at share 11 the careful Regent fight runs 47-50 s for both heroes; with its lane and its rod
scaled to hold the fight's whole harm (C5c, x0.45) no gated cohort moves (clumsy +0.00, CI -0.38 to +0.40) and the standing
cohort eases by 1.80 points; scaled by the share ratio alone (C5a, x7 / 11) the clumsy cohort pays 0.72 points, inside
docs/56's bar. No block is spent; 18.4 gives the confirmation on 22401-25600 for the lead's pick. **Sections 18.6-18.8
(2026-12-05): C5a passed its confirmation on 25601-28800, and C4 and C5a now ship with the held roster** - the floor assets
carry them, the simulation's default and the research's `shipped` follow (`roster-pre-c4` is the roster before them), and
the V0.1 gate's fight row is met (met 7 of 9; the roles and synergy rows are read as the roster's shape). **Section 19
(2026-12-06): the owner said yes, and the roster with C4 and C5a is the shipped default on today's main** - `roster-ready`
merged onto main with the fairness bundle, the shelved open map and the Riftblade; with `development/nix.txt` the
Riftblade is a roster hero and its Daggers leave the shared pool, without it they stay there; the merged default re-read
on the exploration seeds against `roster-ready` and against main without the roster; no block spent. **docs/70 (2026-12-07)
refills the pool docs/69's six heroes empty** with three new shared weapons - the Gravity Anvil (section 3.4's, a crowd
weapon that pins), Ember Mines (section 3.4's, area denial) and the Searing Lance (single-target, x1.5 on elites) - as pure
rules, assets and the simulation behind `FoundryLevers.SharedWeapons`, measured with all six heroes on the roster.

**The owner's request (2026-11-22, translated from Turkish):** "Like Megabonk: weapons distributed to characters, each
character with its own weapon; characters pick 3 weapons as they level up, and once they have 3, only those 3 appear as
weapon options."

**Megabonk, as the lead checked it on the web (2026-11-22):** each character starts with one unique weapon and a passive;
weapon slots start at 2 and grow to 4 through meta progression; there are about 29 weapons. **We keep three slots,
fixed** (docs/40 section 5.1): no slot meta-progression.

## 0. The short version

- **Signature weapons.** Each hero's starting weapon is its own, and **no other hero ever finds it as a card**: the
  Vanguard's Sword, Ilya's Staff; planned, the Riftblade's Daggers, the Bastion's Iron Halo, the Voltwright's Arc
  Conduit, the Sanguine's Sanguine Sickle (docs/40 section 4, docs/44 section 2). The rule is one line of pure code: a
  weapon is a signature exactly when it is a roster hero's starting weapon (`WeaponRoster`).
- **A shared pool** every hero draws from: today the Daggers (until the Riftblade ships, section 3.3), and from docs/40
  section 5.2 the **Magma Mortar** and the **Forge Bow**, built behind the lever (section 7), and the **Cinder Saw**
  (phase 2, section 13). Later: Gravity Anvil, Ember Mines (section 3.4).
- **Three slots, fixed, and the full-slot rule:** slot 1 is the signature weapon, slots 2-3 are picked from the shared
  pool as the hero levels; once three are held, no level-up, bonus offer or chest offers a new weapon - only levels of
  the three, beside the tomes and the general cards. It was already the code's rule; its tests could not see it (section
  4).
- **The forge's weapon rack is gone:** every hero is bound to its own weapon, so the rack sold nothing (section 5).
- **Ilya's unlock** stays "Clear The Foundry with the Staff" with today's catalogue, where the Vanguard can take the
  Staff as a card (97-100 % of its floor-1 clears carry it); under the roster no card can hand it over, and the clear
  alone unlocks (section 6).
- **Measured (section 9): the roster as asked fails docs/56's rule by 9-18 points a cohort, and the whole cost is the
  Vanguard's** (careful 96 % -> 60 % of full climbs; Ilya 96 % -> 98 %). The Staff did two thirds of the Vanguard's damage;
  under the roster only the Mortar holds a crowd, it is held in about 55 % of runs, and the runs without it almost never
  finish. Stronger Mortar numbers, an area-first pilot and a Sword sweep each close part of the gap, none enough. No
  candidate is ready for a confirmation read; section 10 proposes the next round's two (a crowd weapon guaranteed, or a
  second shared crowd weapon).
- **Phase 2 (section 13): both built, neither enough alone.** The Cinder Saw (C2) at docs/40's numbers fails the bar
  (careful -8, first-card -7 points); the guarantee (C1) passes it as an easing but only with c-mortar15's Mortar, which
  out-deals Ilya's own Staff where it is held (51 % against 35 %). One Mortar cannot carry the Vanguard and leave Ilya's
  Staff first; the Saw's circle round the hero can, since it serves the hero who stands in the crowd. The next candidate
  (13.6): the guarantee, the Mortar as built, the Saw striking 8 within 2.0 - on the exploration seeds it passes the bar
  (careful -0.15, CI -0.90 to +0.60; the clumsy cohort eased by 14 points) and keeps Ilya's Staff first. No block spent.

## 1. Where the weapons stood on 2026-11-22

- Three hero weapons (`Assets/_Project/Data/Weapons`): Sword (Cleave), Staff (Area), Daggers (DirectHit, a crit every
  third strike, double damage to elites). The other nine assets there are enemy weapons.
- Every hero starts with its own weapon only: Ilya its Staff since 2026-10-29, the Vanguard its Sword since 2026-11-22
  (`HeroDefinition._startsWithItsOwnWeaponOnly`, removed on 2026-11-23 with the rack: section 5).
- On the foundry a run builds by category (docs/42): slot 0 is the starting weapon, and every weapon of the catalogue
  (`CombatSetup._weapons`: Sword, Staff, Daggers) can come as a card, so the Vanguard picks up the Staff and the Daggers
  and Ilya the Sword and the Daggers. Three slots, three weapons: every careful run ends holding all three.
- So "choose three" chose nothing: with three weapons a full loadout is the whole catalogue. A roster bigger than three
  is what makes the choice, and the full-slot rule, real.

## 2. The rules

1. **Three weapon slots, fixed** (docs/40 section 5.1; Megabonk's 2-to-4 meta growth is not taken). Slot 0 is the
   hero's signature weapon, always; slots 1 and 2 fill from the cards.
2. **A signature weapon is its hero's alone.** It is never offered to another hero, not as a new weapon and so never as
   a level. The hero's own is in its catalogue for its levels and its evolution.
3. **The shared pool** is every hero weapon that is no roster hero's signature. Each hero's catalogue is its signature,
   then the shared pool, in the authored order (`CombatSetup._weapons` then `_rosterWeapons`; the simulation the same).
4. **The full-slot rule.** With three weapons held the new-weapon kind closes; its offer share goes to the other kinds
   (`OfferWeights`); weapon cards are levels (and the evolution) of the three held. Every bonus offer (an altar's, an
   Outworks anvil's, the forge's) is the same offer, and a chest's book never hands a weapon (docs/42 section 6, the
   owner's 2026-10-26 decision).
5. **Tomes stay global** (three tome slots, eight levels), so a shared weapon picked up at minute five gets every tome
   level taken before it (`WeaponLoadout.AddGlobal`).

The rule in code (`Assets/_Project/Scripts/Progression/WeaponRoster.cs`), one body for the scene's `CombatSetup` and the
simulation's `FoundryRun`:

```text
Offers(own, weapon, signatures) = weapon == own  or  weapon not in signatures
signatures = { hero.StartingWeapon.Id for every hero on the roster }    // CombatSetup._heroes; the simulation's RosterSignatures
own        = the weapon the run starts with (HeroWeapon: the hero's own, or development/start-weapon.txt's)
```

## 3. The roster

### 3.1 Signature weapons

| Hero | Signature | Status | Behaviour today / planned | Notes |
|---|---|---|---|---|
| Vanguard (Edda Vale) | **Sword** | shipped | Cleave: 18 / 0.8 s (category base), the nearest second enemy within 2 of the target for 60 %; x1.5 on the gate boss (WardenRule) | Lines: +2 damage, +12 % area, +0.3 reach. Evolution with Force: Resonant Edge (a pulse every 4th strike). |
| Cinder Arcanist (Ilya Kest) | **Staff** | shipped | Area: 24 / 1.1 s, every enemy within 3.5 of the target for 75 % | Lines: +2 damage, +12 % area, +8 % attack speed. Evolution with Reach: Cinder Nova (kills burst). Ember Memory lights every hit of every weapon Ilya carries. |
| Riftblade (Nix Vane) | **Daggers** | planned (docs/46; simulated only) | DirectHit: 7 / 0.3 s, a crit every third strike x2, x2 on elites | In the shared pool until the Riftblade ships (section 3.3). |
| Bastion (Orr Bramm) | **Iron Halo** | planned | docs/40: 11 / 0.65 s, pulses round the hero (+12 % radius, +8 % guard) | A pulse round the attacker exists (PulseRule); the guard does not. |
| Voltwright (Tess Coil) | **Arc Conduit** | planned | docs/40: 16 / 0.85 s, chains between targets (+1 bounce, +8 % shock) | Needs a chain target rule. |
| Sanguine (Serel Morrow) | **Sanguine Sickle** | planned | docs/40: 21 / 1.0 s, bleed and lifesteal | Needs a heal on hit. |

### 3.2 The shared pool

| Weapon | Status | Behaviour | Category base | Lines (green; x1.25 / x1.5 / x2 rare, epic, gold) | Evolution hook | Visual / effect |
|---|---|---|---|---|---|---|
| **Daggers** | shipped; leaves with the Riftblade | DirectHit, reach 1.8, crit every 3rd x2, x2 on elites | 7 / 0.3 s | +1 damage, +5 pp crit, +8 % attack speed | Rift Echo with Precision (crits splinter) | the double slash and the crit star |
| **Magma Mortar** | **built, lever** | Area: lobbed at reach 4.0; the target and every enemy within 2.5 of it take the full blast (fraction 1.0) | 34 / 1.8 s | +6 damage, +15 % area (blast radius), +8 % attack speed | proposed: Magma Pool with Force (a burning pool where it lands: SigilZone and BurnRule for any hero); read in section 16.4 as Magma Eruption with Reach (kills burst; research lever) | an ember shell streak dropping onto the target and an ember floor ring at the blast's radius |
| **Forge Bow** | **built, lever** | DirectHit at reach 5.0, a crit every 4th shot x2; Precision's chance on top | 25 / 1.2 s | +4.5 damage, +7 pp crit, +0.5 reach | proposed: Piercing Volley with Precision (a crit pierces the line behind its target); read in section 16.4 as Shatter Arrow with Precision (crits splinter; research lever) | a hot tracer from the hero to the target, the hit spark, the crit star |
| **Cinder Saw** | **built in phase 2, lever** (section 13) | an aura: every enemy within 2.0 of the hero, the full strike (`WeaponBehavior.Aura`) | 8 / 0.2 s (read as C2 at docs/40's 5) | +0.8 damage, +10 % area, +8 % attack speed | read in section 16.4 as Spark Shower with Tempo (kills burst; research lever) | a spinning ember blade circling the hero, an ember ring at its circle once a second |
| Gravity Anvil | later | Area at the target with a knockback | 42 / 2.0 s | +7 damage, +12 % size, +10 % knockback | - | needs a knockback on the pack (PackMotion) |
| Ember Mines | later | mines laid on the ground that burst when an enemy steps on them | 28 / 1.5 s | +5 damage, +15 % area, +12 % duration | - | the first weapon with objects: pooled, a capped count (docs/42's projectile rule, section 7.3) |

docs/40's other designs are signatures (Iron Halo, Arc Conduit, Sanguine Sickle). Every number in this table is a
starting value for the simulation (docs/40 section 5.2), not a decision; section 9 measures the two built ones.

### 3.3 The Daggers' transition

The Daggers are docs/46's Riftblade's signature. Until the Riftblade ships, no roster hero starts with them, so the rule
of section 2 puts them in the shared pool with no special case. The day the Riftblade's `HeroDefinition` joins
`CombatSetup._heroes` (with the Daggers as its starting weapon), the Daggers become a signature by the same rule and leave
the Vanguard's and Ilya's catalogues; nothing in `WeaponRoster` changes. The simulation's `RosterSignatures` gets the
Daggers' id on the same day (a scene-value test holds it to the scene's heroes). Then the shared pool is the Mortar and the
Bow alone - two weapons for two slots, no choice left - so **a third shared weapon must ship with the Riftblade** (Cinder
Saw is the cheapest: section 3.2).

**As built (2026-12-06, section 19.3):** the Riftblade joins the scene's roster behind `development/nix.txt`
(`CombatSetup.Heroes`), and the simulation's behind `FoundryLevers.RiftbladeOnRoster`, both off; one body,
`WeaponRoster.Signatures`, reads the roster heroes' starting weapons in both. With it the Daggers are a signature and the
Vanguard's and Ilya's cards draw from the Mortar, the Bow and the Saw (three shared weapons for two slots: the Saw shipped
with the roster); without it the Daggers stay shared. The Riftblade's own runs start with its Daggers either way.

### 3.4 What a larger roster asks for

Each new shared weapon: a `WeaponDefinition` with its three lines (a Damage line Flat, docs/42), the simulation's
`HeroWeapon` and lines (WeaponContentTests holds them equal), the strings (docs/60), an icon and its socket icon
(`Tools/ArtReview/build_upgrade_icons.py`), its strike in `CombatEffectsView` (by weapon id, `EffectArt.StrikeFor`), and a
measured read (section 9). A weapon whose behaviour the combat code lacks (an aura, a chain, a knockback, mines) also
needs its rule in `Combat` as one pure body for the scene and the simulation.

## 4. The full-slot rule, verified

- **Code.** `UpgradeService.WeaponOpen`: a new weapon is open while a slot is free and the hero does not carry it; a
  carried one's upgrade while it is below level 8 or its evolution waits. `CreateCategoryOffer` draws a kind from
  `OfferWeights` over the kinds still open, so with three held the new-weapon kind's share goes to the others.
  `TryGrantCategoryBook` draws only tome levels and general cards. Every other source of a weapon - an altar, an Outworks
  anvil, the forge's upgrade - grants a level-up (`RunState.GrantBonusUpgrade`) answered by the same offer. The scene and
  the simulation build the same `UpgradeService`.
- **The gap was in the tests.** With three weapons in the catalogue a full loadout holds them all, so
  `OfferCategoryTests.NoNewWeaponIsOfferedOnceThreeSlotsAreHeld` passes with the slot check removed. `FullSlotRuleTests`
  hands the service five weapons: no fourth weapon from level-ups and bonus offers over 30 seeds, both extra weapons
  reachable before the slots fill, full offers still three cards, no book ever a weapon. With the slot check removed all
  three fail. The roster's own tests repeat it on the roster's catalogue (section 8).

## 5. The forge's weapon rack is gone (built, on)

With every hero bound to its own weapon the rack's only card was the hero's own, "Equipped", and two painted empty
places. Removed on 2026-11-23:

- **Code.** `WeaponShop` and its flow (`PlayerProfile.TryForgeWeapon`, `EquipWeapon`, `UnequipWeapon`;
  `CombatSetup.Weapons`, `FollowNextHero`; telemetry's "weapon" forge spend; the result screen's weapon hint, now relics
  alone; `HeroDefinition._startsWithItsOwnWeaponOnly`).
- **UI.** The forge's weapons' place shows the next run's hero's own weapon, read only: its name, what it does and
  "Signature weapon" (TR "İmza silahı"), under the header "Weapon: the hero's own" (TR "Silah: kahramanın kendi
  silahı"), following the hero chooser (`CombatSetup.NextWeapon`). Gameplay.unity lost Weapon Cards 2 and 3 (42 objects,
  no reference left) and the relics' header and cards moved up two card places; the band they leave above the start
  button was empty, and since 2026-11-25 holds the hero's skills (section 12, answer 7). The Anvil's weapon slot reads the
  same next weapon.
- **Save.** `PlayerProfile.OwnedWeaponIds` and `EquippedWeaponId` stay in the profile and the save, unchanged and read by
  no run (the arena's build still reads them, `ArenaProfileBuild`). No migration, no version bump
  (`ProfileStoreTests.TheRetiredRacksWeaponsSurviveALoadAndASave`). A player who bought the Staff or the Daggers keeps the
  record; the gold is not refunded (owner question 2).

## 6. Ilya's unlock

Ilya unlocks by clearing The Foundry carrying the Staff (`HeroDefinition._unlockWeapon`, docs/45). With the Vanguard
bound to its Sword the Staff can only come as a card. **With today's catalogue that still works:** in the default batch
(seeds 1-200, typical hands) a Vanguard clearing floor 1 carries the Staff in 195 of 195 careful clears, 187/187
standing, 182/182 first-card, 76 of 78 clumsy and 10/10 auto-farmer.

**Under the roster** the Staff is Ilya's signature and never offered to the Vanguard, so the condition can never be met.
The closest fair rule keeps everything but the impossible part: **the clear alone unlocks** when the run's cards could
never have handed the weapon over (`HeroUnlock.UnlocksOnFoundryClear(carried, cardsCouldOfferIt)`; `CombatSetup` asks
whether this run's catalogue holds it). With today's catalogue the rule is the one it always was; in the hall arena (the
legacy engine, no catalogue) the weapon must still be carried. When the roster ships, the hint becomes "Clear The
Foundry" (TR "Dökümhane katını temizle") and `_unlockWeapon` can go. **Built 2026-11-25:** with the roster's lever on
(`development/weapon-roster.txt`) the hint already reads "Clear The Foundry" wherever it shows - the forge's hero chooser,
the map choice, the arena (`CombatSetup.UnlockHint`, `HeroText.UnlockHint(hero, roster)`: a hero unlocked by carrying its
own starting weapon, which the roster never hands another hero); without the lever it is exactly "Clear The Foundry with
the Staff" as before (`WeaponRosterFlowTests.UnderTheRosterIlyasHintIsTheClearAlone`, `WithTodaysCatalogueIlyasHintIsUnchanged`).

## 7. The two shared weapons built

### 7.1 Why these two

The two that best fit what the combat code already does, so each is data plus a strike effect, with no new combat rule:

- **Magma Mortar** is `WeaponBehavior.Area` - the Staff's path, every enemy within the splash radius of the target - at a
  long reach, a slow cadence and the full blast (fraction 1.0). The ring is the Staff's floor ring, tinted ember. It is
  also the Vanguard's area weapon once the Staff is Ilya's alone: without it the roster's Vanguard would hold the Sword
  and the Daggers, two single-target weapons, on a horde floor.
- **Forge Bow** is `WeaponBehavior.DirectHit` with the crit rhythm (the Daggers' path) and the rolled crit chance a tome
  or a line grants (`WeaponRuntime.RollsCritical`), at the longest reach in the game. It gives Ilya, whose Staff and
  Ember Memory are all area, a single-target weapon for the elites and the gate boss, and every hero a weapon that keeps
  striking while kiting.
- The others need a rule the code lacks: Cinder Saw an aura strike, Gravity Anvil a knockback, Ember Mines objects
  (section 3.2).

### 7.2 What was built

| | Magma Mortar | Forge Bow |
|---|---|---|
| Asset | `Data/Weapons/Weapon_MagmaMortar.asset`, id `weapon_magma_mortar` | `Data/Weapons/Weapon_ForgeBow.asset`, id `weapon_forge_bow` |
| Behaviour | Area, reach 4.0, blast radius 2.5, fraction 1.0 | DirectHit, reach 5.0, crit every 4th x2 |
| Base | 34 / 1.8 s (legacy and category alike) | 25 / 1.2 s |
| Lines (`Data/Upgrades/WeaponLines`) | `line_magma_mortar_damage` +6 flat; `line_magma_mortar_area` +15 %; `line_magma_mortar_attack_speed` +8 % | `line_forge_bow_damage` +4.5 flat; `line_forge_bow_crit` +7 pp; `line_forge_bow_range` +0.5 |
| Shares | 1 on the gate boss and the elites | 1 and 1 |
| Evolution | none yet (hook: Magma Pool, section 3.2) | none yet (hook: Piercing Volley) |
| Strike (`CombatEffectsView`, `EffectArt.StrikeFor(id, behaviour)`) | an ember shell streak falling onto the target and the Staff's floor ring tinted ember at the blast's radius (Reach and the area line widen it) | a hot tracer from the hero to the target (`EffectArt.TracerFrames`), stretched along the shot and fading in 0.12 s; the crit star on a crit |
| Icon (`UI_UpgradeIcons.png`, `build_upgrade_icons.py`) | a squat iron mortar with an ember shell; its lines the mortar small with the stat's mark | a recurve bow with a glowing forged arrow; its lines likewise |
| Strings (docs/60) | "Magma Mortar" / "Magma Havanı" | "Forge Bow" / "Ocak Yayı" |

The shared math is the existing bodies: the splash and area radius are `WeaponRuntime.SplashRadius` (one non-inlined body,
the area factor applied once), every reach comparison squares the radius into `ArenaFloor.FloorDistanceSquared`'s float as
the targeting always has, and the crit roll is `RollsCritical`'s. Nothing new is restated in the simulation but the two
weapons' numbers, which WeaponContentTests holds to the assets.

### 7.3 docs/42's projectile rule

docs/42 section 4: "no projectile objects in V0.1". **Both weapons respect it:** each is an instant hit - the damage lands
on the strike's frame, as the Sword's and the Staff's do - and the shell and the arrow are drawn, not simulated: a pooled
sprite in `CombatEffectsView`'s strike pool (24 shared slots), alive for 0.12-0.2 s, with no collider, no update of its
own and nothing the simulation must follow. The first weapon that needs objects is Ember Mines (section 3.2); it should
come with the exception argued then: a pooled, capped count, stepped by the encounter as the pit's eruptions are.

## 8. The lever

- **Simulation:** `DescentSimulation.FoundryLevers.WeaponRoster` (off). On, a run's catalogue is
  `DescentSimulation.RosterCatalogue(own)`: the five hero weapons (Sword, Staff, Daggers, Magma Mortar, Forge Bow)
  filtered by `WeaponRoster` with `RosterSignatures` (the Sword and the Staff). Off, it is `WeaponCatalogue()` as shipped.
- **Scene:** `development/weapon-roster.txt` (any text but "off"; the Editor and a development build only):
  `CombatSetup` adds `_rosterWeapons` (Magma Mortar, Forge Bow) to `_weapons` and filters them with `WeaponRoster`
  against `_heroes`' starting weapons. `development/start-weapon.txt` may also name a roster weapon, so a scene test can
  start a run with it.
- **Research only:** `FoundryLevers.RosterPool` and `RosterSignatureIds` hand the roster another pool or other signatures
  (section 9's decomposition and candidates), and `WeaponRosterResearch`'s `pref-area` reading uses `FoundryLevers.Picker`.
- **Byte-identical default.** With the lever off nothing the default batch reads changed (section 9.1).

## 9. Measurements (exploration seeds 1-2000)

### 9.1 The default batch, the lever off

`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_FLOORS=2`, filter
`FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`, on the merged base (b525281c), on the rack's
removal (77f660bf) and on the roster's commit (4775964c), each from a clean snapshot: every CSV byte-identical
(foundry-batch.csv, foundry-batch-floor2.csv, foundry-cohorts-floor2.csv), and the three reports identical once the two
things that change from run to run are masked (the header's timestamp and the floor-time table's wall-clock seconds).

### 9.2 The roster as built, against today (seeds 1-2000, all five cohorts, typical hands, the whole climb)

`WeaponRosterResearch` (`ROSTER_OPTIONS=shipped,roster`, 40,000 runs). Completion: the finale walked out of. The change
in points is paired on the seeds, its 90 % CI from `Tools/BalanceRule/paired_bootstrap.py` (10,000 resamples of seeds,
both heroes of a seed together):

| Cohort | Shipped | Roster | Change (points) | 90 % CI | SD per 400 seeds |
|---|---|---|---|---|---|
| careful | 95.9 % | 79.0 % | **-16.88** | -17.93 to -15.82 | 11.4 |
| standing | 81.6 % | 68.5 % | **-13.10** | -14.43 to -11.78 | 14.3 |
| first-card | 82.2 % | 63.9 % | **-18.25** | -19.55 to -16.95 | 14.3 |
| clumsy | 37.6 % | 28.9 % | **-8.75** | -10.32 to -7.17 | 17.4 |
| auto-farmer | 0.9 % | 0.8 % | -0.10 | - | - |

**It fails docs/56's rule by a wide margin, and the whole cost is the Vanguard's.** By hero (completion, change):

| Cohort | Vanguard shipped | Vanguard roster | Ilya shipped | Ilya roster |
|---|---|---|---|---|
| careful | 96.0 % | 60.0 % (-36.1) | 95.7 % | 98.0 % (+2.4) |
| standing | 81.0 % | 48.3 % (-32.7) | 82.2 % | 88.7 % (+6.5) |
| first-card | 77.5 % | 36.4 % (-41.2) | 86.8 % | 91.5 % (+4.7) |
| clumsy | 26.4 % | 6.3 % (-20.1) | 48.9 % | 51.5 % (+2.6) |

Floor 1 alone tells the same story: the careful Vanguard clears it in 70.8 % of runs under the roster against 98.5 % today.

**Why.** Today the Vanguard's damage is Ilya's Staff's: of the weapons' damage in the Vanguard's runs that held it, the
Staff dealt **64.8 %**, the Sword 29.8 %, the Daggers 5.9 % (all cohorts but the auto-farmer). Under the roster the Staff
is gone, and of the three shared weapons only the Mortar fights a crowd:

| Hero, roster | Sword / Staff (own) | Daggers | Magma Mortar | Forge Bow |
|---|---|---|---|---|
| Vanguard: held | 100 % | 59 % | 55 % | 58 % |
| Vanguard: share of the weapons' damage among holders | 29.7 % | 13.2 % | **55.2 %** | 27.5 % |
| Ilya: held | 100 % | 65 % | 60 % | 63 % |
| Ilya: share among holders | 53.9 % | 6.2 % | 39.0 % | 25.6 % |

The Vanguard's runs that took the Mortar completed **65.5 %** (4,384 runs); the runs that were offered it and passed it
**2.6 %** (2,725 runs). The Sword, the Daggers and the Bow hold no crowd on the horde floor. The autopilot takes new weapons
in the order the offer shows them (the first of equal scores, `AutopilotCohort.Pick`), so it passes the Mortar in two
runs of five that see it; with the Staff in the pool there was no wrong pick to make, since the Staff and the Daggers were
the only two to take.

Ilya gains a little: it loses the Sword (a quarter of its damage today) and takes the Mortar and the Bow instead; its own
Staff and Ember Memory already hold the crowd.

**No weapon dominates in the sense of crowding the others out.** The Mortar's 55 % of the Vanguard's damage is less than
the Staff's 65 % today; the Bow takes a quarter wherever it is held; the Daggers are the weak pick for both (6-13 %) and
were already today (6 %). Pick rates are the autopilot's order, not a preference: each shared weapon is offered in about
90 % of runs and held in 55-65 %. What does dominate is the **need**: a Vanguard without an area weapon cannot finish.

### 9.3 Follow-up reads (seeds 1-1000, the four docs/56 cohorts)

Each reading's design reason was written in `WeaponRosterResearch` before it was read. Paired change against `shipped`
on the same seeds, points, 90 % CI; the roster's own row on these seeds for comparison:

| Option | What | careful | standing | first-card | clumsy |
|---|---|---|---|---|---|
| roster | as built | -16.25 (-17.75 to -14.75) | -11.35 (-13.15 to -9.55) | -17.85 (-19.75 to -15.95) | -10.15 (-12.45 to -7.80) |
| exclusive | each hero's own weapon, no new weapon (Vanguard: Sword + Daggers) | -50.65 | -45.80 | -43.45 | -15.40 |
| open | the two new weapons for both, no exclusivity (five weapons each) | -6.70 (-7.95 to -5.45) | -1.85 (-3.60 to -0.10) | -5.35 (-7.00 to -3.70) | +1.35 (-0.95 to +3.60) |
| pref-area | the roster, the pilot taking the Mortar first among new weapons | -10.45 (-11.85 to -9.05) | -5.80 (-7.55 to -4.05) | -17.85 (unchanged: it scores nothing) | -7.90 (-10.25 to -5.55) |
| c-mortar15 | the roster, the Mortar's blast at 3.0 every 1.5 s | -12.20 (-13.70 to -10.70) | -3.80 (-5.75 to -1.85) | -7.55 (-9.60 to -5.50) | -2.40 (-4.90 to +0.05) |
| c-sweep | the roster, the Vanguard's Sword sweeping (2.5 round the hero, 60 %, reach 2.5; simulation only) | -14.00 (-15.40 to -12.55) | -10.95 (-12.75 to -9.15) | -14.65 (-16.55 to -12.65) | -8.70 (-11.00 to -6.35) |
| c-sweep-m15 | c-sweep and c-mortar15 together | -10.35 (-11.80 to -8.90) | -3.25 (-5.15 to -1.35) | -5.75 (-7.75 to -3.70) | -1.65 (-4.15 to +0.85) |

The Vanguard alone (completion, careful / clumsy; shipped 96.0 % / 28.1 % on these seeds, the roster 60.7 % / 7.2 %):
exclusive 2.8 / 0.1, pref-area 72.1 / 9.2, c-mortar15 68.4 / 19.0, c-sweep 65.2 / 10.1, c-sweep-m15 72.1 / 20.5, open
80.0 / 20.5. Ilya never loses: careful 98-99 % in every roster reading (95.5 % shipped), clumsy 51-60 % (50.1 %).

What the reads say:

- **The Vanguard must hold a crowd weapon, and its own Sword is not one.** Exclusivity alone leaves it the Sword and the
  Daggers: 2.8 % careful. A sweep on the Sword (the 2026-11-04 sword-role research's "2.5 round the hero, 60 %") adds about
  two points; the Vanguard runs without the Mortar still finish 4.5 %.
- **The Mortar's strength matters when it is held**: the Vanguard's runs holding it finish 65.5 % as built, 88.2 % with
  c-mortar15; but it is held in about 57 % of runs whatever its numbers, and the other 43 % finish 2 %.
- **Picking it on sight is not enough** (pref-area): the careful pilot takes the first new weapon it is offered while a
  slot is free, and a third of its runs fill both slots before the Mortar shows.
- **More weapons dilute the old answer too** (open): with five weapons and no exclusivity the Vanguard holds the Staff in
  43 % of runs instead of 85 %, and the careful cohort loses 6.7 points - even "adding weapons" costs the Vanguard until
  its picks reliably include a crowd weapon.
- **Dominance.** c-mortar15 makes the Mortar 65 % of the Vanguard's weapon damage among holders (the Staff's 65 % today)
  and 51 % of Ilya's - a sign that at those numbers it would crowd out Ilya's own Staff (46 %). The Bow stays at a quarter
  wherever it is held in every reading; the Daggers stay the weak pick (5-13 %).

How to rerun (exploration seeds only; the probe refuses a seed past 2000):

```text
# seeds 1-2000, every cohort (40,000 runs, about an hour on 12 threads)
FOUNDRY_SEEDS=2000 ROSTER_OPTIONS=shipped,roster FOUNDRY_OUT=<out>/a dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
# seeds 1-1000, the four docs/56 cohorts (about 10 minutes an option)
FOUNDRY_SEEDS=1000 ROSTER_COHORTS=careful,standing,first-card,clumsy ROSTER_OPTIONS=exclusive,open,pref-area,c-mortar15,c-sweep,c-sweep-m15 FOUNDRY_OUT=<out>/b dotnet test ...
python Tools/BalanceRule/paired_bootstrap.py <out> 1 2000    # or 1 1000 for the follow-ups
```

## 10. The candidate for a confirmation read

**None yet; no confirmation block should be spent on what is measured here.** Every reading of the roster fails docs/56's
rule for the careful cohort by 10 points or more, and the cost is the Vanguard's alone. The reads point at one design
fact, not at numbers: on the horde floor a hero must hold a crowd weapon, the Vanguard's own Sword is not one, and today's
answer was another hero's weapon.

**Proposed for the next design round (exploration first, then at most two to the confirmation block):**

1. **C1, "a crowd weapon guaranteed"** - the roster with c-mortar15's Mortar (34 damage every 1.5 s, reach 4, blast 3.0 at
   the full damage; lines as built), and an offer rule: while a hero holds no crowd weapon (an Area weapon or a sweep) and
   a slot is free, a new-weapon card it is shown is a crowd weapon when the pool holds one (docs/40 section 9.2's step 3,
   "early-game guarantee"). The reason: the Vanguard's runs that hold the strong Mortar finish 88 % (shipped 96 %), and
   the 43 % that never hold it finish 2 %; the guarantee removes exactly that failure. Ilya is unaffected (its Staff is
   its crowd weapon).
2. **C2, "a second shared crowd weapon"** - the roster with c-mortar15's Mortar and docs/40's Cinder Saw (an aura round
   the hero: 5 every 0.2 s within a short radius) in the shared pool, so two of the Vanguard's four shared choices hold a
   crowd. The reason: the same failure, removed by the pool's shape instead of a rule. It needs the aura strike built in
   `Combat` (section 3.2).
3. A guard against the Mortar crowding out Ilya's Staff at c-mortar15's numbers (51 % of Ilya's damage): read Ilya's
   shares beside the completion, and if needed keep the Mortar's damage at 30 for Ilya's sake (a number, not a rule).

The confirmation read for whichever candidate passes on exploration seeds: the fresh block from **seed 11601** (the lead's
note), 3,200 seeds (a change from floor 1 diverges over all four floors, docs/56 rule 1), both heroes, typical hands, the
four cohorts, paired against `shipped` on the same code.

## 11. Owner questions

1. **The roster as asked costs the Vanguard its finish today.** Keeping each hero's own weapon to that hero takes Ilya's
   Staff from the Vanguard, and the Staff did two thirds of the Vanguard's damage. With the two new shared weapons the
   careful player's full climb drops from 96 % to 60 % for the Vanguard (Ilya goes from 96 % to 98 %). Do you still want
   the Staff kept to Ilya alone, knowing the Vanguard then needs a crowd weapon guaranteed (C1) or a second crowd weapon in
   the shared pool (C2) before this can ship?
2. **The old weapon purchases.** The forge no longer sells weapons. A save that bought the Staff or the Daggers keeps the
   record but the gold is not given back. Refund it, or leave it (there are no players yet)?
3. **Names.** "Magma Mortar" (TR "Magma Havanı") and "Forge Bow" (TR "Ocak Yayı") - keep, or rename?
4. **Ilya's unlock.** Under the roster the Vanguard can never carry the Staff, so the closest fair rule is "Clear The
   Foundry" with any weapon (built, behind the roster's switch). Is that the rule you want, or something harder (for
   example clearing The Foundry on a higher tier)?
5. **The Riftblade's Daggers.** When the Riftblade ships, the Daggers become its own and leave the shared pool; the pool
   then needs a third shared weapon. Is the Cinder Saw the one to build first?
6. **Evolutions for the new weapons** (Magma Pool for the Mortar, Piercing Volley for the Bow): in the next phase, or
   after the roster's balance is settled?
7. **The forge's empty space.** With the rack gone, the forge shows the hero's weapon and the relics, and the band above
   the start button is empty. Leave it, or put something there (the hero's passive, or the skills)?

## 12. The lead's answers (2026-11-23, the night shift; Q1 is put to the owner)

1. **Strict exclusivity waits** until the shared pool can carry a hero's crowds. The lever stays off, so today's game
   keeps the Staff and the Daggers open to both heroes. The next round measures C2 first (the Cinder Saw aura beside
   c-mortar15's Mortar), then C1 (a guaranteed crowd weapon while a slot is free), on exploration seeds, then one
   confirmation on the fresh block from 11601. **For the owner:** strict "each hero's own weapon" costs the Vanguard
   36 points of completion until the pool has two crowd weapons.
2. **No refund for old weapon purchases.** There are no players yet, and the records stay.
3. **Names:** Magma Mortar / Magma Havanı and Forge Bow / Ocak Yayı stand as working names, pending the owner's docs/60
   review.
4. **Ilya unlocks on any clear of The Foundry under the roster.** The hint text follows when the roster goes live.
5. **The Cinder Saw is the next shared weapon** (C2).
6. **Evolutions** for the new weapons come after the roster's balance is settled.
7. **The forge's empty band** will show the hero's skills entry (docs/57 section 14). A small follow-up. **Built
   2026-11-25** (docs/57 14.9): the band over the start button holds a section in the relics' look - a header counting
   the skills the next run's hero carries ("Skills: 1 of 3 ready" / "Yetenekler: 1/3 hazır") and one card, the hero's next
   skill with its picture, what it does and its state (locked, to forge, short of gold, forged) in the relics' frames - and
   a tap on the card opens the Forge's Skills tab. The entry moved: the weapons header's row lost its "Skills" button and
   keeps its words alone, so the panel has one way in, not two lit at once.

## 13. Phase 2 (2026-11-23)

The lead's next round (section 12, answers 1 and 5): build the second shared crowd weapon (C2, the Cinder Saw) and the
crowd-weapon guarantee (C1), measure C2 alone, C1 alone and both on the exploration seeds 1-2000, and read at most one
candidate once on a fresh block, only if it passes docs/56's bar there with room. Everything is still behind the roster's
lever: with it off the game and the default batch are what they were (13.8).

### 13.1 What was built

**The Cinder Saw (C2)** - `Data/Weapons/Weapon_CinderSaw.asset`, id `weapon_cinder_saw`, a shared weapon after the Mortar
and the Bow in `CombatSetup._rosterWeapons` and the simulation's `RosterWeapons()`.

| | Cinder Saw |
|---|---|
| Behaviour | **`WeaponBehavior.Aura`** (appended, number 3): every enemy within its circle round the **hero** takes the strike, at the full damage (fraction 1.0); the circle is also its reach - it strikes whenever an enemy stands inside it, and only then (`WeaponRuntime.TargetReach`) |
| Base | built and read as C2 at docs/40 section 5.2's 5 every 0.2 s within 2.0 (the circle the enemies' 1.5-1.7 reach stands inside); **8 every 0.2 s within 2.0 since 13.6** (the asset as the next candidate reads it); one base for both engines; no crits |
| Lines (`Data/Upgrades/WeaponLines`) | `line_cinder_saw_damage` +0.8 flat (docs/40's common); `line_cinder_saw_area` +10 % (its circle: docs/40's "+10 % duration" has no stat here, and an aura's size is its circle); `line_cinder_saw_attack_speed` +8 %. Rare, epic, gold x1.25 / x1.5 / x2 |
| Shares | 1 on the gate boss and the elites |
| Evolution | none yet |
| Look (`CombatEffectsView`) | one blade (`EffectArt.SawFrames`: a 15-texel toothed ember disc, three frames a third of a tooth apart, played in a loop) circles the hero at 0.85 of the circle's radius once every 0.7 s while the loadout holds the Saw, in a slot of its own after the motes' (`SawSlots`, so the foundry's depth test sees it); every fifth strike (once a second) a faint ember ring at the circle's edge round the hero (the Staff's ring sprite, `StrikeEffect.SawBite`). No effect at a target per strike: the hits spark and number as every hit does. No cue on the hero per strike (`GameFeel.CuesEachStrike`); the Staff's glow when it is picked up. The blade and ring painted since 13.10, these kept as the fallback |
| Icon (`build_upgrade_icons.py`) | a round iron blade with ten hooked ember teeth, three molten vents, a gold hub; its lines the blade small with the stat's mark; a socket icon. Appended: the 42 existing sprites keep their ids and pixels (checked against the committed sheet), the socket strip moves into the last row's free cells, the sheet stays 1020x1020 (ASTC 0.99 MiB). In the painted blade's iron and straw heat since 13.10 |
| Strings (docs/60) | "Cinder Saw" / "Kor Testeresi" (working name); "{0:0} damage every {1:0.0#}s to every enemy close around the hero" / "Her {1:0.0#} sn'de kahramanın yakın çevresindeki her düşmana {0:0} hasar"; the lines as the Mortar's |

The aura in code, one body for the scene and the simulation:

```text
AttackPattern.StrikesRoundWielder = Behavior == Aura            // the splash circle is drawn round the attacker
AttackPattern.HoldsACrowd         = Behavior == Area or Aura    // C1 reads it
WeaponRuntime.TargetReach  [NoInlining] = StrikesRoundWielder ? SplashRadius (x Area) : Range
AttackController.Fire:   Acquire(TargetReach); CollectNear(StrikesRoundWielder ? owner : target, SplashRadius)
FoundryRun.HeroAttacks:  Acquire(TargetReach); CollectNear(hero, SplashRadius) for an aura
DescentSimulation.StrikeInSlotOrder (the hall's engine): WithinReachOfHero for an aura
```

`TryAttack` is unchanged: the target is struck as the strike's own, and the circle's list (which holds the target too) is
struck at the fraction, the target skipped. For every other weapon `TargetReach` returns `Range`'s value and the circle is
gathered as before. No projectile, no object the fight follows (docs/42 section 4): the blade is a drawing.

**The crowd-weapon guarantee (C1)** - `UpgradeService(..., guaranteesCrowdWeapon)`, the one offer body the scene's
`CombatSetup` and the simulation's `FoundryRun` build: while the hero holds no weapon that holds a crowd (an Area or an
Aura: the Staff, the Mortar, the Saw; the Sword's cleave is not one) and a slot is free, a new-weapon card is only ever a
crowd weapon, as long as the catalogue holds one the hero does not carry. The kinds of pick and their weights are
untouched - the new-weapon kind is open exactly when it was - so only which weapon its card shows narrows; a hero that
starts with a crowd weapon (Ilya) and a catalogue with none draw word for word what they drew without it. A card's crowd
is read off a runtime it makes the first time it is asked (`WeaponCard.HoldsACrowd`), so a run without the guarantee never
makes one. The simulation's lever is `FoundryLevers.CrowdWeaponGuarantee`; the scene turns it on with the roster's
development file (`development/weapon-roster.txt`), and a release build never reads that file.

### 13.2 The candidates and their reasons (written in `WeaponRosterResearch` before each read)

The roster failed because the Vanguard's runs that never hold the Mortar - 43 % of them - finish 2 %: its Sword, the
Daggers and the Bow hold no crowd, and the Staff that held it today is Ilya's alone (section 9). Both candidates sit on
c-mortar15's Mortar (blast 3.0 every 1.5 s), as section 12 asked.

- **`p2-c2` (C2)**: the failure removed by the pool's shape - a second shared crowd weapon, the Cinder Saw at docs/40's
  numbers, so two of the Vanguard's four shared choices hold a crowd and a run that passes one is still likely to take
  the other.
- **`p2-c1` (C1)**: the failure removed by a rule - the guarantee, so the first new weapon the Vanguard takes holds a
  crowd. Ilya's Staff already does, so the rule never touches her offers. The pool is phase 1's five.
- **`p2-c1c2`**: both - the guarantee picks between two crowd weapons.
- **Ilya's guard** (section 10.3, the lead's condition for this round): her own Staff must stay her main damage, read
  overall and, as section 9.3 read the Mortar's 51 %, in the runs that hold each shared weapon. Written before the
  1-2000 read: **the Staff is her main damage when, in the runs that hold each shared weapon, it deals more than that
  weapon, and it deals the most of her weapons in most of her runs** ("led" below; shipped 100 %, phase 1's roster 75 %).
  A candidate that passes docs/56's bar and fails this guard does not go to a confirmation block.

### 13.3 The exploration probes (seeds 1-200)

Short reads to set numbers before the 1-2000 read; seeds 1-200 move a cohort's change by about 2.5 points either way.
Change in completion points against `shipped`; Ilya's columns are her Staff's share against the named weapon's in the
runs that hold it, and the runs the Staff led.

| Option | careful | first-card | clumsy | Ilya: Staff / Mortar | Ilya: Staff / Saw | Staff led |
|---|---|---|---|---|---|---|
| phase 1 `roster` | -18.50 | -22.25 | -9.75 | 46.1 / 38.7 | - | 74.5 % |
| `p2-c2` (Saw 5 / 0.2 s / 2.0) | -7.50 | -9.25 | +2.50 | 31.8 / 53.4 | 48.3 / 22.4 | 54.5 % |
| `p2-c2`, Saw within 2.5 | -4.00 | -4.50 | +9.25 | 29.4 / 51.5 | 36.9 / 37.0 | 37.0 % |
| `p2-c2`, Saw 6 a strike | -6.50 | -7.50 | +6.25 | 31.3 / 53.2 | 46.4 / 24.9 | 53.3 % |
| `p2-c1` | +1.25 | +4.25 | +15.00 | 35.1 / 50.7 | - | 43.8 % |
| `p2-c1`, the Mortar's damage 30 (section 10.3) | +1.00 | +3.25 | +13.00 | 37.4 / 49.1 | - | 47.3 % |
| `p2-c1`, the Mortar 3.0 every 1.8 s | -2.00 | +1.50 | +5.50 | 41.1 / 45.0 | - | 55.5 % |
| `p2-c1`, the Mortar at phase 1's 2.5 every 1.8 s | -6.00 | -7.75 | -3.25 | 47.3 / 38.3 | - | 75.0 % |
| `p2-c1c2` | +0.25 | -0.50 | +12.00 | 31.8 / 53.4 | 48.3 / 22.4 | 54.5 % |
| `p2-c1c2`, the Mortar at phase 1's | -3.00 | -7.00 | +3.00 | 43.4 / 40.4 | 52.4 / 24.2 | 77.0 % |
| `p2-c1c2`, phase 1's Mortar, the Saw within 2.5 | -1.00 | -1.00 | +13.25 | 39.9 / 38.8 | 39.9 / 39.1 | 56.7 % |
| `p2-c1c2`, the Mortar's damage 30, the Saw within 2.25 | -0.25 | +3.50 | +18.25 | 31.9 / 51.2 | 43.3 / 29.3 | 50.0 % |
| `p2-c1c2`, phase 1's Mortar, the Saw 7 a strike within 2.25 | +0.00 | +0.00 | +16.75 | 40.4 / 39.2 | 41.3 / 36.9 | 59.8 % |
| `p2-c1c2`, phase 1's Mortar, the Saw 8 a strike within 2.0 | -0.75 | -2.25 | +11.25 | 41.9 / 39.7 | 47.0 / 30.4 | 69.8 % |
| `p2-c1c2`, phase 1's Mortar, the Saw 10 a strike within 2.0 | +0.00 | -0.25 | +19.00 | 41.0 / 39.4 | 43.7 / 34.3 | 61.5 % |

(Ilya's columns pool her careful, standing, first-card and clumsy runs in the first probe's rows - phase 1's, `p2-c2`
and its two Saws, `p2-c1`, `p2-c1c2` - and her careful, first-card and clumsy runs in the others.)

What they say:

- **One Mortar cannot serve both heroes.** Strong enough to carry the Vanguard (c-mortar15, even at damage 30 or a
  3.0 blast every 1.8 s), it out-deals Ilya's Staff in the runs that hold it; weak enough to leave her Staff first (phase
  1's numbers), it leaves the Vanguard 6-8 points short even when the guarantee hands it over first. A lob at reach 4
  onto a crowd is Ilya's own game played better, so it competes with her Staff directly.
- **The Saw's circle round the hero splits the heroes.** At 2.0 it barely touches Ilya's Staff (48 / 22: she fights from
  her Staff's 2.4 and keeps the crowd off), while the Vanguard, who stands in the crowd, finds it worth a third to a half
  of its damage. Widening it to 2.5 brings it level with Ilya's Staff (37 / 37); a harder strike at 2.0 helps the Vanguard
  and leaves Ilya's share where it was (46 / 25). An aura is the melee hero's crowd weapon.
- **The guarantee is what removes the failure**: 96-100 % of the Vanguard's runs hold a crowd weapon under `p2-c1` and
  `p2-c1c2` (the first-card pilot's misses are runs that never took a new weapon), against 54-87 % under `p2-c2` and
  35-68 % in phase 1, by cohort. Every reading with it but the weakest Mortar's eases the clumsy cohort, by 3-18 points.

### 13.4 The readings (exploration seeds 1-2000)

`WeaponRosterResearch`, seeds 1-2000, both heroes, typical hands, the whole climb, the four docs/56 cohorts (16,000 runs an
option; the auto-farmer, 1 % today, left out). Change in completion against `shipped` on the same seeds, points, 90 % CI
from `paired_bootstrap.py` (10,000 resamples of seeds, both heroes of a seed together). `shipped`: careful 95.8 %,
standing 81.6 %, first-card 82.2 %, clumsy 37.6 % (section 9.2's numbers, run again: the same).

| Option | careful | standing | first-card | clumsy |
|---|---|---|---|---|
| `p2-c2` (C2) | **-7.97** (-8.95 to -7.03) | -0.97 (-2.30 to +0.35) | **-6.75** (-8.10 to -5.40) | +6.35 (+4.30 to +8.32) |
| `p2-c1` (C1) | +2.33 (+1.70 to +2.98) | +9.45 (+8.35 to +10.60) | +7.85 (+6.78 to +8.93) | +18.05 (+16.30 to +19.75) |
| `p2-c1c2` (C1 + C2) | -0.78 (**-1.55** to +0.00) | +6.85 (+5.62 to +8.07) | +3.33 (+2.17 to +4.45) | +15.03 (+13.28 to +16.73) |
| `p3-saw8` (13.6, the Saw 8) | -0.15 (-0.90 to +0.60) | +7.67 (+6.47 to +8.90) | +2.95 (+1.73 to +4.17) | +14.12 (+12.15 to +16.05) |
| `p3-saw10` (13.6, the Saw 10) | +0.72 (+0.03 to +1.45) | +9.30 (+8.10 to +10.53) | +5.15 (+3.92 to +6.38) | +19.45 (+17.35 to +21.50) |

By hero, completion and change in points (shipped: the Vanguard 96.0 / 81.0 / 77.5 / 26.4 %, Ilya 95.7 / 82.2 / 86.8 /
48.9 %):

| Option | Vanguard careful | standing | first-card | clumsy | Ilya careful | standing | first-card | clumsy |
|---|---|---|---|---|---|---|---|---|
| `p2-c2` | 76.8 (-19.3) | 67.3 (-13.7) | 54.7 (-22.8) | 21.4 (-4.9) | 99.0 (+3.3) | 93.9 (+11.8) | 96.2 (+9.3) | 66.5 (+17.6) |
| `p2-c1` | 97.9 (+1.9) | 91.3 (+10.3) | 87.6 (+10.1) | 55.7 (+29.4) | 98.5 (+2.8) | 90.7 (+8.5) | 92.5 (+5.6) | 55.6 (+6.8) |
| `p2-c1c2` | 91.2 (-4.9) | 83.0 (+2.0) | 74.8 (-2.7) | 38.8 (+12.4) | 99.0 (+3.3) | 93.9 (+11.8) | 96.2 (+9.3) | 66.5 (+17.6) |
| `p3-saw8` | 92.5 (-3.5) | 84.5 (+3.5) | 74.5 (-3.0) | 37.7 (+11.4) | 98.9 (+3.2) | 94.0 (+11.9) | 95.8 (+8.9) | 65.8 (+16.9) |
| `p3-saw10` | 94.0 (-2.0) | 87.5 (+6.5) | 78.8 (+1.3) | 45.7 (+19.4) | 99.1 (+3.4) | 94.3 (+12.1) | 95.8 (+9.0) | 68.5 (+19.6) |

Each weapon, the four cohorts pooled: held (runs that held it at any point) / its share of the weapons' damage in the runs
that held it. Shipped for comparison: the Vanguard's Staff held 85 % / 64.8 %, Sword 29.8 %, Daggers 5.9 %; Ilya's Staff
69.7 %, Sword 92 % / 25.0 %.

| Option | Hero | Sword / Staff (own) | Daggers | Magma Mortar | Forge Bow | Cinder Saw |
|---|---|---|---|---|---|---|
| `p2-c2` | Vanguard | 100 / 25.2 | 45 / 9.8 | 43 / 63.7 | 45 / 26.5 | 45 / 35.6 |
| `p2-c2` | Ilya | 100 / 46.5 | 49 / 5.4 | 48 / 53.0 | 48 / 26.1 | 49 / 22.9 |
| `p2-c1` | Vanguard | 100 / 20.4 | 45 / 5.3 | 99 / 66.3 | 43 / 22.5 | - |
| `p2-c1` | Ilya | 100 / 46.4 | 65 / 5.6 | 60 / 51.3 | 64 / 25.2 | - |
| `p2-c1c2` | Vanguard | 100 / 23.2 | 29 / 7.2 | 63 / 63.9 | 28 / 25.0 | 65 / 31.6 |
| `p2-c1c2` | Ilya | 100 / 46.5 | 49 / 5.4 | 48 / 53.0 | 48 / 26.1 | 49 / 22.9 |
| `p3-saw8` | Vanguard | 100 / 26.1 | 29 / 8.0 | 64 / 50.9 | 28 / 25.6 | 64 / 43.1 |
| `p3-saw8` | Ilya | 100 / 49.2 | 49 / 5.4 | 48 / 39.8 | 48 / 26.2 | 48 / 30.9 |
| `p3-saw10` | Vanguard | 100 / 25.2 | 29 / 7.2 | 64 / 49.9 | 29 / 25.3 | 64 / 45.9 |
| `p3-saw10` | Ilya | 100 / 47.5 | 49 / 5.3 | 48 / 39.6 | 48 / 26.1 | 48 / 34.4 |

**Ilya's guard** (13.2): her Staff's share of all her weapon damage; in the runs that hold each shared weapon, the Staff's
share against that weapon's; and the runs in which the Staff dealt the most (shipped 99.9 %).

| Option | Staff overall | Staff / Mortar | Staff / Bow | Staff / Saw | Staff / Daggers | Staff led | Guard |
|---|---|---|---|---|---|---|---|
| `p2-c2` | 46.5 | **31.7 / 53.0** | 48.1 / 26.1 | 48.7 / 22.9 | 56.9 / 5.4 | 56.5 % | **fails** |
| `p2-c1` | 46.4 | **34.6 / 51.3** | 48.7 / 25.2 | - | 54.4 / 5.6 | **46.1 %** | **fails** |
| `p2-c1c2` | 46.5 | **31.7 / 53.0** | 48.1 / 26.1 | 48.7 / 22.9 | 56.9 / 5.4 | 56.5 % | **fails** |
| `p3-saw8` | 49.2 | 41.1 / 39.8 | 49.4 / 26.2 | 46.2 / 30.9 | 59.3 / 5.4 | 69.4 % | holds |
| `p3-saw10` | 47.5 | 40.1 / 39.6 | 48.3 / 26.1 | 42.9 / 34.4 | 58.1 / 5.3 | 62.5 % | holds, by half a point on the Mortar |

The Vanguard's runs that held a crowd weapon (the Mortar or the Saw), by cohort, careful / standing / first-card /
clumsy: `p2-c2` 83 / 83 / 75 / 55 % (the rest finish 14 / 4 / 0.4 / 0 %); `p2-c1`, `p2-c1c2` and both `p3` readings
100 / 100 / 95 / 100 % (the first-card pilot's 5 % never took a new weapon at all). Shipped: the Staff in 100 / 100 /
91 / 50 %.

### 13.5 The verdict: no confirmation block spent

| Candidate | docs/56's bar (seeds 1-2000) | Ilya's guard | To a fresh block? |
|---|---|---|---|
| C2 (`p2-c2`) | **fails**: careful -7.97, first-card -6.75 | fails (the Mortar 53 / 32) | no |
| C1 (`p2-c1`) | passes, an easing in every cohort (careful +2.33, CI +1.70 to +2.98; clumsy +18.05) | **fails**: the Mortar out-deals her Staff 51 / 35 where it is held; the Staff leads 46 % of her runs | no |
| C1 + C2 (`p2-c1c2`) | **fails, narrowly**: careful -0.78, its lower bound -1.55 under -1.5 (the Vanguard alone -4.9) | **fails**: the Mortar 53 / 32 | no |

**No candidate of this round passes both**, so, as the round's instructions set, no confirmation block was read and
docs/56 section 10's ledger is unchanged here. The skills re-read (docs/57) spent 11601-14800 (recorded on its branch);
the next fresh block starts at **14801** - 3,200 seeds for this whole-Descent change, 14801-18000.

What the round shows:

- **C2 alone is not enough.** A second crowd weapon in the pool lifts the Vanguard's runs that hold one (phase 1: the
  Mortar in 55 % of them) to 83 / 83 / 75 / 55 % by cohort, but at docs/40's numbers the Saw holds a crowd for the
  Vanguard about half as well as the Staff did (36 % of its damage where held, the Staff's 65 %), and the runs that never
  take a crowd weapon still almost never finish.
- **C1 removes the failure outright** - the Vanguard's first new weapon always holds a crowd, and its completion goes
  from 60 % (phase 1, careful) to 98 %, above today's - but it does so with c-mortar15's Mortar, which in Ilya's hands
  out-deals her own Staff. It also eases the clumsy cohort by 18 points, the Vanguard's clumsy runs by 29.
- **The guard and the Vanguard pull one Mortar two ways** (13.3), which is what 13.6's candidate answers with the Saw.

### 13.6 The next candidate (its reason written after the probes, before its 1-2000 read)

**C3 = C1 + C2 with the Mortar as built and a harder Saw** (`p3-saw8` / `p3-saw10` in `WeaponRosterResearch`): the
guarantee; the Magma Mortar at its phase-1 numbers (34 every 1.8 s, blast 2.5 - the asset as it stands), which leaves
Ilya's Staff first; and the Cinder Saw striking 8 (or 10) every 0.2 s within the same 2.0. The reason: one Mortar cannot
serve both heroes (13.3), while an aura's circle round the hero is the melee hero's crowd weapon - the Vanguard stands in
the crowd, Ilya fights from her Staff's reach and keeps it off - so the Vanguard's missing crowd damage goes into the Saw,
harder rather than wider, since widening it to 2.5 brought it level with her Staff.

On the exploration seeds (13.4) both readings pass docs/56's bar with room and keep Ilya's Staff first:

| | careful | first-card | clumsy | Ilya: Staff / Mortar, Staff / Saw, led | The Vanguard alone: careful / first-card |
|---|---|---|---|---|---|
| `p3-saw8` | -0.15 (-0.90 to +0.60) | +2.95 (+1.73 to +4.17) | +14.12 (+12.15 to +16.05) | 41.1 / 39.8, 46.2 / 30.9, 69 % | -3.5 / -3.0 |
| `p3-saw10` | +0.72 (+0.03 to +1.45) | +5.15 (+3.92 to +6.38) | +19.45 (+17.35 to +21.50) | 40.1 / 39.6, 42.9 / 34.4, 63 % | -2.0 / +1.3 |

**Proposed for the next round's confirmation: `p3-saw8`** - the smaller easing and the wider margin under Ilya's Staff -
with `p3-saw10` as the round's second candidate if the lead wants the Vanguard closer to today on its own (docs/56 rule 4
allows two). Both were chosen on seeds 1-2000, which are spent; the confirmation reads 3,200 fresh seeds (14801-18000),
`shipped`, the candidate and the A/A `aa-f1`, the four cohorts, both heroes, once:

```text
ROSTER_CONFIRM=14801-18000 FOUNDRY_FIRST_SEED=14801 FOUNDRY_SEEDS=3200 ROSTER_OPTIONS=shipped,aa-f1,p3-saw8 \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_OUT=<folder>/confirm \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <folder> 14801 18000
```

The assets already carry `p3-saw8` behind the lever: the Saw strikes 8 (`Weapon_CinderSaw.asset`, the simulation's
`CinderSaw()`), the Mortar is as built, and the scene's roster file turns the guarantee on - so
`development/weapon-roster.txt` plays the proposed roster in the Editor. `p2-c2` and `p2-c1c2` keep the Saw they were read
with (5), so their rows can be read again.

### 13.7 Can the roster's lever go on for players?

**Not yet.** What stands between it and players:

1. **A candidate confirmed on a fresh block** (docs/56 rule 1): none of this round's passed both the bar and Ilya's
   guard. The next round's candidate (13.6) reads `p3-saw8`, and at most `p3-saw10` beside it, once on 14801-18000.
2. **Ilya's guard with a margin.** Under both `p3` readings the Mortar sits 0.5-1.3 points under her Staff in the runs
   that hold it; a confirmation should read the guard beside the completion.
3. **The Vanguard on its own.** docs/56 reads cohorts with both heroes together; under `p3-saw8` the Vanguard alone is
   still 3.5 points under today for the careful cohort and 3.0 for first-card, paid for by Ilya's gains (+3.2, +8.9). The
   owner should see that split (section 11, question 1).
4. **The easing.** Every reading that passes eases the clumsy cohort by 14-19 points (the roster's shared weapons serve
   Ilya better than the Sword and the Daggers did): reported to the lead, as docs/56 rule 3 asks.
5. **What only Unity shows** (13.9): the Saw's blade and ring, its icon, the PlayMode roster tests.
6. The owner's answers still open from section 11 (question 1, strict exclusivity) and docs/60's review of the working
   names; the "Clear The Foundry" hint for Ilya's unlock (section 6).

With the Saw in the pool the Daggers' transition (section 3.3) has its third shared weapon: when the Riftblade joins,
the pool is the Mortar, the Bow and the Saw.

### 13.8 The default batch, the lever off

`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_FLOORS=2`, filter
`FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`, on the merged base (b007f489), on the C1 commit
(0e081570, everything of the Saw and the guarantee in) and on the Saw at 8 (a5030d39), each from a clean output folder: foundry-batch.csv,
foundry-batch-floor2.csv and foundry-cohorts-floor2.csv byte-identical; foundry-cohorts.md and foundry-gate.md
byte-identical; foundry-batch.md identical but for the header's clock and the floor-time table's wall-clock seconds.

### 13.9 Checks, and what Unity must run

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: Başarılı (1140), with the new WeaponRosterTests (the
  Saw's aura through the hall engine, every other weapon acquiring at its Range, the Saw in the foundry simulation, the
  guarantee on and off), EffectArtTests (the blade), GameFeelTests and LocalisationTableTests (the Saw's strings).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library`: 0 errors.
- In Unity (not run here): EditMode `WeaponRosterTests`, `WeaponContentTests` (the Saw's asset against the simulation,
  eighteen lines), `UpgradeIconSetTests` (46 offerable ids, the Saw's socket icon, the 1 MiB budget), `EffectArtTests`,
  `GameFeelTests`, `FullSlotRuleTests`, `OfferCategoryTests`, `LocalisationTableTests`; PlayMode `WeaponRosterFlowTests`
  (the catalogues with the Saw, the first offer's parity with the guarantee as the scene sets it, the Saw striking round
  the hero with its blade circling, the guarantee showing the Vanguard only crowd weapons), and, for the effect slot the
  blade adds, `EnemyFeelTests`, `HeroFeelTests`, `SlotCueTests`, `FoundryActorDepthTests`, `FoundryElevationTests`,
  `DepthProofArrangementTests`, `FoundryRegionTests`. What to capture: the Saw circling the Vanguard in the foundry
  (development/weapon-roster.txt and start-weapon.txt `weapon_cinder_saw`, or taken from an offer), the ember ring once a
  second, and its icon on the card and in the loadout socket.

### 13.10 The Saw's painted blade (2026-11-25)

The lead's capture (`ArtDirection/2026-11-25/saw-runtime-01`) showed the pixel blade as a small crisp orange disc among
the rendered actors, in the magma enemies' ember and the telegraphs' red-orange (its `Ember` is #E55640, hue 8; docs/52
section 2.1 rule 3 keeps #FF5A3C, hue 9, for what hurts on a timer). The blade and its ring are now painted, with the
pixel blade and the procedural ring kept as the fallback exactly as the Staff's hit is (`StrikeArtSet.HasCinderSaw`,
`CombatEffectsView.UsesPaintedSaw`). Presentation only: the fight reads nothing from either.

- **Blade** - rendered in the toon pipeline (`Tools/ArtReview/BuildBlenderCinderSaw.py`, Cycles, four threads, about 30 s):
  a dark forged-iron disc (#3B404C local, cool), ten hooked teeth leaning the way it turns, five lightening holes, a
  polished steel boss with a dark socket; the teeth hot in an emission pass that `build_cinder_saw_vfx.py` colours from
  straw #FFD95A to white #FFFBEC (hue 46-48) and blooms, with a faint motion smear (five renders of the 20 degrees just
  behind each frame, under it at 32 %, their hot points trailing into short arcs). 0.5 world units tooth to tooth (the
  pixel blade 0.47 with its outline), 128 texels a unit; 8 frames 80x78, a fifth of a turn over the loop (a quarter of a
  tooth a frame), 0.035 s a frame.
- **Ring** - painted (`build_cinder_saw_vfx.py`): a unit floor ellipse, a thin yellow-white serrated line over a straw
  glow and a faint dark rim, 3 frames 273x138 over the procedural ring's 0.21 s, drawn at 60 %. It is now drawn at the
  aura's edge (`SplashRadius`, 2.0 at base): it was drawn through `RingScale`, the Staff's shown half of its splash, so
  it sat at 1.0 inside the blade's 1.7 orbit, against 13.1's "at the circle's edge". The fallback tint is (1, 1, 0.55,
  0.5): a multiply cannot make the Staff ring's violet yellow-white, so the fallback core is a pale straw (hue 40).
- **Sheet** - `Art/Effects/FoundryStrikes/VFX_CinderSaw.png`, 824x220, imported as `VFX_StaffBlast.png` (bilinear, no
  mipmaps, not readable, ASTC 4x4 on Android): 177 KiB on the phone. Its strips ride `FoundryStrikeArtSet.asset` after
  the staff strips; `build_skill_vfx.write_fields` now replaces each script's own fields, so a rebuild of the Staff's
  sheet keeps the Saw's (re-run here: the Staff's files came back byte for byte).
- **Orbit** - unchanged (0.85 of the circle, lift 0.18): the half-unit blade's teeth reach 1.95 of the base circle's 2.0.
- **Icons** (2026-11-25, `build_upgrade_icons.py`) - the weapon's card and socket icons and its three lines (each shows
  the blade) take the blade's palette: a dark forged-iron plate (`SAW_IRON`, #3B404C at its middle) with its slots cut
  through, a polished steel hub, teeth hot from straw to white (`SAW_HEAT`, every vivid texel of the weapon's card at hue
  39-58) and a straw halo, where 52 % of the card's vivid texels were under hue 30 (the EMBER ramp, #D43E18); the damage
  line's mark stays the ember burst every damage line carries. The other 42 card icons and 13 socket icons keep their ids
  and texels byte for byte (`keep_unchanged`), the sheet's size, meta and rects as they were; EditMode
  `UpgradeIconSetTests.TheCinderSawsIconsAreItsBladesIronAndStrawHeatNeverTheTelegraphsRedOrange`; review
  `ArtDirection/2026-11-25/saw-icon-01/` (`review_saw_icons.py`).
- **Review** - `ArtDirection/2026-11-25/saw-art-01/` (untracked, `Tools/ArtReview/review_cinder_saw.py`): each of the
  lead's frames beside the same frame with the painted blade where the pixel one stood, at the capture's scale
  (`beside-*.png`, `review-sheet.png`), the ring at the aura's edge (`ring-*.png`), the frames at 4x and at the phone's
  120 pixels a unit on the stone and the lava (`frames.png`), and the orbit at the view's timing (`orbit.gif`).
- **Checks** - EditMode `PaintedCinderSawTests` (the set and the scene, the import against the Staff's sheet, the budget,
  the blade's size, hub, holes, plate and teeth, every texel out of red-orange and orchid, the ring's unit ellipse);
  PlayMode `WeaponRosterFlowTests` (the painted blade turning as it circles, the ring at the circle's edge, and the
  fallback for a strike set without the Saw's strips or with a broken one). Not run here (no Unity in a worktree).

## 14. The confirmation read (2026-11-25): `p3-saw8` passes

The owner's answer of 2026-11-24 ("verify p3-saw8") sent section 13.6's candidate to one confirmation read on the fresh
block **14801-18000** (docs/56 section 10): `ROSTER_CONFIRM=14801-18000`, `shipped`, `p3-saw8` (the crowd-weapon
guarantee, the Magma Mortar as built - 34 every 1.8 s, blast 2.5 - and the Cinder Saw striking 8 every 0.2 s within 2.0)
and the A/A `aa-f1`; four cohorts, both heroes, typical hands, the code of main 8921a7b1 (a frozen build). 76,800
four-floor runs in 148 minutes.

| Cohort | `p3-saw8` vs today (points, 90 % CI) | The A/A `aa-f1` | docs/56's bar |
|---|---|---|---|
| careful | **-0.64** (-1.20 to -0.08) | -0.08 | passes (at least -1.0, the bound at least -1.5) |
| first-card | +1.77 (+0.83 to +2.69) | -0.70 | passes: an easing |
| clumsy | **+14.36** (+12.78 to +15.94) | -0.20 | passes: an easing, reported (rule 3) |
| standing | +7.58 (+6.61 to +8.58) | +0.06 | no bar for a weapon change; reported |

**Ilya's guard** (section 13's, defined before the 1-2000 read) **holds**, narrowly against the Mortar as on the
exploration seeds: in the runs that hold each shared weapon her Staff deals more than it - 41.3 % against the Mortar's
39.7 %, 46.3 % against the Saw's 30.2 %, 48.8 % against the Bow's 25.9 %, 59.5 % against the Daggers' 5.6 % - and it is
her top weapon in 69.7 % of her runs (today 99.9 %). Her Staff's overall share falls from 69.7 % to 49.0 %.

**The Vanguard alone** (the split the owner was asked to see): careful 96.6 % -> 92.5 % (-4.03), first-card 78.5 % ->
75.6 % (-2.91), standing +2.59, clumsy +11.56. Ilya: careful +2.75, first-card +6.44, standing +12.56, clumsy +17.16.
The pooled cohorts pass because Ilya gains more than the Vanguard loses. Under the roster the Vanguard holds the Mortar
in 62.9 % of runs and the Saw in 63.7 %; its Sword deals 26.3 % of its damage (today 29.8 %, when the Staff did 64.3 %).

**What this decides:** `p3-saw8` is the roster's confirmed shape. What stands between it and players is no longer the
balance rule but the owner's word, because it changes how both heroes play:
1. **The owner's OK on the split** - the Vanguard about 3-4 points harder for careful and first-card players, Ilya and
   the clumsy cohort clearly easier.
2. Built and ready for the switch: the Saw's painted blade and icons (13.10), Ilya's "Clear The Foundry" hint under the
   lever (docs/57 14.9's branch), the forge's skills band in the rack's place.
3. Still open: docs/60's review of the new names (Magma Havanı, Ocak Yayı, Kor Testeresi), and the switch itself - the
   lever turned on by default in the scene and the simulation (`FoundryLevers`, `DevelopmentStart.WeaponRoster`), the
   default batch re-read with it on, and the Unity suites.

The data: `E:/confirm-li17/roster` (the CSV and `weapon-roster.md`), the bootstrap in
`E:/confirm-li17/rule-roster/paired-bootstrap.txt` (outside the repository). docs/56's ledger records the block.

## 15. The switch (prepared 2026-11-25, waiting for the owner)

Section 14 confirmed `p3-saw8`, and the owner asked for this design; the lead holds the players' switch until the owner
says yes. This section is the switch built on its own branch, so the yes is one merge. On the branch every player plays
the roster with the crowd-weapon guarantee, the simulation's default is exactly what `p3-saw8` played, and
`development/weapon-roster.txt` "off" gives back today's catalogue for comparisons. No new block was spent: the
reproduction (15.3) re-reads 14801-18000, already spent, to show the shipped levers are the confirmed read.

### 15.1 What flips

**The scene.** `DevelopmentStart.WeaponRoster()` is on for every foundry run: a release build always; the Editor and a
development build unless `development/weapon-roster.txt`'s first line is `off` (`DevelopmentStart.WeaponRosterOff`). The
file keeps its name and its word: before the switch "off" or no file meant off and any other text on; after it only "off"
is off, so a development profile still holding the "on" the lever once needed keeps playing the roster. The legacy hall
and the wide preview hand out no weapon card and never play it, as before. Everything that reads it follows:

| Reader | Under the roster (the default) | Under "off" |
|---|---|---|
| `CombatSetup.RunCatalogue` (the run's weapon cards) | the hero's own weapon, then the Daggers, the Magma Mortar, the Forge Bow and the Cinder Saw; another hero's own never | the Sword, the Staff and the Daggers for every hero |
| The crowd-weapon guarantee (`UpgradeService`, section 13.1) | on | off |
| `CombatSetup.UnlockHint` - the forge's hero chooser (`HeroChoiceView`), the map choice (`MapChoiceView`), the arena (`ArenaScreen`) | Ilya: "Clear The Foundry" / "Dökümhane katını temizle" | "Clear The Foundry with the Staff" / "Dökümhane katını Asa ile temizle" |
| `CombatSetup.UnlockHeroesForTheFoundry` (`HeroUnlock.UnlocksOnFoundryClear`) | any clear of The Foundry unlocks Ilya: the catalogue holds no Staff | the Staff carried |

Read nothing of the lever, and unchanged: the forge's weapon header and card ("Weapon: the hero's own", "Signature
weapon", `CombatSetup.NextWeapon`), the Anvil's weapon slot, the result screen's hints (relics and skills alone), and the
arena's build (`ArenaProfileBuild` reads the profile's owned and equipped weapons through the arena's own rules,
`ArenaRules`, version 2: see 15.7).

**Ilya's unlock and the save.** `HeroDefinition._unlockWeapon` stays: it marks Ilya as unlocked by a clear of The
Foundry, `HeroText.UnlockHint` reads it to say "Clear The Foundry", and the off file and the hall still need it. Nothing
new is read or written: the profile's version is unchanged, a profile that unlocked Ilya before keeps her (the unlocked
list is untouched), and the retired rack's records (`OwnedWeaponIds`, `EquippedWeaponId`) stay as section 5 left them.

**The simulation.** `FoundryLevers.WeaponRoster` and `CrowdWeaponGuarantee` default to true, so the default batch, the
cohorts' levers and every research's `shipped` play the roster. `DescentSimulation.LegacyLevers` turns both off (the
scene's "off"); `RosterLevers` turns the roster back on and leaves the guarantee as it finds it (phase 1's roster).
`MortarAt`, `SawAt` and `SawCandidate` moved from the research into `DescentSimulation.WeaponRoster.cs`, so the research
and the tests build `p3-saw8` through one body.

**The research.** `WeaponRosterResearch`, as the Myrr change did with `shipped` / `warden-f3` (docs/64 section 16):

- `shipped` is the roster as it ships - `p3-saw8` run for run (15.3) - and `legacy` the open catalogue (`shipped` before
  the switch). Read an option against `legacy` for what sections 9-14 read against `shipped`.
- Every phase-1 and phase-2 option that does not name the guarantee turns it off (`NoGuarantee`): `roster`, `exclusive`,
  `open`, `roster-no-bow`, `roster-no-mortar`, `c-blast3`, `c-mortar15`, `pref-area`, `c-sweep`, `c-sweep-m15`, `p2-c2`.
  `p2-c1`, `p2-c1c2` and the `p3` options name it, as before. So every option reads the runs it read.
- `ROSTER_OPTIONS` defaults to `legacy,shipped`; a confirmation may read `legacy` beside `shipped` and its one candidate;
  the report gives each change against every base that was run.
- `<option>~warden-f3` puts the Forge Warden back at floor 3's gate (`FoundryLevers.GloamWarden`), as every read before
  Rootmother Myrr shipped played it, so a block read then can be read again run for run.
- `paired_bootstrap.py` reads `shipped` minus `legacy` (the roster's own row, flipped) and every roster option against
  `legacy` and against `shipped`. A CSV written before the switch has no `legacy`: its rows read exactly as before (the
  confirmation folder `E:/confirm-li17/rule-roster` gives section 14's table number for number).

**The Editor's parity.** `HordePacingMeasurement`'s levers line names the roster it played (`roster on|off`), and the
batch report reads a pacing file without that word - every file measured before the switch, with the open catalogue - as
another floor's in the gate and the parity table, until the Editor measurement is run again.

**Strings.** No English or Turkish changes; the notes of the roster's rows in `Strings.txt` say "Shared weapon of the
weapon roster". docs/60 section 13 lists the rows that now reach players for the owner's review.

### 15.2 The tests

Changed (they assumed today's catalogue as the default):

- `WeaponRosterFlowTests` (PlayMode): `WithoutTheFileEveryHeroDrawsFromTodaysCatalogue` inverted into
  `WithoutTheFileEveryHeroDrawsFromTheRosterAsTheSimulationsShippedLevers` (no file: the roster's catalogue, the
  simulation's `CatalogueFor` at its shipped levers, the guarantee as shipped); `WithTodaysCatalogueIlyasHintIsUnchanged`
  is `UnderTheOffFileIlyasHintIsHerOwn` and `WithTodaysCatalogueTheVanguardsSwordAloneUnlocksNothing` is
  `UnderTheOffFileTheVanguardsSwordAloneUnlocksNothing` (both behind "off" now); every roster test loads with no file;
  `TheRostersFirstOfferIsTheSimulations` draws the simulation's offer from the shipped levers and asserts the scene's
  guarantee is theirs.
- `HeroAndMapChoiceFlowTests.ALockedHeroSaysHowToUnlockItAndCannotBeChosen`: Ilya's card reads "Locked: Clear The
  Foundry", the scene's `UnlockHint`.
- `TurkishTierScreensTests.TheMapChoiceWithItsTierRowSpeaksTurkishAndFits`: her hint is "Dökümhane katını temizle".
- `WeaponRosterTests.TheSimulationsRosterCatalogueIsTheRulesForEachHero`: the default catalogue is the roster's, the legacy
  levers' today's; `UnderTheRosterNoHeroMeetsAnothersOwnWeaponAndThreeSlotsCloseTheNewWeapons` plays the shipped levers.
- `FoundryCohortTests.TheClumsyCohortIsBurntByTheSpillsAndNeverTakesAThirdWeapon`, renamed
  `...NeverChoosesAThirdWeapon`: with the open catalogue a two-weapon pilot never held three because after its second
  weapon one new weapon was left to show; under the roster three or four are, so an offer can show nothing but new weapons
  (seed 11's clumsy Vanguard ended with the Sword, the Mortar and the Saw). The test now reads the pick log: a third weapon
  only ever from an offer of new weapons alone, never over another card.
- `FoundryCohortTests.TheAutoFarmerWalksTheFloorAndDoesNothingElse`: the Warden's slams are read over the six spill seeds;
  the Vanguard's auto-farmer no longer reaches seed 11's gate.

Added:

- `WeaponRosterTests.TheShippedLeversPlayTheConfirmedP3Saw8RunForRun`: seeds 14801 and 16613 of the confirmation block,
  both heroes, the careful and clumsy cohorts with typical hands, the whole climb through `GloamChain`: the shipped levers
  and `p3-saw8` as the research builds it take the same cards and end every floor alike (outcome, seconds, health, kills,
  each weapon's damage).
- `WeaponRosterTests.TheShippedLeversPlayTheRosterWithItsGuaranteeAndLegacyIsTheOpenCatalogue`.
- `FoundrySimulationSceneValueTests.TheWeaponRosterIsOnInTheSceneAndTheSimulationAlike` (EditMode, Unity only): no file,
  "off", other text and the hall, against `FoundryLevers` and `LegacyLevers`.
- `WeaponRosterFlowTests.TheOffFileRestoresTodaysCatalogue` (the catalogue, no guarantee, "on" and a padded "off", the
  hall) and `AProfileThatUnlockedIlyaBeforeTheSwitchKeepsHer` (unlocked, the rack's record kept, a clear changes nothing).

`dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: Başarılı (1160). `dotnet build
Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library`: 0 errors.

### 15.3 The reproduction of `p3-saw8`

The confirmation was read on main 8921a7b1, before Rootmother Myrr took floor 3's gate (docs/64 section 16), so the
block is re-read with the Forge Warden put back there (`~warden-f3`), on this branch, against section 14's own CSV
(`E:/confirm-li17/roster/weapon-roster.csv`), every column of a run - each floor's outcome, the climb's seconds, the
weapons held, and each weapon's first floor, offers, damage and kills:

| Read on this branch | Seeds | Against the confirmation's | Runs identical |
|---|---|---|---|
| `shipped~warden-f3` (the default levers) | 14801-18000, the four cohorts, both heroes | `p3-saw8` | **25,600 of 25,600** (20,496 completed in both) |
| `legacy~warden-f3` (the open catalogue) | 14801-15000 | `shipped` | 1,600 of 1,600 |

So the switch ships, run for run, what section 14 confirmed, and `legacy` is the `shipped` it was read against. With
Myrr at floor 3, as the branch plays, `shipped` and `p3-saw8` are still one game: 1,600 of 1,600 runs alike on
14801-15000; against the confirmation's rows they agree on every floor-1 and floor-2 outcome and part from floor 3 on
(1,328 completed now, 1,330 then), which is Myrr's change, not the roster's. On the exploration seeds 1-30 (careful and
clumsy, both heroes, 120 runs an option) every older option reads what it read before the switch, run for run: `roster`,
`exclusive`, `p2-c2`, `p2-c1c2` and `p3-saw8` against themselves on main 06e7edfe, and `legacy` against that main's
`shipped`. `WeaponRosterTests.TheShippedLeversPlayTheConfirmedP3Saw8RunForRun` holds the shipped levers to `p3-saw8` on
two of the block's seeds in CombatChecks. Commands (`FOUNDRY_PARALLEL=6`, 37 minutes for the block):

```text
ROSTER_CONFIRM=14801-18000 FOUNDRY_FIRST_SEED=14801 FOUNDRY_SEEDS=3200 ROSTER_OPTIONS=shipped~warden-f3 \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_OUT=<folder> \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
```

### 15.4 The default batch, before and after

`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=6`, filter
`FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`, `FOUNDRY_EDITOR` an empty folder; "before" main
06e7edfe, "after" this branch, each built in its own folder of its own sources and floor assets. Unlike Myrr's change
the roster plays from floor 1, so **every file differs at both `FOUNDRY_FLOORS=2` and `FOUNDRY_FLOORS=4`**; the two batches
agree on floors 1 and 2.

Cleared, of 200 a hero (Vanguard + Ilya), before and after:

| Cohort | Floor 1 | Floors 1-2 | All three floors and the finale walked out of |
|---|---|---|---|
| careful | 195 + 198 = 393 -> 193 + 197 = 390 (-3) | 191 + 195 = 386 -> 184 + 197 = 381 (-5) | 190 + 193 = 383 -> 183 + 197 = 380 (-3: Vanguard -7, Ilya +4) |
| standing | 187 + 183 = 370 -> 181 + 195 = 376 (+6) | 172 + 164 = 336 -> 173 + 188 = 361 (+25) | 165 + 157 = 322 -> 173 + 188 = 361 (+39: +8, +31) |
| first-card | 182 + 198 = 380 -> 173 + 199 = 372 (-8) | 179 + 192 = 371 -> 162 + 197 = 359 (-12) | 174 + 184 = 358 -> 153 + 195 = 348 (-10: -21, +11) |
| clumsy | 78 + 131 = 209 -> 106 + 161 = 267 (+58) | 65 + 106 = 171 -> 80 + 135 = 215 (+44) | 61 + 101 = 162 -> 78 + 129 = 207 (+45: +17, +28) |
| auto-farmer | 10 + 29 = 39 -> 8 + 31 = 39 (0) | 6 + 12 = 18 -> 7 + 22 = 29 (+11) | 5 + 7 = 12 -> 5 + 13 = 18 (+6: 0, +6) |

In points of the 400 runs a cohort, the whole climb: careful -0.75, standing +9.75, first-card -2.50, clumsy +11.25 -
beside section 14's confirmed -0.64, +7.58, +1.77 and +14.36 on 3,200 seeds. Seeds 1-200 are a small sample (a cohort's
change on them moves by about 2.5 points either way, 13.3): the first-card Vanguard's -21 (-10.5 points; the confirmed
read -2.91) is the largest gap from the confirmed read and sits on these seeds, whose first-card Vanguard cleared 87 %
before the switch against 78.5 % on the block.

Floor 1, the careful pilot (P50): the floor 276 -> 264 s (Vanguard), 271 -> 264 s (Ilya); the Warden's fight 51 -> 40 s
and 46 -> 39 s, with the Mortar or the Saw beside every hero's own weapon by the gate. The whole Descent's P50, careful
14.5 -> 13.8 min (Vanguard) and 14.3 -> 13.9 (Ilya), every cohort still inside docs/40's 13-16 minutes. Evolutions a run
(the batch's mean) 1.06 -> 0.48: the shared weapons have none yet (section 12, answer 6).

**The V0.1 gate (`foundry-gate.md`, the Vanguard's floor 1, the careful pilot's frame-perfect batch) goes from met 9 to
met 6.** Three rows no longer pass, all from the roster's own shape:

| Row | Before | After | Why |
|---|---|---|---|
| Three weapons with distinct roles | met: Sword the Warden's (29 a second), Staff the horde's (32), Daggers the elites' (39) | not met: Sword horde 11, elites 6, Warden 24; Staff 24, 12, 23; Daggers 4, 35, 0 - the Sword and the Staff level on the Warden | It starts the Vanguard with the Sword, the Staff and the Daggers and counts the starting weapon's own damage; under the roster a Sword or Daggers start takes the Mortar or the Saw first (the guarantee) and a Staff start never sees the Sword. The row measures today's three-weapon catalogue; the roster's roles are a new reading (15.7) |
| One synergy | met: 84.0 % / 83.5 % of clears evolve | not met: 45.5 % / 49.5 % | The Mortar, the Bow and the Saw have no evolution yet (section 12, answer 6), and they take the slots the Staff and the Daggers held |
| Warden fight | met: P50 55 s (Vanguard) / 49 s (Ilya) | not met: P50 42 s / 41 s, under docs/41's 45-65 s | The Mortar or the Saw beside the Sword by the gate (the guarantee): the Warden falls about 10 s sooner |

The rest stand: the floor time (267 s / 266 s P50), the uptimes, the first combat, no Warden felled within 5 s, the
extract.

### 15.5 What the owner should feel in play

- **The Vanguard is about 3-4 points harder for careful players** (section 14: careful 96.6 % -> 92.5 % of full climbs,
  first-card 78.5 % -> 75.6 %). It never meets the Staff: its first new weapon is always the Magma Mortar or the Cinder Saw
  (the guarantee), and the Saw's blade circling it is the Vanguard's crowd answer, standing in the crowd. Its Sword stays
  about a quarter of its damage.
- **Ilya and clumsy players are clearly easier** (section 14: Ilya careful +2.75, first-card +6.44, standing +12.56,
  clumsy +17.16 points; the clumsy cohort +14.36, standing +7.58). She never sees the Sword; the Mortar, the Bow and the
  Saw ride beside her Staff, which still leads her damage in about 70 % of her runs (49 % of it overall, from 70 %).
- **The fights are shorter**: floor 1's Warden fight 4-11 s quicker by cohort (careful 51 -> 40 s for the Vanguard),
  the whole Descent 0.2-0.7 minutes shorter, still inside 13-16 minutes.
- **Fewer evolutions** until the new weapons get theirs (section 12, answer 6): about one clear in two evolves a weapon by
  floor 1's end, where five in six did.
- **A new player unlocks Ilya on their first clear of The Foundry**, whatever they carry; her card says "Clear The Foundry".
- **Three new names on the cards**: Magma Havanı, Ocak Yayı, Kor Testeresi (working names, docs/60 section 13).

### 15.6 What Unity must run

Not run here (no Unity in a worktree). Changed or added, then the regressions round them:

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "WeaponRosterTests;FoundryCohortTests;FoundrySimulationSceneValueTests;WeaponContentTests;WeaponForgeTests;FullSlotRuleTests;OfferCategoryTests;OfferEngineTests;CategoryBookTests;WeaponLoadoutTests;WeaponBehaviorTests;WeaponEvolutionTests;UpgradeIconSetTests;EffectArtTests;PaintedCinderSawTests;GameFeelTests;LocalisationTableTests;LocalisationAssetTests;ProfileStoreTests;HeroSkillUnlockTests;ArenaBuildTests;FoundrySimulationTests;FoundryMyrrTests;FoundryFloorThreeTests;FoundryFinaleTests;FoundryGateTests;FoundrySkillsTests;RiftbladeSimulationTests;DescentSeedTests;AutopilotCohortTests;DifficultyTierTests"
pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "WeaponRosterFlowTests;HeroAndMapChoiceFlowTests;TurkishTierScreensTests;TurkishScreensTests;MapChoiceFlowTests;MapChoiceArenaEntryTests;TierChoiceFlowTests;CinderArcanistTests;RelicForgeFlowTests;PaintedScreensFlowTests;SkillForgeFlowTests;AnvilFlowTests;ArenaScreenTests;RunResultTests;WeaponLoadoutFlowTests;LoadoutHudFlowTests;UpgradeIconFlowTests;UpgradeFlowTests;ChoiceCardsFlowTests;PaintedChoiceCardFlowTests;ChoicePanelAllocationTests;RunFeedbackFlowTests;HeroFeelTests;EnemyFeelTests;SlotCueTests;FoundryActorDepthTests;FoundryElevationTests;DepthProofArrangementTests;FoundryRegionTests;GearRunStartTests;HordeFlowTests;FoundryDescentFlowTests;FoundryRunEndFlowTests;StaffSplashTests;SimulationParityTests"
```

The whole PlayMode suite is the safer gate: every foundry scene test now plays the roster (a hall test does not), and a
test that takes new weapons from the offers now takes the Mortar, the Bow or the Saw. What only Unity shows: the Saw's
blade and ring on a player's first runs, Ilya's "Clear The Foundry" on the forge's chooser and the map choice, and the
map choice's text fitting it. `HordePacingMeasurement` should be run again so the parity table reads the roster's Editor
files (15.1).

### 15.7 What is left, and what is uncertain

- **The owner's word.** Nothing here ships until the owner says yes; the merge is the switch.
- **The V0.1 gate's three rows (15.4).** They measure today's three-weapon catalogue and its evolutions; under the roster
  they fail by construction, not by a balance fault the confirmation missed. The lead decides whether the roles row
  reads the roster's weapons (the Sword, the Mortar, the Bow, the Saw and the Daggers as the Vanguard holds them) and
  whether the synergy row waits for the new weapons' evolutions; the Warden fight's 42 s sits under docs/41's 45-65 s.
- **The arena.** `ArenaProfileBuild` lets a profile that bought the Staff or the Daggers from the retired rack fight with
  it as the Vanguard (`ArenaRules`, version 2: the Vanguard carries the Sword, the Staff and the Daggers; Ilya the Staff). The arena's rules are
  versioned and hashed (docs/55) and read no lever, so the switch leaves them; whether the arena follows the roster is
  its own decision.
- **Older research plays the roster now.** Every harness whose `shipped` is the default levers - `GloamEnemiesResearch`,
  `HeroSkillsDescentResearch`, `DifficultyTiersResearch`, `SkillsCampaignResearch`, `MyrrRoundResearch`,
  `RiftbladeResearch` (the simulated Riftblade draws the Daggers, the Mortar, the Bow and the Saw) and the rest - reads
  the roster from now on; their earlier reads were made with the open catalogue, which `LegacyLevers` gives back.
- **docs/60's review** of the three names (docs/60 section 13).

## 16. The roster's companions: the gate bosses' fights and the shared weapons' evolutions (2026-11-25)

Section 15.4 left three rows of the V0.1 gate (`foundry-gate.md`) unmet under the switch. This section takes two of them
- the Warden fight (P50 42 / 41 s, under docs/41's 45-65 s) and the synergy row (evolving clears 84 % -> 46 %) - measures
what the roster does to each gate boss's fight, proposes a share change where a fight falls under the band, and designs
and builds an evolution for each shared weapon behind a research lever that is off. The third row, the roles, is noted
(16.6). Built on the switch's branch (`roster-switch`, held for the owner); exploration seeds 1-2000 only (docs/56 rule 1);
**no fresh block was read**, and nothing a player meets changes.

**The short version.**

- **Every gate fight is shorter under the roster**, by 6-18 s for the careful pilot. The Forge Warden (floor 1) and the
  Glass Regent (floor 2) fall under 45 s for both heroes and both pilots; Rootmother Myrr (floor 3) falls from 59-67 s to
  46-50 s and stays inside for the careful pilot, under it for the other cohorts (16.2).
- **The smallest share change that brings the careful P50 back inside the band** for both heroes and both pilots is the
  Warden at **11.5** (from 8.5) and the Regent at **11** (from 7), Myrr unchanged: careful P50 48-51 s on floor 1 and 46.5-50
  s on floor 2. **It fails docs/56's bar on the exploration seeds**: careful -1.12 (CI -1.60 to -0.65), first-card -2.60,
  clumsy -5.60 points against the roster as shipped - the longer fights take back part of what the roster eased (16.3).
  The gate's own row alone (the Warden at **10**, the frame-perfect careful Vanguard's floor-1 P50 46.8 s) costs less but
  still fails it on the clumsy cohort (-1.40, CI -2.27 to -0.53). **Neither should go to a fresh block as it stands**;
  16.3 lists the lead's options and 16.5 the read either would need.
- **Evolutions for the Mortar, the Bow and the Saw** follow docs/42's pattern exactly - an existing behavioural stat on the
  weapon's runtime, its tome, the shipped evolutions' tiers - so they are data, and they are built in the simulation behind
  `FoundryLevers.RosterEvolutions` (off): Magma Eruption (the Mortar with Reach, kills burst), Shatter Arrow (the Bow with
  Precision, crits splinter), Spark Shower (the Saw with Tempo, kills burst). With the lever on the gate's synergy row is
  met again (the frame-perfect careful Vanguard's floor-1 clears evolve 84.4 %, legacy 84.5 %), but each evolution makes
  the world harder, so completion falls 1.9-3.7 points in the gated cohorts (fails docs/56's bar), and the Mortar's
  evolution breaks Ilya's guard (her Staff 38.1 % / the Mortar 42.5 % where both are held). Built and measured, not
  ready for players (16.4).

### 16.1 The levers

Each gate boss's health is a share of its authored 300, a lever of the simulation and an asset knob of the scene:

| Boss | Simulation lever | Shipped | The scene |
|---|---|---|---|
| The Forge Warden (floor 1) | `FoundryLevers.WardenHealthShare` | 8.5 (`WardenRule.GateHealthShare`) | `Floor_EmberHalls._foundryGateHealthShare` is 0, so `WardenRule.GateHealthShareOn` falls back on the constant |
| The Glass Regent (floor 2) | `FoundryLevers.RegentHealthShare` (`VaultsChain`) | 7 (`FloorTwoGateShare`) | `Floor_QuicksilverVaults._foundryGateHealthShare` |
| Rootmother Myrr (floor 3) | `FoundryLevers.MyrrHealthShare` (`GloamChain`) | 4.7 (`FloorThreeGateShare`) | `Floor_GloamGardens._foundryGateHealthShare` |

`WeaponRosterResearch` takes them as options (`shipped~f1=11.5`, `~f2=11`, `~f3=5`) and now reports each boss's own fight
(`FoundryResult.WardenSeconds`: from walking out of the gate to its fall, the reveal included) on floors 1-3, and floor 1's
evolutions as the gate's synergy row reads them, in `weapon-roster.md` and new CSV columns (`f1_gate_s`, `f2_gate_s`,
`f3_gate_s`, `f1_cleared`, `f1_evolved`, `f1_proc_kills`, `<weapon>_evolved_floor`). With `FOUNDRY_REALISM=frame-perfect`
and the careful cohort it plays the gate's own pilot: its floor 1 is `foundry-gate.md`'s batch run for run (seeds 1-200:
the Warden 42.4 / 40.7 s and the synergy 45.5 / 49.5 % - section 15.4's 42 / 41 s and 45.5 / 49.5 %).

### 16.2 The fights under the roster (seeds 1-2000)

P50 of the fights the boss fell in, seconds, and the share of them inside 45-65 s; the gate's frame-perfect careful pilot
and the four docs/56 cohorts with typical hands; both heroes; the whole climb (`legacy` the open catalogue, `shipped` the
roster as the switch ships it, the last two columns 16.3's readings):

| Boss | Pilot | Hero | `legacy` | `shipped` | `shipped~f1=11.5~f2=11` | `shipped~f1=10` |
|---|---|---|---|---|---|---|
| Forge Warden (floor 1) | frame-perfect careful | Vanguard | 55.5 (70 %) | 41.5 (33 %) | 51.1 (52 %) | 46.8 (44 %) |
| Forge Warden (floor 1) | frame-perfect careful | Ilya | 49.8 (72 %) | 41.2 (34 %) | 50.3 (55 %) | 45.8 (47 %) |
| Forge Warden (floor 1) | careful | Vanguard | 51.1 (71 %) | 39.7 (28 %) | 48.0 (52 %) | 44.1 (40 %) |
| Forge Warden (floor 1) | careful | Ilya | 45.8 (54 %) | 39.4 (26 %) | 47.7 (53 %) | 44.1 (42 %) |
| Forge Warden (floor 1) | first-card | Vanguard | 49.2 (70 %) | 39.2 (23 %) | 47.3 (54 %) | 43.7 (39 %) |
| Forge Warden (floor 1) | first-card | Ilya | 44.2 (43 %) | 39.1 (21 %) | 47.3 (58 %) | 44.1 (40 %) |
| Forge Warden (floor 1) | clumsy | Vanguard | 48.1 (63 %) | 41.4 (31 %) | 49.6 (62 %) | 45.3 (48 %) |
| Forge Warden (floor 1) | clumsy | Ilya | 48.8 (57 %) | 41.8 (33 %) | 49.8 (58 %) | 45.4 (46 %) |
| Forge Warden (floor 1) | standing | Vanguard | 41.6 (30 %) | 37.1 (8 %) | 44.1 (37 %) | 39.7 (19 %) |
| Forge Warden (floor 1) | standing | Ilya | 38.6 (12 %) | 36.4 (6 %) | 42.3 (30 %) | 39.0 (15 %) |
| Glass Regent (floor 2) | frame-perfect careful | Vanguard | 49.1 (64 %) | 35.5 (16 %) | 46.5 (48 %) | 35.6 (17 %) |
| Glass Regent (floor 2) | frame-perfect careful | Ilya | 46.0 (55 %) | 38.3 (24 %) | 49.7 (55 %) | 37.8 (23 %) |
| Glass Regent (floor 2) | careful | Vanguard | 49.4 (66 %) | 36.2 (16 %) | 47.0 (51 %) | 36.3 (17 %) |
| Glass Regent (floor 2) | careful | Ilya | 46.0 (55 %) | 38.3 (23 %) | 49.5 (56 %) | 38.1 (23 %) |
| Glass Regent (floor 2) | first-card | Vanguard | 48.0 (63 %) | 35.6 (11 %) | 45.7 (50 %) | 35.6 (13 %) |
| Glass Regent (floor 2) | first-card | Ilya | 45.3 (51 %) | 37.7 (21 %) | 49.0 (58 %) | 37.8 (20 %) |
| Glass Regent (floor 2) | clumsy | Vanguard | 47.0 (59 %) | 38.0 (18 %) | 48.9 (62 %) | 37.9 (16 %) |
| Glass Regent (floor 2) | clumsy | Ilya | 48.6 (55 %) | 39.5 (25 %) | 50.5 (61 %) | 39.5 (23 %) |
| Glass Regent (floor 2) | standing | Vanguard | 36.8 (8 %) | 32.6 (1 %) | 40.8 (24 %) | 32.5 (1 %) |
| Glass Regent (floor 2) | standing | Ilya | 35.5 (4 %) | 33.0 (2 %) | 41.4 (31 %) | 33.3 (2 %) |
| Rootmother Myrr (floor 3) | frame-perfect careful | Vanguard | 67.2 (43 %) | 49.3 (49 %) | 49.5 (49 %) | 49.3 (50 %) |
| Rootmother Myrr (floor 3) | frame-perfect careful | Ilya | 63.1 (56 %) | 50.3 (54 %) | 50.8 (55 %) | 50.4 (55 %) |
| Rootmother Myrr (floor 3) | careful | Vanguard | 62.8 (56 %) | 46.4 (48 %) | 46.6 (47 %) | 46.6 (48 %) |
| Rootmother Myrr (floor 3) | careful | Ilya | 59.3 (70 %) | 47.9 (55 %) | 48.2 (55 %) | 47.8 (53 %) |
| Rootmother Myrr (floor 3) | first-card | Vanguard | 59.1 (72 %) | 43.0 (38 %) | 41.8 (35 %) | 41.9 (38 %) |
| Rootmother Myrr (floor 3) | first-card | Ilya | 55.9 (80 %) | 45.0 (48 %) | 44.5 (46 %) | 45.0 (47 %) |
| Rootmother Myrr (floor 3) | clumsy | Vanguard | 61.5 (63 %) | 43.0 (40 %) | 44.2 (44 %) | 43.4 (42 %) |
| Rootmother Myrr (floor 3) | clumsy | Ilya | 62.4 (59 %) | 43.1 (40 %) | 44.1 (43 %) | 43.8 (41 %) |
| Rootmother Myrr (floor 3) | standing | Vanguard | 51.5 (75 %) | 43.4 (41 %) | 43.6 (41 %) | 43.3 (40 %) |
| Rootmother Myrr (floor 3) | standing | Ilya | 49.6 (74 %) | 43.4 (43 %) | 44.0 (44 %) | 43.7 (42 %) |

What it says:

- **Floor 1, the Forge Warden: 2-14 s shorter, 6-14 s for the careful pilot.** The careful pilot's P50 falls from 55.5 /
  49.8 s to 41.5 / 41.2 (frame-perfect) and from 51.1 / 45.8 to 39.7 / 39.4 (typical hands). With the guarantee every hero
  reaches the gate with the Mortar or the Saw beside its own weapon; the Vanguard no longer carries the Staff, but the
  Mortar's full blast and the Saw's circle stand where the Warden fights, and Ilya's third weapon is a shared one instead
  of the Sword.
- **Floor 2, the Glass Regent: under the band for every pilot**, 3-14 s shorter - 49.1 / 46.0 s to 35.5 / 38.3
  (frame-perfect careful). Its two Cinder Mites walk out with it, and the crowd weapons clear them and hit the Regent at
  once.
- **Floor 3, Rootmother Myrr: 6-19 s shorter, but from above the band.** Her share (4.7) was confirmed against the Forge
  Warden with the open catalogue, where the careful pilot's fight ran 59-67 s; under the roster it is 46-50 s, inside for the
  careful pilot (frame-perfect 49.3 / 50.3, typical 46.4 / 47.9), under it for first-card, clumsy and standing (43-45 s).
  No change proposed: the careful P50 is inside, if with two seconds of room for the Vanguard.
- The band was always the careful pilot's: under `legacy` the standing cohort's Warden ran 39-42 s and its Regent 36-37 s.

### 16.3 The proposal: the Warden at 11.5, the Regent at 11, Myrr unchanged

**Its design reason** (written after the 1-200 probes, before its 1-2000 read): each gate boss's share was measured on the
open catalogue's damage - the Warden's 8.5 (2026-11-03), the Regent's 7 (2026-11-12), Myrr's 4.7 (2026-11-25, against the
Warden) - to put the careful fight in docs/41 step 4's 45-65 s, and the share is the one lever that sets a fight's length
and nothing else of the floor (`WardenRule`: "measured, not chosen: change it only with a re-measurement"). The roster hands
every hero a crowd weapon before the gate, so more damage lands on the bosses; the candidate gives the Warden and the Regent
back the seconds the roster took and leaves Myrr, whose careful fight stays inside. How much: the probes show the fight
grows slower than the health - about 3 s a unit of share on floor 1 and 2.6 on floor 2, a third to a half of what
proportion would give, since a longer fight gives the hero more levels from the horde and more of the crowd weapons' splash
on the boss. The candidate is the smallest probed step that holds both heroes' careful P50 two seconds inside the band on
both floors for the binding pilot (typical hands, whose fights run a second or two shorter than the frame-perfect pilot's),
so a fresh block's sampling cannot drop it out; no smaller step reaches the band for both heroes with that margin.

**The probes** (seeds 1-200, typical hands; careful P50 s, Vanguard / Ilya; completion change against `shipped`, points,
from `paired_bootstrap.py` over the probe's seeds - wide CIs, 400 runs a cohort):

| Warden / Regent share | Floor 1 careful P50 | Floor 2 careful P50 | careful | first-card | clumsy | standing |
|---|---|---|---|---|---|---|
| 8.5 / 7 (`shipped`) | 40.3 / 39.2 | 36.5 / 38.2 | - | - | - | - |
| 9.5 / 9 | 43.7 / 42.0 | 41.5 / 44.1 | +0.75 | -0.25 | -1.00 | -2.25 |
| 10 / 9.5 | 44.1 / 44.1 | 43.1 / 45.1 | +0.50 | -1.00 | +0.00 | -2.75 |
| 10.5 / 10 | 45.2 / 44.7 | 43.8 / 45.8 | +0.25 | -1.50 | -3.00 | -6.00 |
| 11 / 10.5 | 47.1 / 45.8 | 45.1 / 48.8 | -0.50 | -3.75 | -6.75 | -7.50 |
| **11.5 / 11** | **48.4 / 47.2** | **47.1 / 49.4** | -0.25 | -1.50 | -4.75 | -8.50 |
| 12 / 11.5 | 49.6 / 48.5 | 47.7 / 50.6 | -0.50 | -3.75 | -7.50 | -7.75 |

**The read on 1-2000** (`shipped~f1=11.5~f2=11`, 16,000 runs typical, 4,000 frame-perfect): the careful P50s are inside on
both floors for both heroes and both pilots - floor 1 51.1 / 50.3 s (frame-perfect) and 48.0 / 47.7 (typical), floor 2
46.5 / 49.7 and 47.0 / 49.5; Myrr unchanged (49.5 / 50.8, 46.6 / 48.2). Completion, against the roster as shipped and
against the open catalogue (points, 90 % CI, `paired_bootstrap.py`, both heroes of a seed together):

| Cohort | `shipped` | `legacy` | Candidate | Against `shipped` | Against `legacy` | docs/56's bar (against `shipped`) |
|---|---|---|---|---|---|---|
| careful | 95.8 % | 96.0 % | 94.7 % | **-1.12** (-1.60 to -0.65) | -1.35 (-2.15 to -0.55) | **fails** (under -1.0, the bound under -1.5) |
| first-card | 85.2 % | 82.9 % | 82.6 % | **-2.60** (-3.27 to -1.93) | -0.30 (-1.55 to +0.97) | **fails** |
| clumsy | 52.3 % | 38.5 % | 46.7 % | **-5.60** (-6.53 to -4.67) | +8.22 (+6.22 to +10.20) | **fails** |
| standing | 89.3 % | 81.3 % | 81.8 % | -7.47 (-8.30 to -6.67) | +0.53 (-0.72 to +1.80) | no bar; reported |

By hero, completion `shipped` -> candidate: the Vanguard careful 92.7 -> 91.1 %, first-card 74.6 -> 70.7, clumsy 38.0 ->
33.5, standing 84.4 -> 77.7; Ilya careful 99.0 -> 98.2, first-card 95.7 -> 94.5, clumsy 66.5 -> 60.0, standing 94.2 ->
86.0. The extra deaths fall on the two floors whose boss changed: floor-1 deaths of 4,000 runs, `shipped` -> candidate,
careful 100 -> 140, first-card 344 -> 439, clumsy 1,400 -> 1,636, standing 215 -> 392; floor 2's 52 -> 65, 142 -> 183,
422 -> 445, 157 -> 288. The
roster's own easing (`shipped` against `legacy` on these seeds: careful -0.23, first-card +2.30, clumsy +13.82, standing
+8.00) was in part the shorter fights: the candidate gives two fifths of the clumsy easing and nearly all of the standing
one back.
Ilya's guard is untouched (her Staff 41.1 / the Mortar 39.5 where both are held, top in 70.6 % of her runs; `shipped` 40.8 /
40.2, 68.5 %).

**The verdict: the band for both heroes costs more than docs/56 allows**, on every gated cohort, so this candidate is not
ready for a fresh block (section 13.5's precedent: a candidate that fails the bar on the exploration seeds spends none).

**The gate's own row, narrower** (`shipped~f1=10`; its reason written after the 11.5 / 11 read, before its own): the V0.1
gate's Warden row reads the frame-perfect careful Vanguard on floor 1 alone (`FoundryGate.PerHero` takes the V0.1 hero's
status; Ilya's is noted). The smallest change that meets that row is the Warden's share alone - by the two frame-perfect
points on 1-2000 (8.5 -> 41.5 s, 11.5 -> 51.1 s, about 3.2 s a unit) 10 puts it near 46 s - leaving the Regent and Myrr as
reported rows (docs/56 rule 5: fight lengths are reported rows); on the 1-200 probes the steps to 10 cost nothing
measurable and the cost rose from 10.5 up. The read on 1-2000: the frame-perfect careful Warden fight 46.8 / 45.8 s - the
gate's row met for the Vanguard and inside for Ilya - but the typical careful pilot's 44.1 / 44.1 s, just under, and the
Regent's and Myrr's as `shipped`. Against `shipped`: careful -0.12 (-0.57 to +0.33), first-card -0.50 (-1.12 to +0.12),
**clumsy -1.40 (-2.27 to -0.53)**, standing -1.45 (-2.08 to -0.85); against `legacy` careful -0.35, first-card +1.80,
clumsy +12.43, standing +6.55. Careful and first-card pass the bar; **the clumsy cohort fails it by 0.4 points** - the
clumsy cohort's floor-1 deaths go from 1,400 to 1,540 of 4,000 runs, on the one floor whose boss changed.

**For the lead** (the band, and so the decision, is the gate's - docs/63 15.7):

1. **Keep the shares and read the band as the roster's**: under the roster the careful Warden fight is 39-42 s; the row
   would read the roster's shape, as 15.7 proposes for the roles and synergy rows. The cheapest for players: nothing moves.
2. **The gate's own row alone**: the Warden at 10 (above) - the smallest step that meets the V0.1 row's reading, and the
   nearest to the bar: careful and first-card pass, clumsy fails by 0.4 points on the exploration seeds. A whole-Descent
   change wants its candidate a little inside the bar there (docs/56 section 10), so not this one as read; a smaller step
   (9.5) would sit on the row's edge (about 45 s by the two frame-perfect points).
3. **The band for every boss and both heroes** (11.5 / 11): costs 1-6 points of completion, more than docs/56 allows. A
   cost-neutral way to it would lengthen the fight without lengthening the harm: the boss's health up and its blow
   (`WardenRule.HeroShare`, 0.2 of the hero's maximum, and the Regent's) down in the same proportion, so a fight is longer
   but costs what it costs now. That is a new lever of the slam (none exists: `WardenRule.HeroShare` is a constant the scene
   and the simulation read), and a design round of its own.

**In the scene**, whichever share is chosen: floor 1's by `Floor_EmberHalls._foundryGateHealthShare` (the floor's own
share, read by `WardenRule.GateHealthShareOn`; the constant `WardenRule.GateHealthShare` stays 8.5 as the measured open
catalogue's) with the simulation's floor-1 lever reading the same value, and floor 2's by
`Floor_QuicksilverVaults._foundryGateHealthShare` with `DescentSimulation.FloorTwoGateShare`
(`FoundrySimulationSceneValueTests` holds the two equal).

### 16.4 The shared weapons' evolutions

**How evolutions work today** (docs/42 section 2, `EvolutionRule`, `WeaponCard`, `WeaponDefinition._evolution` and
`_evolvesWithTome`, `WeaponEvolutionTests`): a weapon at level 5 of its 8 with its tome at level 2 offers its evolution as
one of its own cards (`EvolutionRule.WeaponUnlocked`); taken, it grants **an existing behavioural stat to that weapon's
runtime alone** and makes the world harder by 0.2 like every evolution (`EvolutionRule.DifficultyPerStack`: enemy health
and damage). Three behaviours exist, each one body in `WeaponRuntime` that the scene's `AttackController` and the
simulation's `FoundryRun.HeroAttacks` gather for any weapon by its stat, never by its id: the pulse round the wielder every
4th strike (`PulseDamage`, `PulseRule`, 2.2 x Area), the crit's splinter round the target (`CritSplash`, `CritSplashRule`,
2.0 x Area) and the burst round each enemy the strike fells (`KillBurst`, `KillBurstRule`, 1.6 x Area). The three that ship:

| Weapon | Tome | Evolution | Stat | Green / orange / red / gold |
|---|---|---|---|---|
| Sword | Force | Resonant Edge / Çınlayan Ağız | PulseDamage | 0.4 / 0.65 / 1.0 / 1.33 |
| Staff | Reach | Cinder Nova / Kül Novası | KillBurst | 0.4 / 0.6 / 1.0 / 1.33 |
| Daggers | Precision | Rift Echo / Yarık Yankısı | CritSplash | 0.4 / 0.6 / 1.0 / 1.33 |

So the pattern is data - an `UpgradeDefinition` (a stat, Flat, four tiers, one stack) and a tome id on the weapon's asset,
its two strings and an icon - and no weapon needs combat code to evolve as long as its evolution is one of the three
behaviours. **That is clean, so they are built** - in the simulation, behind a research lever that is off
(`FoundryLevers.RosterEvolutions`; `DescentSimulation.WithRosterEvolutions` hands the roster's pool copies of the Mortar,
the Bow and the Saw that carry them; the scene has none, and with the lever off every run is what it was).

**The design.** Each shared weapon takes the behaviour that changes its own kill pattern (docs/41 step 3's synergy: "a
tome that changes a weapon's kill pattern, not only its number") at the tiers of the shipped evolution that carries the
same stat, and a tome that fits it:

| Weapon | Tome | Evolution (EN / TR, working names for docs/60 section 14) | Stat | Tiers | What changes |
|---|---|---|---|---|---|
| Magma Mortar | **Reach** | **Magma Eruption / Magma Püskürmesi** | KillBurst | 0.4 / 0.6 / 1.0 / 1.33 (Cinder Nova's) | every enemy a shell fells erupts for that share of the Mortar's damage onto everything within 1.6 x Area of where it fell (34 x 0.4 = 13.6 at green): the target-centred blast becomes a chain into the next ring of the pack |
| Forge Bow | **Precision** | **Shatter Arrow / Kıymık Oku** | CritSplash | 0.4 / 0.6 / 1.0 / 1.33 (Rift Echo's) | a critical shot - every 4th, and Precision's chance on the rest - shatters for that share of the critical damage onto everything within 2.0 x Area of its target (50 x 0.4 = 20 at green): the one weapon that only ever strikes one enemy reaches the pack its target stands in |
| Cinder Saw | **Tempo** | **Spark Shower / Kıvılcım Yağmuru** | KillBurst | 0.4 / 0.6 / 1.0 / 1.33 | every enemy the Saw cuts down bursts into sparks for that share of its strike within 1.6 x Area of where it fell (8 x 0.4 = 3.2 at green): kills at the circle's edge reach past it |

Why these:

- **The Mortar, a kill burst.** docs/63 section 3.2 proposed a burning pool where a shell lands (Magma Pool); a pool is a
  new behaviour (a zone that ticks) in both engines, not this pattern - a later design if the burst is not enough. The burst
  is the Mortar's own idea among the behaviours that exist: its blast fells packs at once, and each fall carries the blast
  on. **With Reach, not section 3.2's Force**, after the first probe: with Force the Vanguard's likely three (the Sword, the
  Mortar, the Saw) evolved with two tomes of five (Force, Tempo) where the open catalogue's three evolved with three, and the
  frame-perfect careful Vanguard's floor-1 clears evolved 70.0 % (seeds 1-200) against the row's 80 %; with Reach - the
  blast's own tome, which also widens the circle its kills burst from - its three evolve with Force, Reach and Tempo, and
  84.0 %.
- **The Bow, a crit splinter.** Section 3.2 proposed a piercing volley (a crit pierces the line behind its target); a line
  is a new shape. The splinter is the Bow's crit rhythm (every 4th shot x2) turned outward, and Precision feeds both the
  rhythm's chance and the splinter's frequency - the Daggers' pairing, whose reach (1.8) is not the Bow's (5.0).
- **The Saw, a kill burst with Tempo.** The Saw already strikes round the hero, so the pulse round the hero (the Sword's
  Resonant Edge, 2.2 against the Saw's 2.0) would change its number and not its pattern; a burst where each cut enemy falls
  is the one behaviour that reaches past its circle. Tempo is the one tome no weapon evolved with (Vitality is the hero's),
  and a faster spin is the Saw's fantasy.
- **docs/42's constraints**: no projectile objects in V0.1 (docs/42 section 4, section 7.3 here) - all three are circles
  drawn on enemies already there; nothing flies, lingers or is followed. The full-slot rule is untouched (an evolution is a
  card of a weapon held), the cost is every evolution's (+0.2 a stack), no Damage line is Percent, no combat code changes.

**Measured** (seeds 1-2000, `shipped~evo` against `shipped`):

| Reading | `legacy` | `shipped` | `shipped~evo` |
|---|---|---|---|
| **The gate's synergy row**: the frame-perfect careful pilot's floor-1 clears that evolved a weapon, Vanguard / Ilya (the row: >= 80 % of the Vanguard's) | 84.5 / 83.9 % | 46.9 / 53.7 % | **84.4 / 74.0 %: met** |
| The same with typical hands, careful | 83.6 / 82.5 % | 44.3 / 52.7 % | 82.8 / 73.5 % |
| Evolutions a run over the climb, careful (typical) | 1.71 / 1.71 | 0.76 / 0.89 | 1.67 / 1.77 |
| Of the runs that held it, the share that evolved the Mortar / the Bow / the Saw (careful, Vanguard; Ilya) | - | 0 | 55 / 53 / 57 %; 60 / 58 / 60 % |

Completion against `shipped` (points, 90 % CI, `paired_bootstrap.py`, 16,000 runs an option):

| Cohort | `shipped` | `shipped~evo` | Change | docs/56's bar |
|---|---|---|---|---|
| careful | 95.8 % | 93.9 % | **-1.88** (-2.38 to -1.38) | fails |
| first-card | 85.2 % | 82.7 % | **-2.42** (-3.02 to -1.85) | fails |
| clumsy | 52.3 % | 48.6 % | **-3.70** (-4.62 to -2.80) | fails |
| standing | 89.3 % | 82.1 % | -7.15 (-7.97 to -6.35) | reported |

By hero, `shipped` -> `shipped~evo`: the Vanguard careful 92.7 -> 90.2 %, first-card 74.6 -> 72.3, clumsy 38.0 -> 36.2,
standing 84.4 -> 78.5; Ilya careful 99.0 -> 97.7, first-card 95.7 -> 93.2, clumsy 66.5 -> 61.0, standing 94.2 -> 85.8.

**Ilya's guard** (section 13.2) **fails, on the Mortar**: in the runs that hold both, her Staff deals 38.1 % against the
Mortar's 42.5 % (`shipped` 40.8 / 40.2), and it leads 62.3 % of her runs (`shipped` 68.5 %); against the Bow 46.6 / 27.8,
the Saw 44.0 / 31.5, the Daggers 56.8 / 5.2. Her Staff overall 46.5 % (`shipped` 49.0 %).

What the reads say:

- **The synergy row comes back, and so does its price.** With the lever on, a careful run evolves about as often as the
  open catalogue's did (1.7 evolutions a climb), and the gate's row is met again for the Vanguard. But every evolution makes
  the world harder by 0.2 (`EvolutionRule.DifficultyPerStack`), and the roster's lower evolution count (0.8 a climb) was part
  of its easing: with the evolutions back, the gated cohorts lose 1.9-3.7 points against the roster as shipped, which fails
  docs/56's bar; against `legacy` the reading is careful -2.10, first-card -0.12, clumsy +10.12, standing +0.85.
- **The Mortar's evolution tips Ilya's guard.** The guard held by 0.6 points under the roster (14: 41.3 / 39.7 on the
  confirmation block); Magma Eruption gives the Mortar more than Cinder Nova gives her Staff, even though both evolve with
  Reach. The probes on seeds 1-200 (typical hands, all four cohorts):

  | Probe (1-200) | Staff / Mortar where both held | Staff led | Synergy, frame-perfect Vanguard / Ilya | careful | first-card | clumsy |
  |---|---|---|---|---|---|---|
  | `shipped` | 40.9 / 40.3 | 68.5 % | 45.5 / 49.5 % | - | - | - |
  | Mortar with Force (`~evo=force/precision/tempo`, the first pairing) | 38.8 / 41.7 | 62.6 % | 70.0 / 78.5 % | -0.25 | -1.75 | -3.00 |
  | Mortar with Reach (`~evo`, the design) | 38.5 / 42.5 | 61.0 % | 84.0 / 71.5 % | -1.25 | -0.25 | -3.00 |
  | Reach, Magma Eruption's tiers halved (`~evo~mortarevo=0.5`) | 39.1 / 41.8 | 62.1 % | - | -1.25 | -0.25 | -3.50 |
  | No Mortar evolution (`~evo=none/precision/tempo`) | 40.5 / 39.7 | 66.4 % | 69.0 / 70.5 % | -1.00 | -1.00 | -2.75 |

  Without the Mortar's evolution the guard holds and the cost is about the same - the cost is the evolutions' harder world,
  not the Mortar - but the Vanguard's synergy falls back to 69 %: the Mortar is in two of three of its runs, and its
  evolution is what lifts the row over 80 %.
- **The Saw's evolution is small.** Spark Shower at Cinder Nova's shares bursts for 3.2-10.6 (the Saw strikes for 8), and
  the Saw's share of the Vanguard's damage where held barely moves (43.0 % -> 43.3 %); it evolves in 57 % of the runs that
  hold it and counts for the synergy row, but its kill pattern is a faint one. If the Saw's evolution should be seen, its
  burst wants a share sized to its strike (about three times the tiers, so a spark bursts as hard as a Nova at the same
  tier) - a reason to write before a read, not read here.

**The verdict: built and measured, not ready for players.** The pattern is clean and the synergy row is met, but no
reading of the three passes both docs/56's bar and Ilya's guard: the evolutions' own cost (the harder world) fails the bar
in every variant read, and the Mortar's evolution fails the guard. What the lead would choose between: (1) the synergy row
read as the roster's (15.7), no evolutions for the shared weapons yet; (2) the Bow's and the Saw's alone (the guard holds;
the row stays near 70 %); (3) all three with the guard relaxed for an evolved shared weapon. Whatever the choice, the cost
of the harder world is the evolutions' own design (docs/32, docs/42 decision 11), and a confirmation would read it.

**In the scene** (not built: the lead's word first): three `UpgradeDefinition` assets in `Data/Upgrades/Evolutions`
(`evolution_magma_mortar`, `evolution_forge_bow`, `evolution_cinder_saw`: the stat, Flat, the four tiers, one stack, the
descriptions of docs/60 section 14), each weapon asset's `_evolution` and `_evolvesWithTome` (`tome_reach`,
`tome_precision`, `tome_tempo`), the six strings, three icons (`build_upgrade_icons.py`, appended so every existing
sprite keeps its id), any art the procs need (checked against how the Staff's burst and the Daggers' splinter are
drawn today), and `WeaponContentTests` holding the assets to `MagmaMortarEvolution()`, `ForgeBowEvolution()` and
`CinderSawEvolution()`. Turning them on for players is a scene change behind no lever (the weapon asset carries its
evolution), so it would want its own confirmation read; the simulation's lever is what that read plays.

### 16.5 What a confirmation read would need

Nothing here was read on a fresh block, and docs/56 section 10's ledger is unchanged. The next fresh block starts at
**19201**. A gate share changes the climb from floor 1 (the Warden) and floor 2 (the Regent), so its divergence runs over
the whole Descent: **3,200 seeds** (docs/56 rule 1's floor-2 count, as the roster and the skills read), **19201-22400**,
spent once, whatever the verdict.

**No reading here is ready for it**: both gate-share readings fail docs/56's bar on the exploration seeds (11.5 / 11 in
every gated cohort, the Warden at 10 on the clumsy cohort by 0.4 points), and docs/56 asks a whole-Descent change to stand
a little inside the bar there before a block is spent. What a confirmation would need, once the lead picks a candidate
(`<candidate>` below: `shipped~f1=10` as read, or the next round's - say a cost-neutral slam, 16.3 option 3, with its
reason written before its 1-2000 read):

The read: `shipped` (the roster as the switch ships it), the A/A from floor 1 and the one candidate, the four cohorts, both
heroes, typical hands, once:

```text
ROSTER_CONFIRM=19201-22400 FOUNDRY_FIRST_SEED=19201 FOUNDRY_SEEDS=3200 ROSTER_OPTIONS=shipped,aa-f1,<candidate> \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<folder>/confirm \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <folder> 19201 22400
```

Pass: docs/56's bar for clumsy, careful and first-card against `shipped` (at least -1.0 point, the CI's lower bound at
least -1.5) with `aa-f1` inside its noise; reported: standing, the fights (`weapon-roster.md`'s gate table, typical
hands) and Ilya's guard. 76,800 four-floor runs, about 100 minutes on 8 threads. The gate's own row is then read where it
always is, by the default batch on seeds 1-200 (`foundry-gate.md`), and docs/56 section 10 records the block.

**The evolutions** are a separate change and would want their own block (22401-25600, the same size and the same command
with `shipped~evo` or its successor), once the lead has chosen between the guard and the synergy row (16.4); not with the
gate's candidate in one option, since docs/56 rule 4 reads a candidate once and a fail would not say which half failed.

### 16.6 The roles row: what it would take (noted, nothing built)

`FoundryGate.Roles` reads the batches `FoundryBatch.RunWeapons` makes: the Vanguard started with each weapon of
`WeaponCatalogue()` - the Sword, the Staff, the Daggers - on the gate's seeds, each weapon's own damage on the horde, the
elites and the Warden a second; a weapon's role is a job it leads by more than 10 %. Under the roster that reading fails
by construction, not by balance: a Sword or Daggers start takes the Mortar or the Saw first (the guarantee) and a Staff
start never sees the Sword, so the Sword and the Staff level on the Warden (24 and 23 a second) - the Staff start now has
a crowd weapon beside it, where it had the Sword. To make the row read the roster, any one of:

1. **Read the roster's starts.** `RunWeapons` over the Vanguard's roster catalogue (`RosterCatalogue(Sword)`: the Sword,
   the Daggers, the Mortar, the Bow, the Saw), each a start, and the row's target re-written for five weapons and three
   jobs: the Sword the Warden's (its 1.5, `WardenRule.SwordShare`), the Mortar or the Saw the horde's, the Daggers the
   elites' (their 2x, `EliteRule`). The Bow has no job of its own by design (a reach weapon), so "each leads a job" needs a
   fourth job (reach, or the elite rooms' whole waves) or the Bow outside the row.
2. **Read the shipped runs instead of starts**: each weapon's damage by job in the gate's own batch (every weapon the
   careful Vanguard held, as `FoundryWeaponWork` already splits it) - the roles of the roster as players will hold it,
   not of a start no player can make.
3. **Keep today's row as the open catalogue's** (`legacy`), reported beside the roster's gate, and let V0.1's "three
   weapons with distinct roles" mean the three a hero can hold now.

Each is a change to the gate's reading (`FoundryGate`, `foundry-gate.md`), which the lead owns; none changes a weapon.

### 16.7 The default batch, checks, and what Unity must run

**The default batch, every new lever off.** `FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical
FOUNDRY_FLOORS=2`, filter `FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`, `FOUNDRY_EDITOR` an empty
folder, on `roster-switch` (46a9bdb4) and on this branch (50b850ac and f939fe5f, the code as committed), each built in
its own folder of its own sources and floor assets: foundry-batch.csv, foundry-batch-floor2.csv,
foundry-cohorts-floor2.csv, foundry-cohorts.md and foundry-gate.md byte-identical; foundry-batch.md identical but for the header's clock and the floor-time table's wall-clock
seconds. Nothing a default path reads changed: `CatalogueFor` hands the roster's pool as before unless
`RosterEvolutions` is on, and the research's new columns and options are the research's.

**Checks.**

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: Başarılı (1162), with two new tests in
  `WeaponRosterTests`: `TheSharedWeaponsEvolutionsAreResearchOnlyAndEachTakesAnExistingBehaviourWithItsTome` (off on the
  shipped levers; on, each shared weapon's stat, tome, tiers and one stack, the signatures' own kept, the pool untouched)
  and `UnderTheLeverEachSharedWeaponEvolvesInTheFoundryAndItsProcsLand` (seeds 1, 2 and 29 of the gate's pilot: the
  Mortar, the Saw and the Bow evolve on floor 1, their procs land, the world grows harder; off, none evolves).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors.
- Parity: no shared math was added (the evolutions are data on the existing `WeaponRuntime` bodies); no `System.Random`,
  no `Math.Pow`.

**What Unity must run** (not run here: no Unity in a worktree). Only test code and the simulation changed; the scene is
untouched:

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "WeaponRosterTests;WeaponContentTests;WeaponEvolutionTests;FoundrySimulationTests;FoundrySimulationSceneValueTests"
```

**The data** (outside the repository, the development machine's scratch folder of this session; rerun with the commands
below): the seeds-1-2000 reads `legacy`, `shipped`, `shipped~f1=11.5~f2=11`, `shipped~f1=10` and `shipped~evo` with typical
hands and the gate's frame-perfect pilot, the 1-200 probes. To rerun one:

```text
FOUNDRY_SEEDS=2000 ROSTER_OPTIONS=legacy,shipped,shipped~f1=11.5~f2=11,shipped~f1=10,shipped~evo \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<out>/typical \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
FOUNDRY_SEEDS=2000 ROSTER_OPTIONS=legacy,shipped,shipped~f1=11.5~f2=11,shipped~f1=10,shipped~evo ROSTER_COHORTS=careful \
  FOUNDRY_REALISM=frame-perfect FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<out>/gate-pilot \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <out> 1 2000
```

## 17. The cost-neutral gate fight (2026-11-26)

The lead's decisions after section 16: the synergy row and the roles row are read as the roster's shape (15.7, 16.4
option 1, 16.6) - no evolutions for the shared weapons now, `FoundryLevers.RosterEvolutions` stays off and untouched -
and **the fight row is the one to fix, with a lever that does not change what the fight costs**: section 16.3's option 3,
the gate boss's health share up and its blow down in the same proportion. Built on section 16's branch
(`roster-companions`, on the held switch); exploration seeds 1-2000 only (docs/56 rule 1); no fresh block is read.

### 17.1 The reason (written and committed before any read)

**What section 16.3 found.** The share alone puts the fights back in docs/41's 45-65 s, and the fights' harm grows with
them: the Warden at 11.5 and the Regent at 11 cost careful -1.12, first-card -2.60 and clumsy -5.60 points against the
roster as shipped, and the extra deaths fell on the two floors whose boss changed (floor 1's clumsy deaths 1,400 -> 1,636
of 4,000). The fight grew slower than the health: the careful pilot's Warden 39.7 -> 48.0 s (x1.21) for x1.35 the health,
its Regent 36.2 -> 47.0 s (x1.30) for x1.57.

**The hypothesis.** What a gate fight costs the hero is the harm that lands in it. The boss's blow - the Forge Warden's
slam, `WardenRule.HeroShare` 0.2 of the hero's maximum, the Glass Regent's lane, `RegentRule.LaneShare` 0.1 - lands at
most once a beat (6 s, 4 s enraged), so the blows a fight lands grow with its length. Scaled by the old share over the
new one, each blow takes that much less, and since the fight grows slower than the health, the blows' harm over the fight
comes out a little under today's: the Warden at 11.5 x1.21 x (8.5 / 11.5) = 0.89, the Regent at 11 x1.30 x (7 / 11) =
0.83, the Warden at 10 x1.11 x (8.5 / 10) = 0.94 of what they take now. The rest of what the fight takes grows with it
(x1.11-1.30): the boss's own weapon between its beats (the Warden's hammer 6 every 1.8 s at reach 1.7, the Regent's rod
5, each held from the mark to the recovery), the horde that keeps coming and thickens round an enraged boss, the floor's
pit, the Regent's two escort Mites. So the lever is neutral in harm when the blow carries about two thirds of what the
hero loses in the fight (0.89 s + 1.21 (1 - s) = 1 gives s = 0.66; the Regent's 0.63), and the lighter blow should help
more than its share of the harm says, since a death at the gate is a blow landing on a hero already low: at 0.148 or 0.17
of its maximum the blow no longer finishes a hero at 15-20 %. Where the blow carries less - the careful pilot reads most
marks, so its harm in the fight is mostly the boss's weapon and the horde - the lever leaves a cost the share alone would
have had.

**What it changes, and what it does not.** The boss's health share and its blow, by floor; nothing else - not the beat,
the telegraph, the recovery, the mark's size, the boss's weapon, the horde, the escort, the rewards. Myrr stays as
shipped (her careful P50 is inside the band, 16.2). A player meets a longer gate fight whose blow is lighter: the mark
reads the same and costs less.

**The candidates** (`WeaponRosterResearch`; the blow scaled by the shipped share over the candidate's):

| Candidate | Option | The Forge Warden (floor 1) | The Glass Regent (floor 2) | Why |
|---|---|---|---|---|
| C1, the band for both bosses | `shipped~f1=11.5:blow~f2=11:blow` | share 11.5, blow x 8.5 / 11.5 (0.739: 0.148 of the maximum) | share 11, blow x 7 / 11 (0.636: 0.064) | 16.3's shares, the smallest probed step that holds both heroes' careful P50 two seconds inside the band on both floors |
| C2, the gate's own row | `shipped~f1=10:blow` | share 10, blow x 8.5 / 10 (0.85: 0.17) | as shipped | 16.3 option 2's share, the smallest that meets the V0.1 gate's Warden row; it failed only the clumsy cohort (-1.40), whose fights land the most blows |

**What would falsify it.** A candidate that still fails docs/56's bar on the exploration seeds against `shipped`
(clumsy, careful, first-card: at least -1.0 point, the CI's lower bound at least -1.5). The read also records, for every
gate fight, what the hero lost in it by source - the blow, the boss's weapon, the horde, the pit, the escort - and who
dealt a death at the gate, so a residual cost says where it comes from. If it comes from the boss's own weapon, a third
variant scales that weapon's damage by the same ratio (the boss's harm per second scaled as a whole); if from the horde
or the pit, nothing of the boss can buy it back and the verdict says so. That variant's reason is written here, after the
probe that measures where the cost comes from and before its own read.

**The read.** Probes on seeds 1-200 (typical hands, the four cohorts, both heroes, the whole climb) for `shipped`, 16.3's
share-only `shipped~f1=11.5~f2=11` (the diagnosis: where its extra deaths came from) and C1 and C2; then the best one or
two on 1-2000 beside `shipped` and the A/A `aa-f1`, with `paired_bootstrap.py`; the frame-perfect careful pilot for the
gate's own row; and the V0.1 gate's default batch on seeds 1-200 with the best candidate as the levers. A candidate that
passes the bar inside it here is named for the lead's confirmation on 19201-22400 (16.5); none is read there in this round.

### 17.2 The lever, and the probe (seeds 1-200)

**Built.** A floor knob of the scene, `FloorDefinition._foundryGateBlowScale` (0 keeps the rule's own blow: every floor
ships 0, no asset changed), read by `WardenSlamService` as each blow lands through `WardenRule.GateBlowScaleOn`, and the
blow taken through **one non-inlined body, `WardenRule.BlowShare(share, scale)`**, for the Warden's slam
(`WardenRule.HeroShare`), the Regent's lane (`RegentRule.LaneShare`) and Myrr's roots (`MyrrRule.SnareShare`) - the same
body the simulation's slam takes them through. In the simulation, `FoundryLevers.WardenBlowScale` (1) is floor 1's, a
later floor plays its own (`FoundryFloor.GateBlowScale` through `LaterFloorLevers`, as the scene reads its asset), and
`RegentBlowScale` and `MyrrBlowScale` (0, the floor's) set floors 2 and 3 for the research, as `RegentHealthShare` and
`MyrrHealthShare` set their shares. At a scale of 1 `BlowShare` returns the share bit for bit, so every shipped value is
what it was: the default batch is byte-identical (17.5). `WeaponRosterResearch` takes `~f1=<share>:blow` (the blow by the
shipped share over the new one; `:blow=<scale>` names one) and now records each gate fight's harm - the hero's health at
the gate, the deaths there and their killers, and what the fight took by source - in `weapon-roster.md` ("The gate
fights' harm") and the CSV (`f<n>_gate_health`, `_died`, `_killer`, `_blow`, `_weapon`, `_horde`, `_pit`, `_escort`).

**The probe** (seeds 1-200, typical hands, both heroes, 400 runs a cohort; points against `shipped`, `paired_bootstrap.py`,
90 % CI - wide at this size). The share-only row reproduces 16.3's probe exactly:

| Option | careful | first-card | clumsy | standing |
|---|---|---|---|---|
| `shipped~f1=11.5~f2=11` (16.3, the share alone) | -0.25 (-1.75 to +1.25) | -1.50 (-3.50 to +0.50) | -4.75 (-7.75 to -1.75) | -8.50 (-11.50 to -5.75) |
| C1 `shipped~f1=11.5:blow~f2=11:blow` | +0.25 (-1.25 to +1.75) | +0.50 (-1.25 to +2.25) | **-3.00** (-6.00 to +0.00) | **-7.75** (-10.50 to -5.00) |
| C2 `shipped~f1=10:blow` | +1.00 (-0.25 to +2.25) | -0.50 (-2.50 to +1.25) | +1.25 (-1.75 to +4.25) | -1.00 (-2.75 to +0.75) |

The fights are as long as the share alone makes them (the blow does not change how fast the boss falls): C1's careful P50
48.5 / 47.2 s on floor 1 and 47.1 / 48.9 s on floor 2 (Vanguard / Ilya), C2's 44.1 / 44.1 s on floor 1.

**Where a fight's harm comes from** (the mean share of the hero's maximum lost in a gate fight, by source; deaths at the
gate of 400 runs, with their killers):

| Cohort | Floor | Option | Blow | Boss's weapon | Horde | Pit | Deaths at the gate (killers) |
|---|---|---|---|---|---|---|---|
| careful | 1 | `shipped` | 0.113 | 0.041 | 0.037 | 0.016 | 10 (slam 6, Warden 2, horde 2) |
| careful | 1 | C1 | 0.100 | 0.053 | 0.049 | 0.021 | 12 (horde 7, slam 3, pit 1) |
| clumsy | 1 | `shipped` | 0.081 | 0.057 | 0.030 | 0.160 | 68 (pit 35, Warden 16, slam 15) |
| clumsy | 1 | share alone | 0.096 | 0.076 | 0.035 | 0.179 | 98 (pit 39, Warden 27, slam 22) |
| clumsy | 1 | C1 | 0.073 | 0.078 | 0.036 | 0.183 | 88 (pit 37, Warden 28, slam 14) |
| clumsy | 2 | `shipped` | 0.060 | 0.048 | 0.016 | 0.116 | 25 (Regent 11, lane 6, pit 5) |
| clumsy | 2 | C1 | 0.045 | 0.067 | 0.020 | 0.146 | 21 (pit 11, Regent 5, lane 3) |
| standing | 1 | `shipped` | 0.108 | 0.181 | 0.032 | 0.025 | 22 (slam 9, Warden 7, horde 5) |
| standing | 1 | C1 | 0.100 | 0.237 | 0.040 | 0.028 | 29 (Warden 17, slam 6, horde 5) |
| standing | 2 | `shipped` | 0.011 | 0.230 | 0.014 | 0.023 | 9 (Regent 8, horde 1) |
| standing | 2 | C1 | 0.009 | 0.326 | 0.019 | 0.033 | 31 (Regent 28, horde 3) |

**What it says.** The scaled blow does what 17.1 said of its own part: C1's blows take a little less over the longer
fight than the shipped blows over the shorter one, and the slam's deaths fall (clumsy floor 1: 22 under the share alone,
14 under C1, 15 shipped). But 17.1's condition fails: **the blow carries about half of the careful pilot's harm in the
Warden's fight and a quarter to a third of the clumsy and standing pilots'**, and on floor 2 the Regent's lane takes
little (0.009-0.060) beside its rod. The rest grows with the fight: the boss's own weapon (the Warden's hammer for the
clumsy cohort 0.057 -> 0.078, the Regent's rod for the standing cohort 0.230 -> 0.326) and the floor's pit (clumsy
0.160 -> 0.183). So C1's residual cost - clumsy -3.00, standing -7.75 - is **the bosses' own weapons first** (the
clumsy cohort's floor-1 deaths to the Warden's hammer 16 -> 28, the standing cohort's floor-2 deaths to the Regent's rod
8 -> 28) **and the pit second**. C2, a smaller share step on floor 1 alone, reads inside the noise on every cohort.

### 17.3 The third variant's reason (written after the probe, before its own read)

**C3, the boss's harm a second scaled as a whole: `shipped~f1=11.5:blow:weapon~f2=11:blow:weapon`.** C1's shares (the band
for both bosses and both heroes), with the blow and **the boss's own weapon** - the Warden's hammer (6 every 1.8 s), the
Regent's Glass Rod (5) - each scaled by the shipped share over the new one (0.739, 0.636), before the climb's and the run's
hardening as every enemy's weapon is hardened (`FloorScaling.DamageBonus`); the escorts, the horde and the pit as they
are. The probe says the residual cost is the bosses' weapons first: a longer fight is more hammer and more rod, and the
standing hero - who stands at the boss's feet and is struck through its cast by design (docs/50 "The Regent's bite for the
standing hero") - takes most of it. With the boss's whole harm a second scaled, each boss takes from the hero over the
longer fight what it takes now (17.1's arithmetic for the blow, now for the weapon too: x1.21 x 0.739 = 0.89 on floor 1,
x1.30 x 0.636 = 0.83 on floor 2). What it cannot buy back is the floor's: the pit and the horde keep coming for the
seconds the fight adds (clumsy floor 1: about +0.02 of the maximum each), so a residual cost on the clumsy cohort is
expected, smaller than C1's. The design price: the hammer and the rod strike softer, so the Regent's bite for the
standing hero is the same over the fight but lighter a strike. C3 is read on C1's shares because C1 is the candidate for
the whole fight row (both bosses in the band); C2 already reads inside the noise.

If C3 is the candidate the lead confirms, the scene needs a second floor knob for the boss's own weapon (the gate boss's
weapon hardened by the floor's damage times its scale, in `EncounterController.SpawnWave` and the simulation's
`SpawnWave` through one body); 17.5 says whether it was built.

### 17.4 The readings (exploration seeds 1-2000)

The two best of the probes - C2 and C3 (C1 is C3 without the weapon, and failed the clumsy and standing cohorts on the
probe) - beside `shipped` and the A/A `aa-f1`: typical hands, the four cohorts, both heroes, the whole climb, 16,000 runs
an option; and the gate's frame-perfect careful pilot, 4,000 runs an option.

**The gate fights** (P50 s of the fights the boss fell in, Vanguard / Ilya; the share inside 45-65 s for typical hands):

| Boss | Pilot | `shipped` | C2 `shipped~f1=10:blow` | C3 `shipped~f1=11.5:blow:weapon~f2=11:blow:weapon` |
|---|---|---|---|---|
| Forge Warden (floor 1) | frame-perfect careful (the V0.1 row's) | 41.5 / 41.2 | **46.8 / 45.8** | **51.1 / 50.3** |
| Forge Warden (floor 1) | careful | 39.7 / 39.4 (28 / 26 %) | 44.1 / 44.1 (40 / 42 %) | **48.2 / 47.8** (52 / 54 %) |
| Glass Regent (floor 2) | frame-perfect careful | 35.5 / 38.3 | 35.6 / 37.8 | **46.5 / 49.7** |
| Glass Regent (floor 2) | careful | 36.2 / 38.3 (17 / 23 %) | 36.3 / 38.1 (17 / 23 %) | **47.1 / 49.4** (51 / 56 %) |
| Rootmother Myrr (floor 3) | frame-perfect careful | 49.3 / 50.3 | 49.3 / 50.4 | 49.5 / 50.8 |
| Rootmother Myrr (floor 3) | careful | 46.4 / 47.9 | 46.6 / 47.7 | 46.7 / 48.1 |

The blow and the weapon do not move a fight's length: C2's and C3's frame-perfect fights are the share alone's of 16.2-16.3
(46.8 / 45.8 and 51.1 / 50.3, 46.5 / 49.7). **C3 puts every gate fight inside docs/41's band for both heroes and both
pilots; C2 the Warden's for the gate's own pilot alone** (the typical careful pilot's 44.1 s, the Regent's 36 s, as 16.3
found for the share alone).

**Completion, against `shipped`** (points, 90 % CI, `paired_bootstrap.py`, both heroes of a seed together; docs/56's bar
for clumsy, careful and first-card: the point at least -1.0, the CI's lower bound at least -1.5):

| Cohort | `shipped` | `aa-f1` | C2 | C3 |
|---|---|---|---|---|
| careful | 95.8 % | +0.30 (-0.23 to +0.80) | +0.12 (-0.30 to +0.55): passes | **+0.45 (+0.05 to +0.85): passes, an easing** |
| first-card | 85.2 % | -0.38 (-1.20 to +0.45) | +0.00 (-0.62 to +0.60): passes | +0.40 (-0.23 to +1.02): passes |
| clumsy | 52.3 % | -0.15 (-1.45 to +1.12) | **-0.65 (-1.52 to +0.23): the bound 0.02 under** | **-0.93 (-1.85 to +0.00): the point inside by 0.07, the bound 0.35 under** |
| standing | 89.3 % | +0.78 (+0.05 to +1.50) | -0.80 (-1.40 to -0.23), reported | +0.90 (+0.28 to +1.52), reported: an easing |

The A/A's SD per 400 seeds for the clumsy cohort is 13.9 completions (docs/57's 13.0); its own CI reaches -1.45, and its
standing row lies wholly above 0 - the width a whole-Descent change is read at on 2,000 seeds. By hero (points): C2 the
Vanguard careful +0.45, first-card -0.30, clumsy -0.30, standing -1.10, Ilya -0.20, +0.30, -1.00, -0.50; C3 the Vanguard
+0.95, +0.15, -1.30, +0.95, Ilya -0.05, +0.65, -0.55, +0.85. Against 16.3's share-only reads on the same seeds, the
lever bought back 0.75 points of the clumsy cohort's cost at the Warden's 10 (-1.40 -> -0.65) and 4.7 points at 11.5 / 11
(-5.60 -> -0.93); careful, first-card and standing go from -1.12, -2.60 and -7.47 to +0.45, +0.40 and +0.90.

**Where the clumsy cohort's residual cost comes from** (deaths at the gate of 4,000 runs and their killers; what a fight
took, shares of the hero's maximum):

| Option | Floor 1: deaths at the gate | Pit | Slam | Warden's hammer | Horde (Grunt) | Lost in a floor-1 fight: blow / weapon / horde / pit | Floor 2: deaths at the gate (of the runs that met it) |
|---|---|---|---|---|---|---|---|
| `shipped` | 737 | 305 | 210 | 134 | 76 | 0.078 / 0.057 / 0.031 / 0.159 | 211 of 2,389 |
| C2 | 828 (+91) | 346 | 187 | **184** | 93 | 0.075 / 0.067 / 0.035 / 0.174 | 173 of 2,309 |
| C3 | 796 (+59) | 343 | 167 | 145 | 108 | 0.071 / 0.058 / 0.039 / 0.187 | 203 of 2,327 |

As 17.3 said: C3's scaled hammer and slam take less than today's (deaths to the Warden 344 -> 312), and the rest of its
cost is the floor's, the pit (+38) and the horde (+32) for the 8.5 s the fight adds; C2, whose hammer is unscaled, loses
50 more runs to it. **Ilya's guard holds** in both (her Staff / the Mortar where both are held: `shipped` 40.8 / 40.2 %,
C2 40.7 / 40.2, C3 41.1 / 39.6; the Staff leads 68.5, 68.7 and 69.7 % of her runs).

### 17.5 The second knob (built), the default batch and the gate

**The boss's own weapon, built in the scene too** (after the probe made C3 the candidate for the whole row; the probe was
read again with the scene's body, its CSV byte-identical): `FloorDefinition._foundryGateWeaponScale` (0 keeps the authored
weapon; every floor ships 0), read by `EncounterController.SpawnWave` for the gate boss alone (the escort, the horde and
every other wave as before), the weapon hardened by **one non-inlined body, `WardenRule.GateWeaponMultiplier(floorMultiplier,
scale)`**, which the simulation's `SpawnWave` takes too (`FoundryLevers.WardenWeaponScale`, a later floor's
`FoundryFloor.GateWeaponScale` through `LaterFloorLevers`, the research's `RegentWeaponScale` and `MyrrWeaponScale`). At a
scale of 1 it returns the floor's multiplier bit for bit. `WeaponRosterResearch` reads it as `:weapon` beside `:blow`.

**The default batch, every new knob at 0** (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical`,
`FOUNDRY_FLOORS=2` and `4`, filter `FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`, `FOUNDRY_EDITOR`
an empty folder), before (the merge of `roster-companions`, 129184eb) and after (f7bf7aed, and 40067508 with the blow
alone), each built of its own sources: every CSV, `foundry-gate.md`, `foundry-cohorts.md` and `foundry-finale.md`
**byte-identical** at both floor counts; `foundry-batch.md` identical but for the header's clock and the floor-time table's
wall-clock seconds.

**The V0.1 gate with a candidate as the levers** (the same batch, `FOUNDRY_FLOORS=2`, the candidate made the simulation's
default in a build of its own, never committed):

| Levers | Warden fight (the frame-perfect careful pilot's floor 1, P10 / P50 / P90) | The gate |
|---|---|---|
| `shipped` | Vanguard 35 / 42 / 57 s, Ilya 32 / 41 / 54 s: **not met** | met 6, not met 3 (roles, synergy, the fight) |
| C2 | Vanguard 37 / 47 / 64 s, Ilya 35 / 45 / 59 s: **met** | met 7, not met 2 (roles, synergy) |
| C3 | Vanguard 39 / 51 / 72 s, Ilya 38 / 50 / 65 s: **met** | met 7, not met 2 (roles, synergy) |

Every other row as shipped (floor time, uptimes, first combat, no Warden felled within 5 s, the extract); 200 of 200 clears
a hero, no death at the Warden. The roles and synergy rows are read as the roster's shape (the lead's decision).

### 17.6 The verdict, and what the lead would confirm

**The lever works as designed, and the fight row is met** - by both candidates for the gate's own pilot, by C3 for every
gate fight, both heroes and both pilots. **Neither candidate stands inside docs/56's bar on the exploration seeds**: both
pass careful and first-card and keep the clumsy cohort's point inside -1.0, but the clumsy cohort's lower bound falls
under -1.5 - C2's by 0.02 (-1.52), C3's by 0.35 (-1.85). docs/56 asks a whole-Descent change to stand a little inside the
bar here before a block is spent (section 10; 13.5's and 16.3's precedent), so **no block was spent, and neither is
recommended for one as read**. At the confirmation's 3,200 seeds the clumsy cohort's CI is about +-0.75 points, so a true
-0.65 would pass about three times in five and a true -0.93 about one time in three.

**The next candidate** (its reason written here, after these reads and before any read of its own; not read):
**C4, `shipped~f1=10:blow:weapon`** - C2's share with the Warden's hammer scaled by 8.5 / 10 as well as its slam. C2's
residual on the clumsy cohort is its unscaled hammer first (floor-1 deaths to it 134 -> 184, +50 of the +91) and the pit
second (+41); C3 shows that scaling the weapon takes the boss's part out (its hammer +11 for a fight 8.5 s longer, its
slam -43). With the hammer scaled, C4's residual should be the pit's and the horde's over the 4.4 s C2 adds - about half
of C3's +70 - which puts the clumsy cohort's point near -0.3, inside the bar with room. It meets the gate's own row as C2
does (the frame-perfect careful Warden near 46.8 / 45.8 s: the weapon does not move the fight's length) and leaves the
Regent under the band, as C2. Its read: the 1-200 probe, then 1-2000 beside `shipped` and `aa-f1`, as here.

**If the lead confirms one** (docs/56 rule 4: one candidate a block; 16.5's read, 19201-22400, 3,200 seeds, about 2.2
hours on 8 threads):

```text
ROSTER_CONFIRM=19201-22400 FOUNDRY_FIRST_SEED=19201 FOUNDRY_SEEDS=3200 ROSTER_OPTIONS=shipped,aa-f1,<candidate> \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<folder>/confirm \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <folder> 19201 22400
```

with `<candidate>` = `shipped~f1=10:blow:weapon` (C4, once it stands inside the bar on 1-2000),
`shipped~f1=11.5:blow:weapon~f2=11:blow:weapon` (C3, the whole fight row) or `shipped~f1=10:blow` (C2, the likelier pass
as read). Pass: docs/56's bar for clumsy, careful and first-card against `shipped`, `aa-f1` inside its noise; reported:
standing, the gate table, Ilya's guard; then the V0.1 gate's batch as 17.5 read it, and docs/56 section 10 records the
block.

**To ship a confirmed candidate** (not done here): the floor assets carry it - C3: `Floor_EmberHalls`
`_foundryGateHealthShare: 11.5`, `_foundryGateBlowScale` and `_foundryGateWeaponScale: 0.73913044` (8.5 / 11.5 as a
float, the research's own), `Floor_QuicksilverVaults` `_foundryGateHealthShare: 11` and both scales `0.6363636` (7 / 11);
C2 and C4: floor 1's share 10 and its scale(s) `0.85`. The simulation's defaults follow the assets
(`FoundryLevers.WardenHealthShare`, `WardenBlowScale`, `WardenWeaponScale`; `FloorTwoGateShare` and `FoundryFloorTwo`'s two
scales), and `FoundrySimulationSceneValueTests`' "floor 1 sets none" lines become the assets' values. The constants
(`WardenRule.GateHealthShare`, `HeroShare`, `RegentRule.LaneShare`, the weapons' authored damage) stay as measured.

**What a player would meet** (C3): the Forge Warden and the Glass Regent stand about 8 and 11 s longer; their marks read
the same and land lighter (the slam 0.148 of the hero's maximum for 0.2, the lane 0.064 for 0.1), and the hammer and the
rod strike softer (x0.74, x0.64), so a fight costs about what it cost; the standing hero, struck at the Regent's feet by
design, takes the same over the fight in lighter strikes. No string changes (docs/60 untouched).

### 17.7 Checks, and what Unity must run

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **Başarılı (1170)**. New:
  `WardenRuleTests.AFloorsOwnBlowScaleScalesEveryGateBossesBlowAndZeroKeepsTheRules` and
  `AFloorsOwnWeaponScaleHardensTheGateBossesWeaponAndZeroKeepsItsOwn`;
  `FoundrySimulationTests.EveryGateBossesBlowTakesItsFloorsScaleAndTheShippedFloorsTakeTheRules` (every blow the clumsy
  cohort with typical hands takes on floors 1-3 is the floor's share of its maximum; a scale of 1 is the shipped game run
  for run) and `TheGateBossesOwnWeaponTakesItsFloorsScale` (the standing cohort's first strike of each fight at half and
  three quarters).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors. No `.meta` GUID is duplicated; no asset changed.
- Parity: the scene and the simulation take the blow through `WardenRule.BlowShare` and harden the boss's weapon through
  `WardenRule.GateWeaponMultiplier`, both never inlined; the simulation's slam trace now carries its blow (`share`,
  `blow`, `max`) and the Warden's strike its damage.

**What Unity must run** (not run here: no Unity in a worktree). Changed: `WardenSlamService` (the blow through the
floor's scale), `EncounterController` (two validations, the gate boss's weapon), `FloorDefinition` (two fields),
`WardenRule`; tests in `WardenRuleTests`, `FoundrySimulationTests`, `FoundrySimulationSceneValueTests` (every floor's two
knobs against the simulation's) and `WardenFlowTests` (new: `AFloorsBlowScaleTakesTheSlamDownInProportion`, the proof
floor's scale set to 0.5 for the test and given back in its teardown):

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "WardenRuleTests;RegentRuleTests;MyrrRuleTests;FoundrySimulationTests;FoundrySimulationSceneValueTests;FoundryGateTests;FoundryMyrrTests;FoundryFloorThreeTests;FoundryFinaleTests;FloorTests;EncounterTests;ClimbFloorContentTests;WeaponRosterTests;FoundryCohortTests"
pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "WardenFlowTests;GlassRegentFlowTests;MyrrFlowTests;GateBossFlowTests;GateHoldFlowTests;GateArrivalTests;BossFeelTests;FloorFlowTests;FoundryDescentFlowTests;FoundryRunEndFlowTests;DescentFlowTests;SimulationParityTests"
```

The scene's weapon knob has no flow test of its own (the gate boss walks out as the proof floor loads, before a test can
set it); it is held by the shared body and the asset test.

**The data** (outside the repository, this session's scratch folder; rerun with the commands below): the 1-200 probes of
`shipped`, `shipped~f1=11.5~f2=11`, C1, C2 and C3; the 1-2000 reads of `shipped`, `aa-f1`, C2 and C3 (typical) and of
`shipped`, C2 and C3 (the frame-perfect careful pilot):

```text
FOUNDRY_FIRST_SEED=1 FOUNDRY_SEEDS=2000 ROSTER_OPTIONS=shipped,aa-f1,shipped~f1=10:blow,shipped~f1=11.5:blow:weapon~f2=11:blow:weapon \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<out>/typical \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
FOUNDRY_FIRST_SEED=1 FOUNDRY_SEEDS=2000 ROSTER_OPTIONS=shipped,shipped~f1=10:blow,shipped~f1=11.5:blow:weapon~f2=11:blow:weapon \
  ROSTER_COHORTS=careful FOUNDRY_REALISM=frame-perfect FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<out>/gate-pilot \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <out> 1 2000
```

### 17.8 C4 read and confirmed (2026-11-26, the lead)

**C4's own read on the exploration seeds 1-2000** (its reason is 17.6's, written before it; typical hands, four cohorts,
both heroes, against `shipped` with `aa-f1` from 17.4's read):

| Cohort | C4 `shipped~f1=10:blow:weapon` (90 % CI) |
|---|---|
| clumsy | -0.03 (-0.90 to +0.85) |
| careful | +0.30 (-0.12 to +0.72) |
| first-card | +0.07 (-0.55 to +0.70) |
| standing (reported) | +0.35 (-0.23 to +0.93) |

17.6's prediction held: with the Warden's hammer scaled as well as its slam, the clumsy cohort's point moved from C2's
-0.65 to -0.03, inside docs/56's bar with room. So the lead spent the next fresh block on it.

**The confirmation, 19201-22400** (3,200 seeds; `shipped`, `aa-f1` and C4; four cohorts, both heroes, typical hands, 1 h 35 m
on 8 threads; `python Tools/BalanceRule/paired_bootstrap.py <folder> 19201 22400`):

| Cohort | C4 vs `shipped` | `aa-f1` vs `shipped` |
|---|---|---|
| clumsy | -0.39 (-1.11 to +0.33) | +0.27 (-0.75 to +1.23) |
| careful | +0.23 (-0.09 to +0.56) | +0.16 (-0.28 to +0.59) |
| first-card | +0.81 (+0.38 to +1.25) | +0.25 (-0.36 to +0.88) |
| standing (reported) | -0.22 (-0.73 to +0.30) | -0.33 (-0.97 to +0.30) |

**Pass.** Clumsy, careful and first-card are each at least -1.0 with the lower bound at least -1.5; first-card's +0.81 is
an easing (its CI above zero), reported, not a cost. The A/A sits inside its noise in every cohort.

- **Ilya's guard holds**: her Staff 41.1 % / the Mortar 39.9 % where both are held (`shipped` 41.0 / 40.0); the Staff led
  70.1 % of her runs.
- **The fights** (typical hands, P10 / P50 / P90 s): the Forge Warden 35.3 / 44.4 / 59.3 for the careful Vanguard and
  34.4 / 44.2 / 57.0 for the careful Ilya (`shipped`'s 39.7 / 39.4 at P50); the Glass Regent unchanged (36.4 / 38.2, under
  the band, as 17.6 said); Myrr inside (46.7 / 47.7). The gate's own row reads the frame-perfect careful Vanguard, which
  17.4 put at 46.8 s for the Warden at share 10 (the scales do not move the fight's length): **met**.
- docs/56 section 10 records the block; the next fresh block starts at **22401**.

**What ships with the roster** (not done: the roster switch is held for the owner's word): `Floor_EmberHalls`
`_foundryGateHealthShare: 10`, `_foundryGateBlowScale: 0.85` and `_foundryGateWeaponScale: 0.85`, with the simulation's
floor-1 defaults following (`FoundryLevers.WardenHealthShare` 10, `WardenBlowScale` and `WardenWeaponScale` 0.85) and
`FoundrySimulationSceneValueTests` holding the two equal. With it, the V0.1 gate under the roster meets seven rows of nine
(17.5's batch: the fight row met; the roles and synergy rows read as the roster's shape, 15.7 and 16.4). The Glass Regent
stays under the band; a floor-2 candidate would be its own read and its own block.

The data: `E:/roster-c4` (the 1-2000 read) and `E:/roster-c4-confirm` (the confirmation), outside the repository.

## 18. The Glass Regent's fight, on top of C4 (2026-12-04)

Section 17 left the Glass Regent (floor 2) under docs/41's 45-65 s band. With C4 - the confirmed Warden of 17.8, floor 1's
Forge Warden at share 10 with its slam and its hammer x 8.5 / 10, which would ship with the roster - the careful pilot's
Regent fight runs 36.4 / 38.2 s (P50, Vanguard / Ilya, typical hands). C3 (17.3) put it in the band (47.1 / 49.4 s), but
its clumsy cohort read -0.93 (CI to -1.85) on 1-2000, its floor 1 at 11.5 as well. This section looks for **a floor-2
candidate that puts the careful Regent fight in the band for both heroes at no completion cost, on top of C4 and read
against it**; Rootmother Myrr (floor 3) as shipped. Built on `roster-c4` (the held roster and C4) with main's li20-24
merged; exploration seeds 1-2000 only (docs/56 rule 1); no fresh block is read.

### 18.1 The reason (written and committed before any read)

**The base is C4.** A floor-2 change would ship on the roster with C4, so each candidate is read against C4, not against
the roster as it ships today. `WeaponRosterResearch` takes `c4` as an option - `shipped~f1=10:blow:weapon` through the same
parse, run for run - and as a base beside `shipped` and `legacy` (the report's changes, the confirmation's one-candidate
guard), and a candidate is named on it: `c4~f2=11:blow:weapon`. `paired_bootstrap.py` reads every option named `c4~...`
against `c4` as well as against `shipped`; the rows are appended after every other comparison, so every row it printed
before reads as it did. A candidate and `c4` play the same runs until the Regent walks out of floor 2's gate, so the
paired change is the Regent's fight and what follows it.

**Where the Regent's fight takes its harm** (17's reads on 1-2000, typical hands, the runs whose hero met the Regent: the
mean share of the hero's maximum lost in the fight, by source; "lane" is the Regent's blow, the simulation's "Warden
slam" as a killer, and "rod" its own weapon. Main's merge changed only floor 3's pilots - Myrr's snare read over its own
ring - so floors 1 and 2 should play as 17 read them; 18.2 checks it):

| Cohort | Option | Lane | Rod | Horde | Pit | Escort (two Cinder Mites) | The fight | Died there (killers) |
|---|---|---|---|---|---|---|---|---|
| careful | C4 (floor 2 as shipped) | 0.017 | 0.027 | 0.024 | 0.024 | 0.000 | 0.091 | 32 of 3,898 (horde 17, rod 6, pit 6) |
| careful | C3 (the Regent at 11, lane and rod x 7 / 11) | 0.014 | 0.025 | 0.033 | 0.033 | 0.000 | 0.104 | 39 of 3,902 |
| standing | C4 | 0.009 | 0.223 | 0.015 | 0.024 | 0.000 | 0.271 | 115 of 3,766 (rod 91) |
| standing | C3 | 0.008 | 0.221 | 0.020 | 0.031 | 0.000 | 0.281 | 124 of 3,786 (rod 82) |
| first-card | C4 | 0.018 | 0.042 | 0.032 | 0.029 | 0.000 | 0.120 | 84 of 3,583 (rod 29, horde 24, pit 20) |
| first-card | C3 | 0.016 | 0.039 | 0.045 | 0.039 | 0.000 | 0.140 | 84 of 3,571 |
| clumsy | C4 | 0.059 | 0.043 | 0.017 | 0.109 | 0.000 | 0.228 | 183 of 2,348 (pit 84, rod 41, lane 37) |
| clumsy | C3 | 0.046 | 0.043 | 0.023 | 0.143 | 0.000 | 0.255 | 203 of 2,327 (pit 102, rod 41, lane 31) |

What it says:

- **The escort carries nothing.** The two Cinder Mites touch about one fight in a hundred (29-37 of 2,348-3,898 under
  C4), take at most 0.012 of the hero's maximum in any one, and kill no one at the gate: the crowd weapons clear them as
  they walk out (16.2). Scaling them would change nothing, so no candidate touches them.
- **Scaled by 7 / 11, the Regent's own harm over its 30 % longer fight is what it is now or a little less** (the boss's
  part 0.87-0.99 of C4's: the lane 0.059 -> 0.046 for the clumsy cohort, the rod as it was), as 17.3 designed.
- **The rest is the floor's**, and on floor 2 the boss carries only about half of what the careful, first-card and clumsy
  heroes lose in the fight (0.48, 0.49, 0.45; the standing hero's 0.86). The horde and the pit grow with the seconds the
  fight adds (x1.31-1.38), so C3's floor-2 fight takes more than C4's: +0.013, +0.019 and +0.027 of the maximum (careful,
  first-card, clumsy; standing +0.010) - for the clumsy cohort the pit's +0.034.
- **Whether that lands in completion, 17's reads cannot say**: C3 parts from C4 on floor 1 (the Warden at 11.5). Its
  clumsy runs died 7 more on floor 1, 34 more on floor 2 and 5 fewer on floor 3 than C4's (completion 51.38 % against
  52.27 %), but the floor-2 gate's deaths per arrival of the options whose floor 2 is the same spread wider (`shipped`
  8.83 %, `aa-f1` 8.13, C2 7.49, C4 7.79) than C3's 8.72 % sits from C4's.

**The hypothesis.** The Regent's share sets its fight's length (16.3, 17.4); its lane and its rod scaled by the shipped
share over the new one hold its own harm over the longer fight (17.3); what the longer fight adds is the floor's - at 11
about +0.03 of the clumsy hero's maximum, 12 % more than the fight takes now. At the clumsy cohort's death rate at the
Regent (7.8 % of arrivals) that is about 20 more deaths of 4,000 runs, **near -0.5 points, inside docs/56's bar**; the
careful, first-card and standing cohorts lose less (-0.1 to -0.3), and a longer fight gives every hero more of the horde's
experience for floor 3. If the read says more, the boss can take the floor's part out of its own: its lane and its rod
scaled so that the fight's whole harm holds (C5c).

**The candidates** (`WeaponRosterResearch`; each on C4 and read against `c4`; Myrr as shipped):

| Candidate | Option | The Glass Regent | Why |
|---|---|---|---|
| C5a, C3's floor-2 half | `c4~f2=11:blow:weapon` | share 11, lane and rod x 7 / 11 (0.636: the lane 0.064 of the maximum) | the smallest share step that held both heroes' careful P50 two seconds inside the band (16.3's probe 47.1 / 49.4 s; C3's 1-2000 read 47.1 / 49.4, frame-perfect 46.5 / 49.7), with 17.3's whole-boss scaling |
| C5b, a smaller step | `c4~f2=10.5:blow:weapon` | share 10.5, lane and rod x 7 / 10.5 (0.667) | if C5a costs too much: the smallest share whose careful P50 reached the band for both heroes on 16.3's probes (45.1 / 48.8 s, the Vanguard on the edge); its fight about 2 s shorter than C5a's, its residual about four fifths. The lead's example, 10 (43.8 / 45.8 s there), leaves the Vanguard under the band; the probe reads it as a row (`c4~f2=10:blow:weapon`) |
| C5c, the fight's whole harm held | `c4~f2=11:blow=0.45:weapon=0.45` | share 11, lane and rod x 0.45 (the lane 0.045 of the maximum) | if C5a's residual is the floor's and too large, the boss takes it out of its own. From the table, the scale at which C3's fight takes from the hero what C4's does: clumsy 0.446, careful 0.430, first-card 0.415 (standing 0.610); 0.45 is the clumsy cohort's, the bar's binding one. **Its design price**: the standing hero, struck at the Regent's feet by design (docs/50 "The Regent's bite for the standing hero"; docs/56 decision 3), loses about 30 % less to the rod over the fight - an easing of the standing cohort, reported against that decision |

No mite variant: the escort carries none of the harm.

**The read.** Probes on seeds 1-200 (typical hands, the four cohorts, both heroes; and the frame-perfect careful pilot):
`shipped`, `c4`, `shipped~f1=10:blow:weapon` (`c4`'s runs must be its runs), C5a, C5b, C5c and the row
`c4~f2=10:blow:weapon`. Then the one or two that put both heroes' careful P50 in the band with room, at the smallest
residual, are read on seeds 1-2000 beside `shipped`, `aa-f1` and `c4` (`paired_bootstrap.py`, each against `c4`), with the
frame-perfect careful pilot for the gate table. A candidate that stands a little inside docs/56's bar there - clumsy,
careful and first-card against `c4`: the point at least -1.0, the CI's lower bound at least -1.5, with room - is named
for the lead's confirmation on **22401-25600** (3,200 seeds, docs/56 rule 1's count for a change on floor 2); none is read
there in this round. Reported: standing, Ilya's guard (her Staff against the Mortar where both are held), the gate table.

**What would falsify it.** C5a's clumsy, careful or first-card change against `c4` under -1.0, or its lower bound under
-1.5, on 1-2000; or a careful P50 outside 45-65 s for either hero. If C5a's residual is large and C5c does not take it
back, it is the floor's (the pit, the horde), nothing of the boss buys it back, and the verdict says so.

### 18.2 The probe (seeds 1-200), and the two read on 1-2000

**The base.** `c4` plays `shipped~f1=10:blow:weapon` run for run (1,600 of 1,600 runs, every column of the CSV), and on
this branch's code `shipped` and `c4` play section 17's runs of seeds 1-200 run for run, floor 3 and the finale included:
main's change to the pilots' reading of Myrr's snare moved none of them. Each candidate plays `c4`'s runs until the Regent
walks out (floor 1 and the hero's health at floor 2's gate are the same in all 1,600 runs) and parts there, so its paired
change is narrow: its SD per 400 seeds is 3.2-4.5 completions for the clumsy cohort, 1.4-2.0 careful, 2.8-3.7 first-card
and 3.2-4.7 standing, about a third of `aa-f1`'s (17.4: 13.9 clumsy).

**The Regent's fight** (P50 s, Vanguard / Ilya, of the fights it fell in):

| Option | Careful, typical hands | Careful, frame-perfect | Clumsy, typical |
|---|---|---|---|
| `c4` (floor 2 as shipped) | 36.5 / 37.4 | 34.7 / 37.8 | 39.1 / 40.9 |
| C5a `c4~f2=11:blow:weapon` | **46.8 / 49.0** | **46.0 / 49.5** | 51.4 / 52.7 |
| C5b `c4~f2=10.5:blow:weapon` | **45.9 / 47.5** | 44.3 / 48.0 | 49.1 / 51.9 |
| C5c `c4~f2=11:blow=0.45:weapon=0.45` | **46.8 / 49.0** | **46.0 / 49.5** | 51.4 / 52.7 |
| `c4~f2=10:blow:weapon` (the lead's example) | 44.4 / 46.3 | 43.4 / 46.4 | 48.1 / 50.3 |

**Completion against `c4`** (points, 90 % CI; 400 runs a cohort):

| Option | clumsy | careful | first-card | standing (reported) |
|---|---|---|---|---|
| C5a | -1.00 (-2.25 to +0.25) | -0.50 (-1.00 to +0.00) | +0.00 (-0.75 to +0.75) | -0.25 (-1.50 to +1.00) |
| C5b | -0.50 (-1.75 to +0.75) | -0.25 (-0.75 to +0.00) | -0.75 (-1.75 to +0.25) | +0.75 (+0.00 to +1.75) |
| C5c | +0.25 (-0.75 to +1.25) | -0.50 (-1.00 to +0.00) | +0.00 (-0.75 to +0.75) | +1.75 (+0.50 to +3.25) |
| 10 | -0.75 (-2.00 to +0.50) | -0.50 (-1.00 to +0.00) | +1.00 (+0.00 to +2.00) | +0.75 (-0.50 to +2.00) |

**What the fight took** (floor 2, the runs that met the Regent - 234 clumsy, 377 standing; the mean share of the hero's
maximum: lane / rod / horde / pit, the fight; deaths there):

| Option | Clumsy | Standing |
|---|---|---|
| `c4` | 0.057 / 0.048 / 0.016 / 0.112, **0.232**; 11 | 0.011 / 0.229 / 0.014 / 0.020, **0.274**; 11 |
| C5a | 0.048 / 0.048 / 0.023 / 0.149, **0.268**; 14 | 0.009 / 0.232 / 0.021 / 0.031, **0.293**; 11 |
| C5b | 0.048 / 0.047 / 0.022 / 0.140, **0.257**; 14 | 0.009 / 0.229 / 0.020 / 0.029, **0.287**; 8 |
| C5c | 0.034 / 0.034 / 0.024 / 0.149, **0.241**; 12 | 0.006 / 0.165 / 0.021 / 0.031, **0.223**; 4 |

What it says:

- **The fight is the share's**: C5a and C5c run the same lengths (the scales do not move the fight). At 11 both heroes'
  careful P50 are in the band for both pilots, with 1.8 s of room for the typical Vanguard and 1.0 s for the frame-perfect
  one; at 10.5 the typical Vanguard has 0.9 s and the frame-perfect one falls under (44.3 s); at 10 both Vanguards do (44.4,
  43.4 s), as 16.3's probes said.
- **C5a's residual is the floor's, as 18.1 said**: the clumsy hero loses +0.036 of its maximum more in the fight (the pit
  +0.037, the horde +0.008, the lane -0.009, the rod as it was). C5c takes it back to +0.009, and eases the standing hero
  as written (its rod 0.229 -> 0.165, deaths there 11 -> 4).
- At 400 runs a cohort the CIs are wide: C5a's clumsy point sits on the bar, C5c's above zero.

**Read on 1-2000: C5a and C5c** - the two that put both heroes' careful P50 in the band with the most room, the
share-ratio scaling and the harm held. C5b keeps half of C5a's room for the typical Vanguard and none for the frame-perfect
one, for about two thirds of its residual (+0.024), and the lead's 10 misses the band; neither is read further.

### 18.3 The read (exploration seeds 1-2000)

C5a and C5c beside `c4`, `shipped` and the A/A `aa-f1` (typical hands, the four cohorts, both heroes, 16,000 runs an
option), and the gate's frame-perfect careful pilot for `c4`, C5a and C5c (4,000 runs an option). `c4` replays 17.8's
1-2000 read of C4 run for run (all 16,000 runs, every column), and `shipped` and `aa-f1` replay 17.4's (32,000 of 32,000):
the A/A reads as 17.4 read it, and `c4` against `shipped` as 17.8 did (clumsy -0.03, careful +0.30, first-card +0.07,
standing +0.35).

**The gate fights** (P50 s, Vanguard / Ilya, of the fights the boss fell in; for typical hands the share in 45-65 s):

| Boss | Pilot | `c4` | C5a `c4~f2=11:blow:weapon` | C5c `c4~f2=11:blow=0.45:weapon=0.45` |
|---|---|---|---|---|
| Forge Warden (floor 1) | frame-perfect careful (the V0.1 row's) | **46.8 / 45.8** | the same runs | the same runs |
| Forge Warden (floor 1) | careful | 44.1 / 44.1 (40 / 42 %) | the same runs | the same runs |
| Glass Regent (floor 2) | frame-perfect careful | 35.6 / 37.8 | **46.8 / 49.6** | **46.8 / 49.6** |
| Glass Regent (floor 2) | careful | 36.3 / 38.1 (17 / 23 %) | **47.3 / 49.6** (52 / 56 %) | **47.3 / 49.6** (52 / 56 %) |
| Rootmother Myrr (floor 3) | frame-perfect careful | 49.3 / 50.4 | 49.1 / 50.5 | 49.1 / 50.5 |
| Rootmother Myrr (floor 3) | careful | 46.6 / 47.7 | 46.7 / 48.0 | 46.7 / 48.0 |

**Completion against `c4`** (points, 90 % CI, `paired_bootstrap.py`, both heroes of a seed together; docs/56's bar for
clumsy, careful and first-card: the point at least -1.0, the CI's lower bound at least -1.5):

| Cohort | `c4` | C5a | C5c | `aa-f1` against `shipped` |
|---|---|---|---|---|
| clumsy | 52.27 % | **-0.72 (-1.15 to -0.33)**: passes, a measured cost | **+0.00 (-0.38 to +0.40)**: passes | -0.15 (-1.45 to +1.12) |
| careful | 96.10 % | -0.07 (-0.30 to +0.15): passes | -0.05 (-0.28 to +0.17): passes | +0.30 (-0.23 to +0.80) |
| first-card | 85.22 % | -0.20 (-0.57 to +0.20): passes | +0.17 (-0.20 to +0.57): passes | -0.38 (-1.20 to +0.45) |
| standing (reported) | 89.62 % | +0.42 (+0.03 to +0.82) | **+1.80 (+1.38 to +2.23)**: an easing | +0.78 (+0.05 to +1.50) |

Each candidate parts from `c4` at the Regent, so its paired change is narrow: SD per 400 seeds 4.3-4.6 completions for
the clumsy cohort, 2.4 careful, 4.1-4.2 first-card, 4.3-4.5 standing - a third to a half of `aa-f1`'s whole-Descent noise
(13.9, 5.6, 8.9 and 7.9), whose own CI is as wide as 17.4 found it (its standing row wholly above zero). Against the
roster as it ships today (`shipped`, C4 and the candidate together): C5a clumsy -0.75 (-1.65 to +0.15), careful +0.23,
first-card -0.12, standing +0.78; C5c clumsy -0.03 (-0.93 to +0.85), careful +0.25, first-card +0.25, standing +2.15. By
hero (points): C5a the Vanguard careful -0.10, first-card -0.20, clumsy -0.80, standing +0.20, Ilya -0.05,
-0.20, -0.65, +0.65; C5c the Vanguard -0.05, +0.00, -0.40, +1.35, Ilya -0.05, +0.35, +0.40, +2.25.

**Where the change lands** (of 4,000 runs a cohort: the deaths at the Regent with the three most killers - "Grunts" the
horde's - and the deaths on floor 3; what the fight took, the mean share of the hero's maximum over the runs that met it):

| Cohort | Option | Died at the Regent | On floor 3 | The fight took (lane / rod / horde / pit) |
|---|---|---|---|---|
| clumsy | `c4` | 183 (pit 84, rod 41, lane 37) | 74 | 0.228 (0.059 / 0.043 / 0.017 / 0.109) |
| clumsy | C5a | 214 (pit 118, rod 31, lane 31) | 72 | 0.257 (0.048 / 0.044 / 0.024 / 0.142) |
| clumsy | C5c | 183 (pit 104, lane 30, rod 28) | 74 | 0.233 (0.034 / 0.031 / 0.024 / 0.143) |
| first-card | `c4` | 84 (rod 29, Grunts 24, pit 20) | 90 | 0.120 (0.018 / 0.042 / 0.032 / 0.029) |
| first-card | C5a | 102 (Grunts 51, pit 21, rod 12) | 80 | 0.138 (0.016 / 0.039 / 0.045 / 0.038) |
| first-card | C5c | 89 (Grunts 51, pit 13, rod 8) | 78 | 0.122 (0.011 / 0.028 / 0.045 / 0.038) |
| careful | `c4` | 32 (Grunts 17, rod 6, pit 6) | 22 | 0.091 (0.017 / 0.027 / 0.024 / 0.024) |
| careful | C5a | 41 (Grunts 20, pit 10, rod 7) | 16 | 0.106 (0.014 / 0.025 / 0.034 / 0.033) |
| careful | C5c | 40 (Grunts 15, pit 12, rod 6) | 16 | 0.094 (0.010 / 0.018 / 0.034 / 0.033) |
| standing | `c4` | 115 (rod 91, Grunts 11, Runners 5) | 66 | 0.271 (0.009 / 0.223 / 0.015 / 0.024) |
| standing | C5a | 113 (rod 81, pit 12, Grunts 11) | 51 | 0.286 (0.008 / 0.225 / 0.021 / 0.032) |
| standing | C5c | 64 (rod 38, Grunts 14, pit 8) | 45 | 0.219 (0.006 / 0.161 / 0.021 / 0.032) |

What it says:

- **C5a is 18.1's hypothesis, a little dearer than it said.** The Regent's own harm holds (the clumsy hero's lane 0.059 ->
  0.048, the rod as it was); the floor's grows with the fight: the clumsy hero loses +0.029 of its maximum more in it, the
  pit kills 34 more there and the Grunts 12, and the clumsy cohort pays -0.72 points (18.1 said near -0.5), its CI wholly
  under zero. The longer fight's experience gives some back on floor 3 (careful 22 -> 16 deaths, first-card 90 -> 80,
  standing 66 -> 51), so careful and first-card read inside their noise and standing a little above it.
- **C5c holds the fight's whole harm and costs nothing.** The clumsy hero loses +0.005 more (the floor's +0.042 paid by
  the boss's -0.037); its deaths at the Regent and on floor 3 number C4's (183 and 74), and every gated cohort reads
  within 0.2 points of zero, each lower bound above -0.4. Its price is the one 18.1 wrote: the standing hero, struck at the
  Regent's feet, loses 0.161 of its maximum to the rod in place of 0.223 and dies there 64 times in place of 115 - **+1.80
  points for the standing cohort**, more than docs/50's `regent-feet` took from it (-1.12 against the Warden, 2026-11-17).
- In both, the first-card cohort's deaths at the Regent are the horde's (the Grunts 24 -> 51): the horde thickens round a
  longer fight, as 17.1 said, and the lighter strikes pay it back elsewhere.
- **Ilya's guard holds**: her Staff / the Mortar where both are held, `c4` 40.7 / 40.2 %, C5a 41.0 / 39.8, C5c 41.0 / 39.8;
  the Staff leads 68.7, 69.9 and 69.7 % of her runs.

### 18.4 The verdict, and what the lead would confirm

**Both candidates stand inside docs/56's bar on the exploration seeds against C4, and both put the careful Regent fight
in the band for both heroes and both pilots** (47.3 / 49.6 s typical, 46.8 / 49.6 frame-perfect; the Warden's and Myrr's
fights as C4's). They differ in what they cost and whom they ease:

- **C5c stands inside the bar with room, and meets the brief - the band at no completion cost**: clumsy +0.00, careful
  -0.05, first-card +0.17, every lower bound above -0.4. At the confirmation's 3,200 seeds its CI is about +-0.33 points.
  Its price is a design one: the standing cohort eases by 1.80 points (the rod lighter), more than the Regent's round of
  2026-11-17 took from it, and docs/56 decision 3 asked that round for standing no better than the Warden's. Whether that
  target binds under the roster - where `f2-warden` is no longer the comparison - is the lead's call.
- **C5a keeps the Regent's bite for the standing hero** (standing +0.42) and costs the clumsy cohort 0.72 points, a
  measured cost (CI -1.15 to -0.33), inside the bar by 0.28 on the point and 0.35 on the bound. At 3,200 seeds a true
  -0.72 passes about nine times in ten; it would fail on the point.
- **The next candidate, if the lead wants the bite kept at a smaller cost** (its reason written here, after these reads
  and before any read of its own; not read): **C5d `c4~f2=11:blow=0.45:weapon`** - the lane at C5c's 0.45, the rod at C5a's
  7 / 11. The rod is the standing hero's harm (0.225 of the 0.286 it loses in C5a's fight), and the lane half of what C5c
  took back from the clumsy hero (the lane -0.014, the rod -0.013 of C5a's); a lighter boss saves deaths in proportion to
  the harm it takes back, not by its own kills (C5c's 31 fewer clumsy deaths than C5a's are the pit's and the Grunts' 24,
  the boss's 4), so C5d should read about half of C5a's clumsy cost (near -0.35) with standing near C5a's (+0.4). Its read:
  1-2000 beside `c4`, as here.

**Named for the confirmation: C5c**, the one that stands a little inside the bar with room on every gated cohort, if the
lead accepts the standing cohort's easing; **C5a** if the Regent's bite for the standing hero is to stay, at its measured
clumsy cost. One of them, not both: a block reads one candidate.

**If the lead confirms one** (docs/56 rule 4: one candidate a block, read once; rule 1's 3,200 seeds for a change on floor
2; the next fresh block, **22401-25600**):

```text
ROSTER_CONFIRM=22401-25600 FOUNDRY_FIRST_SEED=22401 FOUNDRY_SEEDS=3200 ROSTER_OPTIONS=c4,<candidate>,shipped,aa-f1 \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<folder>/confirm \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <folder> 22401 25600
```

with `<candidate>` = `c4~f2=11:blow=0.45:weapon=0.45` (C5c) or `c4~f2=11:blow:weapon` (C5a). `c4` is one of the
research's bases, so its guard takes the one candidate beside `c4`, `shipped` and the A/A. Pass: the `docs/63 18: ... vs
c4` rows - docs/56's bar for clumsy, careful and first-card - with `aa-f1` against `shipped` inside its noise; reported:
standing, the Regent's fight (`weapon-roster.md`'s gate table: the careful P50 in 45-65 s for both heroes) and Ilya's
guard. 102,400 runs, about 2 h 10 m on 8 threads of an idle machine (this round's read of 1-2000 ran at about half that
speed beside other runs). docs/56 section 10 then records the block.

**To ship a confirmed candidate** (not done here; it would ship with the roster and C4, held for the owner):
`Floor_QuicksilverVaults` `_foundryGateHealthShare: 11` with `_foundryGateBlowScale` and `_foundryGateWeaponScale` at 0.45
(C5c) or 0.6363636 (C5a: 7 / 11 as a float, the research's own), the simulation's floor-2 defaults following
(`DescentSimulation.FloorTwoGateShare` and `FoundryFloorTwo`'s two scales) and `FoundrySimulationSceneValueTests` holding
them equal. Both knobs are in the scene since 17.2 and 17.5 (the lane through `WardenRule.BlowShare`, the rod through
`WardenRule.GateWeaponMultiplier`): no code changes.

**What a player would meet** (C5c): the Glass Regent stands about 11 s longer (the careful pilot's 47 / 50 s); its lanes
read the same and land at 0.045 of the hero's maximum (0.1 now), its rod strikes at 0.45 of today's, so its fight costs
what it costs now to a hero who reads its lanes and less to one who stands at its feet. C5a: the lanes at 0.064, the rod at
0.64 - the fight costs the standing hero what it costs now and the clumsy one a little more. No string changes.

### 18.5 The default batch, checks, and what Unity must run

- **The default batch** (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical`, `FOUNDRY_FLOORS=2`
  and `4`, filter `FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`, `FOUNDRY_EDITOR` an empty
  folder), before (the merge of `roster-c4`, 3e305b2c) and after (this branch, its code as of e0106869), each built of
  its own sources and floor assets: every CSV, `foundry-gate.md`, `foundry-cohorts.md` and `foundry-finale.md`
  **byte-identical** at both floor counts; `foundry-batch.md` identical but for the header's clock and the floor-time
  table's wall-clock seconds. Nothing a default path reads changed: this round's code is the research's `c4` and
  `paired_bootstrap.py`'s rows.
- `paired_bootstrap.py` on 17's data (`E:/roster-c4`, seeds 1-2000): its output byte-identical before and after its change.
- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **Başarılı (1182)**, none failed (the research tests
  are explicit; this round adds no test).
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors. No `.meta` GUID is duplicated (2,357 metas); no asset changed.

**What Unity must run: nothing for this round.** Only `Tools/` (the research and the bootstrap) and docs changed, and Unity
compiles neither; the `roster-c4` code this builds on carries 17.7's filters. If a candidate is confirmed and shipped, the
floor asset and the simulation's floor-2 defaults change, and then:

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "FoundrySimulationSceneValueTests;FoundrySimulationTests;RegentRuleTests;WardenRuleTests;ClimbFloorContentTests;FloorTests;WeaponRosterTests"
pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "GlassRegentFlowTests;GateBossFlowTests;FoundryDescentFlowTests;SimulationParityTests"
```

**The data** (outside the repository, `E:/roster-regent`): `probe/` (seeds 1-200: typical, and the frame-perfect pilot in
`gate-pilot`), `read/` (seeds 1-2000: `typical` - `c4`, C5a, C5c; `gate-pilot`; `aa` - `shipped`, `aa-f1`). To rerun the
read:

```text
FOUNDRY_FIRST_SEED=1 FOUNDRY_SEEDS=2000 ROSTER_OPTIONS=c4,c4~f2=11:blow:weapon,c4~f2=11:blow=0.45:weapon=0.45,shipped,aa-f1 \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<out>/typical \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
FOUNDRY_FIRST_SEED=1 FOUNDRY_SEEDS=2000 ROSTER_OPTIONS=c4,c4~f2=11:blow:weapon,c4~f2=11:blow=0.45:weapon=0.45 \
  ROSTER_COHORTS=careful FOUNDRY_REALISM=frame-perfect FOUNDRY_PARALLEL=8 FOUNDRY_OUT=<out>/gate-pilot \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <out> 1 2000
```

### 18.6 C5a confirmed (2026-12-05, the lead)

The lead named **C5a** (`c4~f2=11:blow:weapon`, the Regent's bite for the standing hero kept) and read it on the next fresh
block, **25601-28800** (22401-25600 went to the floor fixes of 2026-12-04, docs/56 section 10): 18.4's command with that
block, `ROSTER_OPTIONS=c4,c4~f2=11:blow:weapon,shipped,aa-f1`, four cohorts, both heroes, typical hands, 3,200 seeds -
102,400 runs, 3 h 16 m beside another read. A first read on 2026-12-04 was stopped with its session and read again whole
on the same code (ce3c2b11, `roster-c5`). `python Tools/BalanceRule/paired_bootstrap.py <folder> 25601 28800`:

| Cohort | C5a vs `c4` (90 % CI) | `aa-f1` vs `shipped` (90 % CI) | `c4` / C5a completion |
|---|---|---|---|
| clumsy | -0.33 (-0.69 to +0.02) | -0.80 (-1.78 to +0.19) | 52.7 % / 52.4 % |
| careful | -0.33 (-0.52 to -0.14) | -0.05 (-0.48 to +0.39) | 95.8 % / 95.5 % |
| first-card | -0.36 (-0.66 to -0.06) | +0.44 (-0.17 to +1.06) | 86.2 % / 85.8 % |
| standing (reported) | -0.31 (-0.64 to +0.02) | +0.02 (-0.61 to +0.64) | 88.6 % / 88.3 % |

**Pass.** Clumsy, careful and first-card each at least -1.0 with the lower bound at least -1.5; the careful and first-card
CIs lie wholly under zero - measured costs of a third of a point, inside the bar with room (18.3 read careful -0.07 and
first-card -0.20 on 1-2000). The clumsy cohort's -0.33 is under half of 18.3's -0.72. The paired change is narrow, as 18.2
said (its SD per 400 seeds 2.5-4.9 completions against the A/A's 5.9-13.4), and `aa-f1` sits inside its own noise.

- **The Regent's fight is in the band** (typical hands, careful, P10 / P50 / P90 s, the share in 45-65 s): the Vanguard
  36.5 / **46.9** / 63.3 (50.6 %), Ilya 36.8 / **49.5** / 66.1 (54.9 %), from C4's 28.1 / 36.2 / 48.8 (17.6 %) and 28.5 /
  38.0 / 50.8 (23.5 %). The Forge Warden's is C4's (44.4 / 44.1 s P50), Rootmother Myrr's unchanged (46.0 / 47.8 s).
- **Ilya's guard holds**: her Staff 41.2 % / the Mortar 39.6 % where both are held (`c4` 40.9 / 40.0); the Staff led 70.3 %
  of her runs (`c4` 68.9 %).
- **Where it lands** (both heroes, 6,400 runs a cohort; deaths in the Regent's fight, `c4` -> C5a): careful 46 -> 66,
  first-card 100 -> 141, clumsy 288 -> 355, standing 224 -> 264 - the floor's horde and pit for the seconds the fight adds
  (the clumsy cohort's pit 121 -> 187, the first-card cohort's Grunts 41 -> 65), while the Regent's own lane and rod take
  what they took (the clumsy hero's lane 5.9 % -> 4.6 % of its maximum, its rod 4.4 % both). The longer fight's experience
  gives some back at Myrr: deaths in her fight careful 29 -> 29, first-card 84 -> 74, clumsy 81 -> 56, standing 89 -> 75.
- **Against the roster before C4** (`shipped` of this read): C4 alone clumsy -0.75 (-1.45 to -0.03), careful +0.48,
  first-card +0.98, standing +0.31; C4 and C5a together clumsy **-1.08** (-1.80 to -0.36), careful +0.16, first-card +0.62,
  standing +0.00. Each step passed against its own base; together they cost the clumsy cohort about a point on this block,
  as wide as its A/A's own reach (-0.80, CI to -1.78). `legacy` was not read here; on 1-2000 the roster eased the clumsy
  cohort by 13.8 points against it (16.3).

docs/56 section 10 records the block and the next fresh one (the lead's commit 4f77a103). The data:
`E:/confirm-regent` (`read/confirm/weapon-roster.md` and `.csv`, `bootstrap.out`), outside the repository.

### 18.7 Shipped with the roster: the floors' values, the simulation, the research's names, the default batch and the gate

Built on `roster-ready` (the held roster with C4 and C5a; main merged up to 583bb5a9), so the owner's yes is one merge.
Exploration seeds only; no block was read.

**The floor assets carry the values** (only these fields; the scene reads both knobs since 17.2 and 17.5, so no code
path changes):

| Asset | `_foundryGateHealthShare` | `_foundryGateBlowScale` | `_foundryGateWeaponScale` |
|---|---|---|---|
| `Floor_EmberHalls` (the Forge Warden, C4) | 10 (none before: the rule's 8.5) | 0.85 | 0.85 |
| `Floor_QuicksilverVaults` (the Glass Regent, C5a) | 11 (7 before) | 0.6363636 | 0.6363636 |

Each scale is the float the research divided - `8.5f / 10f` and `7f / 11f`, bit for bit; the shortest decimals read back
to them. `Floor_GloamGardens` (Myrr, 4.7, unscaled) and the finale are unchanged, and so are the measured constants:
`WardenRule.GateHealthShare` (8.5, the share where a floor sets none), `HeroShare`, `RegentRule.LaneShare`,
`MyrrRule.SnareShare` and the bosses' authored weapons. The comments that said every floor ships no scale
(`FloorDefinition`, `WardenRule`, `WardenSlamService`, `EncounterController`) say what each floor ships now.

**The simulation's defaults follow the assets.** `DescentSimulation.FloorOneGateShare` (10) with
`FloorOneGateBlowScale` and `FloorOneGateWeaponScale` (`WardenRule.GateHealthShare / FloorOneGateShare`) are
`FoundryFloorOne`'s values and `FoundryLevers.WardenHealthShare`, `WardenBlowScale` and `WardenWeaponScale`'s defaults
(the first floor plays the run's levers); `FloorTwoGateShare` is 11 and `FoundryFloorTwo` carries `FloorTwoGateBlowScale`
and `FloorTwoGateWeaponScale` (`FloorTwoRegentShare / FloorTwoGateShare`); `FloorTwoRegentShare` (7) keeps the Regent's
measured share. `FoundrySimulationSceneValueTests` holds each asset to the simulation's floor and levers (its "floor 1
sets none" lines now read 10, 0.85 and 0.85, floor 2's 11 and 7 / 11). What came before stays one call away:
`DescentSimulation.GatesBeforeC4` puts floor 1's Warden back at 8.5 and floor 2's Regent at 7, both unscaled (floor 2's
through the Regent's levers, which `VaultsChain` and so `GloamChain` read), and `LegacyLevers` - the open catalogue - now
gives those gates with its cards: the game before the switch. The scene's `development/weapon-roster.txt` "off" gives back
the cards alone; its floors keep their assets' gates. `FoundryLevers.VaultsWarden` (floor 2's gate before the Regent)
puts the Warden's own slam and hammer back with its share.

**The research's names** (`WeaponRosterResearch`; the option list and the parse in its header):

| Option | Since 18.6 | Sections 15-18 read it as |
|---|---|---|
| `shipped` | the roster with C4 and C5a, as the assets carry them: `c4~f2=11:blow:weapon` run for run | `c4~f2=11:blow:weapon` |
| `roster-pre-c4` (new) | the roster before C4 and C5a (`GatesBeforeC4`): `p3-saw8` run for run | `shipped` |
| `aa-f1` | the A/A on `shipped` | - |
| `aa-f1-pre-c4` (new) | the A/A on `roster-pre-c4` | `aa-f1` |
| `c4` | C4 alone, `roster-pre-c4~f1=10:blow:weapon` (the Regent at 7, unscaled) | `c4` (`shipped~f1=10:blow:weapon`) |
| `legacy` | the open catalogue with its gates (8.5 and 7, unscaled) | `legacy` |
| every phase-1 and phase-2 option, `p3-saw8`, `p3-saw10` | as written, on the gates before C4 (`Before`) | the same name |
| `pit-lane-before`, `pit-before`, `lane-before` | `shipped` with the 2026-12-04 fixes undone, so their row stays the fixes' own change | the same name (on that day's `shipped`) |

Section 17's candidates read as `roster-pre-c4~f1=10:blow` (C2), `roster-pre-c4~f1=11.5:blow:weapon~f2=11:blow:weapon`
(C3) and `roster-pre-c4~f1=10:blow:weapon` or `c4` (C4); section 18's keep their names (`c4~...`). A gate share's
`:blow` and `:weapon` scale by the share the open catalogue measured over the new one - 8.5 on floor 1, 7 on floor 2
(`FloorTwoRegentShare`), 4.7 on floor 3 - on any base, so `~f1=10:blow:weapon` is C4's 0.85 and `~f2=11:blow:weapon`
C5a's 7 / 11 wherever they are named. A confirmation may read `roster-pre-c4` beside its one candidate, as it may `c4`.
`paired_bootstrap.py` reads an option named `roster-pre-c4~...` against `roster-pre-c4` (beside `c4~...` against `c4`),
and gains three rows, appended last: C4 (`c4`) and the roster as shipped (`shipped`, C4 and C5a) against
`roster-pre-c4`, and the A/A on it (`aa-f1-pre-c4`). Each reads against `roster-pre-c4`, which no read made before 18.6
holds, so such a read prints none of them; C5a against C4 is the row of the option that names it, `c4~f2=11:blow:weapon`
against `c4` (a row of `shipped` against `c4` would read C4 backwards in a read made before). The rows that read an
option against `shipped` now say what `shipped` is: "the open catalogue before the switch, the roster since, with C4 and
C5a since docs/63 18.6".

**The reproduction.** On the exploration seeds 1-10 (four cohorts, both heroes, typical hands, the whole climb), the
build before this change (76089fd6) read under the old names and this branch under the new ones, every column of
`weapon-roster.csv` but the option's name compared run for run:

| Read before (sections 15-18's name) | Read now | Runs identical |
|---|---|---|
| `shipped` | `roster-pre-c4`, and `p3-saw8` | 80 of 80, 80 of 80 |
| `aa-f1` | `aa-f1-pre-c4` | 80 of 80 |
| `shipped~f1=10:blow` (17's C2) | `roster-pre-c4~f1=10:blow` | 80 of 80 |
| `shipped~f1=11.5:blow:weapon~f2=11:blow:weapon` (17's C3) | `roster-pre-c4~f1=11.5:blow:weapon~f2=11:blow:weapon` | 80 of 80 |
| `shipped~f1=10:blow:weapon` (C4) | `roster-pre-c4~f1=10:blow:weapon`, and `c4` | 80 of 80, 80 of 80 |
| `c4` | `c4` | 80 of 80 |
| `c4~f2=11:blow:weapon` (C5a) | `c4~f2=11:blow:weapon`, and `shipped` | 80 of 80, 80 of 80 |
| `c4~f2=11:blow=0.45:weapon=0.45` (C5c) | the same | 80 of 80 |
| `legacy`, `p3-saw8` | the same | 80 of 80 each |

1,040 of 1,040 run pairs; and with the gate's frame-perfect careful pilot (`shipped`, `shipped~f1=10:blow`, `c4` and C5a
then; `roster-pre-c4`, `roster-pre-c4~f1=10:blow`, `c4`, C5a and `shipped` now) 100 of 100. Sections 17's and 18's reads
replay through the new names, and `shipped` is the confirmed C5a. `paired_bootstrap.py` on the C5a confirmation's own CSV
(`E:/confirm-regent/read`, 25601-28800) prints the lead's `bootstrap.out` number for number: only the eight rows read
against `shipped` differ, in their label's words; on the new read (seeds 1-10) every row reads what its label says, the
companions' own rows and `roster-pre-c4~...` against `roster-pre-c4` among them.

Every other harness whose `shipped` is the default levers (`GloamEnemiesResearch`, `MyrrRoundResearch`,
`HeroSkillsDescentResearch`, `DifficultyTiersResearch`, the batch's lever sets and the rest) plays C4 and C5a from now on,
as 15.7 said of the roster; `GatesBeforeC4` gives back the gates their earlier reads were made with.

**The Editor's pacing file names its gate.** `HordePacingMeasurement`'s levers line adds `gate_share`, `gate_blow` and
`gate_weapon` (the floor's as the scene reads them), and the batch report reads a file without them as measured with the
Warden at 8.5, unscaled: another floor's in the gate and the parity table, until the Editor measurement is run again.

**The default batch moves, as it should** (`FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1 FOUNDRY_REALISM=typical
FOUNDRY_PARALLEL=4`, `FOUNDRY_FLOORS=2` and `4`, filter
`FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`, `FOUNDRY_EDITOR` an empty folder; before: this
branch's merge of main, 76089fd6; after: this branch, each built of its own sources). At both floor counts the two
batches of a side agree on floors 1 and 2 (`foundry-batch.csv`, `foundry-batch-floor2.csv`, `foundry-cohorts-floor2.csv`
and `foundry-gate.md` byte-identical between `FLOORS=2` and `4`).

Cleared, of 200 a hero (Vanguard + Ilya), before -> after:

| Cohort | Floor 1 | Floors 1-2 | All three floors and the finale walked out of |
|---|---|---|---|
| careful | 193 + 197 = 390 -> 192 + 199 = 391 (+1) | 187 + 197 = 384 -> 184 + 199 = 383 (-1) | 185 + 197 = 382 -> 183 + 199 = 382 (+0: -2, +2) |
| standing | 181 + 195 = 376 -> 184 + 195 = 379 (+3) | 174 + 190 = 364 -> 174 + 191 = 365 (+1) | 172 + 189 = 361 -> 170 + 191 = 361 (+0: -2, +2) |
| first-card | 173 + 199 = 372 -> 177 + 200 = 377 (+5) | 162 + 195 = 357 -> 158 + 195 = 353 (-4) | 154 + 192 = 346 -> 155 + 193 = 348 (+2: +1, +1) |
| clumsy | 106 + 161 = 267 -> 108 + 155 = 263 (-4) | 81 + 138 = 219 -> 78 + 135 = 213 (-6) | 78 + 130 = 208 -> 75 + 133 = 208 (+0: -3, +3) |
| auto-farmer | 8 + 31 = 39 -> 7 + 35 = 42 (+3) | 8 + 22 = 30 -> 7 + 25 = 32 (+2) | 6 + 13 = 19 -> 5 + 16 = 21 (+2: -1, +3) |

On seeds 1-200 the whole climb's completions do not move beyond the sample's reach (a cohort's change on these seeds
moves by about 2.5 points either way, 13.3); the confirmation block reads the change (18.6). The fights move as
confirmed (P50 of the felled fights, Vanguard / Ilya, typical hands): the Forge Warden careful 40 / 39 -> 44 / 44 s,
standing 37 / 35 -> 40 / 38, first-card 40 / 40 -> 44 / 44, clumsy 42 / 41 -> 45 / 45; the Glass Regent careful 36.7 /
38.5 -> 46.7 / 49.1, standing 32.9 / 32.9 -> 40.2 / 41.4, first-card 35.5 / 37.6 -> 45.6 / 49.2, clumsy 38.1 / 40.3 ->
51.3 / 52.8; Myrr as she was (careful 47.2 / 48.0 -> 45.9 / 47.8). The whole Descent's P50 for the careful pilot 13.9 ->
14.1 minutes (Vanguard) and 13.9 -> 14.2 (Ilya), every cohort inside docs/40's 13-16 minutes.

**The V0.1 gate (`foundry-gate.md`, the Vanguard's floor 1, the careful pilot's frame-perfect batch) goes from met 6 to
met 7**: the fight row is met.

| Row | Before (the roster alone) | After (with C4 and C5a) | Status |
|---|---|---|---|
| Warden fight | Vanguard 35 / 42 / 57 s, Ilya 32 / 41 / 54 s: not met | Vanguard 37 / **47** / 64 s, Ilya 35 / 45 / 59 s (her P50 44.95 s, noted): **met** | met (17.5's C2 row, the fight's length the share's) |
| Three weapons with distinct roles | Sword horde 11, elites 6, Warden 24 a second; Staff 24, 12, 23; Daggers 4, 35, 0 | Sword 11, 6, 26; Staff 25, 12, 24; Daggers 4, 35, 0 | not met: read as the roster's shape (15.7, 16.6, the lead's decision) |
| One synergy | 45.5 % / 49.5 % of the clears evolve | 45.5 % / 49.5 % | not met: read as the roster's shape (16.4, the lead's decision) |
| Floor time (the autopilot) | P50 267 / 266 s | 272 / 271 s | met |
| The hero's health at the Warden (reported) | 8 / 4 health lost, none died | 9 / 5 lost, none died | reported |
| Clock at clear (reported) | P50 250 / 248 s, none past 300 s | 255 / 252 s, one Vanguard clear of 200 past 300 s | reported |

The uptimes, the first combat, no Warden felled within 5 s and the extract stand as they were; 200 of 200 clears a hero, no
death at the Warden. The two rows not met are the two the lead reads as the roster's shape, so **every row the roster's
gate is read on is met**. The report's line on the Editor's files names what a file holds now (the floor's levers, the
weapon roster, the gate boss's share and scales).

### 18.8 What the owner sees, the tests, the checks, and what Unity must run

**What the owner should feel in play** (with the roster, held for the owner's word; section 15.5 is the roster's own):

- **The Forge Warden and the Glass Regent stand longer and hit lighter.** The Warden walks out with 10 shares of its
  health for 8.5 (4,800 for 4,080 at a difficulty of 1.6): the careful fight about 4-5 s longer, P50 44 s with a human's
  hands (40 before), 47 s for the gate's frame-perfect pilot. The Regent with 11 for 7: about 10 s longer, P50 46.9 /
  49.5 s on the confirmation block (36.2 / 38.0 before), inside docs/41's 45-65 s for both heroes. Their marks read the
  same and land lighter - the slam 0.17 of the hero's maximum for 0.2, the lane 0.064 for 0.1 - and the hammer strikes
  at 0.85 and the rod at 0.64 of today's, so a fight costs about what it cost: the hero that reads the marks loses as
  much over the longer fight in lighter blows; the hero that stands at the Regent's feet keeps its bite (standing -0.31
  on the block).
- **Completion barely moves.** Against the roster alone, careful +0.16, first-card +0.62, standing +0.00 points on
  25601-28800; the clumsy cohort about a point lower (-1.08), most of it the floor's pit and horde in the longer fights.
  Rootmother Myrr (floor 3) and the finale are unchanged; the whole Descent is about 0.2 minutes longer (14.1 for the
  careful pilot).
- **No string changes** (docs/60 untouched); nothing in a menu, the save or the arena moves.

**The tests** that pinned the roster's gate numbers, changed, each with its reason:

- `FoundrySimulationSceneValueTests.TheFoundryFloorIsTheAsset` (EditMode, Unity only): floor 1's gate share and scales are
  the asset's 10, 0.85 and 0.85 and the simulation's levers, where it pinned "floor 1 sets none".
- `FoundrySimulationSceneValueTests.TheFoundrysSecondFloorIsTheAsset` (Unity only): floor 2's are 11 and 7 / 11 (the
  research's float) where it pinned 7 and none.
- `ClimbFloorContentTests.TheGateBossKeepsFloorOnesHealthAndFloorTwosHasItsClimbCancelled`, renamed
  `EachFloorsGateBossTakesItsFloorsShareOnTheClimbsTier` (Unity only): the Warden at 10 (4,800) and the Regent at 11
  (7,392) where it pinned 8.5 and 7 (4,080, 4,704); `FloorThreesGateBossTakesTheBossGrowthAndItsOwnShare` compares Myrr
  with floor 1's Warden, since the Regent at 11 now outweighs her.
- `FoundrySimulationTests.FloorTwosGateBossHasItsOwnShareAndFloorOnesIsUnchanged`, renamed
  `EachFloorsGateBossHasItsOwnShare`: floor 1's share is the floor's 10 now, floor 2's 11; the 8.5, 7 and 8.5 / 1.4 stay as
  what came before.
- `FoundrySimulationTests.EveryGateBossesBlowTakesItsFloorsScaleAndTheShippedFloorsTakeTheRules`, renamed
  `EveryGateBossesBlowTakesItsFloorsScale`: the shipped floors play their own scales (0.85, 7 / 11, none), and the
  run-for-run check of a scale of 1 against a floor's none moves to floor 3, the one floor that sets none.
- `FoundrySimulationTests.TheGateBossesOwnWeaponTakesItsFloorsScale`: the same for the weapon; its reference runs name a
  scale of 1 on floor 2, which sets its own.
- `FoundrySimulationTests.TheFloorIsPlayedThroughItsRoomsAndAccountedForWhole`: the Warden walks out at floor 1's own
  share (10), not WardenRule.GateHealthShare.
- `FoundrySimulationTests.TheShippedWardenIsTheGamesAndEveryWardenLeverMovesIt`: the shipped share is Floor_EmberHalls' 10.
- `FoundrySimulationTests.AStopInsideThePitsWarningStartsTheWarningOver`: runs through `GloamChain`, so `LegacyLevers`'
  floor 2 is the Regent at 7 - the game the fix was found and confirmed on, run for run as before.
- `WeaponRosterTests.TheShippedLeversPlayTheRosterWithItsGuaranteeAndLegacyIsTheOpenCatalogue`: `LegacyLevers` carries the
  gates the open catalogue was measured with (8.5 and 7, unscaled), the shipped levers C4's 10.
- `WeaponRosterTests.TheShippedLeversPlayTheConfirmedP3Saw8RunForRun`: its comment only - both sides play the shipped gates,
  so it holds the roster's own part.
- `WardenFlowTests.AFloorsBlowScaleTakesTheSlamDownInProportion` (PlayMode): its message only - the proof floor sets no
  scale; floors 1 and 2 scale theirs.

Added: `WeaponRosterTests.TheShippedLeversPlayTheConfirmedC4AndC5aRunForRun` - the shipped levers carry C4's and C5a's
floats bit for bit (floor 1's from the levers, floor 2's from `FoundryFloorTwo`) and play `c4~f2=11:blow:weapon` as the
research builds it (`GatesBeforeC4`, then each boss's share and its scales by the measured share over the new one) run
for run on seeds 25601 and 27207 of the C5a block: both heroes, the careful and clumsy cohorts with typical hands, the
whole climb through `GloamChain` - each floor's outcome, length, health, kills, its gate fight and what the boss's blow
and weapon took, the cards and each weapon's work.

**Checks.**

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **Başarılı (1248)**, none failed, with main merged up to
  583bb5a9 (its release-pipeline tests among them); 1,241 before that merge - 1,240 on the first merge and the one test this
  change adds. The default batch and the reproduction were read before it: main's merge touches nothing the simulation reads.
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings.
- No asset or `.meta` added (2,368 metas with main's merge, no GUID duplicated); two floor assets changed, three fields
  each at most.
- Parity: no shared arithmetic added - the scene and the simulation read the same values through the same bodies
  (`WardenRule.GateHealthShareOn`, `GateBlowScaleOn`, `BlowShare`, `GateWeaponScaleOn`, `GateWeaponMultiplier`).

**What Unity must run** (not run here: no Unity in a worktree). The two floor assets change what every foundry run
meets at floors 1 and 2's gates, so the roster's lists (15.6), the gate fight's (17.7) and 18.5's, with the floor, gate
and boss flow tests:

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "WeaponRosterTests;FoundryCohortTests;FoundrySimulationSceneValueTests;FoundrySimulationTests;ClimbFloorContentTests;WardenRuleTests;RegentRuleTests;MyrrRuleTests;FoundryGateTests;FoundryGateCallTests;FoundryMyrrTests;FoundryFloorThreeTests;FoundryFinaleTests;FoundrySkillsTests;FloorTests;EncounterTests;MapStartFloorTests;FloorThemeTests;WeaponContentTests;WeaponForgeTests;FullSlotRuleTests;OfferCategoryTests;OfferEngineTests;CategoryBookTests;WeaponLoadoutTests;WeaponBehaviorTests;WeaponEvolutionTests;UpgradeIconSetTests;EffectArtTests;PaintedCinderSawTests;GameFeelTests;LocalisationTableTests;LocalisationAssetTests;ProfileStoreTests;HeroSkillUnlockTests;ArenaBuildTests;RiftbladeSimulationTests;DescentSeedTests;AutopilotCohortTests;DifficultyTierTests"
pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "WeaponRosterFlowTests;HeroAndMapChoiceFlowTests;TurkishTierScreensTests;TurkishScreensTests;MapChoiceFlowTests;MapChoiceArenaEntryTests;TierChoiceFlowTests;CinderArcanistTests;RelicForgeFlowTests;PaintedScreensFlowTests;SkillForgeFlowTests;AnvilFlowTests;ArenaScreenTests;RunResultTests;WeaponLoadoutFlowTests;LoadoutHudFlowTests;UpgradeIconFlowTests;UpgradeFlowTests;ChoiceCardsFlowTests;PaintedChoiceCardFlowTests;ChoicePanelAllocationTests;RunFeedbackFlowTests;HeroFeelTests;EnemyFeelTests;SlotCueTests;FoundryActorDepthTests;FoundryElevationTests;DepthProofArrangementTests;FoundryRegionTests;GearRunStartTests;HordeFlowTests;StaffSplashTests;WardenFlowTests;GlassRegentFlowTests;MyrrFlowTests;GateBossFlowTests;GateHoldFlowTests;GateArrivalTests;BossFeelTests;BossBarkFlowTests;FloorFlowTests;FoundryDescentFlowTests;FoundryRunEndFlowTests;DescentFlowTests;IceFloorStartTests;PitEruptionFlowTests;DensityProofParityTests;SimulationParityTests"
```

The whole PlayMode suite is the safer gate, as 15.6 said: every foundry scene test plays the roster and now its gates.
What only Unity shows: the Warden's and the Regent's longer fights on a player's run, their lighter marks and strikes.
`HordePacingMeasurement` should be run again, so the parity table and the gate's Editor column read files that name the
gates they were measured with (18.7).

The data (outside the repository, this session's scratch folder; rerun with 18.5's and 18.7's commands): the default
batch before and after at both floor counts, the reproduction's CSVs.

## 19. Shipped (2026-12-06)

### 19.1 The owner's yes

On 2026-12-06 the owner said yes to the weapon roster as this document designs it - each hero its own signature weapon,
a shared pool, three fixed slots - with the two gate-fight companions confirmed for it: C4 (section 17.8, 19201-22400,
the Forge Warden at share 10 with its slam and hammer x 8.5 / 10) and C5a (section 18.6, 25601-28800, the Glass Regent at
share 11 with its lane and rod x 7 / 11). `roster-ready` (tip 1f358af0), held since 2026-12-05, is merged onto main
e2a884a6 (with lead-integrate-38's docs commit a7c64c26), so the roster is the shipped default:

- **The scene.** Every foundry run plays the roster and its crowd-weapon guarantee - a release build always (it reads no
  development file), the Editor and a development build unless `development/weapon-roster.txt`'s first line is `off`
  (section 15.1; `DevelopmentSwitchTests` holds a release build to `WeaponRoster()` true). Ilya unlocks on any clear of
  The Foundry and her card says "Clear The Foundry" / "Dökümhane katını temizle". `Floor_EmberHalls`:
  `_foundryGateHealthShare` 10, `_foundryGateBlowScale` and `_foundryGateWeaponScale` 0.85; `Floor_QuicksilverVaults`:
  11, 0.6363636 and 0.6363636 (`8.5f / 10f` and `7f / 11f` bit for bit, section 18.7). Myrr's floor and the finale as
  they were.
- **The simulation.** `FoundryLevers.WeaponRoster` and `CrowdWeaponGuarantee` true, the Warden's share and scales floor
  1's, `FoundryFloorTwo` floor 2's: the default batch, every cohort's levers and every research's `shipped` play the
  roster with C4 and C5a. `LegacyLevers` (the research's `legacy`) is the open catalogue with the gates before C4 - today's
  main without the roster, run for run (19.4).

### 19.2 What the merge resolved

main had moved 78 commits past `roster-ready`'s last merge of it (583bb5a9): the fairness bundle (docs/56 block
28801-32000), the relic words and the development hero label, the double-tap jump probe (docs/62 section 13), the open
map B0-B6b (docs/65, shelved behind `development/open-map.txt` and `FoundryLevers.OpenFloor`, both off) and the
Riftblade, Nix Vane (docs/46 "Built in the scene", behind `development/nix.txt`). Git merged every file but eight; each of
the eight keeps both sides (merge commit 857c0b73):

| File | main | `roster-ready` | Resolved |
|---|---|---|---|
| `Resources/Localisation/Strings.txt` | the Riftblade's rows and `hero.unlock_vaults_clear` ("the hint under the weapon roster's lever") | `hero.unlock_foundry_clear`'s note: the roster is every foundry run | both; `hero.unlock_vaults_clear`'s note says the roster is every foundry run too. No English or Turkish text changed |
| `Scripts/Content/HeroDefinition.cs` | `_unlockFloor` (the Riftblade's Quicksilver Vaults) in the unlock comment | the comment on the roster as the default | one comment with both |
| `Scripts/Content/HeroText.cs` | `UnlockHint`'s comment names the Riftblade's Vaults hint | the comment on the roster as the default | one comment with both; the code was main's (it merged) |
| `Scripts/Core/DevelopmentStart.cs` | the jump button's and the open map's switches above the roster's | the roster's comment: on unless "off" | main's two switches, then `roster-ready`'s comment and code |
| `Scripts/Core/WardenSlamService.cs` | `IsLandingBlow` and Phase Dash's `SlamTurned` on every boss's blow | the floor's blow scale (`WardenRule.BlowShare`) on every boss's blow | both: main's flag and event round the blow, the blow at the floor's scale (the simulation's slam merged the same two without a conflict) |
| `Tests/EditMode/DevelopmentSwitchTests.cs` | a release build reads no jump button, no open map, no Riftblade | a release build plays the roster (1f358af0) | both: `(false, true, false, false)` and main's three lines |
| `Tools/CombatChecks/WeaponRosterResearch.cs` | the fairness bundle's run columns (`reveal_s1_s`, `forge_strikes`, `forge_taken`) and `fair-before` | the gate fights' columns (sections 16-17) and the new names (18.7) | both; the CSV takes the gate columns, then the fairness bundle's (`paired_bootstrap.py` reads by name) |
| `docs/21` | the two entries of 2026-12-05 | the roster made ready (2026-12-05) | both, main's first |

After the merge one CombatChecks test failed, of 1,427: `OpenMapSimulationTests.TheOpenFloorsForgeHealsItsLeversShare`
(the shelved open floor, its lever on in the test). Its precondition - a Vanguard the open phase leaves under 0.85 of its
health on seed 11 - no longer holds under the roster (the phase leaves it at 0.91), so no Mend reaches the Warden and
the test reads nothing. It reads seed 9 now (0.71 of its health; the Warden met at 159 / 134 with
the 0.4 and the 0.1 Mend), the same claim (e814883b). The open map stays off and shelved; no other of its CombatChecks
tests moved (its PlayMode flows play it with its own switch, 19.6).

What survives, checked: the fairness bundle's files (`AbilityController`, `AbilityRuntime`, `HordeDirector`, the
simulation's skills) are main's byte for byte, and `fair-before`, `skill1-before` and `forge-before` still play (seeds
1-2, beside `shipped` and `aa-f1`); the
merged `legacy` plays today's main run for run (19.4); the Riftblade's bodies and switch are main's, and a release build
still reads no `nix.txt`.

### 19.3 The Riftblade on the roster (as built)

Section 3.3's rule, made exact for both sides (8b6c1418):

- **The scene.** `CombatSetup.Heroes` appends `Hero_Riftblade` behind `development/nix.txt` (docs/46), and
  `CombatSetup.RosterSignatures` now reads the heroes' starting weapons through `WeaponRoster.Signatures` - each once, in
  the roster's order. With `nix.txt` the signatures are the Sword, the Staff and the Daggers: the Vanguard's cards are its
  Sword, the Magma Mortar, the Forge Bow and the Cinder Saw, Ilya's her Staff and the same three; without it the Daggers are
  shared, as before. A release build never reads `nix.txt`, so players meet the two heroes and the Daggers in the pool.
- **The simulation.** `FoundryLevers.RiftbladeOnRoster` (off, as `nix.txt` is) puts the Riftblade on the simulation's
  roster (`DescentSimulation.RosterHeroes`), and `RosterSignaturesFor(levers)` reads its heroes' starting weapons through
  the same `WeaponRoster.Signatures`; `CatalogueFor` takes it. Off, the signatures are `RosterSignatures` (the Sword and
  the Staff), the very array as before: the default batch reads nothing new.
- **Nix's own runs** start with its Daggers in slot 0 and draw the Daggers, the Mortar, the Bow and the Saw (another
  hero's own never), whether or not the lever is on: the Daggers are its own weapon, which `WeaponRoster.Offers` always
  keeps. So the lever reads in the Vanguard's and Ilya's runs alone. Three shared weapons stay for two slots, the choice
  section 3.3 asked for (the Saw shipped with the roster).
- **The unlock.** Under the roster with `nix.txt` no card can hand the Vanguard or Ilya the Daggers, so a clear of the
  Quicksilver Vaults alone unlocks Nix (`HeroUnlock.UnlocksOnFoundryClear`, main's code) and its card says "Clear the
  Quicksilver Vaults" (`hero.unlock_vaults_clear`). A development build opens every hero, so this shows only in the hint.
- **The research.** `RiftbladeResearch` plays the game `nix.txt` puts on the phone (`RIFT_ON_ROSTER`, 1 by default: the
  Vanguard's and Ilya's rows without the Daggers; 0, as a release build plays them), and its weapon table lists the
  roster's weapons. docs/46's tables were read with the open catalogue, before this.
- **Tests.** `WeaponRosterTests.WithTheRiftbladeOnTheRosterTheDaggersAreItsOwnAndLeaveTheOthersCards` (the signatures'
  body, the lever, every hero's catalogue with and without it, `legacy` and the research's own signatures) and
  `TheRiftbladesRunsStartWithItsDaggersAndOnTheRosterNoOtherHeroMeetsThem` (seeds 1-3: Nix's runs alike with and without
  the lever, the Daggers in slot 0 from the first frame; seeds 1-4: no Daggers offered to or held by the Vanguard and
  Ilya with it); PlayMode `WeaponRosterFlowTests.WithTheRiftbladeOnTheRosterTheDaggersAreItsOwn` (`nix.txt` in the
  foundry: the scene's three heroes and signatures, the Vanguard's and Nix's catalogues against the simulation's with the
  lever, the guarantee on).

### 19.4 The re-read (exploration seeds; no block spent)

The merged default read three ways, each side built of its own sources in its own folder (`E:/roster-ship-a6c30`):
**merged** (this branch's code, 8b6c1418), **`roster-ready`** (1f358af0, the roster with C4 and C5a as held - the numbers
18.7 recorded) and **main** (a7c64c26's code, e2a884a6's: the open catalogue, no roster).

**The default batch** (docs/62 12.6's command: `FOUNDRY_SEEDS=200 FOUNDRY_LEVERS=0 FOUNDRY_COHORTS=1
FOUNDRY_REALISM=typical FOUNDRY_PARALLEL=12`, `FOUNDRY_FLOORS=2` and `4`, `FOUNDRY_EDITOR` an empty folder, filter
`FullyQualifiedName~FoundryBatchReport.TheFoundryFloorOverASeedBatch`). `roster-ready`'s batch is 18.7's "after" number
for number. Cleared, of 200 a hero (Vanguard + Ilya):

| Cohort | Floor 1: `roster-ready` / merged / main | Floors 1-2 | The whole climb, the finale walked out of |
|---|---|---|---|
| careful | 391 / 388 / 393 | 383 / 385 / 387 | 382 / **383** / 385 (merged 184 + 199) |
| standing | 379 / 381 / 369 | 365 / 367 / 337 | 361 / **365** / 318 (174 + 191) |
| first-card | 377 / 377 / 380 | 353 / 354 / 371 | 348 / **348** / 358 (155 + 193) |
| clumsy | 263 / 262 / 212 | 213 / 215 / 170 | 208 / **209** / 162 (75 + 134) |
| auto-farmer | 42 / 42 / 39 | 32 / 32 / 19 | 21 / **21** / 10 (5 + 16) |

Merged against `roster-ready`: no cohort moves more than 4 of 400 over the climb (seeds 1-200 move a cohort about 2.5
points, 10 runs, either way; 13.3). The fights, P50 of the felled ones, Vanguard / Ilya, typical hands, careful: the Forge
Warden 44 / 44 s on both (main 51 / 46), the Glass Regent 47 / 49 on both (main 49 / 46), Myrr 46 / 48 on both (main
62 / 60); the careful Descent 14.1 / 14.2 minutes on both (main 14.5 / 14.3), every cohort inside 13-16.

**The V0.1 gate** (`foundry-gate.md`, the Vanguard's floor 1, the careful pilot's frame-perfect batch):

| Row | `roster-ready` (18.7) | Merged | main (no roster) | Status, merged |
|---|---|---|---|---|
| Floor time (the autopilot) | 262 / 272 / 291 s; Ilya 260 / 271 / 287 | 262 / 271 / 290; Ilya the same | met | **met** |
| Combat uptime, engaged uptime, first combat | met | met (engaged 0.93 / 0.93 P50 for 0.92 / 0.93) | met | **met** |
| Three weapons with distinct roles | not met: Sword 11 / 6 / 26 a second, Staff 25 / 12 / 24, Daggers 4 / 35 / 0 | not met: Sword 11 / 6 / 26, Staff 24 / 12 / 24, Daggers 4 / 35 / 0 | met | not met, read as the roster's shape (15.7, 16.6) |
| One synergy | not met: 45.5 % / 49.5 % of clears evolve | not met: 45.5 % / 49.5 % | met (84.0 % / 83.5 %) | not met, read as the roster's shape (16.4) |
| Warden fight | met: Vanguard 37 / **47** / 64 s, Ilya 35 / 45 / 59 | Vanguard 37 / **46** / 64 s, Ilya 35 / 45 / 59 | met: 45 / 55 / 69, 41 / 49 / 60 | **met** |
| Warden felled within 5 s | 0 of 200 | 0 of 200 | 0 | **met** |
| Extract available | met | met | met | **met** |
| Clock at clear (reported) | P50 255 / 252 s, one Vanguard clear past 300 s | P50 254 / 252 s, none past 300 s | - | reported |

**Met 7, not met 2 - the same rows as `roster-ready`'s**, against main's met 9: every row the roster met still holds, and
the two it does not are the roster's shape the lead decided on (18.7). The Vanguard's Warden P50 moves 47 -> 46 s, still in
45-65 s; Ilya's stays at 45 (44.95 in 18.7, noted there as under the band's edge and read on the Vanguard).

**The exploration read, seeds 1-2000** (`WeaponRosterResearch`, four cohorts, both heroes, typical hands, the whole
climb; 16,000 runs an option; `pair.py` pairs two builds' CSVs run for run with `paired_bootstrap.py`'s bootstrap, both
heroes of a seed together, 10,000 resamples). Completion, then the paired change in points (90 % CI):

| Cohort | `roster-ready` | Merged | main (= merged `legacy`) | Merged vs `roster-ready` | Merged vs main | `roster-ready` vs main | Recorded (18.3: C5a on 1-2000, before the floor fixes) |
|---|---|---|---|---|---|---|---|
| clumsy | 51.38 % | 51.35 % | 38.10 % | **-0.03** (-0.40 to +0.35) | +13.25 (+11.22 to +15.20) | +13.28 (+11.28 to +15.20) | 51.55 % |
| careful | 96.10 % | 96.25 % | 96.17 % | **+0.15** (-0.07 to +0.38) | +0.07 (-0.65 to +0.80) | -0.07 (-0.82 to +0.65) | 96.03 % |
| first-card | 84.85 % | 84.85 % | 83.08 % | **+0.00** (-0.28 to +0.28) | +1.77 (+0.57 to +2.98) | +1.77 (+0.60 to +2.98) | 85.02 % |
| standing (reported) | 90.22 % | 90.53 % | 81.25 % | **+0.30** (+0.00 to +0.60) | +9.28 (+8.05 to +10.53) | +8.97 (+7.75 to +10.22) | 90.04 % |

- **Main survived the merge, run for run.** The merged `legacy` - the open catalogue with the gates before C4 - and main's
  `shipped`, each from its own build, are the same game: 16,000 of 16,000 runs alike in every one of the 46 columns the two
  CSVs share (each floor's outcome, the climb's seconds, the weapons, each weapon's offers, damage and kills, the fairness
  bundle's reveal seconds and forge strikes). So the fairness bundle, the open map's seam and the Riftblade's bodies play
  in the merged build exactly as on main, and what the merge adds is the roster with its companions.
- **Against `roster-ready`, nothing moves beyond the noise.** The paired change is narrow (SD per 400 seeds 2.4-4.0
  completions, against the whole-Descent A/A's 5.6-13.9, 18.3), and every gated cohort's CI holds zero: clumsy -0.03,
  careful +0.15, first-card +0.00. 77-83 % of a cohort's runs are alike in every shared column; the rest part where main's
  changes since 583bb5a9 reach them. The standing cohort's +0.30 (CI from +0.00) is the Vanguard's (+0.65; Ilya -0.05):
  the fairness bundle holds the Forge Burst's cooldown through the boss's reveal, and under the roster the Vanguard meets
  more of its reveals with skill 1 cooling (2.2 s a run for the careful pilot, 1.5 s under `legacy`; Ilya 0.1-0.2 s). The
  bundle's own exploration read under the open catalogue was careful +0.23, first-card +0.20, clumsy -0.07, standing +0.05
  (docs/56 section 10). The frozen horde struck no one at a forge in any run, as the bundle wants.
- **Against today's main without the roster**, the merged default reads what `roster-ready` read against the open
  catalogue: clumsy +13.25, standing +9.28, first-card +1.77 (CIs above zero: easings), careful +0.07. The chain of sections
  16.3, 17.8 and 18.3 on the older code sums to clumsy +13.07, standing +8.77, first-card +2.17, careful +0.00. By hero
  (merged against `legacy`): the Vanguard careful -2.85, first-card -3.85, standing +4.70, clumsy +10.35; Ilya +3.00,
  +7.40, +13.85, +16.15 - the roster's shape of section 15.5.
- **The recorded column** is 18.3's C5a (`c4` and its change) on the code before the floor fixes of 2026-12-04, which
  `roster-ready` carries; the two differ by those fixes (their own 1-2000 read: clumsy -0.30, careful -0.07, first-card
  +0.03, standing -0.07, docs/56 section 10).
- **Ilya's guard holds**: her Staff 40.9 % / the Mortar 39.8 % of her weapon damage where both are held, the Staff ahead
  in 69.6 % of her runs (`roster-ready` 40.9 / 39.8, 69.7 %; 18.6's block 41.2 / 39.6).
- **The fights** (careful, typical hands, P50 s, Vanguard / Ilya): the Forge Warden 44.1 / 44.1 (`roster-ready` the
  same; main 51.1 / 45.9), the Glass Regent 47.3 / 49.4 (47.2 / 49.4; main 49.4 / 46.1), Rootmother Myrr 46.7 / 47.6
  (46.9 / 47.5; main 62.6 / 59.3).

So **every V0.1 gate row the roster met still holds** (met 7: the floor time, the uptimes, the first combat, the Warden
fight, no Warden within 5 s, the extract), and **no cohort moved beyond the noise** against `roster-ready`: the clumsy,
careful and first-card changes sit well inside docs/56's bar (each point above -1.0, each lower bound above -1.5) and
their CIs hold zero; standing +0.30 is reported.

### 19.5 The ledger, and whether a confirmation is due

No block was read: every number above is on the exploration seeds 1-2000 (docs/56 rule 1), and the next fresh block is
still **32001**. docs/56 section 10 gets no row.

Each part of today's default was confirmed once on a fresh block against `shipped` on the code of its day: the roster
(`p3-saw8`, 14801-18000, against the open catalogue), C4 (19201-22400, against the roster), C5a (25601-28800, against C4),
the floor fixes (22401-25600) and the fairness bundle (28801-32000), the last two against the open catalogue. docs/56
asks a change to be confirmed once, paired against `shipped` on the same code; it has no rule that changes confirmed
apart be read again together, and none of these is changed by the merge (19.2, 19.4). So by docs/56's letter no fresh
confirmation is due. The one thing no block has read is the combination itself - the fairness bundle under the roster,
the roster on today's floors - and the exploration read finds nothing there: against `roster-ready` no gated cohort
moves beyond its noise, and the rest of today's main plays run for run (19.4). If the lead wants it read on a fresh
block (3,200 seeds: the roster is on from floor 1, docs/56 section 10), one read covers both - the roster with C4 and C5a
against `legacy`, and the fairness bundle under the roster against `fair-before`, beside the A/A; `fair-before` is the
read's one candidate, which the research's guard asks for:

```text
ROSTER_CONFIRM=32001-35200 FOUNDRY_FIRST_SEED=32001 FOUNDRY_SEEDS=3200 ROSTER_OPTIONS=legacy,shipped,aa-f1,fair-before \
  ROSTER_COHORTS=careful,standing,first-card,clumsy FOUNDRY_REALISM=typical FOUNDRY_OUT=<folder> \
  dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
python Tools/BalanceRule/paired_bootstrap.py <folder> 32001 35200
```

Its rows: "docs/63 15: the roster as shipped vs the open catalogue before the switch (`legacy`)" (shipped minus legacy),
"2026-12-05: skill 1 held through the reveal and the forge's frozen horde held vs before (`fair-before`)" and the A/A
`aa-f1`; docs/56 section 10 would then record 32001-35200 and the next fresh block 35201.

### 19.6 Tests, checks, and what Unity must run

- `dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false`: **Başarılı (1429)**, none failed: the merge's 1,427
  (1,426 green straight after it, 19.2's open-floor test the one) and the two tests 19.3 adds.
- `dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj -p:UnityLibrary=E:/MobileGame/Library -p:NuGetAudit=false`:
  0 errors, 0 warnings.
- No asset or `.meta` added: 2,416 metas, no GUID duplicated. The two floor assets are `roster-ready`'s.
- Parity: no shared arithmetic added. The signatures are one body (`WeaponRoster.Signatures`) for the scene and the
  simulation; no float is rounded to an integer anywhere this change touches.

**What Unity must run** (not run here: no Unity in a worktree). Section 18.8's lists - the roster's and its gates' - with
the Riftblade's (docs/46), the switches', the open map's changed test and its flows:

```text
pwsh -File Tools/Run-UnityTests.ps1 -Platform EditMode -SkipApk -Filter "WeaponRosterTests;DevelopmentSwitchTests;FoundrySimulationSceneValueTests;FoundrySimulationTests;FoundryCohortTests;ClimbFloorContentTests;WardenRuleTests;RegentRuleTests;MyrrRuleTests;FoundryGateTests;FoundryGateCallTests;FoundryMyrrTests;FoundryFloorThreeTests;FoundryFinaleTests;FoundrySkillsTests;FloorTests;EncounterTests;MapStartFloorTests;FloorThemeTests;WeaponContentTests;WeaponForgeTests;FullSlotRuleTests;OfferCategoryTests;OfferEngineTests;CategoryBookTests;WeaponLoadoutTests;WeaponBehaviorTests;WeaponEvolutionTests;UpgradeIconSetTests;EffectArtTests;PaintedCinderSawTests;GameFeelTests;LocalisationTableTests;LocalisationAssetTests;LocalisationTests;ProfileStoreTests;HeroSkillUnlockTests;ArenaBuildTests;RiftbladeSimulationTests;BleedRuleTests;MomentumRuleTests;PhaseDashTests;HeroSkillRuleTests;RunTelemetryTests;CombatStateTests;DescentSeedTests;AutopilotCohortTests;DifficultyTierTests;OpenMapSimulationTests;OpenMapRunTests;OutworksSimulationTests"
pwsh -File Tools/Run-UnityTests.ps1 -Platform PlayMode -SkipApk -Filter "AbilityFlowTests;WeaponRosterFlowTests;RiftbladeFlowTests;HeroAndMapChoiceFlowTests;MapChoiceFlowTests;MapChoiceArenaEntryTests;TierChoiceFlowTests;TurkishTierScreensTests;TurkishScreensTests;CinderArcanistTests;CinderArcanistAnimationTests;RelicForgeFlowTests;PaintedScreensFlowTests;SkillForgeFlowTests;AnvilFlowTests;ArenaScreenTests;RunResultTests;WeaponLoadoutFlowTests;LoadoutHudFlowTests;UpgradeIconFlowTests;UpgradeFlowTests;ChoiceCardsFlowTests;PaintedChoiceCardFlowTests;ChoicePanelAllocationTests;RunFeedbackFlowTests;HeroFeelTests;EnemyFeelTests;SlotCueTests;FoundryActorDepthTests;FoundryElevationTests;DepthProofArrangementTests;FoundryRegionTests;GearRunStartTests;HordeFlowTests;HordeBodyPoolTests;StaffSplashTests;HeroSkillsFlowTests;WardenFlowTests;GlassRegentFlowTests;MyrrFlowTests;GateBossFlowTests;GateHoldFlowTests;GateArrivalTests;BossFeelTests;BossBarkFlowTests;FloorFlowTests;FoundryDescentFlowTests;FoundryRunEndFlowTests;DescentFlowTests;IceFloorStartTests;PitEruptionFlowTests;DensityProofParityTests;SimulationParityTests;TelemetryFlowTests;CombatSceneTests;OutworksFlowTests;OutworksJumpFlowTests;OpenMapFlowTests;OpenMapObjectivesFlowTests"
```

The whole PlayMode suite is the safer gate, as 15.6 and 18.8 said: every foundry scene test now plays the roster and its
gates, and main's tests written since 583bb5a9 (the fairness bundle's, the Riftblade's, the open map's) were last run
under the open catalogue - a flow that takes new weapons from the offers or pins a gate fight's length may read the roster
for the first time. `HordeBodyPoolTests` hangs when run alone (docs/21, 2026-12-05); here it runs behind fixtures that load
Gameplay. What only Unity shows: the roster's cards and the Saw on a player's run, Ilya's "Clear The Foundry", the longer
Warden and Regent fights, and with `nix.txt` the Vanguard's cards without the Daggers. `HordePacingMeasurement` should be
run again (18.7). The APK is docs/23's, the lead's.

**The data** (outside the repository, `E:/roster-ship-a6c30`): the three source trees as built (`src-merged` at 8b6c1418's
code, `src-rr` at 1f358af0, `src-main` at a7c64c26), the default batches (`out/batch-<side>-f2`, `-f4`), the reads
(`out/read-merged`, `out/read-rr`, `out/read-main`), and `pair.py`, which pairs two reads' CSVs run for run as
`paired_bootstrap.py` pairs options within one.

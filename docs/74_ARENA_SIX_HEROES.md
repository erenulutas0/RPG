# 74 - The arena for six heroes (2026-12-15)

docs/73 task 23. The arena's duel core (`Assets/_Project/Scripts/Arena/`) knows two heroes, the Vanguard and Ilya, and three
weapons. The game has four more heroes behind switches: Nix Vane with the Riftblade (docs/46), and Orr Bramm with the Cinder Saw, Tess
Coil with the Magma Mortar and Sable Quill with the Forge Bow (docs/69). This page is 23a, the design. 23b builds the core, 23c
balances it and 23d puts it on the server.

**Since 2026-12-23 the six heroes' arena is every player's: section 15 says what shipped.** The rest is as it was written.

**Nothing that plays today moves.** `ArenaRules.Current` stays version 2, hash `1AF9F58A1ED37422`, and the 50-match fingerprint stays
`0E7077FD7DB78B0E`. The six heroes are a second, sealed table beside it: `ArenaRules.SixHeroes`, with its own version and hash. Only
tests and research ask for it until the lead decides otherwise. The duel core gains new skill kinds, passives and log events. A match
under `Current` never reaches them, so its events, its fingerprint and its replay stay as they are. 23b pins that with the existing
50-match fingerprint test and with a new pin for the new table.

The numbers below are the game's own, read from code (`Scripts/Combat/*Rule.cs`, `HeroKits.cs`, `AbilityController.cs`, the
`Data/Weapons` and `Data/Abilities` assets and `Resources/DevelopmentHeroes`). Where docs/46 or docs/69 say otherwise, the code wins,
and the difference is named.

## 1. The lane, and how a run's rule becomes a duel's

The duel's frame is unchanged (`DuelRules`): 60 ticks a second, milli-points, milli-units, a lane with walls at ±6 u, entry at
±4 u, best of three. Every translation follows four rules.

1. **Integers only, in the core's units.** A share is per mille, a time is ticks and a distance is milli-units. Where the game
   multiplies by a float (Retort's ×8, a 1.6× clock), the duel uses the integer that equals it exactly (8000 ‰, 1600 ‰). Where no
   integer equals it, the duel uses the nearest one and the table says which (Bastion's walk, 0.85 × 50 = 42.5, becomes 42).
2. **One foe.** A rule that picks among enemies, such as "the heaviest elite", "the densest point" or "the nearest", picks the foe.
   A rule that hits "every enemy within r" hits the foe when it is within r. A rule that needs a second enemy, such as Conductive's
   arcs or a splash beside the target, has nothing to strike. Section 6 says what stands in for each such rule and why.
3. **Walk speeds.** These keep the arena's convention: factor 1.0 is 50 milli-units a tick (3 u/s; the foundry's 3.5 u/s is the
   same 1.0 at its floor pace). A hero's walk factor scales that.
4. **Skills** keep their cooldowns. They play at the arena's rank (III, +12 %, `ArenaRules.SkillRank`). The rank grows each skill's
   own number as it grows today's six: a blow's damage, Mirror Riposte's wound (600 to 672 ‰), Molten Guard's armour (+200 to
   +224, so the plate reads 235 / 335 = 7,014), and Overclock's bonus, not its whole clock (+600 to +672 ‰, a clock of 1.672). The
   tables below give the rank-I numbers. Skills start at half their cooldown plus up to a second, as today. A skill's damage scales with the build as Burst, Rush and Vent do today (DuelCore's
   `SkillDamage`).

## 2. Nix Vane - the Riftblade

| Part | The game | In the lane |
|---|---|---|
| Health | 85 | 85,000 |
| Walk | 1.0 | 50 a tick |
| Weapon | the Daggers at the foundry's numbers: 7 every 0.3 s, a rhythm crit every 3rd strike ×2; reach 1.8 + 0.4 in Nix's hands (`RiftbladeReachRule`) | the arena's Daggers (7,000, 18 ticks, every 3rd ×2) with a hero reach bonus of 400 (new `ArenaHero.ReachBonus`, 0 for everyone else) |
| Passive: Quicksilver Stride | after 2.5 u walked, and 1.2 s since the last, the Daggers' next strike is a primed crit ×2; a rhythm crit does not spend it; Phase Dash's travel counts (`MomentumRule`) | the same: a counter of milli-units actually moved (a step, a dash, never a push) and a 72-tick clock; primed is a flag the next strike spends unless it is already a rhythm crit |
| Bleed | every Daggers crit (rhythm, rolled or primed) opens a wound of 60 % of the crit's landing on the struck foe; wounds pool, and each new one resets the bleed to six ticks of 0.5 s; the pool is paid evenly over the ticks left (`BleedRule`) | the same: a pool in milli-points, 6 payments 30 ticks apart, each `pool / payments left`, rounded down, with the last payment taking the rest |
| Skill 1: Phase Dash (cd 9 s) | 3 u in 0.2 s along the stick, then a 0.3 s guard from the first step that turns every hit away; a full dash primes the stride | new kind **Dash**: 3,000 in 12 ticks; a 1000 ‰ guard for 18 ticks from the first step; the distance counts for the stride. Toward the foe when it stands beyond the Daggers' reach + 1 u (closing in); otherwise out of reach, away from it, when at hand as a guard is used (careful: under 70 % health; bold: whenever), and the walk back in primes the stride. (23b found that a dash used only to close in was never pressed: by the time it was ready, Nix stood at hand.) |
| Skill 2: Quicksilver Flurry (cd 20 s) | for 3 s every Daggers strike takes the primed crit ×2 (so every strike opens a wound) | new kind **Flurry**: 180 ticks during which every strike is primed. Policy: press with the foe in reach |
| Skill 3: Mirror Riposte (cd 18 s) | for 1.2 s every hit is turned away and the striker takes a wound of 60 % of the blow as it was before it was turned; a hit under both the dash's guard and the riposte counts as the dash's | new kind **Riposte**: 72 ticks of a 1000 ‰ guard; each blow turned opens a 600 ‰ wound on its striker. Policy: careful presses at hand under 70 % health (as the guard does today); bold presses at hand |

**Lost:** only the ×2 on elites, which has no meaning in a duel.

## 3. Orr Bramm - the Bastion

| Part | The game | In the lane |
|---|---|---|
| Health | 130 | 130,000 |
| Walk | 0.85 | 42 a tick (0.84; 42.5 has no integer) |
| Plate | armour 11, reduction 11 / 111 = 9.9 % (docs/69 §2.1 says 25; the lead trimmed it to 11 on 2026-12-07) | a hero armour of 990 (per 10,000, the core's armour unit), combined with a gear armour line as `1 - (1 - gear)(1 - plate)` |
| Weapon: Cinder Saw | 8 every 0.2 s, reach 2.0, an aura that strikes every enemy within 2.0, no crit | new pattern **Aura**: 8,000 every 12 ticks on the foe within 2,000. It takes the arena's base crit like every weapon (`DuelRules.BaseCritPermille`; the run's saw has none: 23c reads what that is worth) |
| Passive: Retort | what armour prevents is banked; at 4 banked, the Saw's next strike flares for bank × 8 on everything in its circle and the bank empties | the same: the bank holds milli-points prevented by the plate and Molten Guard (not by a gear armour line); at 4,000 the next Saw strike adds bank × 8 on the foe |
| Skill 1: Molten Guard (cd 12 s) | +200 armour for 3 s: 211 armour, 67.8 % | new kind **ArmourGuard**: for 180 ticks the plate reads 211 / 311 = 6,784 (rounded down); what it prevents is banked |
| Skill 2: Groundbreak (cd 16 s) | every enemy within 2.5 takes 15 (scaled) + the whole bank × 8, the bank cashed (not a flare); daze 1 s | new kind **Groundbreak**: 15,000 scaled + bank × 8 on the foe within 2,500, the bank emptied, a 60-tick daze (the existing Daze) |
| Skill 3: Halo Cast (cd 14 s) | 32 (scaled) on every enemy within 0.9 of a 5 u line, aimed at the heaviest elite between the weapon's reach and 5 u | new kind **Line**: 32,000 scaled on the foe within 5,000. Policy: press when the foe is within 5,000 |

**Lost:** the aura's and the flare's other enemies, the "heaviest elite" aim, and the pilot's crowd triggers (`HoldsGround`,
`GuardCrowd`). The duel's careful policy reads health instead: Molten Guard at hand under 70 %, as Iron Resolve is today.

## 4. Tess Coil - the Voltwright

| Part | The game | In the lane |
|---|---|---|
| Health | 80 | 80,000 |
| Walk | 1.0 | 50 a tick |
| Weapon: Magma Mortar | 34 every 1.8 s, reach 4, kites, an area blast of 2.5 around the target | 34,000 every 108 ticks, reach 4,000, kites (the arena's backpedal), pattern Area |
| Passive: Conductive | after each shell, 2 arcs of 50 % of its landing jump to enemies within 3 u of a conductor, never to one already struck | **a stand-in** (section 6): after each shell, one arc of 250 ‰ of its landing on the foe, as a separate blow |
| Skill 1: Overclock (cd 16 s) | for 4 s every weapon clock ticks ×1.6 (the Mortar every 1.125 s); arcs +2 | new kind **Overclock**: 240 ticks of the weapon clock at 1,600 ‰; the stand-in's arc count +1 while it lasts |
| Skill 2: Barrage (cd 12 s) | 3 shells × 34 (scaled), all at once, on the densest point within 4 | new kind **Barrage**: 3 blows of 34,000 scaled on the foe within 4,000, each a separate Hit event |
| Skill 3: Coil Anchor (cd 20 s) | a 2.5 u zone at her feet for 5 s; every 0.5 s from the press (10 ticks in all) every enemy inside is slowed 35 % and takes 4 (scaled, fixed at the press) | new kind **Zone**: a zone at her position for 300 ticks; every 30 ticks from the press, a foe within 2,500 of it is slowed 350 ‰ until the next tick and takes 4,000 scaled at the press. Policy: press when the foe is within 2,500 |

The slots follow the code: skill 2 is Barrage and skill 3 is Coil Anchor. docs/69 §3.2-3.3 had Coil Anchor second and Ground Out
third; Ground Out failed its measurement and was never built.

## 5. Sable Quill - the Beaconkeeper

| Part | The game | In the lane |
|---|---|---|
| Health | 90 | 90,000 |
| Walk | 1.0 | 50 a tick |
| Weapon: Forge Bow | 25 every 1.2 s, reach 5, kites, a rhythm crit every 4th shot ×2 | 25,000 every 72 ticks, reach 5,000, kites, DirectHit, every 4th ×2 |
| Passive: Beacon | the Bow aims at the heaviest elite; Kindle: each shot on the same target as the last adds a stack (4 at most), each worth 15 % of the shot's landing, dealt after it; a new target resets | the aim is moot (one foe). Kindle in full: shot 1 is 0 stacks and shot 5 onward is 4, each stack 150 ‰ of the landing (crit included) as a separate blow after the strike. A new round resets the stacks |
| Skill 1: Signal Flare (cd 12 s) | 25 (scaled) to the heaviest within 7, 10 to others within 2 of it; the target is marked for 5 s: her weapon's landings on it deal +30 % (the kindle's extra too) | new kind **Flare**: 25,000 scaled on the foe within 7,000; a mark for 300 ticks: her strikes and kindles on it deal 1,300 ‰. One mark at a time |
| Skill 2: Piercing Volley (cd 14 s) | 62.5 (scaled) to every enemy within 0.6 of a 7 u line | kind **Line**: 62,500 scaled on the foe within 7,000 |
| Skill 3: Scatter Shot (cd 16 s) | every enemy within 3 takes 25 (scaled) and is slowed 50 % for 2 s | new kind **Scatter**: 25,000 scaled on the foe within 3,000 and a 500 ‰ slow for 120 ticks (the existing slow) |

**Lost:** the heaviest-target aims, the Flare's 10 on others within 2, and the Volley's pierce.

## 6. What stands in for a crowd

| Rule | Why it is empty in a duel | Stand-in | Why this one |
|---|---|---|---|
| Conductive's arcs (2 × 50 %, +2 in Overclock) | they jump to other enemies, never to one already struck | one arc of 250 ‰ on the foe after each shell; one more under Overclock | It keeps the shape a player knows, a shell and then a crackle, and gives Overclock its double meaning. At a quarter of one arc it is worth what the rule pays against a crowd of one and a half. It is a number in the table (`ArcPermille`, `ArcsOverclocked`), and 23c may move it. Removing it entirely would leave Tess's identity to a single slow weapon |
| The Saw's aura and Retort's flare "on everything in the circle" | one foe | the foe within the circle | the single target is the duel's whole crowd |
| The Flare's 10 on others; the Volley's pierce; the Mortar's and Barrage's blast | one foe | nothing | the main blow is kept whole; the splash would only double-count the same foe |
| "The heaviest elite", "the densest point", "the nearest" | one foe | the foe | - |
| The pilot's crowd triggers (`GuardCrowd`, `OverclockCrowd`, `FlareCrowd`, Barrage's crowd of 4) | no crowd | the duel's careful and bold policies (DuelRules: at hand and 70 % health, or the foe within reach) | the duel already has a policy per skill kind; the new kinds take the nearest existing one, per section 7 |

## 7. The core's new kinds and events

**Weapon pattern:** `Aura`. It strikes the foe within reach, and there are no rhythm crits.

**Hero fields:**
- `ReachBonus`: milli-units added to the weapon's reach.
- `Armour`: per 10,000, the plate.
- `Passive`: none, Stride, Retort, Conductive or Kindle.

All are hashed into the table. The Vanguard and Ilya keep 0 and none, so `Current`'s hash is untouched only if the new fields are
hashed for the new table alone. 23b does exactly that: `ComputeHash` mixes them in only when the table's version is the six-hero
version, so version 2's hash input is byte-for-byte today's.

**Skill kinds:**

| Kind | Who | Careful | Bold |
|---|---|---|---|
| Dash | Phase Dash | foe beyond reach + 1 u (in), or at hand under 70 % (out) | foe beyond reach + 1 u (in), or at hand (out) |
| Flurry | Quicksilver Flurry | foe in reach | same |
| Riposte | Mirror Riposte | at hand, under 70 % health | at hand |
| ArmourGuard | Molten Guard | at hand, under 70 % health | at hand |
| Groundbreak | Groundbreak | foe within radius | same |
| Line | Halo Cast, Piercing Volley | foe within the line's length | same |
| Overclock | Overclock | foe in the weapon's reach | same |
| Barrage | Barrage | foe within reach | same |
| Zone | Coil Anchor | foe within the zone's radius | same |
| Flare | Signal Flare | foe within 7,000 | same |
| Scatter | Scatter Shot | foe within radius | same |

**Log events.** These are added after `RoundEnd`, with `DuelLog.SchemaVersion` bumped. An old log never holds them, and an old
reader refuses a log of the new schema rather than misdrawing it.

| Event | Fields | What the view draws |
|---|---|---|
| `Primed` | Side | the stride's glint on Nix |
| `Wound` | Side (the bleeder's foe), Value (pool after) | a wound opened |
| `Bleed` | Side (whose wound), Value (paid), Extra (ward absorbed) | a bleed payment, as Burn |
| `Turned` | Side (who turned it), Effect (dash or riposte) | a blow turned away |
| `Retort` | Side, Value (bank after) | the bank's gauge; a flare is a Hit with Effect Retort |
| `Zone` | Side, Aux (position) | the anchor's ring; each tick a Hit |
| `Mark` | Side (marked), Value (ticks) | the beacon's mark |
| `Kindle` | Side, Value (stacks) | the kindle's stacks; its extra is a Hit with Effect Kindle |

An arc is a Hit with Effect Conductive. Barrage is three Hits. Overclock is a Skill with its lasting ticks, like a guard.

**The replay.** `DuelReplay` plays the log by itself (docs/55 2.1). It needs each new event and nothing it cannot read from the
log. A bleed's or a zone's tick carries its own amount, so the view never re-derives a number. 23b's tests:
- **Replay from itself:** every one of 2,000 matches under the new table replays its health curve from the log alone, and the
  result is byte-identical to the core's.
- **Sequential equals parallel:** the 50-match batch run on one thread and on many gives the same fingerprint.
- **A pin:** the new table's version, hash and 50-match fingerprint, so a change without a bump fails, as `ArenaBuildTests`
  does for `Current`.

## 8. What 23c balances, and the knobs it may turn

- **Knobs:** each new hero's `DamagePermille` (today's two are 859 and 1000), Nix's Daggers coefficient (the Vanguard's Daggers
  carry 784), the Conductive stand-in's `ArcPermille`, and the ranked line values only if a line becomes a must-pick.
- **Goals:** docs/55 10.4. Every pair of identities within 45-55 %. No build above 60 %. No line type a must-pick. Fights of
  20-40 s.
- **Method:** search seeds 1-400, report on 1-2000, and confirm once on 2001-4000 at the end. Where a goal is not met, show by
  how much and stop turning.

## 9. For the lead

- The six-hero table's version is **3**. If `Current` ever takes the six heroes, it becomes that version, and the version
  number already tells a match which table fought it.
- `Current` never calls a new path: every new branch in `DuelCore` is guarded by a hero field, a skill kind or a passive that
  version 2's table does not have. 23b proves it with the unchanged 50-match fingerprint and the unchanged rules hash.
- docs/69 §2.1's plate of 25 and §3.2's skill order are stale against the code (11; Barrage second). I did not edit docs/69. Its
  owner may.
- **The Conductive stand-in is my choice.** The easier one to undo is to remove it (`ArcPermille` 0) and leave Tess's balance to
  her coefficient. 23c reads both.

## 10. The balance (23c, 2026-12-15)

**Section 14 replaces Nix's numbers here** (2026-12-22): her bleed was not the game's. Her coefficient is 1.044, and all eight
identities now stand within 45-55 % of the field.

`Tools/CombatChecks/ArenaSixHeroesResearch.Calibrate` runs docs/55 10.4's calibration loop over 8 identities:
- the Vanguard with the Sword, the Staff and the Daggers;
- Ilya with the Staff;
- Nix with the Daggers;
- Orr with the Cinder Saw;
- Tess with the Magma Mortar;
- Sable with the Forge Bow.

Each identity's ranked builds (line types x policy, 180 in all) play against opponents drawn per seed. The opponent is first
an identity, drawn evenly, then one of its builds. The four new heroes' damage coefficients are the knobs. The shipped
identities keep theirs (the Staff 1.023, the Daggers 0.784, Ilya 0.859), so they are the reference.

The seeds: the search ran on 1-400, the report on 1-2000, and the confirmation once, at the end, on 2001-4000. A run of
everything takes about 2 minutes on 9 threads:

    ARENA_SIX_CONFIRM=1 ARENA_PARALLEL=9 ARENA_OUT=<folder> dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false \
      --filter "FullyQualifiedName~ArenaSixHeroesResearch.Calibrate"

### What 23c changed in the core first

At 1.000 the Bastion won 94 % against the field. He still won 94 % with his damage coefficient at 0.10. The reason: Retort's
flare and Groundbreak's banked part were not scaled by the side's coefficient. The arena's rule is that every point a side
deals scales with its coefficient and its damage bonus (`DuelCore`'s strikes, skills and burn). Three amounts now follow
that rule through `Side.DamageScale`:
- Retort's flare;
- the banked part of Groundbreak;
- Mirror Riposte's wound.

The loop itself also changed. The new heroes started between 9 % and 94 %. They counter one another, so ArenaBalanceResearch's
additive step oscillated. The loop now takes a damped multiplicative step, at most 15 % a pass, halved each time an identity
crosses even.

### The coefficients

| Hero | Before | Calibrated |
|---|---|---|
| Nix (Riftblade) | 1.000 | **1.082** |
| Orr (Bastion) | 1.000 | **0.175** |
| Tess (Voltwright) | 1.000 | **0.922** |
| Sable (Beaconkeeper) | 1.000 | **0.619** |

The loop ends in a two-step cycle within about 1 % of these values (Nix 1.072-1.083, Orr 0.173-0.175, Tess 0.922-0.931,
Sable 0.619-0.625). It stops there; the table takes the first step.

### The goals, on seeds 1-2000 (the confirmation on 2001-4000 reads the same within a point)

| A \ B | V+Sword | V+Staff | V+Daggers | Ilya | Nix | Orr | Tess | Sable | A vs the field | Round P50 / P90 s |
|---|---|---|---|---|---|---|---|---|---|---|
| Vanguard + Sword | 50.2 | 50.2 | 48.9 | 51.1 | 65.4 | 57.5 | 44.8 | 15.2 | 48.0 | 26.1 / 42.7 |
| Vanguard + Staff | 50.1 | 50.5 | 49.2 | 47.4 | 73.6 | 59.2 | 47.0 | 19.3 | 49.6 | 25.9 / 42.5 |
| Vanguard + Daggers | 52.0 | 49.6 | 50.2 | 47.1 | 51.7 | 57.6 | 38.1 | 9.9 | 44.5 | 26.2 / 42.9 |
| Ilya + Staff | 51.0 | 51.4 | 53.1 | 49.1 | 65.1 | 49.4 | 62.7 | 74.0 | 57.0 | 20.9 / 31.3 |
| Nix + Daggers | 33.7 | 25.0 | 49.0 | 33.8 | 48.3 | 34.2 | 68.9 | 67.6 | 45.1 | 20.8 / 32.4 |
| Orr + Cinder Saw | 40.7 | 40.2 | 43.5 | 49.9 | 65.1 | 49.6 | 35.9 | 82.0 | 50.8 | 38.3 / 55.4 |
| Tess + Magma Mortar | 56.7 | 52.4 | 60.7 | 36.7 | 31.4 | 63.8 | 49.8 | 74.1 | 53.3 | 18.6 / 24.3 |
| Sable + Forge Bow | 85.7 | 80.8 | 89.5 | 24.7 | 30.8 | 17.8 | 26.8 | 49.8 | 51.1 | 21.4 / 30.3 |

| Goal (docs/55 10.4) | Met? | By how much it is missed |
|---|---|---|
| Every pair of identities within 45-55 % | **no: 19 of 28 pairs outside** | It is the new heroes against everyone; the shipped four stay within 47-53 % of each other. Every identity's mean against the field is 44.5-57.0 %. The new heroes are a **rock-paper-scissors**: Sable takes 81-90 % of the Vanguard's melee and loses 75-82 % to Ilya, Nix and Orr. No single coefficient fixes a counter |
| No build above 60 % | **no: the best is 87 %** | It is Orr + Cinder Saw, damage/health/armour, bold. Orr's builds spread from about 15 % to 87 % while his mean is 50.8 %: his policy and lines matter far more than anyone else's |
| No line type a must-pick | **yes** | Carriers against non-carriers differ by -2.8 to +1.5 points |
| Fights of 20-40 s | **partly** | The P50 is inside for six of eight. Orr's is 38 s with a P90 of 55 s (his plate and 130 health make long fights). Tess's is 18.6 s and the Vanguard's P90 is 42-43 s |

The Conductive stand-in: with the arc at 0, Tess wins 9.2 % against the field; at 250 ‰, 53.3 %. Removing it is not neutral.
Without it, Tess has no answer to anyone, so it stays at 250.

### What would move the misses (proposed, not applied: "stop turning the knob")

1. **Orr's health (`HealthPermille`), not his damage.** At 0.175 his damage is already a fifth of anyone's. He wins by not
   dying: 130 health × 8, plate, Molten Guard. A health coefficient near 0.75 with his damage back near 0.5 is the next loop
   to run. ArenaHero has the knob; this list did not allow turning it.
2. **Sable against melee.** She kites at reach 5 with a backpedal of 600 ‰, so a melee hero rarely closes. A ranged weapon's
   reach longer than the Staff's 2.4 needs a lane rule, for example a slower backpedal for reach above 4, or a reach cap in
   the duel. This is a rule change for the lead, not a coefficient.
3. **Orr's policy spread.** The bold Orr lets Molten Guard run whenever the foe is at hand. A cooldown that long held for
   the careful case only (as Iron Resolve is) would narrow his builds.


## 11. The shared weapons in the lane (tasks 37 and 41)

**Section 14 replaces Nix's numbers and both tables' pins here** (2026-12-22).

**The table.** `ArenaRules.SharedWeapons` is version 4: the six-hero table with docs/70's three shared weapons, which every hero carries
beside its own. Task 37 built it (2026-12-16). The lead's review of it found three faults: every new hero's passive fired on any weapon,
the Anvil's pin was a stun-lock, and a v4 log broke the server's compact codec. Task 41 (2026-12-17) fixed them and calibrated the table.
Table v4 is research and ships nothing.

**The pins.**

| Table | Hash | Pinned batch's fingerprint | Note |
|---|---|---|---|
| v2 (`Current`) | `1AF9F58A1ED37422` | `0E7077FD7DB78B0E` | untouched |
| v3 (`SixHeroes`) | `B3DD934090CEF616` | `4EEDE88DEB400A8A` | untouched (see (b)) |
| v4 (`SharedWeapons`), task 37 | `4359E1413B84A061` | `03CA26B966743D4E` | |
| v4, task 41 | `072A45A363A33FE6` | `063032336B54B993` | |
| v4, the pin fix (2026-12-17) | **`072A45A363A33FE6`** | **`070343BD7FA4253A`** | re-pinned in `ArenaSharedWeaponsTests` |

**The weapons.**
- **The Gravity Anvil:** a blast, 48 every 1.8 s at 3.5, whose blow **pins**. The foe is dazed for 0.25 s (`DuelRules.PinDazeTicks`, 15
  ticks), then is immune to the pin for 1.8 s (`PinImmuneTicks`, 108 ticks, counted from the pin's end). Both values are hashed into v4
  alone. With no attack-speed line, every other blow pins. Task 37 used the game's 0.8 s on every blow (`GravityAnvilRule.DazeSeconds`),
  which held a lone foe still 44 % of the time. The game never pins a gate boss (`DazeOn`), and the lead's pin is closer to that.
  **The pin fix (2026-12-17):** the weapon's blow is queued before the skills, so when Groundbreak lands in the pin's tick its
  longer daze replaced the pin but left `PendingPin` set, and the foe was immune for 123 ticks with no pin logged. A daze that replaces
  a pending pin now clears it (`DuelCore.Control`; test `ALongerDazeOverThePinLeavesTheFoeOpenToTheNextPin`). The table's hash holds;
  the pinned batch's fingerprint moved from `063032336B54B993` to `070343BD7FA4253A`. v2 and v3 have no pin and do not move.
- **Ember Mines:** a field on the lane. A ready weapon with the foe within 2.4 lays a mine **at the foe's place** (task 41: the lane's
  "step on it"). The mine arms after 0.3 s and bursts with the foe within 0.8, for the weapon's damage, never critical. It lies at most
  6 s, and eight lie at once. Task 37 laid it 1.6 from the wielder, as `EmberMineRule`'s ring does, and a kiting foe never stood on it.
  `MineRingMilli` is gone. The log's `MineLaid` carries the place; the burst is a Hit with effect `Mines`.
- **The Searing Lance:** a heavy blow, 40 every 1.6 s at 4; it kites. Its line and its +50 % on elites have nothing to strike with one
  foe and no elite, so the lane plays the blow alone. Unchanged.

**What task 41 changed (docs/73 task 41, the lead's decisions).**
- **(a) A new hero's passive and its reach bonus ride on its own weapon alone,** as in the game (`RiftbladeReachRule`, `MomentumRule`,
  `BleedRule`, `BastionKit`, `VoltwrightKit`, `BeaconkeeperKit`). `ArenaWeapon.Shared` marks the three weapons and is hashed into v4
  alone; `ArenaFighter.OwnWeapon` and `ArenaFighter.Reach` read it. With a shared weapon:
  - Nix's +0.4 reach is gone, the stride primes nothing, Quicksilver Flurry primes nothing, and a crit opens no wound. Mirror Riposte's
    wounds stay: the riposte is a skill.
  - Orr's flare does not fire. His bank still fills and Groundbreak still cashes it, as the game's `BastionKit` banks every hit.
  - Tess's arcs do not fire.
  - Sable's kindle does not fire. Signal Flare's mark holds on every weapon, as the game's `BeaconkeeperKit` marks every weapon she
    carries.
- **(b) The pin**, as above. Also, **a blow turned away (Phase Dash's guard, Mirror Riposte) neither pins, nor dazes, nor slows.** This
  covers Shield Rush, Groundbreak, Scatter Shot, a Coil Anchor tick and the Anvil. Each such effect now rides on its blow (`DuelCore`'s
  `Blow.Stun`, `Pin`, `SlowTicks`) and settles only when the blow lands unturned. This would move v3, whose fingerprint would read
  `11758FEE8CDD7383`. So v3 keeps its own behaviour through `ArenaRules.TurnedBlowsControl`, which is true for version 3 alone. The flag
  is read from the version, so it needs no hash of its own. v3's pins hold.
- **(c) The Mines**, as above.
- **(f) The server.**
  - `EventLogCodec` version 3 is version 2 with a whole byte for the kind. The head byte keeps the side and the two flags, and the kind
    follows it. The server writes version 3, and versions 1 and 2 stay readable. Version 2's encoder now refuses a kind past its four
    bits; before, it wrote another log.
  - `DuelSummary.Id` names `pin` and `mines`.
  - `Server:Rules` takes `shared` as a third table, and `ServerRules.Known` replays its matches.

**Tests.** `Tools/CombatChecks/ArenaSharedWeaponsTests`. The four new ones failed first against task 37's core:
- 362 stride events with shared weapons;
- a 48-tick pin;
- 120 dazes and 9 slows on Nix from blows he turned;
- a mine 0.8 off the foe's place.
- The older tables are untouched, and the new one is pinned.
- Each passive and the reach bonus rides on the hero's own weapon: no `Primed`, crit `Wound`, `Retort` flare, `Conductive` arc or
  `Kindle` with a shared weapon, each present with the own weapon. Nix's crit rate with the Anvil and the Lance is the Vanguard's.
- The pin is 15 ticks, at least 123 ticks apart.
- A turned blow neither dazes nor slows Nix in v4, and still does in v3.
- A mine lies where the foe stands.
- The Anvil pins, and the Mines lay and burst.
- Every match replays from its log alone, and sequential equals parallel.

Server tests:
- a v4 match round-trips through version 3;
- version 2 refuses kind 16;
- corruption is refused in all three versions;
- `shared` is named and replays in admin replay;
- every effect has a unique id.

### Before and after, against 23c's goals (seeds 1-2000)

The readings use `ArenaSixHeroesResearch.TheSharedWeapons` and `CalibrateTheSharedWeapons`. Each identity is read against the field: every
ranked build of 26 identities (600 builds) plays opponents drawn per seed, an identity evenly and then one of its builds. The columns:
- **Task 37:** the old section 11's reading.
- **(a)-(c):** task 41's rules with 23c's coefficients and the weapons at 1.000.
- **Calibrated:** the table as it stands.

| Identity | Task 37 | (a)-(c), 23c's coefficients | Calibrated | Calibrated round P50 / P90 s |
|---|---|---|---|---|
| Vanguard + Sword | 35.1 % | 52.3 % | 50.4 % | 23.1 / 28.4 |
| Vanguard + Staff | 36.8 % | 54.0 % | 52.1 % | 22.9 / 28.3 |
| Vanguard + Daggers | 33.1 % | 49.6 % | 48.2 % | 23.3 / 28.4 |
| Ilya + Staff | 39.7 % | 58.3 % | 49.0 % | 18.4 / 22.3 |
| Nix + Daggers | 39.1 % | 57.0 % | 49.0 % | 18.5 / 22.6 |
| Orr + Cinder Saw | 44.0 % | 53.1 % | 50.9 % | 12.1 / 15.6 |
| Tess + Magma Mortar | 41.7 % | 49.2 % | 51.0 % | 16.9 / 19.8 |
| Sable + Forge Bow | 32.8 % | 46.8 % | 50.4 % | 19.3 / 22.6 |
| Vanguard + Anvil | 88.2 % | 93.1 % | 85.1 % | 21.9 / 27.5 |
| Vanguard + Mines | 68.8 % | 95.8 % | 96.8 % | 18.8 / 23.5 |
| Vanguard + Lance | 61.7 % | 78.0 % | 85.4 % | 21.0 / 26.2 |
| Ilya + Anvil | 85.5 % | 85.7 % | 76.2 % | 18.8 / 23.2 |
| Ilya + Mines | 18.1 % | 39.8 % | 45.0 % | 18.4 / 22.9 |
| Ilya + Lance | 55.5 % | 73.6 % | 74.9 % | 18.1 / 21.9 |
| Nix + Anvil | 97.6 % | 56.4 % | 42.8 % | 20.2 / 25.4 |
| Nix + Mines | 23.8 % | 39.9 % | 48.8 % | 18.4 / 22.6 |
| Nix + Lance | 78.4 % | 31.5 % | 43.5 % | 19.3 / 24.0 |
| Orr + Anvil | 61.1 % | 17.8 % | 12.7 % | 15.1 / 22.9 |
| Orr + Mines | 21.2 % | 26.8 % | 32.8 % | 13.1 / 17.1 |
| Orr + Lance | 22.9 % | 11.4 % | 12.9 % | 14.6 / 21.9 |
| Tess + Anvil | 92.1 % | 75.7 % | 68.5 % | 17.2 / 20.0 |
| Tess + Mines | 42.8 % | 61.4 % | 67.6 % | 14.7 / 18.5 |
| Tess + Lance | 69.1 % | 49.5 % | 65.9 % | 16.4 / 19.0 |
| Sable + Anvil | 76.0 % | 19.8 % | 15.2 % | 21.0 / 26.3 |
| Sable + Mines | 4.5 % | 9.7 % | 8.2 % | 18.9 / 24.0 |
| Sable + Lance | 31.4 % | 13.3 % | 14.8 % | 20.2 / 24.9 |

| Goal (docs/55 10.4) | Task 37 | (a)-(c) | Calibrated | Met? |
|---|---|---|---|---|
| Every pair within 45-55 % | 21 of 325 | 24 of 325 | 29 of 325 | **no** |
| No build above 60 % | best 98.3 % (Nix + Anvil) | best 97.7 % (Vanguard + Mines) | best 98.3 % (Vanguard + Mines, damage/health/armour, careful); worst 5.6 % | **no** |
| No line type a must-pick | gaps -1.1 to +0.7 | -2.6 to 0.0 | -2.4 to -0.2 | **yes** |
| Rounds of 20-40 s (P50 inside) | 15 of 26 (Orr's P90 at the 90 s limit) | 15 of 26 (Orr's P90 at the limit) | 8 of 26 (P50 12.1-23.3 s, P90 15.6-28.4 s) | **no** |

**The confirmation** ran once, on seeds 2001-4000. It reads the same within 0.9 point for every identity: 298 pairs outside, and the best
build 98.0 %.

### The calibration (task 41 e)

`ArenaSixHeroesResearch.CalibrateTheSharedWeapons` is 23c's loop over the 26 identities. It takes a damped multiplicative step, at most
15 % a pass, halved each time a knob crosses even. It searches on seeds 1-400, then reports on 1-2000 and confirms once on 2001-4000. It
settled in 9 passes. A run of everything takes 2-4 minutes on 9 threads, depending on what else the machine runs:

    ARENA_SIX_CONFIRM=1 ARENA_PARALLEL=9 ARENA_OUT=<folder> dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false \
      --filter "FullyQualifiedName~ArenaSixHeroesResearch.CalibrateTheSharedWeapons"

It starts where task 37 left the table: 23c's coefficients and the weapons at 1.000. Orr starts at the lead's aim, his damage set to 0.500
and held, his health at 0.750. A hero's knob steers its own weapon's identity, as 23c's did. A weapon's knob steers the mean of its six
identities. The shipped identities keep their coefficients.

| Knob | Start | Calibrated (in the table) |
|---|---|---|
| Nix's damage | 1.082 | **1.073** |
| Orr's damage (held) | 0.175 in v3 | **0.500** (held; v3 keeps 0.175) |
| Orr's health | 0.750 | **0.356** |
| Tess's damage | 0.922 | **0.960** |
| Sable's damage | 0.619 | **0.649** |
| The Anvil's damage | 1.000 | **0.958** |
| The Mines' damage | 1.000 | **1.048** |
| The Lance's damage | 1.000 | **1.078** |

Every knob met its own target, within a point of even. The eight identities of the six-hero table are within 48-52 % of the field, and each
weapon's six average 50 %. The misses are in the spread inside each mean.

**Where a goal misses, and by how much (the loop stopped there).**
1. **A hero's coefficient cannot even out its own weapon and the shared ones at once.**
   - A coefficient prices the hero's passive with its own weapon: Sable's 0.649 pays for the kindle on her Bow.
   - With a shared weapon the passive is gone (a), but the coefficient stays. So the Vanguard (1.000, no passive) wins 85-97 % with every
     shared weapon and Ilya 45-76 %, while Sable wins 8-15 % and Orr 13-33 %.
   - Steering each hero's knob by the mean of all four of its identities (`ARENA_KNOB_STEER=all`) does not help. The knobs settle (Nix
     1.161, Orr's health 0.540, Tess 0.949, Sable 0.901, the weapons 0.919 / 1.004 / 1.027), but the shared weapons drag Orr's Saw and
     Sable's Bow to 90-94 % and the shipped Vanguard to 20-27 %. Only 5 identities are inside 45-55 %, against 10
     here.
   - **Proposed:** a second coefficient for each hero on the shared weapons (six knobs), or shared weapons that take no hero
     coefficient. These are rule changes for the lead, not tried.
2. **The Mines are the strongest weapon in melee hands** (the Vanguard 96.8 %, Tess 67.6 %) and weak in Sable's (8.2 %). Laid at the
   foe's place, a mine bursts under any foe that stands to trade blows. A kiting foe steps off it.
   - **Proposed:** a burst only on a foe that walks onto an armed mine, or a shorter trigger.
3. **Orr's health lands at 0.356, not 0.75.** With the Saw's flare back on its own weapon, Orr at damage 0.5 wins too much unless he dies
   fast. His P50 is 12.1 s, and his shared weapons' P50s are 13-15 s.
   - A side reading with his damage held at 0.300 (`ARENA_ORR_DAMAGE=300`, the same loop) settles his health at 0.564-0.570, a two-step
     cycle. His P50 is then 20.7 s and the rounds goal holds for 15 of 26 identities. The pairs are worse there: 307 of 325 outside.
   - Health near 0.75 needs his damage below 0.3. Which way to go is the lead's call.
4. **The rounds are short.** Tess's and Orr's P50s are 12-17 s with every weapon.
   - The goal's 20-40 s holds for 8 of 26 identities (P50). It held for 15 of 26 before calibration, but with Orr's P90 at the 90 s
     limit.

### For the lead (task 41's choices)
- **Own weapon = not shared.** `ArenaWeapon.Shared` marks docs/70's three, so a hero's own weapons are the rest. The Vanguard has three
  own weapons and no passive. The alternative was the hero's starting weapon.
- **What a shared weapon keeps, as in the game.**
  - Kept: Retort's bank fills on every hit, so Groundbreak cashes it; Signal Flare's mark multiplies every weapon; Overclock speeds every
    weapon (its extra arc is Conductive's, so it goes).
  - Gone: Quicksilver Flurry's priming, which is the Daggers' alone (`RiftbladeSkillRule`).
  - Not given: Sable's mark does not reach a mine's burst. A burst is a Hit, not a strike.
- **The pin's immunity** counts 1.8 s from the pin's end (123 ticks from the pin's landing), not from its start. A pin that a longer
  daze in the same tick swallows, such as a Shield Rush, still starts the immunity.
- **A turned blow** loses only its pin, daze and slow. A burn stack from Ilya's strike and the ward's stacks still come with a turned
  blow, as before; the lead's text named pin, daze and slow.
- **Ilya's glyph slow** is not a blow, so it is never turned.
- **The daze's effect** is now that of the longest daze in the tick. In task 37, a Shield Rush landing with a pin was logged as a pin. v3
  never meets the case, and its pins hold.
- **The calibration is applied to v4.** v3 keeps 23c's coefficients (Orr 0.175 / 1.000). Undoing it means writing task 37's values back
  in `SharedWeaponsTable`.
- **`EventLogCodec.Current` is 3.** The phone does not decode server logs yet, so no client changes. `FightTests` now checks
  `eventLogVersion` against `Current`.

## 12. The local arena behind a switch (docs/73 task 51, 2026-12-17)

**The switch.** `ArenaTables.Local(bool)` is the table the phone's local arena fights under, as the server's `Server:Rules` is
its. Off, it is `ArenaRules.Current` itself, version 2. On, it is `ArenaRules.SixHeroes`, version 3. `ArenaTables.Named` reads the
server's names, "current" (or nothing) and "six". Any other name gives null, "shared" included: table v4 stays research and is not
on the phone. The scene reads it behind `development/arena-six.txt` since the wiring below (2026-12-17, "Wired in the
scene").

**What is behind it.** Every piece already took a table; the switch only names it.
- **The rivals.** `ArenaRivals.Ranked` and `Open` draw a hero from the table's heroes. Under v3 the training ladder, the open
  ladder and the open offers draw from all six, with the same handicaps by rung (v3 shares v2's training table).
- **The ranked builds.** `ArenaProfileBuild.Ranked` and `Open`, given v3, make a build of any of the six. A bare profile fights
  with the hero's own weapon. The three skills come in their slots and the line types as picked, and the resolver takes the build as
  it is. A server's strict check (`RankedBuilds`) needs exactly that. With the switch off, a new hero's id still falls back to the
  Vanguard, as an unknown hero always did.
- **The skill lines.** `ArenaText.SkillName` names the twelve new skills. `ArenaText.Why` has a line for each of the 18 new effects,
  with docs/83 section 3's keys and English. `Strings.txt` holds the 30 rows with docs/83's Turkish drafts; their notes say the
  owner reviews them. `DuelSummary.Line` writes the same English. An effect a build has no words for reads the core's English. It
  never throws: before, every effect from `Bleed` (18) on threw.
- **A save across the switch.** `ArenaLadder.Restamp` draws the generated rivals of both ladders again when a save was last
  fought under a table of other heroes. That is two heroes to six, or back; versions 1 and 2 count as one. The store calls it on
  load (`ArenaSaveStore.Load(seed, rules)`). Each rival keeps its id, name, rung, rating and record. Its build becomes the table's
  draw at its rung, as a server's rivals change with its table. The player's past heroes stay where they stand.
  - A past hero the table does not know (a Nix kept with the switch on, and the switch turned off) cannot be fought:
    `ArenaResolver` refuses an unknown hero. `ArenaLadder.Opponents`, given the table, never offers it. It is offered again once
    the switch is back on.
  - Without a table, `Opponents` offers every rival, as before.

**Found on the way, and fixed: the playback lost a bleed.** `DuelPlaybackState` (the replay's pure state) took no health for a
`Bleed` event, while `DuelReplay` did. A v3 duel's bars stood above the real health: in the season below, the first such round
ended at 242.7 against the replay's 27.2. A bleed's payment now takes health as a burn's tick does. A v2 log has no `Bleed`
event, so nothing it plays moves.

### The proof (`Tests/EditMode/ArenaLocalTableTests`, also in Tools/CombatChecks)

A **season** of the local ladder is docs/55 section 3.5's four weeks at five tickets a day: 140 fights. Each day:
- three ranked fights against the offered training rivals, then two open offers;
- the save is read back from its JSON;
- the player takes the table's heroes in turn, each weapon it carries in turn, through `ArenaProfileBuild`;
- each week's last build is kept as a past hero.

**Switch off: byte-identical.**

| What | Before task 51 (17c3f28e) | After |
|---|---|---|
| `Current`'s hash | `1AF9F58A1ED37422` | `1AF9F58A1ED37422` |
| `Current`'s 50-match pin | `0E7077FD7DB78B0E` | `0E7077FD7DB78B0E` |
| v3's hash, its pin | `B3DD934090CEF616`, `4EEDE88DEB400A8A` | the same |
| The season's save, FNV-1a of its JSON (105,447 characters) | `BFC527C800523FB2` | `BFC527C800523FB2` |
| The season's 140 fights, XOR of their fingerprints | `672EDD06C2ACAC73` | `672EDD06C2ACAC73` |

The season was read on the base commit before any change, then pinned. It reads the same with the table named
(`ArenaTables.Local(false)`) and without it (today's calls). Three more checks with the switch off:
- the store's new save and a loaded v2 save are the same text with the table named or not;
- a save marked version 1 is restamped to the same text: nothing is drawn again between versions 1 and 2;
- `Opponents` given `Current` offers what it offered without it, at every rating from 600 to 1,600.

**Switch on: a season plays through with all six.** 140 fights, all v3: each record carries version 3 and v3's hash, and each
re-runs from its record to its fingerprint.
- Each of the six is the player's hero, is met as a rival and wins.
- The training ladder's generated rivals are drawn from all six.
- Past heroes of Nix and Orr stand in it.
- Every one of the eighteen skills is used, and each is called out by name.
- 151 of the 379 "why" lines name a docs/74 effect: 12 of v3's 16. Each line is `DuelSummary.Line`'s English word for word, and
  in Turkish has no placeholder left.
- The playback's health at every round's end is the replay's, across 2,991 bleed payments.
- The player ends the training ladder at 47-37 (rating 1,146) and the open arena at 32-24 (1,123).

**A save across the switch** (`ASaveCarriedAcrossTheSwitch...`):
1. A week under v2, through the store, then loaded with the switch on: every rival in its place with v3's draw. Six heroes stand,
   and restamping again draws nothing new.
2. A week under v3 keeps Nix as a past hero. Then the switch goes off: the rivals are v2's draw again. Nix stands but is never
   offered at any rating, and fighting him under v2 throws, which is why he is not offered. A week under v2 goes by.
3. On again: Nix is offered again.

The tests failed first. They were run against the code without each piece:
- without the playback fix, the round's health read 242.7 against 27.2;
- with the old `ArenaText`, `SkillName` was empty for Phase Dash;
- without the redraw, a generated rival held a Vanguard where v3 draws Nix;
- without the filter, Nix (rival 16) was offered.

### What the lead wires (scene-side files that Tools/CombatChecks does not compile)

Every item below is wired (2026-12-17); each says where. "Wired in the scene", after the list, says how and with which tests.

1. **The switch.** In `DevelopmentStart`, for example `ArenaSixHeroesFileName = "arena-six.txt"` with
   `ArenaSixHeroes() => SwitchOn(...)`, as the hero switches are made. Or the file's first line through `ArenaTables.Named(line) ??
   ArenaRules.Current`.
   **Wired:** the first way. `DevelopmentStart.ArenaSixHeroesFileName`, `ArenaSixHeroesPath` and `ArenaSixHeroes()`, through
   `SwitchOn`: any text but "off". Behind the one gate, so a release build never reads it.
2. **`ArenaScreen`** keeps one `_rules = ArenaTables.Local(DevelopmentStart.ArenaSixHeroes())`, read when it opens, and uses it at
   each of today's `ArenaRules.Current` or default (line numbers at 17c3f28e):
   - **The store.** `LoadSave` (226): `_store.Load(NewSeed(), _rules)`.
   - **The build.** `RestoreBuild`: the hero list (266), `WeaponOf(..., _rules)` (273) and the pool and line count (276, 285,
     287). Also `Playable` (316), `Owns` (324), `RankedBuild` and `OpenBuild` (329, 331: pass `_rules` last), `PickHero` (338-339),
     `ToggleLine` (360, 362) and `BuildReady` (403).
   - **The fights.** `FightSelected`: `ArenaLadder.Fight(..., _rules, log)` (433) and `FightOffer(..., _rules, log)` (440).
   - **The pages.** `RefreshBuild` (552) and `RefreshLadder` (619): `ArenaRules rules = _rules`. Also
     `ArenaLadder.Opponents(ladder, ArenaLadder.Offered, _rules)` (628) and `ArenaLadder.OpenOffers(_save, OpenBuild(), _rules)`
     (632).
   - **The hero cards.** The build page has two hero cards (`_heroCards = new Choice[2]`, line 87, laid out in `BuildBuildPage`
     at 822-827). Six need a layout. `MaxWeapons` 3 is enough: each new hero carries one weapon.

   **Wired:** all of the above. `_rules` is set first thing in `Initialize`, before the canvas is built, and every listed line
   reads it. The only `ArenaRules.Current` left in `ArenaScreen` is `_rules`' starting value. The six cards are laid out in "Wired in the scene" below.
3. **Who may be played.** `Playable` takes a hero only when its `HeroDefinition` is loaded, and a new hero's definition loads
   behind its own switch (`nix.txt`, `bastion.txt`, `voltwright.txt`, `beaconkeeper.txt`). So with the arena's switch alone, the
   new heroes are rivals but not the player's. With a hero's switch too, the player may take it. The rivals need nothing: their
   names come from `ArenaText`'s fallback, and a hero with no definition is drawn as the painted Vanguard (`ArtFor`'s fallback).
   **Wired as written:** `Playable` reads `_rules` and is otherwise unchanged. A new hero's card is shown either way. It is
   picked only where the hero's own switch loaded its definition; without that, the card reads "Locked" and does nothing.
4. **Proposed, not made (scene-side).** **Both made (2026-12-17):**
   - `DuelPlaybackView.Show(DuelEvent)` (around line 442 at 17c3f28e) draws nothing for a `Bleed` payment. The bars are right now (the fix above). A
     number as a burn's, in the wound's red:
     `case DuelEventKind.Bleed: ShowNumber(1 - side, DuelNumbers.Points(e.Value).ToString(), new Color(.9f, .2f, .25f, 1f), 40); break;`.
     Docs/74 section 7's other events (`Primed`, `Wound`, `Turned`, `Retort`, `Mark`, `Kindle`) draw shapes, not words. A Coil
     Anchor tick and a flare are Hits and already show.
     **Made:** the case as proposed, its red named `DuelPlaybackView.BleedColour`.
   - `DuelFigure` (line 86 at 17c3f28e) reads the weapon from `ArenaRules.Current`: a new weapon gets a 1 s strike and, on the painted
     Vanguard, the sword and buckler. `ArenaRules.Current.Weapon(weaponId) ?? ArenaRules.SixHeroes.Weapon(weaponId)` gives the
     strike its time.
     **Made:** that line.
   - `DuelPlaybackView._rules` (line 71 at 17c3f28e) may stay `Current`: it reads only the boons, Forge Burst and Flame Sigil, the same in
     both tables.

**Changed files outside `Scripts/Arena/` and `Core/ArenaProfileBuild.cs`:**
- `Save/ArenaSaveStore.cs`: `Load` takes the table, null for `Current`.
- `UI/Duel/ArenaText.cs`, `UI/Duel/DuelPlayback.cs`.
- `Resources/Localisation/Strings.txt`: 30 rows.

All are pure and compiled by Tools/CombatChecks. `ArenaProfileBuild` needed no change: it already took a table.

### Wired in the scene (2026-12-17)

**The switch.** `<profile folder>/development/arena-six.txt`. Any text but "off" turns it on, as with the hero switches; an empty
file, "off" or no file leaves it off. It is read once, when the arena opens. Only the Editor and a development build look. To
let the player take a new hero, turn on that hero's own switch too:

    adb shell "echo on > /sdcard/Android/data/com.cryptforge.prototype/files/development/arena-six.txt"
    adb shell "echo on > /sdcard/Android/data/com.cryptforge.prototype/files/development/nix.txt"

**The six cards.** (The three-across grid below was replaced by layout B on 2026-12-22: see "Layout B" at this section's end.)
The two cards are laid out exactly as before: same loop, same numbers. Six cards stand three across in two
rows, in the weapon chips' columns: 310 x 196 each, rows 208 apart. In each card the portrait fills the top 55 % and the name
and its second line sit under it. A hero with no portrait loaded (a rival only) has its words across the whole card. The grid
ends at 634, which is 174 lower than the two cards' 460. Every row under it moves down by those 174: the weapon, lines and
policy headings, the chips and the note. The policy chips then end at 1,558, clear of Continue at 1,650, which stays where it
was. The switch-off path adds 0, so every position is the same number as before.

**Why the switch-off path cannot change.** `ArenaTables.Local(false)` is `ArenaRules.Current` itself: the same object every
call defaulted to, given by name now. The changes that touch the scene with the switch off:
- `Opponents` now gets the table. Given `Current`, it offers what it offered without one (the EditMode proof above). The only
  difference is that it no longer offers a past hero `Current` does not know, and such a hero exists only after the switch
  was on.
- The `DuelFigure` fallback reads `SixHeroes` only for a weapon `Current` does not know, and a v2 duel has none.
- The `Bleed` number shows only on a `Bleed` event, and a v2 log has none.

**The tests.**
- PlayMode `ArenaScreenTests` (all of it), unchanged. The switch is off in every one, since each test has a new profile folder.
- PlayMode `ArenaScreenSixHeroesTests`, new:
  - `TheSwitchShowsSixHeroCardsAndNixFightsARankedFightUnderV3`, with arena-six.txt and nix.txt on and a v2 arena save
    (seed 51) from before the switch:
    - the screen's table is `SixHeroes`, and the save is the player's own, restamped to v3 with its training rivals drawn from
      all six;
    - six cards, in order, at their grid places, with no button overlapping another or a heading, all inside the surface;
      every label fits in English and Turkish, and none shows a key;
    - Vanguard, Ilya and Nix can be picked; the Bastion, Voltwright and Beaconkeeper cards read "Locked" and picking one does
      nothing;
    - Nix is picked: Daggers, three lines, Continue;
    - ranked fights under v3, at most 8, until one is decided and one has bled. Each record carries v3 and its hash, and the
      log played is the fight's own. A bleed's payment shows over the wounded in `BleedColour`. A decided fight's summary lines
      are `DuelSummary.Line` word for word, with no placeholder left. The save on disk holds every fight as v3.
  - `WithTheSwitchOffTheArenaIsAsShipped`, with the file saying "off" and nix.txt on:
    - the table is `Current`, and the v2 save's rivals are the same hash for hash;
    - two heroes on two cards, every position as before;
    - one fight under v2.
- EditMode `DevelopmentSwitchTests`: the release-build test now writes arena-six.txt as well, and a new
  `TheArenaSixFileHasTheLocalArenaFightUnderTheSixHeroesTable` checks the file's values.

**Not done.** The new heroes' rendered sets in the duel are read through `ArtFor` as written. Nix's set (with nix.txt on) is the
first new set the duel has drawn. A rival without its own switch is drawn as the painted Vanguard, as item 3 above says.
**Done 2026-12-22 (docs/73 task 68; the Unity tests not run, the editor was down):** `ArenaScreen.Look` finds a hero's definition
for its art alone - the run's, else the development hero's own from Resources, its switch on or off - and `ArtOf` draws every side
through it, so Orr, Tess and Sable fight in their own rendered sets. `Playable` still reads the run's roster only. A hero with no
definition anywhere keeps the painted Vanguard. The shipped table never reaches the load. Tests: PlayMode
`ARivalWhoseOwnSwitchIsOffIsDrawnAsItself`, EditMode `ADevelopmentHerosDefinitionIsFoundByItsId`.

### Layout B: two across, with a role and the whole hint (2026-12-22)

The owner's review page (`ArtDirection/2026-12-17/arena-six/README.md`) found three faults in the three-across grid: a locked
hero's hint was cut, the heroes were small or missing, and nothing said what a hero does. Its option B is built, behind the same
`arena-six.txt`. Without the switch the two cards are built by the same lines as before.

- **`ArenaHeroCard`** is the card: 470 x 144, two across at x 20 and 510, rows 154 apart from y 230. The rows below move down by
  222 (174 before); the policy chips end at 1,606 and Continue stays at 1,650.
- **On it:** the portrait in the forge's niche; the name (36); then the character's own name and two tags, the role and
  Melee or Ranged. The reach is the hero's own weapon's (`ArenaWeapon.Kites`), not the weapon picked below: the Vanguard reads
  Melee with a Staff too.
- **Locked, and held by the run:** the unlock hint takes the place of the second name and the tags, in a label of its own at 22
  (18 at least). The five hints (the Vanguard has none) take at most three lines at 22 in both languages.
- **Locked because its own switch is off** (a rival only): its face, name and tags, and "Locked", but no hint, since no feat opens
  it in that run. In the Editor and a development build every hero the run holds is open, so on the phone this is the locked card
  one sees; the hint card needs a release build's answer (the tests give it through `TreatHeroesAs`).
- **Two changes against the review's picture.** Its flat silhouette (.17) vanished on the locked plate's dark niche, so a locked
  hero stands in shade instead (.46, .45, .56); and the padlock hangs in the niche's corner, not over the hero.
- **The words** are eight drafts, docs/83 section 7.

**Checked without Unity** (the editor was down): `ArtDirection/2026-12-22/arena-b-built/render.py` draws the page from the rects in
`ArenaHeroCard.cs`, the words in `Strings.txt` and the game's plates and figures. No label shrinks or is cut, in either language.
**Written, not run:** PlayMode `TheSwitchShowsSixHeroCards...` (the new places, tags and portraits) and
`WithAllSixLoadedAndLockedEveryLabelFitsInBothLanguages`, the state the earlier fit check never reached. **Run:**
`ArenaViewTextTests.EachOfTheSixHeroesHasItsRoleAndItsReach` in Tools/CombatChecks.

## 13. The open proposals, read (docs/73 task 59, 2026-12-22)

Section 11's "where a goal misses" left three proposals untried. This section tries them. **Nothing ships from it:** each
option is a research field that no table sets, and with all of them off no pin moves. (v3's and v4's pins did move the same night,
for section 14's fix.) Which one to take is the owner's choice.

### What a player would feel (written before the reads)

| Proposal | In one line |
|---|---|
| `six`: a second damage coefficient for each hero on the shared weapons | "I found an Anvil and my Sable can fight with it": today the hero decides whether a shared weapon is any good, not the weapon |
| `none`: the shared weapons take no hero damage coefficient | "An Anvil hits as hard in anyone's hands": the simplest rule to say to a player, with no hidden price |
| `whole`: no hero coefficient at all with them, Orr's health too | The same, and Orr feels like the heavy one again when he picks up an Anvil, not like the hero that falls first |
| `step`: a mine bursts only on a foe that walks onto it armed | "It is a trap: whoever steps on it pays". Today it goes off under anyone who stands still to trade blows, so it plays as a second sword |
| `walk`: a mine bursts under a foe that is walking, and spares one that stands | "Keep still among the mines": the nearest rule to `step` that can fire, since nobody in the lane walks back |
| `nearN`: a shorter trigger | "It went off because he stood on it, not because he was near it": the burst looks fair |
| `orr300`: Orr's damage at 0.3 against 0.5, his health free | "Orr is slow and hard to kill": at 0.5 he hits hard and falls in 12 s, which is not the hero on his card |

**In the lane nobody steers.** The fighters walk by their weapon's role, so "stand still among the mines" is not a choice a
player makes. A melee pair stands, a kiter walks backwards, and that is all.

### How they were read

Each option goes through `ArenaSixHeroesResearch.TheOpenProposals` (`ARENA_PROPOSAL=six`, `none`, `whole`, `step`, `walk`, `near200`,
`orr300`, joined with `+`). It is 23c's loop, mended (section 14): search seeds 1-400, at most 16 passes, report 1-2000, and
the confirmation on 2001-4000 once. The field is section 11's: 600 builds of 26 identities. All rows have the game's bleed
(section 14). `base` is v4 through the same loop with no option; a proposal's gain is its distance from `base`, not from v4.

### The proposals against v4 (seeds 1-2000; the confirmation in brackets where it differs)

| Table | Pairs inside 45-55 %, of 325 | Identities inside, of 26 | Builds over 60 %, of 600 (best) | Round P50 inside 20-40 s, of 26 | Heroes apart with the Anvil / the Mines / the Lance, points |
|---|---|---|---|---|---|
| v4 as it stands | 20 (18) | 9 (8) | 200 (98.3 %) | 8 | 73 / 88 / 73 |
| `base` | 20 (19) | 9 | 200 (98.7 %) | 8 (7) | 73 / 89 / 74 |
| `six` | **32 (27)** | 13 (14) | 127 (86.6 %) | 10 | **31 / 65 / 31** |
| `none` | 14 (16) | 16 (17) | 120 (93.8 %) | 10 | 72 / 85 / 73 |
| `whole` | 15 (16) | 8 | 160 (97.9 %) | 14 | 89 / 87 / 88 |
| `near200` | 23 (22) | 8 | 200 (98.0 %) | 7 | 74 / 87 / 77 |
| `walk` | 12 | 5 | 240 (95.4 %) | 15 | 55 / 84 / 72 |
| `step`, no loop | 15 (14) | 2 | 294 (92.1 %) | 14 | 63 / 18 / 63 |
| `orr300` | 21 | 9 | 202 (98.7 %) | **15** | 72 / 91 / 73 |
| `six+orr300` | **41 (39)** | 10 | 178 (85.3 %) | **18** | 33 / 58 / 36 |

**Without the Mines (`nomines`): not one of the asked proposals, and thought of after `six` was read,** because what `six` left was mostly
the Mines. The player's line, so written late: "the mines are for the dungeon; the arena is blade against blade". The field is smaller
here (20 identities, 190 pairs, 460 builds), so read these rows against each other, not as counts against the table above.

| Table | Pairs inside, of 190 | Identities inside, of 20 | Builds over 60 %, of 460 (best) | Round P50 inside 20-40 s, of 20 | Heroes apart with the Anvil / the Lance |
|---|---|---|---|---|---|
| `base+nomines` | 14 (15) | 8 | 160 (91.2 %) | 8 | 82 / 83 |
| `six+nomines` | 22 (24) | **17 (18)** | **0 (0)** (58.9 %) | 11 | **8 / 5** |
| `six+orr300+nomines` | 22 | 16 | 11 (9) (63.2 %) | **15** | 10 / 8 |

Taking the Mines out alone does nothing; the coefficients do the work, and the Mines were what kept them from it.
Neither loop met its own bar (every knob within 1 point) in 16 passes: `six+nomines` stopped within 3.0 points on its worst knob,
`six+orr300+nomines` about 4 off, so part of the second's gap may be the loop's and not `orr300`'s.

| Coefficient | Nix | Orr's health (damage) | Tess | Sable | Anvil / Lance | With a shared weapon: V / Ilya / Nix / Orr / Tess / Sable |
|---|---|---|---|---|---|---|
| `six+nomines` | 1.037 | 0.396 (0.5) | 0.907 | 0.619 | 0.898 / 1.006 | 0.887 / 0.794 / 1.146 / 1.329 / 0.890 / 0.873 |
| `six+orr300+nomines` | 1.047 | 0.560 (0.3) | 0.900 | 0.621 | 0.853 / 0.974 | 0.921 / 0.810 / 1.216 / 0.982 / 0.911 / 0.905 |

No line type is a must-pick in any row: a carrier's gap is -3.0 to +1.0 points.

| Coefficient | v4 | `base` | `six` | `none` | `whole` | `near200` | `walk` | `orr300` | `six+orr300` |
|---|---|---|---|---|---|---|---|---|---|
| Nix's damage | 0.999 | 1.023 | 1.031 | 1.031 | 1.020 | 1.033 | 0.369 | 1.026 | 1.023 |
| Orr's health (damage) | 0.356 (0.5) | 0.362 (0.5) | 0.391 (0.5) | 0.378 (0.5) | 0.375 (0.5) | 0.359 (0.5) | 0.230 (0.5) | 0.568 (0.3) | 0.571 (0.3) |
| Tess's damage | 0.960 | 0.971 | 0.917 | 0.897 | 0.914 | 0.952 | 0.333 | 0.939 | 0.890 |
| Sable's damage | 0.649 | 0.651 | 0.621 | 0.618 | 0.630 | 0.658 | 0.216 | 0.636 | 0.616 |
| Anvil / Mines / Lance | 0.958 / 1.048 / 1.078 | 0.993 / 1.083 / 1.116 | 0.856 / 0.933 / 0.955 | 0.759 / 0.827 / 0.855 | 0.743 / 0.818 / 0.841 | 1.000 / 1.128 / 1.107 | 0.782 / 8.527 / 0.938 | 0.981 / 1.081 / 1.101 | 0.847 / 0.930 / 0.945 |
| With a shared weapon: V / Ilya / Nix / Orr / Tess / Sable | their own | their own | 0.894 / 0.852 / 1.222 / 0.757 / 0.941 / 0.931 | 1.000 for all | 1.000 for all, Orr's health too | their own | their own | their own | 0.892 / 0.850 / 1.230 / 0.531 / 0.911 / 0.933 |

### What each one does

- **`six` is the only one that shrinks the first miss.** The heroes stand 31 points apart with the Anvil and the Lance, not 73, and
  no build is past 87 %. The Mines stay 65 apart. With one number for three weapons, the loop balances a hero's mean over
  them: the Vanguard and Orr win 80 % with the Mines and 34-37 % with the other two. The loop ended in a two-step cycle; every knob was within
  2.2 points of even.
- **`none` moves the miss to other heroes.** More identities stand inside, but Ilya wins 87 % with the Anvil and the Lance (her
  burn is full there, 0.859 elsewhere), Nix 14 %, and Orr wins 93 % with the Mines.
- **`whole` is worse than `none`.** Orr at full health wins 94 % with every shared weapon.
- **The Mines' rules do not help, and the reason is the lane.** `HowOftenAMineBursts` counts over the whole field (5,600 matches a row, before section 14's fix):

  | What sets a mine off | Mines laid a match | Burst |
  |---|---|---|
  | near, 800 (v4) | 38.0 | 97.2 % |
  | near, 400 | 38.2 | 94.1 % |
  | near, 200 | 38.2 | 93.4 % |
  | walking, 800 | 68.6 | 6.6 % |
  | stepped onto, 800 | 74.3 | 0.1 % |
  | stepped onto, 400 | 74.1 | 1.1 % |

  - **A shorter trigger changes nothing.** The mine is laid under the foe and arms in 0.3 s, so the foe is still on it.
  - **`step`: a mine that waits for a foe to walk back onto it never goes off.** Nobody in the lane walks back.
  - **`walk` was tried as the nearest rule that can fire.** It has no price: at 8.5 times the damage the Mines still win 33 %, the loop
    did not settle in 16 passes, the shipped identities rise to 78 %, and some rounds run to the 90 s limit.
- **`orr300` mends the rounds and costs little.** Orr with his Saw lasts 20.5 s, not 12.0 s, at a health of 0.568. 15 identities are inside
  20-40 s, not 8. The pairs do not move (21 against 20). His long fights with the Anvil and the Lance have a P90 of 40-41 s.

### The recommendation, ranked (the choice is the owner's)

1. **`six`, with the Mines left out of the arena until they have a rule of their own** (`six+nomines`). The only table read here with no
   build over 60 % on either set of seeds, and a hero's choice of Anvil or Lance costs at most 8 points, not 73. The price: six more numbers to keep, a
   weapon a player owns that the arena refuses, and rounds that stay short (Orr with his Saw 13.0 s).
2. **The same with `orr300`**, if Orr's short fights matter more: his Saw fights last 20.1 s and 15 of 20 round lengths are inside,
   for 11 builds over 60 % (best 63-66 %) and one or two identities fewer. Worth a longer loop before it is refused.
3. **`six` alone**, if the Mines must stay: better than v4 on every column, but 127 builds of 600 stay over 60 %.
4. **`orr300` alone**, if only the rounds are to be mended.

Not worth taking: `none`, `whole`, `nearN`, `walk`, `step`.

**No row makes the pairs even.** At best 24 of 190 or 41 of 325 are inside 45-55 %: who beats whom is still decided mostly by the
match-up. These coefficients balance a hero against the field, not against one foe; that needs another kind of change.

**What was not read:** `near400` went through the burst count only, `step` without the loop, and no phone or person has played any of
these. The fighters are the lane's two policies. Taking a row means a new table version with its own pins, and for the first two
also a word on what the arena does with a player who carries only the Mines.

**Sahibi için kısaca:** Bugünkü taslakta (v4) ortak silahın iyi olup olmadığını silah değil kahraman belirliyor: aynı Çekim Örsü
bir kahramanda kazandırıyor, diğerinde kaybettiriyor (arada 73 puan). Önerim, her kahramana ortak silahlar için ikinci bir hasar katsayısı vermek
ve Kor Mayınları'nı kendine uygun bir kural bulana kadar arenadan çıkarmak. Böylece fark 8 puana iniyor ve %60'ın üstünde
kazanan hiçbir dizilim kalmıyor. Bedeli: mayın sahibi bir oyuncu onları arenada kullanamaz ve Orr'un dövüşleri kısa kalır
(yaklaşık 13 saniye). Orr'u uzatan seçenek de var, ama denge biraz bozuluyor. Kimin kimi yendiği hiçbir seçenekte
eşitlenmiyor. Hiçbiri açık değil; karar senin.

## 14. The bleed's clock and the turned ember (docs/80 h4 and h5, 2026-12-22)

The review of the arena found two places where the lane was not the game. Both are fixed in versions 3 and 4, which have not
shipped. Version 2 has neither mechanic, and its pins hold.

- **h4, the bleed keeps its clock.** In the game a wound that joins a bleed adds to the pool and starts the six payments again,
  but the half-second clock runs on (`BleedState.Wound`). `DuelCore.Wound` set the clock back at every wound, so Nix's quick
  crits kept putting her payments off. `CodeReviewArenaTests.APooledBleedKeepsItsClock`.
- **h5, a turned strike lights no ember.** Ember Memory's stack was lit as Ilya's strike was queued. It now rides on the blow and
  lights where it lands (`Blow.Ember`). `ATurnedStrikeLightsNoEmber`.

**Nix turned again.** `ArenaSixHeroesResearch.CalibrateTheRiftblade` turns her damage alone until her own weapon's identity is even;
every other coefficient stands. Search seeds 1-400, report 1-2000, confirmation 2001-4000 once.

| Table | Nix's damage | Nix + Daggers: before the turn, then 1-2000 / 2001-4000 | Hash | Pinned batch's fingerprint |
|---|---|---|---|---|
| v3 | 1.082 -> **1.044** | 65.5 % -> **49.8 / 50.1 %** | `5410A8FD3B663924` | `5CFA01FEB9F8CC46` |
| v4 | 1.073 -> **0.999** | 64.0 % -> **49.3 / 49.7 %** | `FE6AA0364D797A53` | `83488B09FD2F6F9C` |

| v3, against the field | V + Sword | V + Staff | V + Daggers | Ilya | Nix | Orr | Tess | Sable |
|---|---|---|---|---|---|---|---|---|
| Section 10 | 48.0 | 49.6 | 44.5 | **57.0** | 45.1 | 50.8 | 53.3 | 51.1 |
| Now | 50.8 | 52.0 | 47.9 | 54.8 | 49.8 | 51.1 | 47.4 | 45.9 |

- **v3:** all eight identities are inside 45-55 %; two were outside. The pairs are no better: 18 of 28 outside (19 before), and the
  rock-paper-scissors stands. Nix takes 89-92 % of Tess and Sable and loses 67-83 % to the Vanguard.
- **v4:** the six heroes' eight identities are at 49-55 %. Nix's shared weapons fall with her coefficient, from 43-49 % to 34-35 %:
  they pay for a bleed they do not have. That is section 11's first miss, now larger, and section 13's `six` and `none` are the
  answers to it. The pairs inside 45-55 % go from 29 to 20 of 325.

**The loop took one step too many.** `Calibrate` (over any knobs) broke off once settled, but only after moving every knob again. For
Nix that last step was 1.044 to 1.037, and 50.7 % became 46.8 %. It now answers with the pass that read nearest even. Section
11's coefficients carry such a last step, so section 13 reads its proposals against `base`: v4 through the mended loop, no option.

## 15. As shipped: version 6 (2026-12-23)

The owner's answers (docs/95 decisions 17, 21, 24), made the arena every player gets. Sections 1-14 are the road to it; where they
say "behind a switch" or "research", this section wins.

- **The table is `ArenaRules.FirstRelease`, version 6**, section 13's `six+nomines` with one rule more (below). Six heroes, each with its own weapons, the
  Gravity Anvil and the Searing Lance; a second damage coefficient per hero on those two; no Ember Mines. Hash `29E94166E03FADB2`, pinned
  batch `E3EBA536B03B813A` (`ArenaFirstReleaseTests`). Versions 2-5 keep their hashes and pins.
- **The switch is `Shipped`.** "off" in `development/arena-six.txt` brings the two heroes' arena back, in the Editor and a development build.
- **The hero choice is section 12's layout B only.** The old two-card page and its test are gone; "off" shows two of the new cards.
- **A save from an older table is restamped** as it loads: generated rivals are drawn again from the six, past heroes stand. A hero the
  player has not unlocked is a rival only.
- **Every weapon the table gives a hero is open to every player.** The Forge's rack is gone (docs/63), so "Forge it first" asked for
  something nobody could do. A locked hero stays locked; a stored build and a past hero stay as they are.
- **A player with only the Mines is never without a weapon:** `ArenaProfileBuild.WeaponOf` falls back to the equipped weapon, then to the
  hero's own. The page opens on the build and says why beside "Weapon" (`arena.build.no_mines`, a draft in docs/83).
- **The server** knows it as `Server:Rules=release`. The default is still `current`: phone and server must change together.

### The balance

Section 13's loop circled because its smallest step was 1 %; with a floor of 0.2 % it settles. The first reading of `six+nomines` as sealed
then showed what section 13 had not counted: Orr with the Anvil or the Lance won **100.0 %** against the Vanguard's Sword, Staff and
Daggers, Ilya's Staff and Nix's Daggers. Groundbreak also cashed the damage Retort had banked, at his 1.327. The lead's decision, before anyone
played it: **with a shared weapon Orr's bank does not fill** (`ArenaRules.BankNeedsOwnWeapon`), so Groundbreak deals its own damage there. With
the Saw, and in the game's runs, nothing changes. Calibrated again on seeds 1-400 (every knob within 0.7 points of even), sealed, and read once.

| | Pairs inside 45-55 %, of 190 | Pairs at 95 % or more | Identities inside, of 20 | Builds over 60 %, of 460 (best) | Round P50 inside 20-40 s, of 20 | Heroes apart: Anvil / Lance |
|---|---|---|---|---|---|---|
| Section 13's row, seeds 1-2000 | 22 | not counted | 17 | 0 (58.9 %) | 11 | 8 / 5 |
| The same, settled, 4001-6000 | 28 | 20 | 19 | 0 (59.2 %) | 11 | 6.3 / 5.1 |
| **Version 6, 6001-8000** | **29** | **10** | **20** | **0 (59.6 %)** | 10 | 8.1 / 6.3 |

| Coefficient | Vanguard | Ilya | Nix | Orr (health) | Tess | Sable |
|---|---|---|---|---|---|---|
| Own weapon | 1.000 | 0.859 | 1.035 | 0.500 (0.365) | 0.926 | 0.631 |
| Shared weapon | 0.868 | 0.787 | 1.120 | 1.550 (0.365) | 0.884 | 0.862 |

The Anvil 0.930, the Lance 1.050. Orr with a shared weapon now wins 29-46 % against the Vanguard's own three, 56-77 % against Ilya, 60-62 % against Nix.

### The ten pairs still decided before they start

| Winner | Loser |
|---|---|
| The Vanguard with the Sword, Staff, Daggers, Anvil or Lance | Orr with the Saw (96.6-99.7 %) |
| Orr with the Saw | Ilya with the Staff (97.7 %); Sable with the Bow, the Anvil or the Lance (99.8-100 %) |
| The Vanguard with the Lance | Nix with the Daggers (97.0 %) |

**Nine of the ten are Orr with his Saw, and Retort is most of it.** Its flare returns eight times what his plate and Molten Guard kept off, so
it grows with the size of the foe's blows: about 565 of Sable's 720 health a round, but 340-360 of the Vanguard's 800 (read before the last calibration).

One rule of the same kind was tried in a scratch build: only the plate fills the bank, not Molten Guard. The ten became six, but 44 builds
rose over 60 % (best 70.5 %, Ilya with her Staff), so it is **not in**. The ten stay. A rival is Orr with the Saw about once in eighteen.

### Still weak

- The open arena's "chance to win" reads gear alone, so it does not warn of the ten.
- In the open arena a weapon the player never had carries no gear of its own, so it fights at a lower gear power.
- Orr with his Saw ends a round in 12 s.
- Not read: a phone, a person, and version 5's worths (docs/80 h6), which version 6 does not carry.

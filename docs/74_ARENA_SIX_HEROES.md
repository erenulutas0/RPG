# 74 - The arena for six heroes (2026-12-15)

docs/73 task 23. The arena's duel core (`Assets/_Project/Scripts/Arena/`) knows two heroes, the Vanguard and Ilya, and three
weapons. The game has four more heroes behind switches: Nix Vane with the Riftblade (docs/46), and Orr Bramm with the Cinder Saw, Tess
Coil with the Magma Mortar and Sable Quill with the Forge Bow (docs/69). This page is 23a, the design. 23b builds the core, 23c
balances it and 23d puts it on the server.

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


## 11. The shared weapons in the lane (task 37)

> **The lead's note (2026-12-16).** This section's numbers are inflated for the four new heroes: in table v4 each new hero's passive
> (Stride and its primed crit, Bleed, the reach bonus, Retort, Conductive arcs, Kindle) fires on any weapon it holds, while in the game
> each belongs to its own weapon alone (`RiftbladeReachRule`, `MomentumRule`, `BleedRule`, `BastionRule`, `VoltwrightRule`,
> `BeaconkeeperRule`). The Gravity Anvil's pin is still too strong on its own (the Vanguard with it: 88 %). A v4 log also cannot pass the
> server's compact codec (event kind 16 does not fit its four bits). Table v4 is research and ships nothing; docs/73 task 41 fixes it.

**The table.** `ArenaRules.SharedWeapons` is version 4: the six-hero table with docs/70's three shared weapons, which every hero carries
beside its own. It is pinned with hash `4359E1413B84A061` and fingerprint `03CA26B966743D4E`. Versions 2 and 3 are untouched.

**The weapons.**
- **The Gravity Anvil:** a blast (48 every 1.8 s at 3.5) whose blow **pins**. The foe it lands on is dazed 0.8 s
  (`DuelRules.PinDazeTicks`, GravityAnvilRule's `DazeSeconds`): no walk, no swing, no skill. The pin is caught at the strike, as a burn
  stack is.
- **Ember Mines:** a field on the lane, a new pattern.
  - A ready weapon with the foe within 2.4 lays a mine 1.6 from the wielder toward the foe.
  - Armed after 0.3 s, it bursts with the foe within 0.8, for the weapon's damage, never critical.
  - It lies at most 6 s, and eight lie at once, a new one taking the oldest's place.
  - These are EmberMineRule's numbers. The log has `MineLaid`, and the burst is a Hit with effect `Mines`; `DuelLog.SchemaVersion` is 3.
- **The Searing Lance:** a heavy blow (40 every 1.6 s at 4; it kites). Its line and its +50 % on elites have nothing to strike with one foe
  and no elite, so the lane plays the blow alone. That is the stand-in.

**Tests** (`Tools/CombatChecks/ArenaSharedWeaponsTests`):
- the older tables are untouched;
- the new one is pinned;
- the Anvil pins, the Mines lay and burst (log and credits);
- every match replays from its log alone;
- sequential equals parallel.

### Against 23c's goals (seeds 1-2000, today's coefficients, `ArenaSixHeroesResearch.TheSharedWeapons`)

| Identity | Against the field | Round P50 / P90 s |
|---|---|---|
| Vanguard + Sword | 35.1 % | 23.9 / 45.0 |
| Vanguard + Staff | 36.8 % | 23.9 / 45.1 |
| Vanguard + Daggers | 33.1 % | 24.0 / 45.0 |
| Ilya + Staff | 39.7 % | 19.2 / 34.1 |
| Nix + Daggers | 39.1 % | 19.2 / 36.3 |
| Orr + Cinder Saw | 44.0 % | 35.2 / 90.0 |
| Tess + Magma Mortar | 41.7 % | 18.3 / 30.1 |
| Sable + Forge Bow | 32.8 % | 20.8 / 35.2 |
| Vanguard + Anvil | 88.2 % | 24.0 / 40.6 |
| Vanguard + Mines | 68.8 % | 21.3 / 36.6 |
| Vanguard + Lance | 61.7 % | 23.7 / 42.1 |
| Ilya + Anvil | 85.5 % | 20.9 / 34.3 |
| Ilya + Mines | 18.1 % | 19.6 / 37.0 |
| Ilya + Lance | 55.5 % | 20.0 / 33.7 |
| Nix + Anvil | 97.6 % | 15.4 / 27.5 |
| Nix + Mines | 23.8 % | 20.7 / 63.2 |
| Nix + Lance | 78.4 % | 15.1 / 29.1 |
| Orr + Anvil | 61.1 % | 56.0 / 90.0 |
| Orr + Mines | 21.2 % | 37.4 / 90.0 |
| Orr + Lance | 22.9 % | 38.6 / 90.0 |
| Tess + Anvil | 92.1 % | 16.1 / 25.9 |
| Tess + Mines | 42.8 % | 16.8 / 28.6 |
| Tess + Lance | 69.1 % | 16.2 / 25.6 |
| Sable + Anvil | 76.0 % | 21.6 / 35.3 |
| Sable + Mines | 4.5 % | 19.6 / 44.0 |
| Sable + Lance | 31.4 % | 20.5 / 34.7 |

**None of the goals holds**, and by how much:
- **Pairs within 45-55 %:** 21 of 325; 304 are outside.
- **No build above 60 %:** the best is Nix + Anvil at **98.3 %** (damage, health, armour, careful). Eleven identities stand above 60 % against
  the field, and seven of them carry the Anvil or the Lance.
- **No line type a must-pick:** **holds.** The gaps are -1.1 to +0.7 points.
- **Fights of 20-40 s:** partly. Orr's rounds run 35-56 s P50 and reach the 90 s limit at P90; Nix and Tess with the Anvil or the Lance
  finish in 15-16 s.

**What is wrong, read from the table:**
1. **The Anvil's pin is a near stun-lock in a lane with one foe.** A 0.8 s daze every 1.8 s holds the foe still 44 % of the time, and every
  hero with it wins 61-98 %. In the game the pin is crowd control on many weak enemies, and a gate boss is never pinned (`DazeOn`). The
  lane's foe is a hero, so the right stand-in is closer to a boss's.
  **Proposed:** no pin on a hero, or a pin of 0.2 s with the foe immune for the next 1.8 s. Not tried: 23c's rule is to show the miss and
  stop.
2. **The Mines lose for everyone but the Vanguard.** A kiting foe never stands within 0.8 of a mine 1.6 out, and a melee foe stands on the
  ring only when it closes. They are a close-in weapon for heroes the crowd comes to, which a duel is not.
  **Proposed:** lay the mine at the foe's position (the lane's "step on it"), or count the burst within the weapon's reach.
3. **The Lance is strong on fast heroes** (Nix 78 %, Tess 69 %) and weak on Orr (23 %). It is a plain blow at the Mortar's reach; its
  coefficient is a calibration away.
4. **Orr is still too slow to finish** a round (P90 at the limit), as in section 10.

**Nothing is calibrated here.** The coefficients are 23c's for the six heroes, and the shared weapons carry 1.000. A calibration over 26
identities with the pin unchanged would only bury the Anvil under a low coefficient, so the pin's rule comes first; that is the lead's call.

# Analytics & Experimentation

Status 2026-09-15: no analytics SDK is integrated, and nothing leaves the device. A local event log (`21`, schema 1; schema 2 since 2026-11-25, below) writes this document's run, room, floor, boss, upgrade, checkpoint and currency events to `telemetry/events.jsonl` beside the profile. The implemented names are `run_start`, `room_start`, `room_complete`, `floor_complete`, `extract_choice`, `boss_start`, `boss_end`, `run_end`, `upgrade_offered`, `upgrade_selected`, `currency_earned` and `currency_spent`. It adds `forge_selected`, `first_kill`, `chest_opened`, `ability_used`, `run_interrupted`, app background/foreground and a drop report. It also separates active combat time from choice, pause and background time. Since 2026-10-25 it also logs `wave_start` and `wave_clear` for each ordinary wave, and every event that reports `hero_hp` reports `hero_max_hp` beside it. Since 2026-10-26, while the foundry floor's continuous horde stands, it writes `horde_sample` every 5 seconds of active run time inside the open room (horde state, living horde and its target, living wave enemies, horde spawns and deaths since the previous sample, hero health), and `run_end` reports `horde_kills` beside `kills`. Since 2026-10-26 a foundry run that builds by category (`42`, PR 8) also logs `weapon_acquired` (`weapon_id`, `slot`, `run_level`, `floor_index`, `room_index`) as a weapon card fills a loadout slot, just before the `upgrade_selected` that took it; `upgrade_offered` adds `choice_categories` (the `OfferCategory` names, comma-separated like `choice_rarities`); `upgrade_selected` adds `category`, then `weapon_id` and `weapon_level` for a weapon card or `tome_level` for a tome card, each the level after the pick (an evolution raises none); and `run_end` adds `weapon_ids` and `weapon_levels` in slot order, `tome_ids` and `tome_levels` for the tomes held, and `evolutions` (every evolution taken). These keys are appended after every key a legacy line writes and only in category mode, so a hall-arena line keeps exactly the keys it always had. `run_end.pulses` is the sum over every weapon slot. Since V0.1 (2026-11-02) the foundry plays floor 1 with a copy of its elite room before the gate (`FloorDefinition.FoundryExtraElites`), so on the foundry floor 1 has seven rooms: its gate boss's `room_start`/`room_complete`/`boss_start`/`boss_end` carry `room_index` 7 where they carried 6, the extra elite is `room_index` 6, `floor_complete.rooms` and `run_end.rooms_completed` count it, and a reader that took room 6 for floor 1's boss must read the room's `room_kind` instead (the hall arena keeps six rooms). Since 2026-11-03 the room the gate holds for the floor's clock (`FoundryGateNotBeforeSeconds`, 3:30 on floor 1) adds `gate_hold_sec` to its `room_complete`, after every other key and only when it held: the part of its `active_sec` it stood cleared and waiting while the horde pressed, so a floor breakdown can tell the wait from the fight; no other field's meaning changes. Since 2026-11-25 (`57` section 14.11) the log is **schema 2** (`v` and `session_start.schema` 2), because `ability_used` changed meaning: it is written for each of the hero's three skill slots, under that skill's own `ability_id`, with `slot` (1-3) appended - a schema 1 `ability_used` is slot 1's, the only slot that wrote one. `run_start` appends `skill_2_id` and `skill_3_id` for the skills the run carries (a run of skill 1 alone keeps its keys), `run_end` appends `skill_1_uses` (every run) and `skill_2_uses` / `skill_3_uses` (the carried slots) last, and three events are new: `ability_refused` (`slot`, `ability_id`, `reason` cooling / held / locked, `cooldown_sec`, the room), `stick_on_button` (`slot`, `ability_id`, `stick_held`, the room: a drag that began on a skill button past the stick's dead zone) and `ability_wasted` (`slot`, `ability_id`, the room, `hero_hp` / `hero_max_hp`: a Burst, Vent or Rush with nothing in its own reach, a Flame Sigil that held no enemy for its life). Every key schema 1 wrote is where it was; `DevicePull` reads both schemas. Since 2026-12-04 (docs/59 3.3; still schema 2, every addition a key appended or a new event) the install's lifetime counters (`telemetry/lifetime.json`, beside the events) add `launch_ordinal` last on `session_start` and `lifetime_run` last on `run_start` - `run_ordinal` restarts with each launch, `lifetime_run` 2 is the install's second run, and both are null while a newer build's counters stand - and three one-shot events, each once an install and outside any run: `first_open` right after the install's first `session_start`; `first_death` (`lifetime_run`, `floor_index`, `active_sec`, `cause`) right after its first `run_end` in defeat; `first_basma` (the piece's `item_uid`, `item_id`, `slot`, `rarity`, `level`, then `from_level`, `success`, `lifetime_run`) right after its first `anvil_attempt`. An install older than the counters (its folder already held events), or whose counters could not be read, writes no first. `background_sec` (`app_foreground`, `run_end`, `run_interrupted`) is timed on the wall clock, never below the stopwatch's, because the stopwatch stops while the phone sleeps; the active, choice and pause seconds are the frames' as before. A later launch may write one line under an earlier run's id: `reward_result` `left` (docs/58 7.3), which `DevicePull` reads with neither run. Since 2026-12-17 (docs/75 section 12, still schema 2, development/resume.txt only) a climb resumed from its checkpoint writes `run_resume` instead of a second `run_start`, and the later launch's lines of that run carry the earlier launch's run id. Since docs/75 section 13 `run_end` counts the whole climb (the counters carried through the checkpoint), `DevicePull` reads a later session's lines from its `run_resume` on as the run's (one run, its resumes counted; the killed part's `run_interrupted` is no end, and the floor resumed counts once), and `Pull-DeviceEvidence.ps1` counts such a run once. Since 2026-12-17 (docs/76 section 3.1, still schema 2) a gate boss's `boss_end` appends `boss_harm` and `boss_slam_hits` after every key it had: the health the boss's own blows (its strikes and its slams: the hero's damage whose source is the gate boss, `EncounterController.GateBoss`) took off the hero through the fight, as landed after armour and a ward (a hit a guard turned away takes none; the lethal blow counts its whole landing; any harm under 0.001 is written as 0.001), and how many of its slams (the Warden's, the Regent's lanes, Myrr's snare, Nine's downbeat, the Astronomer's sun spot) came down on the hero, turned away or not. A `hero_died` line carries them too. A boss room the gate sent no boss to (the hall arena) keeps `boss_end`'s keys as they were, so a reader takes a line without them as "harm not read", never as "unharmed"; the achievements read them (`AchievementTelemetry`, docs/76). Since 2026-12-22 (development/first-run.txt only, still schema 2) a new player's guidance writes `hint_shown` and `hint_learned`, listed under Onboarding below. Hero unlocks and meta upgrades are not logged because those features do not exist; the monetisation's events are docs/58 7.3's. `session_end` is not logged, because a mobile app is not reliably told it ends. A provider below is still a later decision.

## Recommended stack

For a solo Unity game, Firebase Analytics is a practical baseline:
- supports Unity,
- free analytics tier,
- up to 500 distinct events supported by Firebase Analytics documentation.

Crash reporting can be added separately.

## North-star hierarchy

Do not optimize revenue before retention.

Priority:
1. technical stability,
2. onboarding completion,
3. first-session engagement,
4. D1/D7 retention,
5. content progression,
6. monetization,
7. LTV/ROAS.

## Minimum event schema

### Session
- `session_start`
  - launch_ordinal (the install's launches, docs/59 3.3)
- `first_open` (once an install)
- `session_end` if reliable/meaningful

### Onboarding
There is no tutorial to complete: a new player is told four things, each once a profile, where they are needed
(`FirstRunGuide`, `FirstRunPointer`; behind development/first-run.txt). A returning player's log has neither event.
- `hint_shown` (the hint came on the screen)
  - hint (`move`, `stamina`, `skill`, `after_run`)
  - ability_id (`skill` only: the hero's skill 1)
  - step (`after_run` only, what the first result pointed at: `retry`, `equip`, `relic`, `skill`, `strike`)
  - active_sec, lifetime_run
- `hint_learned` (the player did it: walked, let the bar refill, used the skill, tapped the button pointed at)
  - the same keys, and was_shown: false when the player did it before the hint had to be shown

Reading them: `hint_learned` with `was_shown` false is a hint nobody needed; `hint_shown` with no `hint_learned` is one that
did not help. `after_run` is written after `run_end`, so it carries no run id; `lifetime_run` names the run. The stop's
risk line and the first launch's skipped choice write nothing: `extract_choice` and `run_start` already tell what followed.

### Run
- `run_start`
  - hero_id
  - weapon_id
  - lifetime_run (the install's runs; 2 is the second run)
- `run_resume` (docs/75 section 12, behind development/resume.txt only: a climb resumed from its checkpoint in place of a
  second `run_start`, under the run id the launch that began it gave it; the run's later lines follow it through to `run_end`.
  Since docs/75 section 13 the recorder's counters ride in the checkpoint, so `run_end`'s `floors_completed`,
  `rooms_completed`, `kills`, `horde_kills`, the skills' uses, the burn, bleed and dash counts and the times are the whole
  climb's, as an uncut run's; the run's clock stops at the gate's Descend and goes on at the resume, the gap between the
  kill and the next launch counted nowhere. `first_death` names the run's `lifetime_run`. An offer the gate left open and
  the resume draws again is not reported a second time)
  - floor_index (the floor it goes on at), start_floor, hero_id, seed, tier (every tier), run_level
- `first_death` (once an install: lifetime_run, floor_index, active_sec, cause)
- `room_start`
  - floor_index
  - room_index
- `room_complete`
  - floor_index
  - room_index
  - gate_hold_sec (foundry: a room the gate held for the floor's clock)
- `floor_complete`
  - floor_index
- `extract_choice`
  - choice (extract / descend)
  - floor_index
- `boss_start`
- `boss_end`
  - boss_harm, boss_slam_hits (a gate boss's fight; since 2026-12-17, docs/76 section 3.1)
- `run_end`
  - result
  - cause (extracted / killed_by:<enemy_id>; killed_by:pit_eruption when the foundry pit's spill fells the hero)
  - duration_sec
  - floors_completed
  - rooms_completed
  - weapon_ids / weapon_levels, tome_ids / tome_levels, evolutions (category mode)
- `weapon_acquired` (category mode)
  - weapon_id
  - slot
  - run_level

### Skills (schema 2, `57` section 14.11)
- `ability_used`
  - ability_id (the slot's own skill)
  - slot (1-3)
- `run_start`
  - skill_2_id, skill_3_id (the skills the run carries)
- `run_end`
  - skill_1_uses, skill_2_uses, skill_3_uses (the carried slots)
- `ability_refused`
  - slot, ability_id, reason (cooling / held / locked / planted), cooldown_sec
- `stick_on_button`
  - slot, ability_id, stick_held
- `ability_wasted`
  - slot, ability_id, hero_hp, hero_max_hp

### Upgrade
- `upgrade_offered`
  - choice_categories (category mode)
- `upgrade_selected`
  - upgrade_id
  - choice_slot
  - run_level
  - category, weapon_level / tome_level (category mode)

### Progression
- `first_basma` (once an install: the first `anvil_attempt`'s piece, from_level, success, lifetime_run)
- `weapon_unlocked`
- `hero_unlocked`
- `meta_upgrade`

### Economy
- `currency_earned` (source `run_bank`: what the profile really took from the run. A gate or an item banked before a kill and
  played again after a resume is counted once, docs/75 section 16; `run_end`'s `gold_banked` is the run's own sum)
- `currency_spent`
  - source/sink
  - amount

### Monetization later

Built instead (docs/58 7.3): `reward_offer`, `reward_result` (watched, skipped, failed, skip_owned, declined, no_ad, left), `store_purchase` (purchased, pending, cancelled, failed, already_owned; restored and purchased_late for a grant by the store's query), `ad_counters`, `play_session`. The names below were the first sketch.

- `rewarded_offer_shown`
- `rewarded_started`
- `rewarded_completed`
- `iap_viewed`
- `iap_purchase`

Do not create separate event names for every weapon.

## Funnels

### First session
install/open
→ gameplay start
→ first kill
→ first upgrade
→ first room clear
→ first boss
→ run complete
→ second run start

### Economy
run reward
→ progression screen
→ spend
→ next run

## Metrics

- tutorial completion %
- time to first kill
- time to first upgrade
- first-run completion
- second-run-start rate
- average sessions/day
- session length
- D1/D7/D30
- boss fail rates
- upgrade pick rates
- hero/weapon win rates
- economy source/sink ratio

## Experiment discipline

Change one major hypothesis at a time.

Experiment record:
- hypothesis,
- control,
- treatment,
- target metric,
- guardrail metric,
- duration/sample,
- result,
- decision.

## Example

Hypothesis:
Showing 3 upgrade choices instead of 2 increases build ownership.

Primary:
- second-run rate.

Guardrails:
- choice screen time,
- run completion,
- crash rate.

Do not ship experiments with no decision rule.

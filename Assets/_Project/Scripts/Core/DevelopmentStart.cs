using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security;
using Cryptforge.Content;
using Cryptforge.Save;
using UnityEngine;

// The EditMode suite answers DevelopmentStart.DevelopmentBuildOverride as a release build would, to show that every
// development file is then ignored (DevelopmentSwitchTests).
[assembly: InternalsVisibleTo("Project.EditModeTests")]

namespace Cryptforge.Core
{
    // Lets a development build or a scene test start the run on a floor other than the one Gameplay.unity carries, without
    // editing the scene: a line holding a floor id in <profile folder>/development/start-floor.txt selects a floor from
    // Resources/Development. Only the Editor and a development build ever look, so a player's release build always starts
    // on the authored floor whatever the file says, and the proof floor stays unreachable. A missing, empty, unreadable or
    // unknown id leaves the authored floor in place too. EncounterController.Initialize asks once, inside Awake: this must
    // therefore never throw and never write to the console, since a scene test asserts no unexpected logs.
    //
    // Every switch below reads its file through ReadFirstLine or Exists, and they are the one gate: outside the Editor and a
    // development build they build no path and read nothing, so a release build answers every switch as if the folder were
    // empty, whatever a development APK installed before it left there. A switch added later is behind the gate without
    // asking for it (gate-arrival.txt was the one switch that forgot its own test, until 2026-12-04).
    public static class DevelopmentStart
    {
        public const string FolderName = "development";
        public const string StartFloorFileName = "start-floor.txt";
        // A run seed, so two development runs can be handed the same offers: a whole number, or any text, hashed.
        public const string RunSeedFileName = "run-seed.txt";
        // Any text in it arms the depth proof on the foundry map (DepthProofArrangement), a device check of structure depth.
        public const string DepthProofFileName = "depth-proof.txt";
        public const string RegionPreviewFileName = "region-preview.txt";
        public const string GateArrivalFileName = "gate-arrival.txt";
        public const string AutopilotFileName = "autopilot.txt";
        public const string HordeProbeFileName = "horde-probe.txt";
        public const string FloorClockFileName = "floor-clock.txt";
        public const string SkillsFileName = "skills.txt";
        public const string HeroFileName = "hero.txt";
        // The Resources subfolder the development-only floors live in; nothing else may live there, because every floor in
        // it is a candidate and Resources folders ship with the build whether or not anything reads them.
        public const string ResourcesFolder = "Development";

        // Whether this is the Editor or a development build, the only builds that read the development folder: a test sets
        // it in place of the platform's answer (as MonetisationRuntime.DevelopmentBuildOverride does) and restores null.
        // Null asks the platform.
        internal static bool? DevelopmentBuildOverride;

        private static bool IsDevelopmentBuild => DevelopmentBuildOverride ?? (Application.isEditor || Debug.isDebugBuild);

        // Inside the profile folder but apart from the profile files, like the telemetry folder, so a scene test that
        // points the profile at a temporary folder writes and deletes this with it.
        public static string StartFloorPath => PathOf(StartFloorFileName);
        public static string RunSeedPath => PathOf(RunSeedFileName);
        public static string RegionPreviewPath => PathOf(RegionPreviewFileName);

        // Separate from floor selection: this changes only the arena, not authored progression. The foundry is the game's
        // first floor and every release build plays it. The Editor and a development build may still name the legacy
        // "hall" (the scene tests' default arena, see TestProfile) or the "wide" preview; "foundry" or no file is the
        // foundry.
        public static bool WideRegionPreview() =>
            string.Equals(ReadFirstLine(RegionPreviewFileName), "wide", StringComparison.Ordinal);
        public static bool HallRegion() =>
            string.Equals(ReadFirstLine(RegionPreviewFileName), "hall", StringComparison.Ordinal);
        public static bool FoundryRegion() => !WideRegionPreview() && !HallRegion();

        // Any text in it opens a foundry run with the gate's arrival (GateArrivalView), which holds the first wave, instead
        // of the map choice. Only the Editor and a development build look; an armed depth proof takes precedence.
        public static string GateArrivalPath => PathOf(GateArrivalFileName);
        public static bool GateArrival() => FoundryRegion() && !DepthProof() &&
            !string.IsNullOrEmpty(ReadFirstLine(GateArrivalFileName));

        // Any text in it hands the foundry run to DevelopmentAutopilot, a hands-off player for device checks.
        public static string AutopilotPath => PathOf(AutopilotFileName);
        public static bool Autopilot() => FoundryRegion() && !string.IsNullOrEmpty(ReadFirstLine(AutopilotFileName));

        // How the autopilot plays, from the same file: "linger" and "idle" are measurement modes (DevelopmentAutopilot),
        // anything else plays the floor; a cohort's name among the words ("standing", "first-card", "clumsy",
        // "auto-farmer"; AutopilotCohort.FromSwitch) says who plays it, the careful pilot when none does.
        public static string AutopilotMode() =>
            Autopilot() ? (ReadFirstLine(AutopilotFileName) ?? string.Empty).Trim() : string.Empty;

        // A whole number in it pads the foundry's first wave with that many more of its first enemy: a device probe of the
        // frame time at the horde's crowd before the horde itself exists (docs/41). Nothing without the file.
        public static string HordeProbePath => PathOf(HordeProbeFileName);
        public static int HordeProbe() =>
            int.TryParse(ReadFirstLine(HordeProbeFileName), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int count) && count > 0 ? count : 0;

        // A number of seconds in it starts each foundry floor's clock that far on (HordeClock): a look at the last minute
        // and the overrun on a device or in a test without waiting five minutes. Nothing without the file.
        public static string FloorClockPath => PathOf(FloorClockFileName);
        public static float FloorClockStart() =>
            float.TryParse(ReadFirstLine(FloorClockFileName), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float seconds) && seconds > 0f ? seconds : 0f;

        // docs/57's skills 2 and 3 before phase 4 opens them: "2" in it gives a run the hero's skill 2 beside its first, "3"
        // its skills 2 and 3 - the Editor's measurement with the skills on (HordePacingMeasurement, the parity table), and a
        // device session's. Only the Editor and a development build look; anything else, or no file, is skill 1 alone, as
        // every release build plays until the first clear and the Forge open them.
        public static string SkillsPath => PathOf(SkillsFileName);
        public static int SkillSlots() =>
            int.TryParse(ReadFirstLine(SkillsFileName), out int slots) && slots >= 2 && slots <= 3 ? slots : 1;

        // docs/62's P0a, the Outworks mechanics probe: any text in it but "off" has a run that begins on floor 1 of the foundry
        // play the Outworks phase in the court before the floor's halls (EncounterController.Outworks.cs) - the Tithe Anvils,
        // the Keeper and its key, the pads over the pit, the Bell and the Ascent Stair - with floor 1's halls trimmed as
        // OutworksRule says. Only the Editor and a development build look; nothing without the file, so a release build and
        // the default batch play the shipped floor.
        public const string OutworksFileName = "outworks.txt";
        public static string OutworksPath => PathOf(OutworksFileName);
        public static bool Outworks()
        {
            string line = ReadFirstLine(OutworksFileName);
            return FoundryRegion() && !string.IsNullOrEmpty(line) && !string.Equals(line, "off", StringComparison.Ordinal);
        }

        // docs/62 section 13's jump probe: on a run that plays the Outworks (outworks.txt above) the hero jumps with a double tap
        // on the stick's field; any text in this file but "off" adds a jump button at the bottom right while the phase runs
        // (JumpButtonView), the double tap staying on beside it. Only the Editor and a development build look; nothing without
        // the file, and nothing at all without the Outworks.
        public const string JumpButtonFileName = "jump-button.txt";
        public static string JumpButtonPath => PathOf(JumpButtonFileName);
        public static bool JumpButton()
        {
            string line = ReadFirstLine(JumpButtonFileName);
            return !string.IsNullOrEmpty(line) && !string.Equals(line, "off", StringComparison.Ordinal);
        }

        // docs/65 step B4a, the open map's first playable greybox: a line in it has a run that begins on floor 1 of the
        // foundry play on the open map in place of the court - "A", "B" or "C" picks the owner's layout, any other text means
        // A (OpenMapStart.KeyFromSwitch) - with the floor's horde walking in by path from the edge mouths, and docs/62 section
        // 13's jump landing by the map. It takes precedence over outworks.txt. Only the Editor and a development build look;
        // nothing without the file (nor with an empty one), so a release build, the default batch and the simulation play the
        // shipped floor.
        public const string OpenMapFileName = "open-map.txt";
        public static string OpenMapPath => PathOf(OpenMapFileName);
        // The file's first line, for OpenMapStart.KeyFromSwitch; null without the file, off the foundry, or in a release build.
        public static string OpenMapSwitch() => FoundryRegion() ? ReadFirstLine(OpenMapFileName) : null;

        // docs/66 step M1, the two new floors in greybox: a line in it has a run that begins on floor 1 of the foundry play
        // that floor on a new map - "choir" the Choir of Gears and its bell, "observatory" the Ashen Observatory and its ash
        // tide, either case, any other text the Choir (NewFloorStart.KeyFromSwitch) - its rooms at the map's sites, the
        // Warden out of its gate; floor 2 on as shipped. It takes precedence over open-map.txt and outworks.txt. Only the
        // Editor and a development build look; nothing without the file (nor with an empty one), so a release build, the
        // default batch and the simulation play the shipped floor.
        // docs/71 M3, the new floors placed as floors 4 and 5 (docs/66 M3): any text in it but "off" has a run on the foundry
        // that begins on the authored Descent climb six stages - floors 1-3 on the court as shipped, the Choir of Gears as
        // floor 4, the Ashen Observatory as floor 5 (each on its map with its rule, the Warden standing in at its gate), then
        // the Final Swarm as floor 6, raised to its new height - and the map choice offer the two new floors once reached
        // (FloorDefinition.PlacedNextFloor, EncounterController.PlacesNewFloors). It takes precedence over new-floor.txt,
        // open-map.txt and outworks.txt: floors 1-3 play as shipped. Only the Editor and a development build look; nothing
        // without the file, so a release build, the default batch and the simulation play the shipped climb.
        public const string FloorsFourFiveFileName = "floors-4-5.txt";
        public static string FloorsFourFivePath => PathOf(FloorsFourFiveFileName);
        public static bool FloorsFourFive() => FoundryRegion() && SwitchOn(FloorsFourFiveFileName);

        public const string NewFloorFileName = "new-floor.txt";
        public static string NewFloorPath => PathOf(NewFloorFileName);
        // The file's first line, for NewFloorStart.KeyFromSwitch; null without the file, off the foundry, or in a release build.
        public static string NewFloorSwitch() => FoundryRegion() ? ReadFirstLine(NewFloorFileName) : null;

        // docs/63's weapon roster, on for every foundry run since the switch (docs/63 section 15): a run's cards draw from the
        // roster - the hero's own weapon, then the shared weapons (the Daggers, the Magma Mortar, the Forge Bow, the Cinder
        // Saw), every other hero's own weapon never (CombatSetup, WeaponRoster) - with the crowd-weapon guarantee, and Ilya
        // unlocks on any clear of The Foundry. "off" as the file's first line turns it off, for comparisons with the open
        // catalogue every hero drew from before (the Sword, the Staff and the Daggers for both heroes, no guarantee, Ilya's
        // unlock the Staff carried): the simulation's FoundryLevers.WeaponRoster and CrowdWeaponGuarantee off, the research's
        // `legacy`. Any other text, an empty or a missing file leaves it on. Only the Editor and a development build look, so
        // a release build always plays the roster. The legacy hall (region-preview.txt "hall") and the wide preview hand out
        // no weapon card and keep the old unlock, as they always did.
        public const string WeaponRosterFileName = "weapon-roster.txt";
        public const string WeaponRosterOff = "off";
        public static string WeaponRosterPath => PathOf(WeaponRosterFileName);
        public static bool WeaponRoster()
        {
            if (!FoundryRegion())
                return false;
            // A release build reads no development file (ReadFirstLine gives null there), so it always plays the roster.
            return !string.Equals(ReadFirstLine(WeaponRosterFileName), WeaponRosterOff, StringComparison.Ordinal);
        }

        // A hero id in it plays that hero whatever the profile chose (docs/45). Nothing without the file.
        public static string HeroPath => PathOf(HeroFileName);
        public static string HeroId() => ReadFirstLine(HeroFileName);

        // docs/46's third hero, the Riftblade (Nix Vane), built 2026-12-06 behind this switch alone: any text in it but "off"
        // puts the Riftblade on the roster - the hero choice on the forge and the map choice's hero cards show it third, it
        // may be played whether or not it is unlocked (a development build opens every hero), and hero.txt may name it
        // (hero_riftblade). Its definition loads from Resources/RiftbladeResourcePath only then. Only the Editor and a
        // development build look; nothing without the file, so a release build and the default batch play the two heroes
        // as shipped, whatever the folder holds.
        public const string RiftbladeFileName = "nix.txt";
        public const string RiftbladeResourcePath = "DevelopmentHeroes/Hero_Riftblade";
        public static string RiftbladePath => PathOf(RiftbladeFileName);
        public static bool Riftblade() => SwitchOn(RiftbladeFileName);

        // docs/69's three new heroes, built in the scene 2026-12-07 behind a switch each, as the Riftblade (the lead's call:
        // the owner tries one at a time until the new shared weapons exist): any text in the file but "off" puts the hero on
        // the roster after the Riftblade's place - the Bastion Orr Bramm (bastion.txt), the Voltwright Tess Coil
        // (voltwright.txt), the Beaconkeeper Sable Quill (beaconkeeper.txt) - so the forge's chooser and the map choice show
        // it, hero.txt may name it (hero_bastion, hero_voltwright, hero_beaconkeeper), it may be played locked or not, and its
        // signature weapon becomes a signature (WeaponRoster.Signatures: it leaves every other hero's cards). Its definition
        // loads from Resources/<its resource path> only then. Only the Editor and a development build look; nothing without
        // the files, so a release build and the default batch play the heroes as shipped, whatever the folder holds.
        public const string BastionFileName = "bastion.txt";
        public const string VoltwrightFileName = "voltwright.txt";
        public const string BeaconkeeperFileName = "beaconkeeper.txt";
        public const string BastionResourcePath = "DevelopmentHeroes/Hero_Bastion";
        public const string VoltwrightResourcePath = "DevelopmentHeroes/Hero_Voltwright";
        public const string BeaconkeeperResourcePath = "DevelopmentHeroes/Hero_Beaconkeeper";
        public static string BastionPath => PathOf(BastionFileName);
        public static string VoltwrightPath => PathOf(VoltwrightFileName);
        public static string BeaconkeeperPath => PathOf(BeaconkeeperFileName);
        public static bool Bastion() => SwitchOn(BastionFileName);
        public static bool Voltwright() => SwitchOn(VoltwrightFileName);
        public static bool Beaconkeeper() => SwitchOn(BeaconkeeperFileName);

        // The development heroes in the roster's order after the scene's own (CombatSetup.Roster): the Riftblade, then
        // docs/69's three; each with its switch and its definition's place in Resources.
        public static readonly string[] DevelopmentHeroResourcePaths =
            { RiftbladeResourcePath, BastionResourcePath, VoltwrightResourcePath, BeaconkeeperResourcePath };

        // A development hero's definition's place in Resources by the hero's id ("hero_bastion" at ".../Hero_Bastion"),
        // whether or not its switch is on; null for any other id. The arena draws a rival by it (ArenaScreen.Look): what may
        // be played is the roster's alone (DevelopmentHeroOn).
        public static string DevelopmentHeroResourcePath(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
                return null;
            foreach (string path in DevelopmentHeroResourcePaths)
            {
                if (path.EndsWith("/" + heroId, StringComparison.OrdinalIgnoreCase))
                    return path;
            }
            return null;
        }

        // Whether the development hero at index (DevelopmentHeroResourcePaths' order) is switched on.
        public static bool DevelopmentHeroOn(int index)
        {
            switch (index)
            {
                case 0:
                    return Riftblade();
                case 1:
                    return Bastion();
                case 2:
                    return Voltwright();
                case 3:
                    return Beaconkeeper();
                default:
                    return false;
            }
        }

        // docs/70's three new shared weapons, built in the scene 2026-12-07 behind this switch: any text in it but "off" puts
        // the Gravity Anvil, Ember Mines and the Searing Lance in the roster's shared pool after the shipped weapons
        // (SharedWeaponPool, the simulation's FoundryLevers.SharedWeapons body: Always while it is on, Never without it), so
        // every hero's cards may hand them over - with bastion.txt, voltwright.txt and beaconkeeper.txt, the six-hero roster
        // docs/70 measured. Only the Editor and a development build look; nothing without the file, so a release build, the
        // default batch and the simulation play the shipped pool.
        // docs/75 section 9: any text in it but "off" writes the climb's checkpoint at every Descend and clears it as a run
        // starts and ends (ClimbCheckpoints), and a start that finds one goes on with that climb (section 11). Where the map
        // choice would open the player is asked first (ResumeOfferView, section 15). Only the Editor and a development build
        // look; nothing without the file, so a release build writes no checkpoint and shows no offer.
        public const string ResumeFileName = "resume.txt";
        public static string ResumePath => PathOf(ResumeFileName);
        public static bool Resume() => SwitchOn(ResumeFileName);

        // The new player's guidance (FirstRunGuide, the first-ten-minutes review of 2026-12-17): any text in it but "off"
        // turns it on - the hints of a new profile's first runs, its first launch without the map choice, the stop cards'
        // risk line and the first result's pointer. A text that begins with "new" ("new 1", "new 2") also takes this profile
        // for a new player's, once for each distinct text, so the guidance can be looked at on a phone that has long been
        // played. Only the Editor and a development build look; nothing without the file.
        public const string FirstRunFileName = "first-run.txt";
        public static string FirstRunPath => PathOf(FirstRunFileName);
        public static bool FirstRun() => SwitchOn(FirstRunFileName);
        public static string FirstRunReplay()
        {
            string line = ReadFirstLine(FirstRunFileName);
            return line != null && line.StartsWith("new", StringComparison.Ordinal) ? line : null;
        }

        public const string SharedWeaponsFileName = "shared-weapons.txt";
        public static string SharedWeaponsPath => PathOf(SharedWeaponsFileName);
        public static bool SharedWeapons() => SwitchOn(SharedWeaponsFileName);
        public static Cryptforge.Progression.SharedWeaponsJoin SharedWeaponsWhen() =>
            SharedWeapons() ? Cryptforge.Progression.SharedWeaponsJoin.Always : Cryptforge.Progression.SharedWeaponsJoin.Never;

        // docs/73 task 51 (docs/74 section 12): any text in it but "off" has the local arena fight under the six heroes'
        // table, ArenaTables.Local(true) - ArenaRules.SixHeroes, version 3: the ladders' and the open offers' rivals drawn
        // from all six, a build of any of them, six hero cards on the arena's build page, a save carried across the switch
        // restamped to the table (ArenaSaveStore.Load). Which of the four new heroes the player may take stays their own
        // switches' (nix.txt, bastion.txt, voltwright.txt, beaconkeeper.txt): without one, its hero is a rival only. Read
        // as the arena opens. Only the Editor and a development build look; nothing without the file, so a release build
        // and the default batch fight under ArenaRules.Current as shipped.
        public const string ArenaSixHeroesFileName = "arena-six.txt";
        public static string ArenaSixHeroesPath => PathOf(ArenaSixHeroesFileName);
        public static bool ArenaSixHeroes() => SwitchOn(ArenaSixHeroesFileName);

        // docs/76 section 3.2 (docs/73 task 61): any text in it but "off" has the achievements earned as a run is played
        // (AchievementService), told by a notice during it and by a card on the result screen, and listed on a page the Relic
        // Forge opens (AchievementsView). They give a badge and nothing else, and are kept in a file of their own beside the
        // profile (AchievementStore), which the profile never reads. Only the Editor and a development build look; nothing
        // without the file, so a release build counts nothing, writes nothing and shows nothing of them.
        public const string AchievementsFileName = "achievements.txt";
        public static string AchievementsPath => PathOf(AchievementsFileName);
        public static bool Achievements() => SwitchOn(AchievementsFileName);

        // The readability fixes a player sees (ArtDirection/2026-12-17/hud-audit): any text in it but "off" has the battle HUD
        // (HudClearView), the Forge and the Anvil use HudLayout.Clear's sizes and colours - the health bar ending beside the
        // third skill's button, brighter room pips and experience bar, plates behind words over the world, larger small texts
        // and minimums, the gold beside its coin. Read as each view starts. Only the Editor and a development build look;
        // nothing without the file, so a release build and the default batch draw every screen as shipped.
        public const string HudClearFileName = "hud-clear.txt";
        public static string HudClearPath => PathOf(HudClearFileName);
        public static bool HudClear() => SwitchOn(HudClearFileName);

        // The arena opened over the map choice as the scene loads (ArenaDevelopmentEntry, docs/55 section 11.5): the file's first
        // line, or null for none. Read here since 2026-12-22, so it stands behind the one gate like every other switch.
        public const string ArenaEntryFileName = "arena.txt";
        public static string ArenaEntryPath => PathOf(ArenaEntryFileName);
        public static string ArenaEntry() => ReadFirstLine(ArenaEntryFileName);

        // The first sound layer (docs/85): any text in it but "off" gives the scene its ear and its voices (SoundStage) and the
        // pause screen a sound row. Read as the run is composed. Only the Editor and a development build look; without the file
        // there is no listener, no source and no clip in memory, and the game is as silent as it shipped.
        public const string SoundFileName = "sound.txt";
        public static string SoundPath => PathOf(SoundFileName);
        public static bool Sound() => SwitchOn(SoundFileName);

        // The settings page (docs/59 section 9): any text in it but "off" puts one Settings button where the language toggle
        // stands on the pause overlay and in the map choice's title band, and the toggle, the sound row, the skip and the
        // privacy policy's link move onto its page, with the credits, the version and "Delete my data". Read as each screen is
        // built. Only the Editor and a development build look; without the file every screen stays as it shipped.
        public const string SettingsFileName = "settings.txt";
        public static string SettingsPath => PathOf(SettingsFileName);
        public static bool Settings() => SwitchOn(SettingsFileName);

        // The trial of the day (docs/89): any text in it but "off" puts today's trial on the map choice (MapChoiceView.Trial) with
        // its stamp page, its line on the HUD and on the result, and keeps the stamps in a file of their own (TrialStore).
        // Without the file nothing of it exists: no component, no view, no file, and every run is what it was. This is the one
        // place to turn it on for everybody: `=> true`.
        public const string DailyFileName = "daily.txt";
        public static string DailyPath => PathOf(DailyFileName);
        public static bool Daily() => SwitchOn(DailyFileName);

        // The near goals (docs/88): any text in it but "off" shows up to three of the closest things to win on the result
        // screen, in the forge hint's place (RunResultView.Goals.cs). Read as that view starts. Only the Editor and a
        // development build look; without the file nothing of them is made. To give them to every player, answer true here.
        public const string GoalsFileName = "goals.txt";
        public static string GoalsPath => PathOf(GoalsFileName);
        public static bool Goals() => SwitchOn(GoalsFileName);

        // A hero's switch: any text in its file but "off" - an empty file, "off" or no file leaves it off.
        private static bool SwitchOn(string fileName)
        {
            string line = ReadFirstLine(fileName);
            return !string.IsNullOrEmpty(line) && !string.Equals(line, "off", StringComparison.Ordinal);
        }

        // docs/67's progression and time pressure (the owner's phone session of 2026-12-06): any text in it but "off" has a
        // foundry run play ProgressionLever.Proposed - the horde pays its experience past the floor's clock, the floor's danger
        // climbs on a curve without a seam (FloorDanger: health, damage, the crowd, the champions) and holds as the gate
        // opens, the HUD's clock says the danger's rank, a weapon or tome at its last level keeps levelling (the overlevel)
        // and the floor's end sweeps the lever's share of the experience left lying. Only the Editor and a development build
        // look; nothing without the file, so a release build, the default batch and the simulation play today's game.
        public const string ProgressionFileName = "progression.txt";
        public static string ProgressionPath => PathOf(ProgressionFileName);
        public static bool Progression()
        {
            string line = ReadFirstLine(ProgressionFileName);
            return !string.IsNullOrEmpty(line) && !string.Equals(line, "off", StringComparison.Ordinal);
        }

        // Development builds and the Editor may play any hero, locked or not, so the owner can try one early.
        public static bool AllHeroesOpen() => IsDevelopmentBuild;

        // The Vanguard wears its Blender-rendered set (RenderedCharacterAnimator; the owner, 2026-11-22), which replaced the
        // cut-out puppet (PuppetAnimator, the owner's 2026-10-29 choice) and the painted frames (VanguardAnimator) before
        // it. The older looks stay for comparison: this file existing, whatever it holds (an empty one from
        // `adb shell touch` counts), gives the Vanguard back its painted frames; puppet.txt (below) its puppet. They are
        // the Vanguard's looks alone and leave every other hero as it is. Nothing without the files.
        public const string PaintedFramesFileName = "painted-frames.txt";
        public static string PaintedFramesPath => PathOf(PaintedFramesFileName);
        public static bool PaintedFrames() => Exists(PaintedFramesFileName);
        public const string PuppetFileName = "puppet.txt";
        public static string PuppetPath => PathOf(PuppetFileName);
        public static bool Puppet() => Exists(PuppetFileName);

        // A weapon id in it starts the run's hero with that weapon instead of its own (the Editor or a development build
        // only). Every hero starts with its own weapon only since 2026-11-22 (the Vanguard its Sword, Ilya its Staff), so
        // this is how the scene tests that pin the Staff's and the Daggers' runs to the simulation, and the research's
        // M1 (horde-weapon.txt), still start the Vanguard with them. An unknown id, an empty or a missing file changes
        // nothing.
        public const string StartWeaponFileName = "start-weapon.txt";
        public static string StartWeaponPath => PathOf(StartWeaponFileName);
        public static string StartWeaponId()
        {
            string id = ReadFirstLine(StartWeaponFileName)?.Trim();
            return string.IsNullOrEmpty(id) ? null : id;
        }

        // docs/58 7.4: how the offline fake rewarded video ends, so every state of the result screen's offer can be captured
        // - "completed" (also no file), "skipped", "failed" (no fault of the player's: one retry, then the offer ends) or
        // "noad" (no video ever fills: the button says so). Read as each run begins (MonetisationRuntime.BeginRun), in
        // lower case; anything else is "completed". Only the Editor and a development build look: a release build's fake
        // never fills, whatever this says (FakeRewardedVideo.ConfigureForBuild, docs/61).
        public const string AdsFileName = "ads.txt";
        public const string AdsCompleted = "completed";
        public const string AdsSkipped = "skipped";
        public const string AdsFailed = "failed";
        public const string AdsNoAd = "noad";
        public static string AdsPath => PathOf(AdsFileName);
        public static string AdsOutcome()
        {
            string line = ReadFirstLine(AdsFileName);
            return string.IsNullOrEmpty(line) ? null : line.ToLowerInvariant();
        }

        public static string DepthProofPath => PathOf(DepthProofFileName);

        // Under the seed's rules: only the Editor and a development build look, and a missing, empty or unreadable file
        // leaves the run alone. It only arranges the foundry, so it means nothing without the foundry preview.
        public static bool DepthProof() => !string.IsNullOrEmpty(ReadFirstLine(DepthProofFileName));

        // "off" in it keeps the map choice (MapChoiceView) from opening before a run: scene tests (TestProfile writes it)
        // and device sessions that need the run to start by itself. Only the Editor and a development build look.
        public const string MapChoiceFileName = "map-choice.txt";
        public static string MapChoicePath => PathOf(MapChoiceFileName);
        public static bool MapChoiceOff() => string.Equals(ReadFirstLine(MapChoiceFileName), "off", StringComparison.Ordinal);

        // Whether the start-floor file names a floor (the Editor or a development build only): such a run starts where the
        // file says, and no map is offered.
        public static bool NamesStartFloor() => !string.IsNullOrEmpty(ReadStartFloorId());

        // Whether a run starts with the map choice: always in a release build, which reads no development file
        // (ReadFirstLine); in the Editor and a development build on the foundry, unless a development file already decides
        // how the run starts or plays (a start floor, the arrival, the depth proof, the autopilot, the density probe) or
        // map-choice.txt says "off".
        public static bool OffersMapChoice() => FoundryRegion() && !MapChoiceOff() && !NamesStartFloor() &&
            !GateArrival() && !DepthProof() && !Autopilot() && HordeProbe() == 0;

        // The seed the file names, under the same rules as the floor: only the Editor and a development build look, and
        // a missing, empty or unreadable file means no seed was chosen.
        public static bool TryRunSeed(out int seed)
        {
            seed = 0;
            string text = ReadFirstLine(RunSeedFileName);
            if (string.IsNullOrEmpty(text))
                return false;
            seed = RunSeeds.Parse(text);
            return true;
        }

        // The floor a run starts on: the one the file names, when this is the Editor or a development build and the id
        // matches a floor of the authored Descent (floor 2, floor 3...) or one in Resources/Development; the authored floor
        // in every other case. Resources are only touched
        // when a file actually named something, so a normal run pays nothing for this hook at startup.
        public static FloorDefinition FirstFloor(FloorDefinition authored)
        {
            string id = ReadStartFloorId();
            if (string.IsNullOrEmpty(id))
                return authored;

            // A floor of the authored Descent itself (floor 2, floor 3...), reached without playing the ones before it.
            var seen = new System.Collections.Generic.HashSet<FloorDefinition>();
            for (FloorDefinition floor = authored; floor != null && seen.Add(floor); floor = floor.NextFloor)
            {
                if (string.Equals(floor.Id, id, StringComparison.Ordinal))
                    return floor;
            }

            FloorDefinition[] candidates = Resources.LoadAll<FloorDefinition>(ResourcesFolder);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] != null && string.Equals(candidates[i].Id, id, StringComparison.Ordinal))
                    return candidates[i];
            }
            return authored;
        }

        private static string PathOf(string fileName) => Path.Combine(ProfileLocation.Resolve(), FolderName, fileName);

        private static string ReadStartFloorId() => ReadFirstLine(StartFloorFileName);

        // Whether the development folder holds the file: always false outside the Editor and a development build, under
        // the same never-throw rule as ReadFirstLine.
        private static bool Exists(string fileName)
        {
            if (!IsDevelopmentBuild)
                return false;
            try
            {
                return File.Exists(PathOf(fileName));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is ArgumentException || exception is NotSupportedException || exception is SecurityException)
            {
                return false;
            }
        }

        // The first non-empty trimmed line of the development folder's file, or null when there is no file or nothing
        // readable in it - and always null outside the Editor and a development build, which never look. Every failure a
        // path from outside this code can produce is swallowed, not only the two the storage itself raises: an exception
        // here would end the run inside Awake, before the player ever sees the arena.
        private static string ReadFirstLine(string fileName)
        {
            if (!IsDevelopmentBuild)
                return null;
            try
            {
                string path = PathOf(fileName);
                if (!File.Exists(path))
                    return null;

                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string id = lines[i].Trim();
                    if (id.Length > 0)
                        return id;
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is ArgumentException || exception is NotSupportedException || exception is SecurityException)
            {
                return null;
            }
            return null;
        }
    }
}

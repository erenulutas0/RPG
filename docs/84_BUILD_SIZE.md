# 84 - What the APK holds and what can go (2026-12-22)

## Sahip için kısa özet

- APK 76,8 MB'tan 90,5 MB'a çıktı (+13,7 MB). Neredeyse tamamı yeni resim: 4. ve 5. katın düşmanları ve patronları
  (+8,3 MB), o katların taşı ve eşyaları (+3,4 MB), beceri ve kart ikonları (+0,7 MB). Kod yalnızca +0,4 MB.
- Telefonda kaplanan yer APK'dan büyük: kurulumda kod kütüphaneleri APK'dan bir kez daha açılıyor. 90,5 MB'lık APK
  yaklaşık **138 MB** yer tutuyor. Tek bir paketleme ayarı bunu yaklaşık 121 MB'a indirir; oyunda hiçbir şey değişmez.
- En kazançlı adım düşman resimlerini biraz daha sıkı sıkıştırmak (ASTC 4x4 yerine 5x5): APK'da **-6,5 MB**, bellekte
  -17 MB. İki kat büyütülmüş karşılaştırmada farkı zor gördüm; yine de telefonda gözle bakılmalı.
- Vuruş parlaması için her düşman karesinin ikinci bir beyaz kopyası var. Kahramanlarda bunu küçük bir gölgelendirici
  yapıyor; düşmanlarda da yaparsa APK -1,4 MB, bellek -10,6 MB.
- Mağaza sürümü zaten daha küçük olur (tahminen 5-6 MB, geliştirme kütüphaneleri olmadığı için). Dört yeni kahraman ve
  4-5. katlar o sürümde oyuncuya kapalı kalacaksa çıkarılmaları 20 MB daha kazandırır.
- Bu gece hiçbir ayarı değiştirmedim: "görünmediği kanıtlanabilir" bir tasarruf bulamadım, kalanların hepsi ya göz ya karar
  istiyor.

## 1. Method and limits

Unity was down, so everything is read from files. MB is 10^6 bytes.
- The APKs of 1e2af7b1 (76,814,063 bytes, 12-09) and 4bf9909a (90,499,483 bytes, 12-17) were unzipped and their
  serialized files parsed: every object, its class, and each texture's size, format and mip count. "APK" below is the object deflated
  by itself (level 6); the archive's own total is within 1 % of the sum.
- `TestResults/android-build.log` has no asset list ("player data was not rebuilt"); the last clean list is li49's (12-10).
  The object table above replaces it.
- Which root pulls an asset in was found by following GUIDs from `Gameplay.unity` and the Resources folders.
- ASTC sizes and PSNR were **measured** with the editor's own `astcenc` on source frames (up to 6 a folder, scaled to the
  folder). Encoding at 4x4 again gives the build's PSNR (42.2 against 42.2 dB) and 66-103 % of its bytes in the large
  folders, so the block-size ratios hold to about a tenth.
- Base, Ice and Gloam frames share names. Their totals are exact, the split between the three is not.
- Not done: no build, no import, nothing looked at on the phone. The commits since 4bf9909a change no asset but `Strings.txt`.

## 2. Where the bytes are (4bf9909a)

| Part | Raw MB | APK MB | Since 12-09 |
|---|---|---|---|
| Textures (1,840) | 131.11 | 66.65 | +12.37 |
| Other player data (3,933 sprites, light data, shaders, scene) | 8.11 | 5.30 | about +0.95 |
| Native libraries, arm64 only | 47.52 | 17.04 | +0.30 (`libil2cpp`) |
| IL2CPP metadata and managed resources | 4.14 | 1.38 | +0.05 (metadata) |
| Dex, manifest, resources | 0.19 | 0.10 | - |

`libunity.so` is 9.38 MB of the APK (the development player), `libil2cpp.so` 7.12. Shaders are 0.34 MB, the only font 0.03,
meshes 0.07; there is no audio clip. None of those is worth work.

**What grew:**

| New since 12-09 | Textures | APK MB |
|---|---|---|
| Floors 4-5 enemies and bosses (13 folders; Astronomer 1.98, Nine 1.93, Bell Thrall 0.84, Lens Stalker 0.74) | 594 | +8.28 |
| Floors 4-5 stone and props (`Art/Environment/Halls`) | 24 | +3.42 |
| Skill icons 0.46, upgrade icon atlas 0.19 | 12 | +0.65 |
| Sprite objects of the above | - | +0.31 |
| Code (`libil2cpp`, metadata) | - | +0.35 |

**Textures by group:**

| Group | Raw MB | APK MB |
|---|---|---|
| Enemies and bosses, floors 1-5 | 52.4 | 21.2 |
| of which Ice and Gloam recolours of floors 1-3's enemies | 10.7 | 5.4 |
| Two shipped heroes | 11.3 | 5.7 |
| Four switched heroes and their 12 skill icons | 15.4 | 8.9 |
| Foundry, halls, platform and backdrops (scene references) | 18.6 | 14.0 |
| `Resources/Ice` and `Resources/Gloam` | 17.1 | 10.7 |
| Baked foundry props in `Resources` | 4.9 | 2.5 |
| UI and effects | 8.4 | 3.6 |

**Resources folders.** The 16 floors in `Resources/Development` pull in **no** texture of their own: the scene already
reaches everything they name. `Resources/DevelopmentHeroes` alone pulls in the four switched heroes, 8.88 MB. Floors 4-5
do not come from Resources but from the scene, through `Floor_GloamGardens._placedNextFloor` (enemies) and
`PlatformMaterials` (halls).

**Duplicates.** One byte-identical pair in the whole build, 4.6 KB (`CHR_LensStalker_rear-focus-0/1_Flash`).

**Import settings.** All project textures have the Android override in ASTC (1,573 at 4x4, 326 at 6x6 in the project) and none is readable.
Crunch does not exist for ASTC. Sprites carry no physics outline (Unity already writes an empty one), so switching
`spriteGenerateFallbackPhysicsShape` off saves nothing.

## 3. The 60 largest textures

The camera shows 9 world units across 1080 pixels (`Gameplay.unity`, `ArenaCameraFollow`): **120 pixels a unit**. The last
column is texels a unit, and texels a pixel in brackets: above 1 the texture is shrunk on the screen, under 1 enlarged.
It is empty where the UV density varies by surface. These 60 are 38.3 of the 66.7 MB.

| # | Texture | Size | ASTC | Raw MB | APK MB | Texels/unit (per pixel) |
|---|---|---|---|---|---|---|
| 1 | `Art/Characters/Voltwright/CHR_Voltwright_0.png` | 1728x2048 | 4x4 | 3.54 | 2.09 | 100 (0.83) |
| 2 | `Art/Characters/Beaconkeeper/CHR_Beaconkeeper_0.png` | 1984x2048 | 4x4 | 4.06 | 2.03 | 100 (0.83) |
| 3 | `Art/Characters/Riftblade/CHR_Riftblade_0.png` | 1664x1764 | 4x4 | 2.94 | 1.59 | 100 (0.83) |
| 4 | `Art/Characters/Bastion/CHR_Bastion_0.png` | 2040x1024 | 4x4 | 2.09 | 1.38 | 64 (0.53) |
| 5 | `Art/Characters/Bastion/CHR_Bastion_1.png` | 2028x920 | 4x4 | 1.87 | 1.26 | 64 (0.53) |
| 6 | `Art/Props/Foundry/GateFacade.png` | 2048x1024 | 6x6, mips | 1.25 | 1.17 |  |
| 7 | `Art/Characters/CinderArcanist/CHR_CinderArcanist_0.png` | 2048x1024 | 4x4 | 2.10 | 1.12 | 100 (0.83) |
| 8 | `Resources/Gloam/GateFacade.png` | 2048x1024 | 6x6, mips | 1.25 | 1.12 |  |
| 9 | `Art/Characters/CinderArcanist/CHR_CinderArcanist_1.png` | 2048x1024 | 4x4 | 2.10 | 1.10 | 100 (0.83) |
| 10 | `Art/UI/UpgradeIcons/UI_UpgradeIcons.png` | 1020x1312 | 4x4 | 1.34 | 0.92 |  |
| 11 | `Resources/FoundryCavernV2.png` | 1024x1536 | 6x6 | 0.70 | 0.64 |  |
| 12 | `Art/Environment/ENV_Furnace_Cavern_v1.png` | 1024x1536 | 6x6 | 0.70 | 0.64 |  |
| 13 | `Art/Environment/ENV_Ice_Vault_v1.png` | 1024x1536 | 6x6 | 0.70 | 0.63 |  |
| 14 | `Art/Environment/ENV_Gloam_Garden_v1.png` | 1024x1536 | 6x6 | 0.70 | 0.63 |  |
| 15 | `Resources/FoundryShortBoiler.png` | 2048x1024 | 6x6, mips | 1.25 | 0.62 | 171 (1.42) |
| 16 | `Resources/Gloam/FoundryShortBoiler.png` | 2048x1024 | 6x6, mips | 1.25 | 0.61 | 171 (1.42) |
| 17 | `Art/Props/Foundry/FoundryEmbers.png` | 1024x1024 | 6x6, mips | 0.63 | 0.61 |  |
| 18 | `Resources/Ice/FoundryShortBoiler.png` | 2048x1024 | 6x6, mips | 1.25 | 0.61 | 171 (1.42) |
| 19 | `Resources/Gloam/FoundryEmbers.png` | 1024x1024 | 6x6, mips | 0.63 | 0.59 |  |
| 20 | `Art/Environment/Platform/ENV_Platform_Wall.png` | 1024x1024 | 6x6, mips | 0.63 | 0.58 |  |
| 21 | `Resources/Ice/FoundryEmbers.png` | 1024x1024 | 6x6, mips | 0.63 | 0.58 |  |
| 22 | `Art/Props/Foundry/FoundryMasonryV4.png` | 1024x1024 | 6x6, mips | 0.63 | 0.56 |  |
| 23 | `Art/Props/Foundry/FoundryIronV2.png` | 1024x1024 | 6x6, mips | 0.63 | 0.56 |  |
| 24 | `Art/Props/Foundry/FoundryPavingV8.png` | 1024x1024 | 6x6, mips | 0.63 | 0.56 |  |
| 25 | `Resources/FoundryBoiler.png` | 2048x1024 | 6x6, mips | 1.25 | 0.55 | 95 (0.79) |
| 26 | `Art/Environment/Gloam/GloamMasonryV1.png` | 1024x1024 | 6x6, mips | 0.63 | 0.55 |  |
| 27 | `Art/Environment/Ice/IcePavingV1.png` | 1024x1024 | 6x6, mips | 0.63 | 0.55 |  |
| 28 | `Art/Environment/Ice/IceMasonryV1.png` | 1024x1024 | 6x6, mips | 0.63 | 0.55 |  |
| 29 | `Art/Props/Foundry/FoundryCastIronV2.png` | 1024x1024 | 6x6, mips | 0.63 | 0.55 |  |
| 30 | `Art/Environment/Gloam/GloamPavingV1.png` | 1024x1024 | 6x6, mips | 0.63 | 0.54 |  |
| 31 | `Resources/Gloam/FoundryBoiler.png` | 2048x1024 | 6x6, mips | 1.25 | 0.54 | 95 (0.79) |
| 32 | `Resources/Ice/FoundryBoiler.png` | 2048x1024 | 6x6, mips | 1.25 | 0.54 | 95 (0.79) |
| 33 | `Art/Characters/Vanguard/CHR_VanguardBlender_4.png` | 1024x1024 | 4x4 | 1.05 | 0.54 | 100 (0.83) |
| 34 | `Resources/Ice/FoundryPavingV8.png` | 1024x1024 | 6x6, mips | 0.63 | 0.53 |  |
| 35 | `Resources/Gloam/FoundryPavingV8.png` | 1024x1024 | 6x6, mips | 0.63 | 0.53 |  |
| 36 | `Resources/Gloam/FoundryIronV2.png` | 1024x1024 | 6x6, mips | 0.63 | 0.53 |  |
| 37 | `Resources/Ice/FoundryIronV2.png` | 1024x1024 | 6x6, mips | 0.63 | 0.53 |  |
| 38 | `Art/Props/Foundry/FoundryPavingV10.png` | 1024x1024 | 6x6, mips | 0.63 | 0.53 |  |
| 39 | `Art/Characters/Vanguard/CHR_VanguardBlender_3.png` | 1024x1020 | 4x4 | 1.04 | 0.51 | 100 (0.83) |
| 40 | `Resources/Ice/FoundryCastIronV2.png` | 1024x1024 | 6x6, mips | 0.63 | 0.51 |  |
| 41 | `Art/Environment/Platform/ENV_Platform_Floor.png` | 1024x1024 | 6x6, mips | 0.63 | 0.51 |  |
| 42 | `Resources/Gloam/FoundryCastIronV2.png` | 1024x1024 | 6x6, mips | 0.63 | 0.51 |  |
| 43 | `Art/Environment/Halls/ChoirPavingV1.png` | 1024x1024 | 6x6, mips | 0.63 | 0.50 |  |
| 44 | `Art/Environment/Halls/ObservatoryPavingV1.png` | 1024x1024 | 6x6, mips | 0.63 | 0.50 |  |
| 45 | `Art/Characters/Vanguard/CHR_VanguardBlender_2.png` | 1024x952 | 4x4 | 0.97 | 0.49 | 100 (0.83) |
| 46 | `Art/Characters/Vanguard/CHR_VanguardBlender_1.png` | 1024x976 | 4x4 | 1.00 | 0.49 | 100 (0.83) |
| 47 | `Art/Characters/Vanguard/CHR_VanguardBlender_0.png` | 1024x1024 | 4x4 | 1.05 | 0.49 | 100 (0.83) |
| 48 | `Resources/Gloam/ENV_Platform_Floor.png` | 1024x1024 | 6x6, mips | 0.63 | 0.47 |  |
| 49 | `Resources/Ice/ENV_Platform_Floor.png` | 1024x1024 | 6x6, mips | 0.63 | 0.47 |  |
| 50 | `Art/Characters/Vanguard/CHR_VanguardBlender_5.png` | 1216x748 | 4x4 | 0.91 | 0.47 | 100 (0.83) |
| 51 | `Art/Environment/Halls/Props/observatory-dome_closed.png` | 1544x832 | 6x6 | 0.57 | 0.31 |  |
| 52 | `Art/Environment/Platform/ENV_Platform_Coping.png` | 1024x256 | 4x4, mips | 0.35 | 0.30 |  |
| 53 | `Art/Environment/Halls/Props/observatory-dome_open.png` | 1544x832 | 6x6 | 0.57 | 0.30 |  |
| 54 | `Art/Effects/Skills/VFX_Skill_Burn.png` | 1080x728 | 4x4 | 0.79 | 0.26 |  |
| 55 | `Art/Props/Foundry/ForgeKeeper.png` | 512x1024 | 6x6, mips | 0.32 | 0.26 |  |
| 56 | `Resources/Gloam/ForgeKeeper.png` | 512x1024 | 6x6, mips | 0.32 | 0.25 |  |
| 57 | `Resources/Ice/ForgeKeeper.png` | 512x1024 | 6x6, mips | 0.32 | 0.25 |  |
| 58 | `Resources/Gloam/GloamGrowth.png` | 1024x1024 | 6x6, mips | 0.63 | 0.24 |  |
| 59 | `Resources/FoundryCrane.png` | 1024x1024 | 6x6, mips | 0.63 | 0.24 | 95 (0.79) |
| 60 | `Resources/Gloam/FoundryCrane.png` | 1024x1024 | 6x6, mips | 0.63 | 0.23 | 95 (0.79) |

What the sizes say:
- **Characters are not too large.** Enemies are 128 texels a unit (1.07 a pixel) and most heroes 100 (0.83; the Bastion
  64). Halving any of them would show. Their saving is in the block size.
- **Backdrops are not too large**: 1536 rows over a 2340-row screen.
- **Iron and cast iron are too fine on plain faces**: the default wall mapping (`Builder.Quad`, 0.32 a unit) puts 328
  texels in a unit, 2.7 a pixel. Masonry walls (`WallQuad`, 2.8 units a repeat) are 3 a pixel, but the gate house maps
  the same masonry at 0.14 a unit, 1.2 a pixel, so halving masonry would show at the gate.
- **Mips**: 68 textures have them. The crane and the tall boiler are always enlarged at 1080 pixels, but a 720-pixel phone
  shows 80 pixels a unit and does use a mip there.

## 4. Texture memory by floor

The scene references every floor in a chain, so **all enemies of floors 1-5 are loaded from the first frame**. Only the Ice
and Gloam dress comes and goes. Reckoned from the raw sizes; render targets, generated textures and meshes are not in it.

| | MB |
|---|---|
| Scene references (two heroes 11.3, enemies 52.4, scenery 18.6, UI and effects 8.4) | 90.7 |
| Baked foundry props from Resources | 4.9 |
| **Floor 1** | **95.6** |
| **Floor 2** (+7.6 `Resources/Ice`) | **103.2** |
| **Floor 3** (+9.5 `Resources/Gloam`) | **105.1** |
| **Floors 4-5** (behind the switch; their art is already in the 90.7) | **95.6** |
| One switched hero, when loaded | +2.9 to 4.1, and its icons |

The enemies a single floor's own list names (with their recolours, which load together) take 18.7, 22.1, 21.9, 25.6 and
23.9 MB on floors 1-5. Loading only the current floor's would free about 27-34 MB.

**Eight climbs in a row (2026-12-23, `MultiRunSoak` with `soak-shipped.txt`: 8f168b05 as players get it, the six heroes by turns, three hours).**
Every climb walked all five floors and the finale and was won. At each result screen, after a collection: 245.6, 245.8, 245.8, 246.0, 243.9,
246.6, 247.4 and 248.2 MB in use, the managed heap 20 to 23 MB, 1,280 to 1,299 objects in the scene, no object kept across scenes but the one
that belongs there, 1,986 to 2,002 textures. What moves is the hero's own art; the three climbs of one hero end the same. The numbers are the
Editor's, so they show that nothing gathers, not what a phone uses.

## 5. Reductions, ranked

APK savings are against the 90.5 MB development APK. They do not add up exactly where two touch the same texture.

| # | Change | APK MB | Memory MB | Risk | How to verify |
|---|---|---|---|---|---|
| 1 | Enemy and boss bodies ASTC 4x4 -> **5x5** (1,311 `.meta`) | **-6.5** (measured) | -17.0 | Low: 32-42 dB against 36-48. Not invisible | **Eye**: a crowd and each boss, on the phone, before and after. Art tests that pin 4x4 must change |
| 2 | Same to 6x6 instead | -10.4 | -26.3 | Medium: 28-37 dB; thin edges break up | **Eye** |
| 3 | Heroes 4x4 -> 5x5 | -4.4 | -9.0 | Medium: the hero is always looked at, and enlarged | **Eye**, chooser and arena too |
| 4 | Iron and cast iron 1024 -> 512 (six files, with Ice and Gloam) | about -2.4 | -0.9, and -0.9 more on floors 2 and 3 | Low on plain faces; close-mapped pieces may soften | **Eye**: gate, workshop, crane on floors 1-3 |
| 5 | Enemy hit flash by shader (`RenderedCharacterFlash`, as the heroes) in place of 394 `_Flash` textures | -1.4, and about 0.1 of sprites | -10.6 | Code: `EnemyArtSet.Frame.Flash`, `CombatantView`, `CinderBloomView`; one more material in batching | Flash tests, frame time in a crowd, **eye** |
| 6 | UI and effect atlases 4x4 -> 5x5 | -1.0 | -3.3 | Medium: icons are flat and still | **Eye** |
| 7 | `CompressWithLz4HC` in `AndroidPrototypeBuild` and `AndroidReleaseBuild` | -0.8 (reckoned) | 0 | Low. Its gain is load time, not size | Build, compare size and start time |
| 8 | Drop `ENV_Furnace_Cavern_v1` from the scene: the foundry shows `FoundryCavernV2` instead | -0.6 | -0.7 | The hall, the scene tests' default arena, draws it, and the foundry needs a non-null plate | Code and test change first |
| 9 | Short boilers 2048x1024 -> 1024x512 (three files) | about -1.4 | -0.9 each | Medium: from 171 to 85 texels a unit, under the screen's 120 | **Eye**; not recommended |
| 13 | Only the hero a run draws in memory (`HeroArtReference`, `Resources/HeroArt`) | 0 | **-26 to -28** | **Done 2026-12-23.** Six heroes' sets are 32.5 MB (6.8, 6.0, 4.1, 5.2, 4.7, 5.7) and one is drawn. The arena loads a rival's as it draws it | `HeroArtReferenceTests`; the scene's load time on the phone |

**Release build only** (the development APK needs this content for its switches):

| # | Change | Saving | Note |
|---|---|---|---|
| 10 | The release player itself | about -5.5 APK | Already so in `AndroidReleaseBuild`: `libunity` 4.98 MB against 9.38 in the AAB of 12-05; the rest is `libil2cpp`, an estimate |
| 11 | ~~Leave out `Resources/DevelopmentHeroes` while the heroes are switched off~~ | - | Void since 2026-12-23: the four heroes ship (docs/95, decision 24) and the arena shows them |
| 12 | Leave out floors 4-5 while `_placedNextFloor` is switched off | -11.7, memory -28.2 | Needs a build step that clears the reference and `PlatformMaterials`' two halls. No use if the floors ship |

**Larger work, not now:** load each floor's enemies by itself (section 4; no APK gain); recolour enemies in a shader
instead of storing Ice and Gloam frames (up to -5.4 MB, but the recolours are painted, not a plain tint: a look change).
18 % of the enemy and boss frames' texels lie outside the figure's bounding box: trimming saves memory, hardly any APK.

**Compression.** The player data is stored raw and deflated by Gradle. In 128 KB blocks: raw 139.2 MB, deflate as now 71.9,
LZ4 78.2, LZ4HC 71.1. LZ4HC costs no size and reads faster.

## 6. For the lead: settings, none changed

1. **Space on the phone.** Gradle has `useLegacyPackaging true` and the manifest `extractNativeLibs="true"`, so the install
   holds the APK (90.5) and the unpacked libraries (47.5): **138 MB**. With both off the APK grows to about 121 MB and the
   install is about 121 MB too: **-17 MB on the phone, +30 MB to copy over**. It takes a Gradle/manifest
   post-process script; check that Swappy and the 16 KB alignment still pass (docs/61). For the full test phone this is
   the largest single gain that changes no pixel.
   **Done after the owner's yes (docs/95, decision 26):** `AndroidLibraryPackaging` changes the two words in the generated
   Gradle project; Run-UnityTests.ps1 and Check-Release.ps1 fail a build whose libraries are squeezed or not aligned to
   16 KB. Unity's own loader finds them in the APK (read in libmain.so: the unpacked folder first, the bare name second).
   Not yet started on a phone.
2. `managedStrippingLevel` Android is 1 (Low). Medium may cut `libil2cpp` and the metadata; not measurable without a build,
   and it can strip types reached by reflection. Try after the art steps, with the whole PlayMode suite and a phone run.
3. IL2CPP code generation is at its default (speed). "Smaller builds" may cut `libil2cpp`, at some frame time. Not measured.
4. `stripEngineCode` is on, the only ABI is arm64: nothing to gain.
5. `Assets/InitTestScene3955dda7-....unity` and its `.meta` are committed by accident (011328e2, a test runner leftover).
   Not in the build. **Removed** (d176250b).

## 7. What was applied

Nothing. The candidates for a provably invisible change came to nothing: no texture is readable, the sprites' physics
outlines are already empty, the one duplicate is 4.6 KB, and mips are used on narrower phones. When any `.meta` of section 5
changes, Unity must reimport it, the art tests and the gate must run, and one clean build (`BuildSizeReport.BuildCleanAndWrite`)
must confirm the saving.

**Recommended order:** 6.1 and row 7 (no pixel changes), row 1 after a look, row 5, then row 4. Together about -11 MB of APK
before 6.1's repackaging, and about 28 MB less texture memory.

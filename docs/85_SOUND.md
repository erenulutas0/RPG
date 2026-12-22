# 85 - Sound (2026-12-22)

## Sahip için özet

- Oyunda hiç ses yoktu. Artık bir **öneri** var: 77 kısa efekt ve 5 katın her biri için 16 saniyelik kısık bir uğultu. Hepsi
  sıfırdan üretildi (`Tools/Audio/forge_sounds.py`); hiçbir şey indirilmedi, lisans derdi yok.
- **Kimse henüz dinlemedi.** Bunları kulakla değil ölçüyle yaptım. "Güzel mi" sorusunun cevabı sende.
- **Bilgisayarda dinle, Unity gerekmez:** `ArtDirection/2026-12-22/sound/`. `01-bir-dakika.wav` bir dakikalık oyun gibi,
  `02-hepsi-tek-tek.wav` bütün sesler sırayla (hangisinin kaçıncı saniyede olduğu yanındaki README'de).
- `development/sound.txt` yoksa oyun bugünkü gibi sessiz. Açıkken duraklatma ekranına iki düğme gelir: "Ses: açık" ve
  "Ses düzeyi: %100".
- **Telefonda duymak için senin bir onayın gerekiyor.** Projede Unity'nin ses modülü kapalı (`Packages/manifest.json`'da yok).
  Eklenecek tek satır: `"com.unity.modules.audio": "1.0.0"`. O satır gelene kadar anahtar açık olsa bile oyun sessiz kalır ve
  günlüğe bir uyarı yazar. **Önerim: ekle.**
- Sesler APK'yı yaklaşık **1,2 MB** büyütür (hesap; bütçe 1,5 MB). Dosyalar anahtar kapalıyken de APK'nın içinde durur.
- Kalabalık gürültüye dönüşmüyor: saniyede 300 ölümde bile kalabalık en fazla 5 sesle konuşuyor, bir patronun uyarısı hiç
  düşmüyor. Ölçüm: uyarı, en gürültülü kalabalığın en az 13 dB üstünde.
- Unity bu gece kapalıydı: sahne testleri yazıldı ama **çalıştırılmadı**.

## 1. What it is

A first sound layer behind `development/sound.txt` (`DevelopmentStart.Sound`). Off, nothing of it exists: no listener, no source,
no clip in memory, no row on the pause screen. It hears events the game already raises and changes no rule.

The palette is the forge's: struck metal, ember, stone and bells, tuned to D so that rewards agree with each other and with the
bells. The dangers are the low, growing sounds; the rewards are the high, short ones. A player with the sound off loses nothing:
every tell keeps its mark on the floor.

## 2. The moments

| Moment | Heard as | Why |
|---|---|---|
| strike | a cut (blade), a blow (pierce, mines) or embers (area, aura), 3-4 variants of each | the attack is automatic: it says "you are working", quietly |
| crit | a bright ring on the strike | a crit is the build paying off |
| kill; many at once | a short crack of slag; past what the ear can count, one bigger fall | the crowd thins |
| coin, shard | a ring and a glass note, climbing a pentatonic scale while they keep coming | the streak is the reward |
| chest, level up, card, new weapon, gate or stair open | five rising figures, larger with what they give | each stops the hand for a moment |
| skill ready | a small ping | the thumb waits for it |
| skill cast | one for each of the 17 kinds | the hero's voice; two skills are told apart without looking |
| hero hurt; under 30 % health | a dull blow with the hit's size; a heartbeat, armed again over 45 % | the only two that ask for retreat |
| a boss's tell | one for each boss, exactly its telegraph long, climbing until the blow | the ear can count the dodge |
| the blow; reveal; enrage; fall | the answer to the tell; a gong; a growl; a collapse and a bell | the fight's punctuation |
| the pit's warning and eruption, the bell's and its toll, Nine's breath, the ash's warning | as the tells | the floor's own dangers |
| button; Anvil hold, strike, success, miss | a click; bellows, hammer, a chord, a dead clank | the hand needs an answer |
| defeat; victory or extraction | a falling bell; a rising chord | the run ends in a sentence |

Left out on purpose, or not yet: the jump, altars, the final swarm's own loop, common enemies' small telegraphs (they would be
noise in a crowd), boss barks, the Astronomer's lens flare, the arena, and music.

## 3. The mix

Every clip of a category is generated equally loud, so `SoundBook`'s level is the mix. The order is the danger over the hero over
the rewards over the crowd.

| Category | Voices | Levels (dB) | While a tell plays |
|---|---|---|---|
| crowd: hits, crits, kills | 5 | -11 to -7.5 | -9 dB |
| rewards | 3 | -14 to -5 | -5.4 dB |
| hero | 4 | -13 to -3 | -2.7 dB |
| dangers | 4 | -3 to 0 | - |
| interface, the run's end | 3 | -12 to -3 | - |
| the floor's loop | 1 | -19 | -9 dB |

## 4. The horde's rule (`SoundDirector`)

Pure, tested without Unity, no allocation, its own random numbers (a run's draws are the same with the sound on or off).
1. **Own voices.** A category cannot take another's. Nothing the crowd does can cost a tell its voice.
2. **Gaps.** A hit every 70 ms, a kill every 55, a crit every 110, whatever happens in between.
3. **Bursts.** Four kills gone unheard within 0.3 s of each other make the next one a single bigger fall, at most every 0.28 s.
4. **Hush.** The busier the crowd, the quieter each of its plays, down to -7 dB, and the longer the gaps, up to twice.
5. **Never the same twice.** Another variant each time, up to two semitones and two dB off either way.
6. **Pickups** of one frame become a run of notes 60 ms apart, at most six waiting. At the top of the scale they slow to one every
   160 ms.
7. **A tell always plays**, at its own pitch and level, and takes the least of the dangers' voices when all four ring.
8. **The frozen run.** Under a choice or the pause the tells and blows stop where they are and go on with the run. The rest rings
   out. A mark that is withdrawn (the boss fell) takes its tell back.

Three hundred kills and three hundred hits a second for ten seconds come to some 21 crowd sounds a second, no more than five of them ringing
together; a tell under that horde is in section 7.

## 5. The code

- `Scripts/Sound/`: `SoundCue`, `SoundBook` (the table), `SoundDirector`, `SoundVolume`. Pure.
- `Scripts/Sound/Unity/SoundStage`: subscribes to the events, reads once a frame the few edges nothing raises an event for (a skill
  ready, a warning begun), asks the director. Asleep it touches no source. With the sound off it reads on and says nothing, so that
  turning it on tells of nothing that is over.
- `Scripts/Sound/Unity/SoundPlayer`: 19 AudioSources and one for the loop, made once. It adds the listener to the camera when the
  scene has none.
- `UI/SoundSettingsView`: the pause row, 952 x 120 under Resume (y 148 to 268 from the bottom), two buttons of 464. The choice is
  kept in PlayerPrefs (`cryptforge.sound`, `cryptforge.volume`), as the language is. Words: docs/83 section 9.

## 6. The Audio module: the owner's decision

Unity gives scripts only the built-in modules the manifest names, and `com.unity.modules.audio` is not one of them. An unguarded
`AudioSource` would fail the phone's build, as `AndroidJavaClass` did on 2026-12-04. So `SoundPlayer` compiles only with
`CRYPTFORGE_AUDIO`, which the asmdefs define by themselves once the module is there. To hear it:
1. add `"com.unity.modules.audio": "1.0.0"` to `Packages/manifest.json` and let the Editor write the lock;
2. run `SoundFlowTests`, `SoundImportTests` and `DevelopmentSwitchTests`;
3. build, and put `on` in `development/sound.txt`.

`Tools/UnityCompileCheck` used to reference every engine module and would have hidden this; it now leaves out the Audio and the
AndroidJNI module, and `-p:AudioModule=true` checks the code with audio.

Import settings are in the generated `.meta` files: mono; ADPCM for half a second and under, Vorbis over it, decompressed on load;
the loops Vorbis at 22 kHz, compressed in memory. Reckoned size in the APK: **1.21 MB** (ADPCM exactly, Vorbis at 12 kB a second
and 3.45 for the loops). The WAV sources in git are 10.3 MB. The fields were written without an Editor at hand, and what an
import does with WAVs while the module is off is not verified either.

## 7. Generated and measured, not heard

`forge_sounds.py` (numpy only, fixed seeds) writes the clips; `check_sounds.py` measures them and draws spectrograms, which were
looked at. All 82 clips pass:
- peak under full, no offset, silent first and last samples, no cut tail;
- loudness within 1.5 dB of the category's target;
- no more than 6 dB lost below 450 Hz, where a phone's speaker gives up (17 of the first draft's failed this or a seam);
- a tell is its rule's telegraph long to 2 ms (`SoundClipTests` compares with the rules), climbs, and is heard within 200 ms;
- the loops' seams are no louder than their insides.

`SoundMinuteResearch` puts written moments through the real director, and `mix.py` renders its decisions. Peaks: -2.5 dBFS for the
minute, nothing clipped. Tells over a horde of 300 kills a second, in the best of four bands between 450 and 7200 Hz:

| Tell | First 300 ms | Whole | Whole, without ducking |
|---|---|---|---|
| Warden | 20.9 dB | 24.3 | 15.3 |
| Regent | 18.1 | 28.3 | 19.3 |
| Myrr | 13.5 | 27.4 | 18.4 |
| Astronomer | 25.8 | 28.2 | 19.2 |
| Nine's downbeat | 22.5 | 29.2 | 20.2 |
| the bell | 18.3 | 18.2 | 9.2 |
| Nine's breath | 21.3 | 19.7 | 10.7 |
| ash | 22.1 | 24.1 | 15.1 |

What a measure cannot say: whether a sound is pleasant, whether the hundredth coin annoys, whether metal reads as metal. Expect to
change some after the first listening; each is a function of a few lines, and a level is one number in `SoundBook`.

```
python Tools/Audio/forge_sounds.py                       # the clips and their .meta
python Tools/Audio/check_sounds.py <folder>              # the measures and the spectrograms
SOUND_OUT=<tapes> dotnet test Tools/CombatChecks -c Release --filter "FullyQualifiedName~SoundMinuteResearch"
python Tools/Audio/mix.py <tapes> <folder>               # the WAVs to listen to
python Tools/Audio/mix.py <tapes> --masking              # the table above
```

## 8. Known limits

- The tide the Astronomer calls warns for 3 s, and the ash's tell is 2 s long: it starts with the warning and ends a second early.
- The hold on the Anvil and the button's click are read from the pointer's press. The scene tests press the button in code; the
  finger's path is for the phone.
- The levels were set on paper for a phone's speaker. Headphones will hear more of the crowd.

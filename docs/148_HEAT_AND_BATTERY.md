# 148 - Heat and battery on Android in 2026 (2026-12-25)

LIST-7 task 123. What lowers a phone's heat and the battery's drain, ranked by effect and work, each with how to measure it on the owner's
phone. Web pages, papers and Android's public source were read on 2026-12-25; nothing was built or run on a phone.

**Marks.** **[M]** measured by the source named. **[C]** claimed by a maker or a manual, no method shown. **[G]** guessed or worked out
here. "Undated": the page shows no date.

**What fits this project.** Unity 6000.0.65f1, **Built-in pipeline**, four packages. So no URP render scale, no GPU Resident Drawer, no Render
Graph. `targetFrameRate` is 60, Optimized Frame Pacing (Swappy) is on, the screen is kept on only in a live run. Not there: resolution
scaling, frame timing statistics, any reading of heat. `AndroidJavaObject` does not compile: its built-in module ("Android JNI") is off.

## 1. Ranked

Work: **S** a setting or a few lines and a test, **M** a small class with a setting, words and tests, **L** more. The effects are other
people's phones and games, the good papers ten years old: the direction holds, the size must be measured here.

| # | Measure | Effect | Work | Risk to look or feel | How to measure (section 3) |
|---|---|---|---|---|---|
| 0 | **Read first:** charge counter and heat headroom by adb, frame times from the `[Perf]` lines | None; without it nothing below can be judged | S | None | One 30-minute run on the owner's S23, one on a cheap phone |
| 1 | **Still screens drawn less often:** home, cards, pause, results at 30 or 15 fps through `OnDemandRendering`, full rate while touched or moving | A system that skipped look-alike frames saved **21.8 %** a session (at most 34.7 %), but it did so all through the game [M: [RAVEN 2017](https://www.microsoft.com/en-us/research/?p=465777)]. **Ours: 2-4 % of a climb** [G: a card every 40 s, 3-5 s a card, a third saved while it is up]; home, pause and results come on top | S | Low; animated moments stay at 60 | 10 minutes on the card screen, before and after. That is the screen's saving; the climb's is too small to be seen (section 3) |
| 2 | **A "save battery" choice: the fight drawn at 30.** `renderFrameInterval = 2` first: the rules still step 60 times a second, so no balance moves. `targetFrameRate = 30` saves more and changes the step | Whole phone **-33.3 %, 16 to 56** over ten games, 60 to 30 fps [M: [HotPower 2015](https://engineering.purdue.edu/~hotpower/HotPower_2015_paper_6.pdf)]. Interval 2 gives less, how much is unknown | S-M | **High for feel.** The player's choice, or the weak phones' default | The test without a build below, then A B B A |
| 3 | **Resolution at 0.8** on weak phones with 1080-pixel screens (Fixed DPI, or `Screen.SetResolution`) | **-10.6 %** a frame at 0.8, -17.7 at 0.65, -24.8 at 0.5 over 14 games [M: [He 2015](https://people.csail.mit.edu/songtao/p27-heA.pdf)] | S; M to keep the HUD sharp | Medium: both ways shrink the words too. The owner's eye | A B B A |
| 4 | **React to heat:** headroom over 0.85 lowers the resolution, over 0.95 also 30 fps; back slowly, between waves | Headroom 1.04 to 0.92 [M: [Netmarble](https://developer.android.com/stories/games/netmarble-got-adpf)]; throttling after 22 minutes instead of 16 [M: [Kakao](https://developer.android.com/stories/games/kakaogames-adaptability)]. Heavy 3D games telling their own success | M, after the owner picks a way in (section 2) | Medium: a step seen in mid-fight | A 30-minute run; `cmd thermalservice override-status 3` tests the status path on a cold phone |
| 5 | **Follow the system's wish:** battery saver on, or Game Mode "battery", chooses 2 | About 25 % [C: Google's sample] | M | Low: the player asked for it | `adb shell cmd game mode battery <app>` |
| 6 | **Keep 60 as the ceiling.** No 90 or 120 | Avoids about +7 % (60 to 120 Hz on a Galaxy S23 Ultra, video and social apps, no game) [M: [2026-04-28](https://arxiv.org/abs/2604.25587)]. Android 15 gives games 60 Hz by default [C] | None | None | The panel's rate on a 90 and a 120 Hz phone |
| 7 | **Fewer see-through layers in the horde** | Unknown. Memory traffic costs some 120 mW a GB/s [C: [Arm 2014](https://developer.arm.com/community/arm-community-blogs/b/mobile-graphics-and-gaming-blog/posts/the-mali-gpu-an-abstract-machine-part-2---tile-based-rendering)] | M-L | Medium: it is the game's look | GPU time first; power only if that moves |
| 8 | **Blit Type "Auto"** in place of "Always" | At most about 145 mW, and only on phones that run OpenGL ES [G] | S | Low; look at the colours on an old phone | The same scene on such a phone |
| 9 | **Performance hints**, by hand or with the Adaptive Performance package | From -12 % power to +9.9 % [C: MediaTek, UNISOC] | L, or a new package | None seen | Only with a phone that reports each part's watts |
| - | Worker counts, physics rate, garbage | Nothing found; the game uses neither jobs nor physics | - | - | Leave |
| - | The screen's brightness | **+46 % from 0 to 50 %**, +86.5 % at full (S23 Ultra) [M, same] | None | The player's own. A game must not force it | Fix it in every test, or it hides the rest |

**In which order.** 0 and the test without a build; then 1, which nobody will see; then the numbers choose between 2, 3 and 4. Row 1
comes first **because it is cheap and nobody sees it, not because it saves most**: row 2 does. docs/23 found a paused window still drawing 59.9 fps. A climb
stops for a card about every 7 s in its first 90 seconds and every 40 s over its whole length. Rows 4 and 5 are ways to switch on 2 and 3.

## 2. The system's warnings, and the way in

| Call | From | What it says |
|---|---|---|
| `getCurrentThermalStatus` | Android 10 | 0 none, 1 light, 2 moderate, 3 severe ... 6 shutdown. **Some phones always say 0** |
| `getThermalHeadroom(0)` | Android 11 | 1.0 is the severe line. Ask every 10 seconds, from one thread; NaN means "not known" or "asked too often" |
| `getThermalHeadroomThresholds` | Android 15 | Which headroom means which status on this phone |
| `addThermalHeadroomListener` | Android 16 | Tells when it moves |

[PowerManager](https://developer.android.com/reference/android/os/PowerManager), [Thermal API](https://developer.android.com/games/optimize/adpf/thermal), undated [C].

Unity 6000.0 itself has nothing on heat (`Application.lowMemory` is about memory). Without a new package there are three ways, none of them
tried here [G]:

1. Turn on Unity's own "Android JNI" module: one line in the manifest, so the owner's word. Reads heat and battery saver.
2. The native calls `AThermal_*` through `DllImport("android")`: no manifest line; headroom only from Android 12; no battery saver.
3. A small Java file: more to look after than either.

Recommended when the time comes: 1. `SystemInfo.batteryLevel` works today without any of them: "under 20 % and not charging" can offer
the saving choice at once.

Two more facts. **The store:** no threshold for heat or for a game's battery use was found; heat reaches Play's numbers only as slow
sessions (over a quarter of frames slower than 50 ms). The new battery threshold of 2026-03-01 counts wake locks held in the background,
and the game holds none. **The hand:** of 20 people who played a 3D game for 20 minutes 75 % felt discomfort, and phones settle
within 30 minutes [M: [KAIST 2019](https://nmsl.kaist.ac.kr/pdf/MobiCom19_Fire.pdf)]. A whole climb is longer than that.

## 3. Measuring on one phone

**A first test without a new build** (Android 13 and later; whether a Galaxy obeys is not known):

    adb shell device_config get game_overlay <app>          # write the old value down
    adb shell device_config put game_overlay <app> mode=3,fps=30                 # the first run: row 2
    adb shell device_config put game_overlay <app> mode=3,downscaleFactor=0.8   # the second: row 3
    adb shell cmd game mode battery <app>                   # then start the game again
    adb shell cmd game mode standard <app>                  # afterwards, and put the old value back

Two runs, one for each, or the numbers cannot choose between them. The system's `fps=30` slows the whole loop, so the first is the **most** row 2 can
save; drawing every second frame with the rules at 60 saves less.

**The run.** (1) Same phone, room and place, no case, no sun; battery between 80 and 40 %; battery saver and the maker's game booster off.
(2) Automatic brightness off, brightness fixed. (3) Airplane mode, then Wi-Fi back on for adb: **on a cable the phone charges and the
gauge reads the charger.** (4) The same scripted climb: floor, seed, hero, length. (5) Before and after `adb shell dumpsys battery`: the
charge counter, the volts, the temperature (tenths of a degree). Once a minute `adb shell dumpsys thermalservice`. (6) Order A B B A,
with a rest until the battery is back within 1 °C.

**The sum.** Watts = mAh used / 1000 x volts / hours. The S23 holds about 15 Wh: at 3 W one per cent lasts three minutes, so whole per cents
are too coarse for ten minutes. Use the charge counter or run for 30.

**How long, how often [G].** Power: 5 minutes to warm, then 10. Heat: 30. First run the same build five times and take the spread: at a
spread of 3 % a saving of 10 % shows in 4 runs a side and one of 5 % in 6; at a spread of 5 % the second needs 16. **Savings under 5 %
cannot be seen this way.** Never use `dumpsys battery unplug` here: it freezes the gauge.

A Galaxy S23 gives one number for the whole phone. Watts for the processor, the graphics and the screen apart exist only on Pixel 6 and later
[C: [Power Profiler](https://developer.android.com/studio/profile/power-profiler)].

## 4. What was not found

- Nobody has published a phone of today at 30, 60 and 120 fps with watts **and** temperature.
- No solid source on heat complaints in this genre: single forum posts only.
- Not known until tried: how fine the S23's charge counter is, and whether `OnDemandRendering` lets its panel drop to 30 Hz.

## Sahip için özet

- Isıyı en çok düşüren şey kare hızı: 60 yerine 30, telefonun harcamasını on oyunda %16 ile %56 arasında azaltmış (eski ama ölçülmüş). Bizimki büyük olasılıkla alt uca yakın.
- **İlk iş:** duran ekranları (kart seçimi, duraklatma, sonuç) saniyede 60 yerine 15-30 kez çizmek. Kazancı küçük (tırmanışta tahminen %2-4) ama işi az, kimse fark etmez.
- Sonra "pil tasarrufu" seçeneği: dövüş 30 kare çizilir, kurallar 60'ta kalır, denge değişmez.
- Çözünürlüğü 0,8'e indirmek yaklaşık %11 kazandırır ama yazılar da yumuşar; yalnız zayıf telefonlar için.
- Telefon ısınınca kendiliğinden düşürmek iyi fikir ama senin iznini ister: Unity'nin kapalı bir parçası açılmalı (yeni paket değil).
- Ekran parlaklığı hepsinden büyük; o oyuncunundur. Ölçerken sabitle.
- Önce ölçüm: yeni sürüm gerektirmeyen dört satırlık deneme yukarıda. Kablo takılıyken pil ölçülmez.

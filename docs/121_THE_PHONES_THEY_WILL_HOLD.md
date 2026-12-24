# 121 - The phones they will hold (2026-12-24)

LIST-6 task 94. Read-only research: web pages were read, nothing was downloaded or signed up for. In the repository (origin/main 1671b2da)
only `docs/84_BUILD_SIZE.md`, `docs/96_PHONE_SESSION.md`, the lines of `docs/23` and `docs/59`/`61` they point to, and
the tracked project settings (`git show HEAD:...`) were read; nothing there was changed.

**Labels.** Every number carries one:
- **[M]** measured (by the source named, or by us on the phone);
- **[R]** reckoned from files, not run (docs/84's method);
- **[3P]** third-party median of user submissions (UL 3DMark);
- **[Off]** an official rule from Google;
- **[E]** my estimate. The reasoning is given, and it should be replaced by Play Console data once the game is live.

**The short version.** About three in four phones in Turkey run Android. The Android phones being sold are mostly
Samsung's Galaxy A0x/A1x and Xiaomi's Redmi entry models: 4 GB of RAM, a two-core Mali GPU and a 720-pixel screen. Our
only test phone, the Galaxy S23, has a GPU about **10 to 20 times** faster than those (3DMark Wild Life). Every
frame-time, memory and size number we have comes from that one flagship, mostly from builds of September to October
2026. Battery and heat have never been measured. The 30-40-alive horde has not been measured on a phone yet (docs/96
step "Frame time").

---

## 1. What Turkey holds

### 1.1 Android against iOS (StatCounter, mobile web traffic, Turkey) [M]

| Month | Android | iOS | Source |
|---|---|---|---|
| 2025-11 | 76.88 % | 22.44 % | [StatCounter OS, Turkey, mobile](https://gs.statcounter.com/os-market-share/mobile/turkey) (monthly CSV, read 2026-12-24) |
| 2026-11 | **78.44 %** | 21.56 % | same |

StatCounter counts page views on its partner sites, not devices or players.

### 1.2 Android versions (StatCounter, mobile + tablet, Turkey) [M]

[Source](https://gs.statcounter.com/android-version-market-share/mobile-tablet/turkey), monthly CSV for 2025-11 to 2026-11, read 2026-12-24.

| Version | 2025-11 | 2026-11 | Note for us |
|---|---|---|---|
| 16 and 17 | 6.10 % | **35.99 %** (16: 28.70, 17: 7.29) | 16 jumped from 20.2 to 31.6 % in 2026-09 |
| 14 and 15 | 32.02 % | 25.54 % | |
| 12 and 13 | 29.63 % | 20.50 % | Play's memory vital counts from 13 up, the LMK metric from 12 up (section 5) |
| 10 and 11 | 20.88 % | 11.78 % | |
| 8.0 to 9 | 6.08 % | 2.99 % | our floor: **minSdk 26 = Android 8.0** (docs/59, docs/61) |
| 7.1 and older | 4.94 % | **2.99 %** | cannot install the game |

So about **3 %** of Android traffic is below our minimum, and about **18 %** runs Android 11 or older. That 18 % is a
rough stand-in for phones that are four or more years old.

### 1.3 Brands

**StatCounter vendor share, Turkey, mobile [M]** ([source](https://gs.statcounter.com/vendor-market-share/mobile/turkey), monthly CSV 2025-01 to 2026-11):

| Vendor | 2025-01 | 2025-11 | 2026-11 |
|---|---|---|---|
| Unknown | 14.73 | 42.06 | **61.19** |
| Apple | 30.13 | 22.44 | 21.56 |
| Samsung | 23.60 | 14.76 | 6.60 |
| Xiaomi | 18.96 | 12.39 | 6.68 |
| Huawei | 3.39 | 1.87 | 0.47 |
| Oppo | 2.73 | 1.59 | 0.94 |
| Realme / Tecno / Vivo / Infinix | 1.62 / 1.35 / 1.11 / 0.65 | 1.11 / 1.05 / 0.68 / 0.71 | 0.40 / 0.67 / 0.38 / 0.44 |

"Unknown" grew from 15 % to 61 % while Apple stayed at 21-30 %, so the unknown phones are almost all Android ones. My
reading is that browsers no longer report the phone model (Chrome's reduced user-agent string). That is **an inference;
StatCounter does not say so on the page**. Because of it, only the split among the *named* Android vendors means
anything:

| Share of named Android vendors [E, from the rows above] | 2025-01 | 2026-11 |
|---|---|---|
| Samsung | 42.8 % | 38.3 % |
| Xiaomi (incl. Redmi, Poco) | 34.4 % | 38.8 % |
| Oppo | 5.0 % | 5.5 % |
| Tecno + Infinix (Transsion) | 3.7 % | 6.5 % |
| Huawei | 6.2 % | 2.7 % |
| Realme, Vivo, Honor, Reeder, General Mobile, others | rest | rest |

Huawei's newer phones ship without Google Play (general knowledge, not checked this session), so they are not our
audience.

**New phones registered in Turkey: BTK IMEI registrations [M by the regulator, as reported in the press]:**

| Period | Total phones | Apple | Samsung | Xiaomi/Redmi | Source |
|---|---|---|---|---|---|
| 2025 Q1 | 2.78 M (down 12 % year on year) | 912 k | 829 k | 452 k (Redmi) | [Teknoblog, 2025-08-26](https://www.teknoblog.com/turkiye-2025-ilk-ceyrek-cep-pazari/) |
| 2025 H1 | 5.313 M | 1.712 M (32.2 %) | 1.738 M (32.7 %) | 0.752 M (14.2 %) | [DonanımHaber, 2025-10-21](https://www.donanimhaber.com/btk-verilerine-gore-turkiye-de-telefon-satislari-dususe-gecti--197555) (the lead says "2026"; the body and comparisons are 2025) |

Of the Android phones registered in 2025 H1 [E, arithmetic on the row]: **Samsung 48 %, Xiaomi/Redmi 21 %, every other
brand together 31 %**. I found no 2026 BTK brand split that I could read.

**Counterpoint / IDC / Canalys for Turkey:** I found no public Turkey-only shipment report. Their public pages are global
or regional. Turkish articles about "market share" quote StatCounter or BTK. Not found, not estimated.

### 1.4 Models selling now

No public source gives Turkey's model shares. What I could read:

- **Vatan Bilgisayar, cell phones, sorted with `srt=CS`** (presumably "en çok satanlar"; the page does not label the sort), snapshot 2026-12-24 [M, retailer order, no counts] ([link](https://www.vatanbilgisayar.com/cep-telefonu-modelleri/?srt=CS)). In the first 20, the Android phones are: Galaxy S26 FE 8/256, **Galaxy A08 4/128 (two colours)**, **Galaxy A17 5G 8/256**, **Redmi 17 5G 4/256**, **Galaxy A37 5G 8/256**, Galaxy S26 Ultra 12/512 and General Mobile GM 26 5G 8/128 (eight rows). The other 12 rows are iPhones.
- **Teknosa** ([link](https://www.teknosa.com/cep-telefonu-c-100001)) and **Akakçe** ("Sırala: Popülerlik", [link](https://www.akakce.com/cep-telefonu.html)), same day: almost only iPhones, so they show where clicks go, not what is sold. Hepsiburada and Trendyol refused the automated read (HTTP 403).
- **Counterpoint, global top 10, 2026 Q1** (via [Tamindir, 2026-05-23](https://www.tamindir.com/haber/2026-ilk-ceyrek-en-cok-satilan-telefonlar_109036/)) [M, global]: iPhone 17, 17 Pro Max, 17 Pro, **Galaxy A07 4G**, iPhone 16, **Galaxy A17 5G**, **Galaxy A17 4G**, Galaxy A36, Galaxy A56, **Redmi A5**. Four of the six Android models are entry phones.
- **AppBrain** shows no Turkey table on its public page. Its global list puts the **Galaxy A12 (2020)** first at about 1.0 % ([link](https://www.appbrain.com/stats/top-devices-by-country-overview), "last 7 days", read 2026-12-24) [M, SDK traffic]. Old entry phones stay in use for a long time.
- **DeviceAtlas:** its Turkey table did not show in what I could read. **Unity's hardware stats page** was retired, and its successor ("Market Insights") needs an account ([forum](https://forum.unity.com/threads/is-hwstats-is-dead.513813/)). Neither was used.
- **Play Console device catalog:** after publishing, it shows *our own* installs by RAM and Android version, and it can exclude devices by RAM, by SoC, by Android Go, or by model ([help](https://support.google.com/googleplay/android-developer/answer/7353455)). **It is the real source for this page's estimates once the closed test runs.**

### 1.5 RAM and chip families

- **AnTuTu, 2026 Q2, global without mainland China** [M, benchmark users] ([link](https://www.antutu.com/web/news/detail?id=137092), 2026-07-03): RAM 4 GB 7.6 %, 6 GB 9.5 %, 8 GB 40.0 %, 12 GB 35.8 %, 16 GB 6.2 %. SoC: Qualcomm 50.4 %, MediaTek 37.7 %, Samsung 9.2 %, Unisoc 1.1 %. People who run benchmarks own better phones than average, so this **understates** low-RAM phones and MediaTek/Mali for Turkey.
- **GPU families in Turkey [E]:** Samsung's A0x/A1x and Redmi's entry models run MediaTek or Unisoc chips with **Mali** GPUs (G52 MC2, G57 MP1/MC2). Samsung's Exynos mid-range has Mali (G68) or **Xclipse** (530/540; the S24/S25 FE have Xclipse 940). Snapdragon phones have **Adreno**. Older Helio P35/G35 phones (Galaxy A12, Redmi 9-series) have **PowerVR GE8320**. My guess for Android phones in Turkey: Mali 55-65 %, Adreno 25-35 %, Xclipse 5-10 %, PowerVR 3-8 %. **No source measures this for Turkey.**

### 1.6 Example phones, checked this session

| Phone (year) | Chip | GPU | RAM | Screen | 3DMark Wild Life / Extreme [3P] | Spec source |
|---|---|---|---|---|---|---|
| Galaxy A12 (2020) | Helio P35 | PowerVR GE8320 | - | - | no Wild Life; Sling Shot Extreme (Vulkan) 658 | [UL](https://benchmarks.ul.com/hardware/phone/Samsung+Galaxy+A12+review) |
| Redmi A5 (2025) | Unisoc T7250 | Mali-G57 MP1 | 3 / 4 GB | - | **574 / 157** | [mi.com](https://www.mi.com/om/product/redmi-a5/specs/), [UL](https://benchmarks.ul.com/hardware/phone/Xiaomi+Redmi+A5+review) |
| Galaxy A06 (2024) | Helio G85 | Mali-G52 MC2 | 4 / 6 GB | 720x1600 | **753 / 190** (Sling Shot Extreme Vulkan 1400) | [GSMArena](https://www.gsmarena.com/samsung_galaxy_a06-13265.php), [UL](https://benchmarks.ul.com/hardware/phone/Samsung+Galaxy+A06+review) |
| Redmi 15C (2025) | Helio G81-Ultra | Mali-G52 MC2 | 4 / 6 / 8 GB | - | not read | [mi.com](https://www.mi.com/global/redmi-15c/specs/) |
| Galaxy A07 4G (2025) | Helio G99 | Mali-G57 MC2 | 4-8 GB | - | not read | [Kimovil](https://www.kimovil.com/en/compare/samsung-galaxy-a07,samsung-galaxy-a17-5g) (secondary source) |
| Galaxy A08 (2026) | Helio G99 (Samsung India says G99+) | Mali-G57 MC2 (one site says G52) | 4 / 6 GB | 720x1600 | not read | [Samsung India](https://news.samsung.com/in/the-samsung-galaxy-a08-a-budget-friendly-performer-for-everyday-productivity-and-photography), [nanoreview](https://nanoreview.net/en/phone/samsung-galaxy-a08-4g) |
| Redmi 17 5G (2026) | Snapdragon 4 Gen 5 | Adreno (model not named) | 4 / 6 GB | 720x1600, 120 Hz | not read | [mi.com](https://www.mi.com/global/redmi-17-5g/specs/) |
| Galaxy A16 4G (2024) | Helio G99 | Mali-G57 MC2 | 4-8 GB | **1080x2340** | **1222 / 337** | [GSMArena](https://www.gsmarena.com/samsung_galaxy_a16-13383.php), [UL](https://benchmarks.ul.com/hardware/phone/Samsung+Galaxy+A16+4G+review) |
| Galaxy A17 5G (2025) | Exynos 1330 | Mali-G68 MP2 | - | - | not shown | [GSMArena](https://www.gsmarena.com/samsung_galaxy_a17_5g_spotted_on_geekbench_with_the_same_old_chipset-news-68722.php) |
| Redmi Note 14 4G (2025) | Helio G99-Ultra | Mali-G57 MC2 | 6 / 8 GB | - | not read | [mi.com](https://www.mi.com/global/redmi-note-14/specs) |
| Galaxy A36 (2025) | Snapdragon 6 Gen 3 | Adreno 710 | 6 / 8 GB | - | not read | [GSMArena](https://m.gsmarena.com/samsung_galaxy_a36_and_a56_hands_on-review-2804.php) |
| Galaxy A37 (2026) | Exynos 1480 | Xclipse 530 | 8 / 12 GB | 1080x2340 | not read | [Vodafone IE](https://deviceguides.vodafone.ie/samsung/galaxy-a37-5g-android-16/specifications/) |
| Galaxy A56 (2025) | Exynos 1580 | Xclipse 540 | 8 GB + | - | **4879 / 1322** | [UL](https://benchmarks.ul.com/hardware/phone/Samsung+Galaxy+A56+review) |
| **Galaxy S23, our test phone** (SM-S911B) | Snapdragon 8 Gen 2 for Galaxy | Adreno 740 | 8 GB | 1080x2340 | **11944 / 3565** | docs/23 ("SM-S911B, Android 16, ARM64, 1080x2340"), [UL](https://benchmarks.ul.com/hardware/phone/Samsung+Galaxy+S23+review) |

By Wild Life, the S23's GPU is **9.8x** a Galaxy A16 4G, **15.9x** a Galaxy A06 and **20.8x** a Redmi A5. Wild Life is a
3D test, and our load (2D sprites, overdraw, alpha blending) is not the same, so read these as **rough ratios**.

---

## 2. Three classes of phone

**Classing rule (proposed) [E]:** a phone belongs to the lower of its RAM class and its GPU class. A 4 GB Helio G99
phone is therefore class A for memory, even though its GPU is class B.

| | **A: weakest common** | **B: middle** | **C: upper** |
|---|---|---|---|
| Example models | Galaxy A06 / A07 4G (4 GB) / A08, Redmi A5 / 15C / 17 5G (4 GB), older Galaxy A12, Tecno Spark and Infinix Hot (not checked) | Galaxy A16 / A17 / A26 / A36 (6-8 GB), Redmi Note 14 4G, Redmi 17 5G (6 GB) | Galaxy A37 / A56 / A57, S24 FE to S26 FE, S23 to S26, Redmi Note Pro+, Xiaomi T-series |
| RAM | 3-4 GB (the OS reports about 2.8-3.8 GB) | 6-8 GB (4 GB counts as A) | 8-12 GB |
| GPU | Mali-G52 MC2, Mali-G57 MP1, PowerVR GE8320, Adreno 610 or lower; Wild Life about 550-900 [3P] | Mali-G57 MC2, Mali-G68 MP2-MP5, Adreno 613-710; Wild Life about 1,200-2,500 ([3P] for the A16 4G; the rest [E]) | Xclipse 530-940, Adreno 720 and up, Mali-G615 and up; Wild Life about 4,000-12,000 [3P] |
| Screen | mostly 720x1600 | 720 or **1080x2340** | 1080x2340 and up, 90-120 Hz |
| Android | 11-17; the 2020-22 models sit on 11-13 | 13-17 | 14-17 |
| Share of Android phones in Turkey [E] | **about 40 % (30-50 %)** | **about 37 % (30-45 %)** | **about 23 % (18-30 %)** |
| Share of all phones (Android = 78 %) [E] | about 31 % | about 29 % | about 18 % |
| Our phone in it | none | none | S23 (top of C) |

**Basis for the shares [E].** Samsung + Redmi make up about 70 % of new Android registrations (BTK H1 2025). Their
best-selling Android models are entry phones (Counterpoint global Q1 2026, the Vatan order). About 18 % of Android
traffic runs Android 11 or older. AnTuTu's sample has 17 % at 6 GB or less, and that sample leans high-end. No
Turkey-specific RAM or GPU distribution was found, so the ranges are wide on purpose. **Play Console → Device catalog /
Reach and devices replaces this row once the closed test runs.**

---

## 3. Budgets per class, with our numbers beside them

Our numbers are all from the Galaxy S23 unless marked. The dates matter: the art and the hordes have grown since.

| | **A: weakest** | **B: middle** | **C: upper** | **Ours (source, label)** |
|---|---|---|---|---|
| **Frame rate target** | 30 fps lock (33.3 ms) | 60 fps; 30 fps when hot or when the probe misses | 60 fps; no 90/120 Hz (Google: a refresh rate above the target "only increased power consumption", [power](https://developer.android.com/games/optimize/power)) | `Application.targetFrameRate = 60` (`CombatSetup.cs:257`); Swappy on (`androidUseSwappy: 1`, `libswappywrapper` in docs/59) |
| **Frame time in play, 30+ alive** | p95 ≤ 33 ms; no frame > 50 ms | p95 ≤ 20 ms; no frame > 35 ms (docs/23's row) | p95 ≤ 20 ms; no frame > 35 ms | **Not measured at 30+ alive on a phone** (docs/96 "Frame time": waiting for the session). Ten enemies (2026-09): p50/p95 16.7 ms, no frame > 20 ms [M]. Quiet routes (2026-10): 59.9 fps, GPU 3.8-4.6 ms [M]. Wave entry (2026-09): one 50 ms frame with 18 MB of garbage [M]; not re-measured since the art moved to textures |
| **Google's floor** | fewer than 25 % of frames over 50 ms in a session, the 20 fps line [Off] | same, plus the 34 ms (30 fps) line | same | - |
| **Process memory (Android's count: PSS / anon RSS + swap)** | ≤ 450 MB [E] (Google sets no threshold under 3,200 MB) | ≤ 700 MB [E]; Google's game threshold at 4-6 GB: 2.25-2.75 GB foreground, P90 [Off] | ≤ 1 GB [E]; Google at 8 GB: 3.5 GB [Off] | **No PSS/RSS of any build measured.** Unity's "Total Used Memory" 110.5-116.3 MB (2026-09-15) and 124 MB (later) [M], on a build with far less art. Texture memory [R, docs/84 §4]: floor 1 95.6, floor 2 103.2, floor 3 105.1 MB, then -26 to -28 MB since only one hero's art loads (done 12-23). Editor soak, 8 climbs: 243.9-248.2 MB, no growth [M, Editor, not a phone] |
| **Download (Play, compressed)** | ≤ 100 MB [E]; never > 200 MB, which brings up the mobile-data dialog [Off, [size limits](https://support.google.com/googleplay/android-developer/answer/9859372)] | same | same | Not measured for an AAB. Development APK 90.5 MB (4bf9909a, 12-17) [M]. With libraries stored uncompressed: 138.8 MB (8f168b05) [M]. The ASTC 5x5 build: 133.1 MB (-5.7) [M]. Release player about -5.5 MB [E, docs/84 row 10] |
| **Space on the phone** | ≤ 150 MB [E] (low-end phones are often full; docs/96: "the phone was full in November") | ≤ 200 MB [E] | ≤ 250 MB [E] | 116 MB for be98f7a4, now on the S23 [M]. About 139 MB expected for the new build, 156 MB without the packaging change [E, docs/96 step 1] |
| **Battery, 10 minutes of play** | ≤ 2 % of a 5,000 mAh battery [E] | ≤ 3 % [E] | ≤ 3 % of a 3,900-5,000 mAh battery [E] | **Never measured** (docs/23: "Sustained FPS, battery/thermal behavior, other devices, and alternate resolutions have not been profiled"). Sanity check [E]: a vendor blog reports about 1.6 W at 30 fps and 2.8 W at 60 fps for live games ([GameOptim](https://dev.to/gameoptim/mobile-game-power-optimization-why-30-fps-vs-60-fps-can-double-energy-usage-real-data-breakdown-110n), not independent). 2.8 W for 10 min is 0.47 Wh, about 3 % of the S23's roughly 15 Wh |
| **Heat** | over one whole 10-minute Descent, the thermal status stays NONE/LIGHT (headroom < 0.85) and the last two minutes' p95 is within 10 % of the first two [E] | same | same | **Never measured.** No code reads the thermal state: no `getThermalHeadroom` or Adaptive Performance in `Assets/_Project/Scripts` |

**A rough GPU check [E].** On the S23 the GPU took 3.8-4.6 ms a frame on quiet routes, with October's art. A Galaxy A06
is about 16x slower by Wild Life but draws 0.46x the pixels (720x1600 against 1080x2340). That gives about **28-34 ms**
on quiet ground, before the horde, the decor and the painted effects. A Galaxy A16 4G (10x slower, full 1080x2340)
gives about **37-45 ms**. Two things follow, both to be confirmed on a real phone:
1. Class A will not hold 60 fps.
2. **The hardest common case is a weak GPU on a 1080-pixel screen**, so class B needs a lower resolution or 30 fps too.

**The start [M, docs/23].** The S23's first frame takes 2.1-2.3 s. On a phone several times slower, that load comes
near Android's 5-second "not responding" limit for input (ANR, section 5). This is an estimate; whether a Unity load
stall counts as an ANR depends on whether the phone's UI thread is blocked.

---

## 4. What we would switch off on the weakest class

Below, "Exists per" says where each knob is named. docs/84 and docs/96 are quoted; the project-settings lines are my own
read-only look at the tracked files.

**The pipeline is not what the brief says.** The tracked project has **no Universal Render Pipeline**: `Packages/manifest.json`
holds only `test-framework`, `ugui`, `audio` and `imgui`, and `GraphicsSettings` has `m_CustomRenderPipeline: {fileID: 0}`.
It is the **Built-in pipeline** on Unity 6000.0.65f1. So there is no URP "render scale" or URP post-processing to turn
down. The Android default quality level is **"Medium"**: hard shadows on (distance 20), one pixel light, no MSAA. A
**"Very Low"** level exists with shadows off and `globalTextureMipmapLimit: 1`. Graphics APIs are automatic, the only ABI
is arm64 and minSdk is 26. I could not see whether the server checkout lags the game repo here, so check it there.

| # | Knob | Exists per | On class A | Expected gain | How to check |
|---|---|---|---|---|---|
| 1 | **30 fps lock** | `CombatSetup.cs` sets 60; Swappy on | `targetFrameRate = 30` (Swappy paces it) | about half the CPU/GPU work a second; about 40 % less power [E, vendor blog] | `[Perf]` p95 ≤ 33 ms; battery before and after |
| 2 | **Painted weapon effects** | docs/96: "the shared weapons' painted effects" | fewer and shorter sprites, or the plain version | overdraw in the horde, which is the cost that grows with the crowd | `[RenderStats]` batches and GPU time, same crowd, before and after |
| 3 | **Smooth contact shadow** | docs/96: "the smooth shadow (128 x 64 in place of 32 x 16)" | back to 32 x 16, or none | fill under 40 bodies | same |
| 4 | **Floor decor** | docs/96: "the five floors' decor" | drop the props that are not in play | draw calls and fill | same |
| 5 | **Resolution** | docs/84: "9 world units across 1080 pixels", "a 720-pixel phone shows 80 pixels a unit and does use a mip" | most class A phones are already 720 px wide. For 1080-pixel phones with a weak GPU (A16 4G), render at about 720 px wide (`Screen.SetResolution`, or Unity's dynamic resolution on Vulkan) | about 0.45x the pixels | text stays readable; the HUD scales with it, **unclear** how it looks |
| 6 | **Texture size** | docs/84 row 1: enemies ASTC 4x4 → 5x5, "-6.5 MB APK, -17 MB memory"; docs/96 step 7: the second build exists | ship 5x5 for everyone if the owner's eye passes it (a build cannot pick the block size per phone class) | -17 MB, and less texture bandwidth | docs/96 step 7 |
| 7 | **Only the current floor's enemies in memory** | docs/84 §4: "Loading only the current floor's would free about 27-34 MB" | do it everywhere; it matters most at 3-4 GB | -27 to -34 MB | `Texture Memory` from `RenderStatsProbe` |
| 8 | **Hit flash by shader** | docs/84 row 5: 394 `_Flash` textures, "-10.6 MB" memory | keep the flash (it carries the game's feedback); only the way it is drawn changes | -10.6 MB | flash tests, crowd frame time |
| 9 | **Real-time shadows** | Android's quality level "Medium": `shadows: 1` | off (the "Very Low" level, or `QualitySettings.shadows`) | **unclear**: sprites usually cast none. If nothing casts, nothing is saved; if the 3D-built walls do, it saves a pass | RenderStats with and without |
| 10 | **Post-processing** | no package for it in the manifest | nothing to switch off. The only `Graphics.Blit` is `AchievementGreyIcons` (icons, once) | - | - |
| 11 | **Crowd cap** | docs/96 and docs/23: "the owner's 30-40" alive, the density probe pads to 40 | **last, and only with the owner**: a lower cap changes the fight. Do knobs 1-8 first | the CPU part of the horde | `horde_sample` alive counts against `[Perf]` |
| 12 | **Heat** | nothing reads it (section 3) | when headroom > 0.85, drop to 30 fps and knobs 2-4 ([Android thermal API](https://developer.android.com/games/optimize/adpf/thermal); Unity's Adaptive Performance is the packaged way, **not installed**) | avoids throttling partway through a Descent | thermal status in the `[Perf]` lines |

**Picking the class at run time [E].** `SystemInfo.systemMemorySize` (≤ 4,096 MB means A) together with
`SystemInfo.graphicsDeviceName`: Mali-G52, Mali-G57 MP1 or PowerVR GE8 means A. `RenderStatsProbe` already logs the GPU
name. A short frame-time check on the first run could then move a phone down a class.

**Excluding phones.** The arm64-only build already keeps 32-bit-only phones out, and minSdk 26 keeps out Android 7.1
and older (3 %). The Play Console RAM rule could also exclude phones under 3 GB ([help](https://support.google.com/googleplay/android-developer/answer/7353455)).
That is the owner's decision; it is not decided anywhere I read.

---

## 5. What Google counts as bad behaviour

Sources: [Android vitals overview](https://developer.android.com/topic/performance/vitals) (read 2026-12-24),
[Play Console Help 9844486](https://support.google.com/googleplay/android-developer/answer/9844486),
[memory preview 18852573](https://support.google.com/googleplay/android-developer/answer/18852573). All rows are [Off].

| Metric | Overall threshold | Per phone model | Window | Core vital? | What happens |
|---|---|---|---|---|---|
| User-perceived crash rate | **1.09 %** of daily users | **8 %** | 28 days | yes | "Play may reduce the visibility of your title. Play may also show users a warning on your store listing." Per model: Play "steers users on those devices toward more suitable titles" (Help) |
| User-perceived ANR rate | **0.47 %** | **8 %** | 28 days | yes | same |
| Excessive partial wake locks | **5 %** of sessions (all wake locks together ≥ 2 h in 24 h, in the background or a foreground service) | - | 28 days | yes; Help: "doesn't currently affect discoverability" | dashboard warnings |
| Memory, games (anon RSS + swap, P90) | foreground: 4 GB phones **2.25 GB**, 6 GB 2.75, 8 GB 3.5, 12 GB 4.0, 16 GB 5.0; nothing under 3,200 MB | by RAM tier | daily P90 over 7 days | yes | "may see store visibility impact starting **February 15, 2027**". The developer page says Android 13 and up for this metric; the Help summary I read said 16 and up. **The two disagree, check before relying on either** |
| Bitmap memory | background 200 MB, cached 400 MB (Android 16+) | - | P90 over 7 days | yes | same date. It is about Android `Bitmap`s; a Unity game makes almost none |
| Slow sessions (games only) | a session is slow when > 25 % of its frames miss **20 fps** (50 ms), or 30 fps (34 ms) in a second metric | - | counted after the first minute of play | no | "In due course, Play will start steering users away from games that cannot achieve 20 FPS" ([page](https://developer.android.com/google/play/vitals/slow-session)) |
| Excessive wake-ups | sessions with > 10 wake-ups an hour; the bad line is relative ("bottom 25 % of the top 1,000 apps") | - | 28 days | no | dashboard. **We set no alarms** (docs/59: no network code), so we should never trip it |
| User-perceived LMK rate | **no threshold**, "informational" (Android 12+) | - | - | no | a foreground kill looks like a crash to the player. This is where class A memory shows first |
| Frozen frames / ANR (definitions) | > 700 ms is "frozen"; an ANR is no response to input within **5 s** ([render](https://developer.android.com/topic/performance/vitals/render)) | - | - | - | our 2.1-2.3 s first frame on the S23 is a frozen frame already, and expected at a start |
| DEX optimisation | games with ≥ 50 MB uncompressed DEX | - | - | - | n/a: our DEX is about 0.2 MB (docs/84 §2) |

**How Play counts.** Rates are per daily active user ("If a user played a game three times in one day and experienced one
crash, Android vitals would show a 100% crash rate"). Only users who opted in, on certified phones, with the app installed
from Play, are counted. "Emerging issues" are flagged after 7 days, "This gives you 21 days to address them." For us,
docs/59 says crash reports are "Play's Android vitals only", so **these vitals are our only field signal.**

**What it means here [E].** With a small player base, one weak model with a few crashing players can cross 8 % on its
own and be steered away. The class A memory and load-time budgets in section 3 are what keep LMK kills (which look like
crashes) and ANRs down on the phones most players hold.

---

## 6. What is unclear or missing

1. **No Turkey-only model share, RAM or GPU distribution** was readable: not from StatCounter (model unknown for 61 %), AppBrain (no Turkey on the public page), DeviceAtlas (table not shown), Unity (retired) or Counterpoint/IDC/Canalys (no public Turkey report). The class shares are estimates.
2. **StatCounter's "Unknown" 61 %:** that it is Android hidden by the browser is my inference.
3. **Our numbers come from one flagship and old builds.** Nothing has been measured at 30-40 alive, as PSS/RSS, for battery or for heat. No class A or B phone has ever run the game.
4. **URP vs Built-in:** the brief says URP, the tracked settings say Built-in (section 4). Checked in the server checkout only.
5. **The crowd cap's place in code:** a quick search found no single alive-cap constant. Where the 30-40 is enforced is unclear.
6. **Google's memory vital:** the two pages differ on the Android version (13+ or 16+).

**Cheapest next measurement:** docs/96's session already plans `[Perf]` with 30-40 alive on the S23. Adding
`System Used Memory` (already in `RenderStatsProbe`), a battery % before and after 10 minutes, and
`adb shell dumpsys thermalservice` would fill three empty cells of section 3. Any 4 GB Galaxy A0x/A1x or Redmi 15C,
borrowed for one hour, would fill the class A column.

## Özet

- Türkiye'de telefonların yaklaşık %78'i Android. Satılanların çoğu Samsung Galaxy A0x/A1x ve Redmi giriş modelleri: 4 GB RAM, zayıf Mali ekran kartı, 720 piksel ekran.
- Üç sınıf: zayıf (Android telefonların tahminen %40'ı), orta (~%37), üst (~%23). Bu oranlar tahmin; Türkiye için model bazında açık veri yok.
- Elimizdeki tek ölçüm S23'ten. Ekran kartı Galaxy A06'nınkinden yaklaşık 16 kat hızlı.
- Kabaca hesap: zayıf telefonlar 60 kare/sn tutamaz. Hedef 30 kare/sn olmalı. 1080 piksel ekranlı zayıf telefon (A16 4G gibi) en zor durum.
- Kalabalık (30-40 düşman), pil ve ısınma telefonda hiç ölçülmedi. Bellek de yalnızca Unity'nin kendi sayımıyla ölçüldü, Android'in saydığı şekilde değil.
- Zayıf sınıfta sırayla: 30 kare/sn, boyalı efektleri sadeleştirmek, yumuşak gölgeyi küçültmek, süsleri azaltmak, sadece bulunulan katın düşmanlarını yüklemek. Düşman sınırını düşürmek en son seçenek ve senin kararın.
- Not: Proje URP değil, Unity'nin yerleşik (Built-in) hattında. Kapatılacak post-processing yok.
- Google sınırları: çökme %1,09, donma (ANR) %0,47, tek model için %8. Aşılırsa uygulama mağazada daha az görünür ve sayfasında uyarı çıkabilir. Bellek sınırı 15 Şubat 2027'de başlıyor.
- İndirme boyutu 200 MB'ın altında kalmalı (mobil veride uyarı çıkıyor). Bizimki şu an bunun altında.
- En ucuz sonraki adım: docs/96 oturumuna pil, ısı ve sistem belleği ölçümünü eklemek. Mümkünse bir saatliğine 4 GB'lık ucuz bir Galaxy veya Redmi ödünç almak.

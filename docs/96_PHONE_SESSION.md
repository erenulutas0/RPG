# 96 - The next phone session (plan, 2026-12-23)

The owner's S23 still has be98f7a4 of 2026-12-06, with `nix.txt` on; nothing newer has run on a phone. This page gathers what waits for
one, so that one session of about 45 minutes answers it all. **Nothing here is done before the owner says so in chat: the install, each
switch file, each pull.** The commands are docs/23's morning runbook (2026-11-12, steps 1-9), used on this phone before.

## Sahibin bakacakları

Sırayla gidiyoruz; her adımdan önce ne yapacağımı söyleyip onayını alıyorum. Oyun telefonda kapalı olsun, kablo takılı olsun.

1. **Açılıyor mu?** Yeni sürüm telefonda daha az yer kaplasın diye paketleme değişti. Bir kez açılması yeter.
2. **Bir tırmanış oyna: en az bir kapıdan aşağı in, sonraki katta uygulamayı kapat, yeniden aç.** "Kaldığın yerden devam" sorusu geliyor mu, son kapıdan sonraki katın başından sürüyor mu?
3. **Yeni kahramanlardan biriyle oyna.** Yetenekleri ekranda anlaşılıyor mu? Kahraman seçimindeki iki sıra rahat mı?
   Kapı patronları artık daha uzun dayanıyor ama daha hafif vuruyor: dövüş sıkıyor mu, fazla mı kolay?
4. **Yeni oyuncu ipuçları.** Profilini bozmadan bir kez "yeni oyuncu" gibi açacağım. İpuçları yolunda mı, fazla mı?
5. **Savaş ekranının okunaklı hali.** Önce şimdiki, sonra yenisi. Hangisi?
6. **Sesler.** Beş dakika dinle: hoparlörle, sonra kulaklıkla. Rahatsız eden ya da duyulmayan var mı?
7. **Düşman resimlerinin sıkıştırılmışı.** Ayrı bir sürüm; aynı kalabalığa iki sürümde de bak. Fark ediyor musun?
8. **4. ve 5. kat patronları.** Vaktin varsa.

## What each step proves

| # | Waiting since | How | Write down | If it fails |
|---|---|---|---|---|
| 1 | docs/84 6.1, docs/95 (26) | install, one cold start | the start's seconds (`am start -W`), the app's size in the phone's settings (116 MB for the build it has now; about 139 for this one with all the new art, 156 without the change) | `AndroidLibraryPackaging` goes back to `useLegacyPackaging true`; nothing else hangs on it |
| 2 | docs/75 section 15, docs/95 (10) | as shipped, no file | the offer's words fit; gold and cards as they were at the last gate, the floor after it from its start (closed before the first gate, no offer comes) | `resume.txt` "off" on the phone, the telemetry pulled |
| 3 | docs/69 11.3, 12, 14; docs/90 | no file: a development build opens every hero | the Bastion's 64-texel body beside the others' 100; the Barrage's three impacts read as three; whether the throw should follow the stick | notes for the art and for `HeroKitView` |
| 3 | docs/82 section 9.8, docs/95 (20) | as shipped | the gate fights' seconds from the telemetry (45-61 are meant for a careful player); whether the owner finds one long or toothless | the gates' numbers are the five floors' assets; floor 1's pit is one line |
| 4 | docs/95 (12) | `first-run.txt` with `new 1` (another text, `new 2`, plays it again); the owner's profile stays as it is | a hint over a finger, a hint too late | - |
| 5 | docs/95 (11), the audit of 2026-12-17 | `hud-clear.txt` with `on`, the scene opened again | the owner's pick | on: `HudClear()` becomes `Shipped`; its texts are in the approval lists |
| 6 | docs/85, docs/95 (19) | `sound.txt` with `on` | each sound by its name in `SoundBook`; levels are one number each | on: `Sound()` becomes `Shipped` |
| 7 | docs/84 section 5 row 1, docs/95 (25) | a second build with the enemies in ASTC 5x5, installed over the first with `-r`: `Cryptforge-Prototype-8f168b05-astc5.apk`, 133,142,834 bytes, SHA-256 `2EF6EDA5...2CEDBF`, the same code as `-8f168b05.apk` (from before the softer bosses; the pictures are today's) | the same crowd and each boss, both builds; 5.7 MB of APK (measured) and 17 MB of memory (counted) are the gain | stay with 4x4 |
| 8 | docs/23, "Floors 4-5 and their gate bosses" | as shipped now; that checklist's steps 3 and 4 | its rows | - |
| all | docs/86 section 3 | rows 5, 1, 3, 9 and 6 on the way, five minutes | each verdict | - |

Along the way, with no step of their own: the smooth shadow under the bodies, the busts, the five floors' decor and the hordes of floors 2 and 3,
and the shared weapons' painted effects if the owner has said yes to them by then.

**Frame time.** `FrameTimeProbe` writes its `[Perf]` lines by itself. After steps 2, 3 and 8 pull with
`pwsh -File Tools/Device/Pull-DeviceEvidence.ps1 -Report`: p95 20 ms or less with 30 and more alive, no frame over 35 ms in play (docs/23). New
since the last reading: floors 2 and 3 with their own hordes, the decor, six heroes, the smooth shadow (128 x 64 in place of 32 x 16).

## The lead's order

1. `adb devices`: one phone. The owner says what is on its screen. `adb shell df /data`: the new APK needs about 140 MB free to be copied
   before the old one goes; the phone was full in November.
2. Back up `profile.json` and `profile.json.bak`, and now also `achievements.json`, `first-run.json`, `arena.json` and
   `climb-checkpoint.txt` where they exist (docs/23 step 3's commands). `nix.txt` may stay: any word but "off" is what players have now.
3. `adb install -r` the APK named in docs/HANDOFF_REPORTS.md's last entry; its SHA-256 on the phone must equal the one written there. The key is
   the same debug key, so the owner's save stays.
4. A switch file, one at a time, and gone before the next step:

   ```powershell
   adb shell "echo on > /sdcard/Android/data/com.cryptforge.prototype/files/development/hud-clear.txt"
   adb shell rm /sdcard/Android/data/com.cryptforge.prototype/files/development/hud-clear.txt
   ```

5. Pull. Then step 7's second build, and the first one again if the owner prefers it.
6. At the end no switch file is left (`adb shell ls .../files/development`), and the profile's hash is compared if something looked wrong.

No tap and no screenshot is sent without the focus check of docs/23 (2026-09-13).

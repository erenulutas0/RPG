# 266 - Google's rules this winter (2026-12-28)

LIST-8 task 148. What a personal account must do, with sources read on **2026-12-28**. [docs/114](114_GOOGLE_RULES_READ_AGAIN.md) is the older reading (four days), [docs/121](121_THE_PHONES_THEY_WILL_HOLD.md) and
[docs/145](145_THE_DAY_THE_CLOSED_TEST_OPENS.md) hold parts of it; this page says what stands, what is new and what of ours does not fit. Not legal advice.

**[G]** Google says it on the linked page. **[M]** read or measured in our files today. **[R]** my reading.

## 1. The dates, in order

| When | What | Does it touch us? |
|---|---|---|
| in force | 12 testers opted in for 14 days without a break, then the application (three parts, "usually takes seven days or less") [G] [test] | yes, unchanged since docs/114 |
| in force since 31 Aug 2026 | new games and updates target API 36 [G] [api] | yes, met [M] docs/59 |
| in force | the Data safety form **and a link to a privacy policy, also for an app that collects nothing**; closed, open and production tracks, not the internal one [G] [data] | yes: our form is "No" throughout, the policy's address is still to be published (docs/145) |
| 1 Feb 2027 | the trader declaration for accounts that exist; a **new account declares at once** [G] [trader] | yes: we have no account yet, so on the day it is opened |
| 1 Feb 2027 | updates without 16 KB pages are refused [G] [16kb] | met [M] docs/59 |
| 15 Feb 2027 | memory limits for games and code limits, with consequences (section 2) [G] [mem], [vitals] | yes, **never measured** |
| 1 Mar 2027 | a trader's contact details are shown to everyone on the store page, not in Europe alone [G] [trader] | only if the owner declares as a trader |
| April 2027 | at least 3 foldable screenshots with new games and updates [G] [fold] | yes, not there |
| August 2027 | games must meet "Tier 3 (Ready)" on foldables and large screens, for new games **and for updates** [G] [fold] | yes, not looked at since docs/114 section 3.3 |
| August 2027 | target API 37 (docs/114 section 3.2); the help page does not name it yet [G] [api] | yes |
| 25 Aug 2027 | whoever targets API 37 and uses the local network declares it [G] [policy] | no: the game asks for no permission [M] |
| during 2027 | developer verification reaches every country; for a Play developer "no new action" [G] [verify] | no work beyond opening the account |

## 2. New since docs/114

1. **Memory has consequences now.** From 15 February 2027 Play looks at the memory a game holds: anonymous RSS and swap, the ninetieth of a hundred over seven days. On a phone of 4 GB a game may hold **2.25 GB in front and 2.0 GB behind**,
   on 6 GB 2.75 and 2.5, on 8 GB 3.5 and 2.75; below 3.2 GB of memory there is no limit [G] [mem], [vitals]. The note of 9 December names what follows: "reduced visibility, update limits, or paused new installs", after a letter [G] [enforce]. **From which Android
   version it counts, Google's two pages do not agree**: the developer page says "Android 13 (API level 33) and higher" [G] [vitals], the help page says the limits apply to Android 17 and the numbers are reported from Android 16 on, and that Google
   "evaluates all of your app versions where data is available" [G] [mem]. docs/121 had seen the same; it is still open. Prepare for 13 [R].
2. **Bitmaps 200 MB in the background.** It is about Android's own `Bitmap` objects; Unity makes next to none of them [R].
3. **Code (DEX) over 50 MB** must be a quarter shrunk, optimised and obfuscated [G] [mem]. Ours is 0.2 MB [M] docs/121.
4. **A base module may be 500 MB**, compressed, and all modules with their install-time packs 4 GB. From 200 MB on "users on a mobile data connection will see a non-blocking dialog" [G] [size]. docs/145 had said so; our tools had not heard (section 3).
5. **A trader's details become public everywhere**, from 1 March 2027 [G] [trader]. Who sells nothing and shows no advertisement can declare as a non-trader; for the owner, or a lawyer, to answer [R].

Settled: another site gives April 2027 for Tier 3. Google's own post says screenshots in April, Tier 3 in August [G] [fold].

## 3. What of ours does not fit

| # | What | What to do | Who |
|---|---|---|---|
| 1 | `Check-Release.ps1` and `Build-Release.ps1` **refused a build of 200 MB or more**, which Google takes | mended here: from 200 MB a warning, from 500 MB a refusal. The build measured in docs/61 is 93.8 MB | done |
| 2 | Nobody has ever read the memory Google reads, on any phone. docs/121 counted in Unity's own words, on one flagship | five minutes with a cable (below), once before the closed test and once before 15 February | the owner's phone, best one of 4 GB |
| 3 | The privacy policy has no public address; without it the closed track does not open | docs/145, step 4 | owner |
| 4 | Three foldable screenshots | from April 2027 a **new game and every update** needs them [G] [fold], so also a game that is in the store by then; the editor can draw them at 1:1, 3:4 and 10:16 | lead |
| 5 | Tier 3: the upright game must turn with the phone and stand between two bars on a wide screen | a task of its own before August 2027; docs/114 section 3.3 lists the points | lead |
| 6 | docs/59 and docs/61 say 200 MB | a line in each; not touched here | lead |

**The memory Google counts, read by cable.** In a fight on the last floor, then again one minute after going to the home screen. The build on the phone can be the release build, no root is needed:

    adb shell dumpsys meminfo <package>          # App Summary: TOTAL PSS, TOTAL RSS, TOTAL SWAP PSS
    adb shell pidof <package>                    # the game's number, for the next line
    adb shell run-as <package> cat /proc/NUMBER/status   # a development build only: RssAnon + VmSwap is what Google adds up

`TOTAL RSS` also holds what the phone shares with other apps, so it is above Google's number: **if TOTAL RSS and swap stay under 2.25 GB in front and 2.0 GB behind, the rule is met** [R]. The commands were not tried on a phone here; neither of Google's pages says how to read the number on one phone.

## 4. Not checked

The console's own forms cannot be read without an account. No phone was measured. The day in August 2027 is not published for API 37 nor for Tier 3. From which Android version the memory counts is said in two ways (section 2). Whether an app that sells later must change its trader declaration the same day was not found.

## Sources (all read 2026-12-28)

[test](https://support.google.com/googleplay/android-developer/answer/14151465),
[api](https://support.google.com/googleplay/android-developer/answer/11926878),
[data](https://support.google.com/googleplay/android-developer/answer/10787469),
[trader](https://support.google.com/googleplay/android-developer/answer/17594752),
[16kb](https://developer.android.com/guide/practices/page-sizes),
[mem](https://support.google.com/googleplay/android-developer/answer/18852573),
[vitals](https://developer.android.com/topic/performance/vitals),
[enforce](https://support.google.com/googleplay/android-developer/answer/19029379) (9 Dec 2026),
[fold](https://developer.android.com/blog/posts/elevating-game-quality-foldables-large-screens-google-play) (18 Nov 2026),
[size](https://support.google.com/googleplay/android-developer/answer/9859372),
[policy](https://support.google.com/googleplay/android-developer/answer/18100766) (29 Oct 2026),
[verify](https://developer.android.com/developer-verification)

[test]: https://support.google.com/googleplay/android-developer/answer/14151465
[api]: https://support.google.com/googleplay/android-developer/answer/11926878
[data]: https://support.google.com/googleplay/android-developer/answer/10787469
[trader]: https://support.google.com/googleplay/android-developer/answer/17594752
[16kb]: https://developer.android.com/guide/practices/page-sizes
[mem]: https://support.google.com/googleplay/android-developer/answer/18852573
[vitals]: https://developer.android.com/topic/performance/vitals
[enforce]: https://support.google.com/googleplay/android-developer/answer/19029379
[fold]: https://developer.android.com/blog/posts/elevating-game-quality-foldables-large-screens-google-play
[size]: https://support.google.com/googleplay/android-developer/answer/9859372
[policy]: https://support.google.com/googleplay/android-developer/answer/18100766
[verify]: https://developer.android.com/developer-verification

## Özet

Google'ın kuralları 28 Aralık'ta yeniden okundu. 12 test kullanıcısı, 14 gün, API 36, 16 KB ve veri formu aynı; ağ kullanmayan oyun da formu doldurup gizlilik adresi vermek zorunda.
Yeni: 15 Şubat 2027'den sonra oyunun tuttuğu bellek ölçülüyor (Google'ın bir sayfası Android 13'ten, öteki 16-17'den sonra diyor). 4 GB'lık telefonda sınır önde 2,25 GB, arkada 2 GB. Aşan oyun mağazada geri plana düşebilir, güncellemesi durabilir.
Bu belleği hiçbir telefonda ölçmedik; kabloyla beş dakikalık bir iş, komutlar yukarıda.
Yeni hesap açılırken "tüccar mısın" sorusu hemen soruluyor; 1 Mart 2027'den sonra tüccarın iletişim bilgisi herkese görünüyor.
Nisan 2027'den sonra yeni oyunda da güncellemede de en az 3 katlanabilir ekran görüntüsü, Ağustos 2027'den sonra geniş ekrana uyum şart; ikisi de bizde yok.
Boyut sınırı 200 değil 500 MB. Bizim denetim betikleri 200'de reddediyordu, düzeltildi: artık 200'de uyarıyor.

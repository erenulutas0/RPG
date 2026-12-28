# 269 - The two maps as asset packs (2026-12-28)

LIST-8 task 151. Two further maps, a desert and a quay, stand beside the Tower and are not in a release yet. The last build measured on `main` is 93.8 MB to download (docs/61); what the maps add has to be weighed
in a build with them, and is taken here as a few tens of MB. Should they come as asset packs of Google Play? Sources read on
2026-12-28; no package was downloaded and nothing was built. **[G]** Google or Unity says it, **[R]** my reading.

## The short answer

**Not now. Put them into the game as everything else.** The question was asked because "200 MB are allowed". That is no longer so: the base module may be **500 MB** compressed [G] [size]. From 200 MB on, a player on mobile data sees a dialog with the size that does not
stop him [G] [size]. Whether the game with both maps stays under 200 is to be weighed; under 500 it is by far.

An asset pack would take the maps out of the first download, and ask for this in return: the maps' pictures leave Unity's own way of loading, the first library of somebody else comes into the game and with it a new look at the data form [G] [pad], and a
player who loses the net before the packs have come stands before a map he owns and cannot enter it. That trade is good for hundreds of MB, not for a few tens.

**The maps are to get further floors** (docs/91, 92), so their share grows. **Come back to it** when the dialog at 200 MB is seen to cost installations, or when the maps outgrow the rest. Squeezing the floors' pictures harder comes before it and costs no player anything.

## 1. The three kinds

| Kind | When it comes | Counts in the store's size | What it would do for us |
|---|---|---|---|
| Install-time | with the game, as split APKs [G] [pad] | yes [G] | Nothing: the same bytes at the same moment. It lifts the 500 MB limit only, up to 4 GB for all together [G] [size] |
| Fast-follow | by itself, right after the installation, without the game being opened [G] [pad] | no | First download smaller by the maps. Who opens the game at once finds the map not there yet: packs "may not be ready to use immediately" [G] [java] |
| On-demand | when the game asks for it | no | The same, and who never goes to the desert never loads it |

If ever, **fast-follow, one pack a map**: nobody waits at a door, and the desert's pack is not needed until the Tower's first floor is won.

Unity's own switch, *Split Application Binary*, is the first kind: everything but the first scene goes into one install-time pack whose delivery cannot be changed [G] [unity]. It helps a game over 500 MB, not us.

## 2. What the player sees

| | In the game (advised) | Fast-follow pack |
|---|---|---|
| First installation over Wi-Fi | all there | smaller, the maps a minute later |
| Over mobile data | under 200 MB: no dialog; above it a dialog with the size that stops nobody | the game: the same. The packs: under 200 MB together they come without asking [G] [java] |
| **Without a net, after a whole installation** | all there | there, if the packs came before the net went |
| **Without a net, packs not come** | cannot happen | the map's card says so: "Bu harita iniyor. İnternete bağlanınca kendiliğinden gelir. / This map is on its way. It comes by itself once you are online." The Tower plays on |
| **After an update, then without a net** | all there | there as a rule: the update brings the packs' changes along before the game itself is replaced, and laying them on is "a local, offline action that should complete quickly" [G] [pad]. "In rare cases" the game is opened before that is done; then the card says "Update in progress", and a climb left at a gate of the desert waits, it is not thrown away |
| Phone nearly full | the installation is refused, by Google | the pack fails with a word of its own; the card must say "yer yok / no room" |
| The game copied to a friend's phone as a file | plays whole | packs come from Google Play only: the friend has the Tower |

## 3. If it is ever wanted: the plan

Each step can be stopped after.

| # | Step | Proof |
|---|---|---|
| 1 | **Weigh first.** A release with both maps in it, read with `bundletool get-size total`. `Tools/Check-Release.ps1` and `Build-Release.ps1` on `main` still refuse 200 MB; that has to be 500 first (LIST-8 task 148 has the change) | the number |
| 2 | **See what the library brings, before the large steps.** A build for the bin with one empty pack in it: which permissions and services stand in the merged manifest | the manifest, line by line |
| 3 | **One door for a map's files.** Today a map's files are asked for by name out of `Resources`. One small class answers "is it here", "load it", "let it go"; behind it `Resources`, as now | all map tests green, no byte of the game changed |
| 4 | **Each map one AssetBundle**, built beside the release, read through that door in a development build from the disk. Files in a pack cannot be used in a scene directly [G] [unity], so it has to be bundles. A picture used by both a map and the Tower stays in the game | the maps' picture tests against the bundle; nothing twice in the bundles |
| 5 | **The pack**: a folder `desert.androidpack` with the bundle under `src/main/assets` and a `build.gradle` that says fast-follow (Unity's default is on-demand) [G] [unity]. Unity 6 has the calls itself (`AndroidAssetPacks`), Google's plugin is not needed. **Unity then adds Google's Play Core library to the build** [G] [unity]: the first library of somebody else in the game | the pack comes in a test of Google's internal sharing |
| 6 | **The words** of section 2 on the map's card, and a climb that waits for its map | a test with a door that says "not here" at each place a map is opened: card, trial, a climb gone on with, the picture on the home page |
| 7 | **Try it** with `bundletool build-apks --local-testing`. A net that fails cannot be tried that way, and fast-follow behaves as on-demand there [G] [test]; that needs Google's internal app sharing, so an account | the list of section 2, by hand |

**Step 2 decides more than the size.** The game asks for no permission at all, and the store's data form rests on that. None of the pages read says which permissions Google's library brings along. **Whatever they are, the data form has to be looked at again**: Google's
page says the library collects "device metadata" and "application version", encrypted, not given to third parties, deleted after a fixed time, and that what we answer in the form is ours alone to decide [G] [pad]. Our form says "No" to everything today
(`docs/store/closed-test-forms.md`).

Work: steps 3 and 4 are the large part, and step 6 is what goes wrong later.

## 4. Not checked

Nothing was built and no map was weighed here. The help page does not say whether install-time packs count toward the 200 MB at which the dialog comes. What a phone does that is without a net at the first start is stated by no page; the
rows of section 2 follow from "the app can't assume the existence of these files" [G] [pad].

## Sources (all read 2026-12-28)

[size](https://support.google.com/googleplay/android-developer/answer/9859372) (Google Play's size limits),
[pad](https://developer.android.com/guide/playcore/asset-delivery) (Play Asset Delivery),
[java](https://developer.android.com/guide/playcore/asset-delivery/integrate-java) (its use; library 2.3.0, December 2024),
[test](https://developer.android.com/guide/playcore/asset-delivery/test) (trying it),
[unity](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/android/developing/application-size-restrictions/play-asset-delivery) (Unity 6.0's manual; it still says 200 MB for the base module)

[size]: https://support.google.com/googleplay/android-developer/answer/9859372
[pad]: https://developer.android.com/guide/playcore/asset-delivery
[java]: https://developer.android.com/guide/playcore/asset-delivery/integrate-java
[test]: https://developer.android.com/guide/playcore/asset-delivery/test
[unity]: https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/android/developing/application-size-restrictions/play-asset-delivery

## What a reader found afterwards

The first form of this page said that every update throws the packs away and that a player without a net loses his map by it: Google's page says the packs' changes are downloaded before the update and laid on without a net. It also put the look at the manifest after the
two largest steps, tied the data form to permissions alone, and gave sizes that are not from `main`. Mended above; the advice stands on the other reasons.

## Özet

İki yeni harita (çöl ve rıhtım) ayrı paket olarak mı insin diye bakıldı. Cevap: şimdilik hayır, oyunun içine girsinler.
Neden: sınır artık 200 değil 500 MB. 200 MB'ı geçince mobil veride yalnızca boyutu söyleyen, kimseyi durdurmayan bir pencere çıkıyor.
Ayrı paket ilk indirmeyi haritalar kadar küçültür. Karşılığında oyuna ilk kez başkasının kütüphanesi girer, veri formuna yeniden bakmak gerekir, paket inmeden interneti kesilen oyuncu haritasına giremez.
İleride gerekirse yedi adımlık plan yukarıda. İlk iş iki haritayla oyunu tartmak, sonra Google'ın kütüphanesinin hangi izinleri getirdiğine bakmak: oyun bugün hiçbir izin istemiyor.
Hiçbir şey indirilmedi, hiçbir şey derlenmedi; ağırlıklar hesap, ölçüm değil.

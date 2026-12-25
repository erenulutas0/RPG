# 145 - The day the closed test opens (LIST-7 task 120, 2026-12-25)

One page from docs/59, 61, 114, 115, 121 and `docs/store/`: every step in order, who does it, what it needs, how long it takes and
what cannot be undone. Google's pages were read again on 2026-12-25. Not legal advice. Nothing was opened, sent or paid.

**Labels:** [G] Google says it on the linked page. [R] our reading. Where no time is given, Google gives none.

---

# Türkçe

## Senin adımların, sırayla

| # | Ne yapacaksın | Ne gerekir | Ne kadar sürer | Geri alınamayan |
|---|---|---|---|---|
| 1 | **Kalıcı paket adını seç** (com.… biçiminde) | Karar | Bir oturum | **İlk yüklemeden sonra hiç değişmez** |
| 2 | **Geliştirici hesabını aç** (kişisel) | 18 yaş, 25 dolar, ön ödemeli olmayan kart; yasal ad, adres, telefon, herkese açık e-posta | Google süre vermiyor | Ücret geri gelmez. Yasal adın, ülken ve e-postan herkese görünür |
| 3 | **"Trader" sorusunu cevapla** | Hesap açılır açılmaz sorulur. Yalnız Türkiye'de, reklamsız ve satışsız bir test "non-trader"a uyuyor; reklam, satış ya da Avrupa gelince avukata sor | Dakikalar | Değiştirilebilir; yanlış beyan hesabı tehlikeye atar |
| 4 | **Kimliğini doğrula** | Kimlik ya da pasaport, **ve son 90 günün adres belgesi** (fatura, banka ekstresi); ad ve adres hesaptakiyle harfi harfine aynı | Google süre vermiyor; buraya boşluk bırak | - |
| 5 | **Telefonunu doğrula** | Android 10 ve üstü bir telefon, Play Console uygulaması | Bir dakika | - |
| 6 | **Yükleme anahtarını üret, iki yere yedekle** (docs/61 bölüm 2) | Parola yalnız sende | Yarım saat | Kaybolursa Google sıfırlar, ama iş durur |
| 7 | **Gizlilik sayfasını yayımla** | Metin hazır (`docs/store/closed-test-privacy-policy.md`); adın, e-postan ve bir web adresi eksik | Bir saat | - |
| 8 | **20 kişiyi bul** (en az 12 şart), adreslerini topla | **Davet** metni (`docs/store/closed-test-testers.md` bölüm 1): Play'de kullandıkları Google adresini sorar | Günler | - |
| 9 | **Play Console'da oyunu oluştur** (dil Türkçe, oyun, ücretsiz) | 4 ve 5 bitmiş olmalı | Dakikalar | Ücretsiz kalır |
| 10 | **Paketi derlet, parolayı kendin gir, dosyayı yükle** | 1 ve 6; derlemeyi lider yapar (`Tools/Build-Release.ps1`, sonra `Tools/Check-Release.ps1`). **Unity lisansı 21 Ocak 2027'de bitiyor**: önce yenile | Bir saat | İlk yükleme paket adını kilitler |
| 11 | **Formları doldur** | Cevaplar hazır (`closed-test-forms.md`, `iarc-answers.md`) | İki saat | Hepsi sonradan değişir |
| 12 | **Kapalı test kanalını kur**: liste, geri bildirim adresi, ülkeler, sürüm notu | 20 adres | Bir saat | - |
| 13 | **"Send for review"e bas**, sonra hiçbir şeye dokunma | 9-12 | Google: 7 güne kadar, bazen daha uzun | - |
| 14 | **Bağlantıyı ve talimatı aynı gün 20'sine yolla**, 14 gün sayıyı izle | `closed-test-testers.md` bölüm 2, docs/115 | 14 gün, ara vermeden | Çıkan kişinin günleri yanar |
| 15 | **Üretim erişimini iste** | Üç sayfa soru; 12 kişi o gün hâlâ testte | Google: genelde 7 gün ya da az | - |

**Toplam:** ilk incelemeye gönderdiğin günden sonra yaklaşık **üç-dört hafta**. Ondan önce kimlik doğrulaması var; süresi belli değil,
o yüzden **2, 3, 4 ve 5. adımlar bugün başlayabilir**: oyunun hiçbir parçasını beklemezler.

**Tuzak:** 20 kişiyi "internal test" listesine koyma. Oraya giren kişi kapalı teste katılamaz [G] [tracks].

## Hazır olan, eksik olan

| Hazır | Eksik | Kimde |
|---|---|---|
| Paket hattı (docs/61), hedef Android 16, 93,8 MB | Kalıcı paket adı, yükleme anahtarı | sen |
| Gizlilik metni | Adın, e-postan, sayfanın adresi; adresin oyunun içine yazılması; **metindeki oyun adı son ad olmalı** (mağazadakinden başka bir ad ret sebebidir) | sen, sonra lider |
| Form cevapları: veri güvenliği, yaş, içerik derecesi (`closed-test-forms.md`, `iarc-answers.md`) | Derece cevaplarının oyunun son sürümüyle karşılaştırılması | lider |
| Mağaza metinleri, iki dilde | Son ad ve ikon (docs/97); 1024x500 görsel; en az 2 ekran görüntüsü | sen karar, lider yapar |
| Davet ve talimat metni, 14 soruluk form metni, docs/115'in on sorusu | Formun kendisi, 20 adres; metinlerde son ad; "14 gün" yerine "Google'ın cevabı gelene kadar" | sen, metinler lider |
| - | Android yedeklemesi açık mı kapalı mı (docs/114 bölüm 3.6) | sen |

---

# English

## 1. Every step, in order

Who: **O** the owner, **L** the lead. Steps 1 and 2 wait for nothing in the game.

| # | Step | Who | Needs | Time | Cannot be undone |
|---|---|---|---|---|---|
| 0 | Decide: package name, public developer name, e-mail, final name and icon, Android backup | O | - | one sitting | - |
| 0b | **Renew the Unity licence: it ends on 2027-01-21** (docs/59 section 8), inside any test that begins in January | O | the Hub | minutes | - |
| 1 | Open a personal account, answer the trader question | O | 18 or over, US$25 by a card that is not prepaid, legal name and address, phone, public e-mail [G] [signup], [acct] | - | The fee. A personal account falls under the 12-tester rule [G] [testreq] |
| 2 | Verify identity, then the device, then the phone number | O | Photo ID **and** proof of address "issued within the last 90 days", same spelling as the payments profile [G] [docsTR]; an Android 10+ phone, not rooted | device "less than a minute" [G] [device]; identity: no figure | - |
| 3 | Upload key, two backups (docs/61 section 2); set the package name in the project | O, L | step 0 | an hour | - |
| 4 | Publish the privacy page; put its address in the game | O, L | step 0; a public page, no PDF [G] [ud] | an hour | - |
| 5 | Icon 512, feature graphic 1024 x 500, two or more screenshots, with the final name | L | step 0 | a day [R] | - |
| 5b | **Build and check the bundle:** the Unity tests, `Tools/Build-Release.ps1 -AskPasswords -BumpVersion`, then `Tools/Check-Release.ps1`; Android backup as decided, tried by section 4's way first | L builds, O types the password | steps 0, 0b, 3, 4 and the final name in the privacy and store texts | an hour [R] | - |
| 6 | Create the app: Turkish as default language, game, free | O | steps 2 and 3 | minutes | **Free stays free** once offered [G] [pricing]. The **package name** is fixed by the first upload [G] [tracks] |
| 7 | The bundle to the **internal** track first, the owner alone (optional; without it step 9 is its first upload) | O, L | signed AAB, target API 36, 16 KB pages | "within minutes" [G] [tracks]; the pre-launch report "within an hour" [G] [prelaunch] | The version code only goes up [G] [updateapp]. **Never the debug key**: the first bundle's key becomes the upload key |
| 8 | App content forms and the listing | O fills in, L checks | `closed-test-forms.md`, `iarc-answers.md`, `StoreListing/text/`; the health and financial forms are asked even with nothing to say [G] [health], [fin] | two hours [R] | Every answer can be edited |
| 9 | The closed track: **upload the bundle of 5b** (or promote the internal one), tester list, feedback address, countries, release notes | O | 20 addresses or a Google Group, collected with the **invitation** (`closed-test-testers.md` section 1; English: 3); Turkey, and the Play country of anyone registered abroad [G] [countries] | an hour | - |
| 10 | "Send for review", then change nothing | O | 6-9 | "up to seven days or longer in exceptional cases" [G] [publish] | A second change can send it to the back of the queue [G] [managed] |
| 11 | The owner's own account leaves the internal test; the **instructions** with the link (`closed-test-testers.md` section 2; English: 4) go to all 20 on one day | O | the opt-in link, some hours after "Published" [G] [tracks] | a day | - |
| 12 | Fourteen days with at least 12 opted in | O asks (docs/115), L mends | real use: "insufficient tester engagement" is a stated reason for more testing [G] [testreq] | 14 days in a row | A tester who leaves loses the days |
| 13 | Apply for production | O | three pages of questions; 12 still opted in that day [G] [testreq] | "usually takes seven days or less" [G] [testreq] | The first production release fixes the signing key [G] [signing] |

**The clock [R]:** about three to four weeks from step 10. Day 1 is the day the **twelfth** tester opts in, not the first.

**One or two updates in the 14 days, not one a day:** each is reviewed, and a review can take a week. The first is worth keeping for day
5-7, when the day-1 and day-3 answers are in. Each needs a build, so a licence that is still valid (0b).

## 2. What cannot be undone, in one place

| Thing | Final when |
|---|---|
| Package name | the first upload; not free again even if the app is deleted [G] [tracks], [delete] |
| "Free" | once offered free [G] [pricing] |
| Google's signing key | the first open-test or production release; a change before that makes testers reinstall [G] [signing], [notes] |
| Version code | every upload; it only goes up [G] [updateapp] |
| What became public | the legal name, the country and the developer e-mail [R] |

Not final: the app's name, the developer's name, the texts, the forms' answers, the upload key, the lists, the countries.

## 3. What earlier pages have wrong or leave out

1. **docs/114 leaves out the trader question.** Every new account must answer it "immediately upon account creation"; existing ones by
   1 February 2027 [G] [trader]. A trader on a personal account has a phone number and address shown publicly [G].
2. **docs/114 section 4, row 1:** the "up to five days" check is of the bank account that receives earnings [G] [acct], not of opening an account.
3. **docs/59 and docs/114 say "ID, address".** In Turkey the address needs a paper under 90 days old [G] [docsTR].
4. **No page says that internal testers are shut out of the closed test** [G] [tracks]. The invitation needs a line for whoever was on it.
5. **docs/115, day 12's message** says uninstalling is fine after day 14. Twelve must still be opted in on the day production is asked
   for, and testing goes on if Google refuses: ask them to stay **until the answer has come**. The invitation and the instructions in
   `closed-test-testers.md` say 14 days too, in both languages.
6. **docs/59 and docs/61 use a 200 MB limit.** It is 500 MB now; above 200 MB a user on mobile data sees a notice [G] [size]. The
   build is 93.8 MB (docs/61).
7. **Ages 13-17 are in our target group.** Google adds that users under 21 may be children under their local laws [G] [audience]. For the lawyer, before the
   release rather than the test [R].
8. **From 15 February 2027** Play sets memory and code-size limits ([announcement](https://support.google.com/googleplay/android-developer/answer/19029379); docs/121). A test opened in
   January meets them at its second update or its production release: measure before that.

## 4. On the day itself

- [ ] The opt-in page opens in a browser signed in with an account that is **not** the owner's.
- [ ] The install works on one phone of 4 GB or less, and one of the brands docs/121 names.
- [ ] The privacy address opens from inside the game and from the store page.
- [ ] The feedback address answers.
- [ ] The instructions, the link and the day-1 form go out in one message, before the evening.
- [ ] A note of the hour the twelfth tester opted in.

**Not on this day: Android's backup.** It is built into the bundle, so it must be tried before 5b. And removing the game and installing it again
shows nothing by itself: a backup is made at most once in 24 hours, with the phone idle and on Wi-Fi (docs/114 section 2), so on the first day
nothing comes back even when backup is on. Force one by cable (`adb shell bmgr backupnow <package>`), or leave the phone a night, then remove and install.

## 5. Not checked

The forms inside Play Console cannot be seen without an account; the steps are from Google's help pages. Google's current page says an app with installs can
be deleted and [an older one](https://support.google.com/googleplay/android-developer/answer/9061737) says not; both leave the package name locked.

## Sources (all read 2026-12-25)

[tracks](https://support.google.com/googleplay/android-developer/answer/9845334),
[signup](https://support.google.com/googleplay/android-developer/answer/6112435),
[acct](https://support.google.com/googleplay/android-developer/answer/13628312),
[testreq](https://support.google.com/googleplay/android-developer/answer/14151465),
[docsTR](https://support.google.com/googleplay/android-developer/answer/15633622?hl=en&co=GENIE.CountryCode%3DTR),
[device](https://support.google.com/googleplay/android-developer/answer/14316361),
[ud](https://support.google.com/googleplay/android-developer/answer/10144311),
[pricing](https://support.google.com/googleplay/android-developer/answer/6334373),
[prelaunch](https://support.google.com/googleplay/android-developer/answer/9842757),
[updateapp](https://support.google.com/googleplay/android-developer/answer/9859350),
[health](https://support.google.com/googleplay/android-developer/answer/14738291),
[fin](https://support.google.com/googleplay/android-developer/answer/13849271),
[countries](https://support.google.com/googleplay/android-developer/answer/7550024),
[publish](https://support.google.com/googleplay/android-developer/answer/9859751),
[managed](https://support.google.com/googleplay/android-developer/answer/9859654),
[signing](https://support.google.com/googleplay/android-developer/answer/9842756),
[delete](https://support.google.com/googleplay/android-developer/answer/16483176),
[notes](https://support.google.com/googleplay/android-developer/answer/9859348),
[trader](https://support.google.com/googleplay/android-developer/answer/17594752),
[size](https://support.google.com/googleplay/android-developer/answer/9859372),
[audience](https://support.google.com/googleplay/android-developer/answer/9867159)

## Özet

- Kapalı testin bütün adımları sıraya kondu; senin on beş işin en üstteki Türkçe tabloda.
- İncelemeye göndermekten üretim iznine kadar yaklaşık üç-dört hafta. Kimlik doğrulamasının süresini Google söylemiyor.
- **Bugün başlayabilecek dört iş oyunu beklemiyor:** hesabı aç, "trader" sorusunu cevapla, kimliğini ve telefonunu doğrula.
- Adres belgesi 90 günden yeni ve hesaptaki adla harfi harfine aynı olmalı.
- Geri alınamayanlar: paket adı, "ücretsiz" seçimi, ilk üretim sürümünden sonra imza anahtarı.
- Test edecekleri "internal test"e koyma: oradan kapalı teste geçilemiyor.
- **Unity lisansı 21 Ocak 2027'de bitiyor;** test Ocak'ta başlarsa düzeltme sürümü çıkamaz. Önce onu yenile.
- Eksikler: paket adı, anahtar, gizlilik sayfasının adresi, son ad ve ikon, görseller, 20 kişi.

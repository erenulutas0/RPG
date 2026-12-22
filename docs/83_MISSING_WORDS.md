# 83 - Henüz anahtarı olmayan kelimeler (2026-12-17)

docs/73 görev 52. Bu sayfa yazılırken `Strings.txt`'e **dokunulmadı**; bu sayfa bir öneri listesi. **Sonradan:** 176 satırın 33'ü
artık `Strings.txt`'de (30'u görev 51'de, f204fd29; 3 ölüm satırı 1e0b4e26'da). 2026-12-22'de devam teklifinin 9 satırı da girdi
(bölüm 2, onaysız taslak, bir geliştirme anahtarının arkasında) ve başarımların 45'i (bölüm 4, aynı biçimde); 42'si hâlâ eksik.

## Sahip için özet

- **Kısa yol (2026-12-22):** tabloda onay bekleyen 204 satırın hepsi, resimleriyle ve "Doğru" / "Düzelt" düğmeleriyle tek sayfada:
  `python -B Tools/TurkishReview/make_page.py ÇIKTI.html ArtDirection/2026-12-22`. Sayfa her seferinde `Strings.txt`'den yapılır.
- **Bu sayfa ne:** oyunun gösterdiği ya da göstereceği, ama `Strings.txt`'de henüz anahtarı olmayan her satır. Her satırda önerilen
  anahtar, İngilizcesi, Türkçe taslağı, ekranda nerede çıktığı ve sığması gereken uzunluk var.
- **Kaç satır:** **176 satır**, beş grupta. **33'ü artık `Strings.txt`'de** (grup 3'ün 30'u görev 51'de, f204fd29; grup 1'in 3
  ölüm satırı 1e0b4e26'da), 101'i taslak olarak (grup 2 ve 4); **42'si hâlâ eksik**:
  - ölüm satırları (kat 4-5'in tehlikeleri): 3 (tabloda, 1e0b4e26; sonuç ekranı artık bu tehlikeleri adıyla yazıyor);
  - sefere devam teklifi: 9 (2026-12-22: 14 satır olarak tabloda, `resume.txt` arkasında, **onaysız taslak**; bölüm 2);
  - arenanın altı kahramanlı yetenekleri: 30 (tabloda, görev 51, f204fd29; `ArenaText.Why` artık hata atmıyor);
  - başarımlar: 122 (60 başarımın adı ve açıklaması, artı 2 ekran satırı). 2026-12-22: 92'si ve 23 yeni ekran satırı tabloda,
    `achievements.txt` arkasında, **onaysız taslak** (bölüm 4);
  - paylaşılan silahların evrimleri: 12.
- **Sonradan eklendi (2026-12-22): grup 7, 15 satır.** Yeni oyuncunun ilk sefer ipuçları. 176'nın dışında; `Strings.txt`'de taslak
  olarak duruyorlar ve yalnız `development/first-run.txt` açıkken görünüyorlar. Resimleri:
  `ArtDirection/2026-12-22/first-run-built/`.
- **Sonradan eklendi (2026-12-22): grup 9, 3 satır.** Duraklatma ekranının ses düğmeleri; taslak, yalnız `development/sound.txt`
  açıkken görünür.
- **Sonradan eklendi (2026-12-22): grup 10, 15 satır.** Ayarlar sayfası; taslak, yalnız `development/settings.txt` açıkken görünür.
- **Bugün yayımlanan oyunda anahtarsız görünen satır: yok (0).** Kod tarandı; oyuncunun bugün gördüğü her metin zaten tablodan
  geliyor. Yani bu sayfadaki hiçbir satır sürümü bugün durdurmuyor. Hepsi bir geliştirme anahtarının arkasındaki ya da henüz
  ekranı olmayan şeyler için.
- **Senden istenen:** "TR taslak" sütununu oku. Doğruysa onayla, değilse yanına doğrusunu yaz. Gruplar, oyuna en yakın olandan
  en uzağa sıralı; ilk üç grup (42 satır) beş dakikada biter.
- **EN sütunundaki işaretler:**
  - **(=)** belgedeki İngilizce, kelimesi kelimesine;
  - **(C)** docs/76 başarımın koşulunu değiştirdi, İngilizce yeni koşula göre yazıldı;
  - **(T)** docs/44'ün cümlesi, oyunun kendi kelimesiyle ("shrine" yerine altar/sunak, "lava" yerine çukur, "meters" yerine
    birim);
  - **(P)** hiçbir belgede İngilizcesi yok, öneri.
- **Sorular:** her grubun altında, en fazla iki tane.

Uzunluk sütunu karakter sayısıdır. "~" tahmin demek. Etiketin kodda ya da sahnede bulunan boyutundan ve Arial'ın ortalama harf
genişliğinden (yazı boyutunun yarısı) hesaplandı. docs/60 kural 7'ye göre Türkçe, İngilizcenin üçte biri kadar uzun olabilir.

## Tabloda, onay bekleyen taslak (2026-12-22)

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `settings.privacy_policy` | Privacy policy | Gizlilik politikası | Duraklatma ekranı, "Devam et"in altındaki bağlantı. Politika sayfasının adresi koda yazılana kadar (`PrivacyPolicy.PublishedUrl`, docs/59 bölüm 7) hiç görünmez | ~24 |

## Bugün sürümü durduranlar (anahtarsız görünen): yok

Taranan yerler ve sonucu aşağıdaki İngilizce notta. Kısaca:
- oyunun her ekranındaki `.text =` atamaları, `string.Format`, `TextMesh`, IMGUI etiketleri ve sahnedeki sabit metinler okundu;
- `Loc`'tan geçmeyen tek görünür metin, açık haritanın greybox harfleri (`D1`, `F`, `G`). Bunlar yalnız boyanmamış haritada,
  geliştirme anahtarının arkasında çiziliyor; satır önerilmedi.

---

## 1. Ölüm satırı: kat 4-5'in tehlikeleri (sonuç ekranı)

**Yapıldı (1e0b4e26):** sonuç ekranı artık kat 4-5'in bu üç tehlikesini adıyla yazıyor; aşağıdaki üç satır `Strings.txt`'de.
Bu sayfa yazılırken Çan'ın vuruşu, kül ya da Gökbilimci'nin ışını kahramanı öldürünce sonuç ekranı "{kahraman}, {oda} içinde bir {son vuran
düşman} karşısında düştü" yazıyordu, yani yanlış düşmanı suçluyordu. Çukurun satırı (`prototype.result_pit_cause_format`) gibi
birer satır gerekiyor. Bu yalnız `floors-4-5.txt` / `new-floor.txt` açıkken olur.

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `prototype.result_bell_cause_format` | {0} fell to the bell's toll in {1} (P) | {0}, {1} içinde çanın vuruşuyla düştü | Sonuç ekranı, ölüm satırı (844×128, 32 → 22). {0} kahraman, {1} oda (ya da kat). Çan ve Koro Şefi Dokuz'un çanı | ~100, adlarla birlikte |
| `prototype.result_ash_cause_format` | {0} was choked by the ash in {1} (P) | {0}, {1} içinde külde boğuldu | Aynı yer. Kül gelgiti ve Gökbilimci'nin çağırdığı kül | ~100 |
| `prototype.result_beam_cause_format` | {0} was burnt by the lens's beam in {1} (P) | {0}, {1} içinde merceğin ışınıyla yandı | Aynı yer. Aç Gökbilimci'nin ışını | ~100 |

Soru: Koro Şefi Dokuz'un çanı da "çanın vuruşu" mu olsun, yoksa onun için ayrı bir satır mı ("Dokuz'un vuruşu")?

## 2. Sefere devam teklifi (docs/75 bölüm 7 ve 11)

Oyun kapatılan bir seferi son durağından sürdürüyor (`development/resume.txt` arkasında).
docs/75 11, teklifin nerede gösterileceğini ve oyuncunun reddedip edemeyeceğini sana bırakıyor. Aşağıdakiler, teklif gelirse
gereken kelimeler. "Climb" burada bir sefer demek; Türkçesi "sefer" (sözlük: run = sefer).

**Durum (2026-12-22): taslak, onayını bekliyor.** Teklif ekranı artık kurulu (docs/75 bölüm 15) ve bu kelimeler `Strings.txt`'de,
ama yalnız `development/resume.txt` varken görünüyorlar; yayımlanan oyunda hiçbiri yok. Bu sayfanın ilk hâlindeki 9 satır ekranın
kurulduğu biçime göre 14 satır oldu: bildirimin tek uzun cümlesi başlık, neden ve "Yeni bir sefer başlıyor." diye üçe bölündü,
"Yeni sefer"in sorusu eklendi, `resume.resume` yerine var olan `prototype.resume_label` kullanıldı. Ekranlar:
`ArtDirection/2026-12-22/resume-offer-built/`.

| Anahtar (hepsi tabloda, hepsi TASLAK) | EN | TR taslak | Nerede |
|---|---|---|---|
| `resume.offer` | Your climb was kept: floor {floor} (P) | Seferin saklandı: Kat {floor} | Teklifin başlığı |
| `resume.offer_detail` | {hero} on {tier} (P) | {hero}, {tier} zorluğunda | Resimlerin altı |
| `prototype.resume_label` (vardı) | Resume | Devam et | Büyük düğme |
| `resume.new_run` | New run (P) | Yeni sefer | Küçük düğme; bildirimde tek düğme |
| `resume.new_run_note` | A new run ends the kept climb. (P) | Yeni sefer, saklanan seferi bitirir. | Küçük düğmenin üstü |
| `resume.end_title` | End the kept climb? (P) | Saklanan sefer bitsin mi? | "Yeni sefer"in sorusu, başlık |
| `resume.end_detail` | The climb's level, weapons and upgrades are lost. This cannot be undone. (P) | Seferdeki seviye, silahlar ve güçlendirmeler kaybolur. Bu geri alınamaz. | Soru: ne kaybolur |
| `resume.end_confirm` | End climb (P) | Seferi bitir | Sorunun kırmızı düğmesi |
| `resume.banked_kept` | Gold and items secured at the gates stay yours. (P) | Kapılarda güvene aldığın altın ve eşyalar sende kalır. | Soru ve bildirim: ne kalır |
| `resume.not_kept_title` | Your climb could not be resumed (P) | Seferine devam edilemedi | Bildirimin başlığı |
| `resume.not_kept_another_build` | It was saved by another version of the game. (P) | Oyunun başka bir sürümüyle kaydedilmiş. | Neden: `CheckpointRead.AnotherBuild` |
| `resume.not_kept_newer_format` | It was saved by a newer version of the game. (P) | Oyunun daha yeni bir sürümüyle kaydedilmiş. | Neden: `CheckpointRead.NewerFormat` |
| `resume.not_kept_damaged` | Its save was damaged. (P) | Kaydı bozulmuş. | Neden: `CheckpointRead.Damaged` |
| `resume.not_kept_changed` | The game has changed since it was saved. (P) | Sefer kaydedildikten sonra oyun değişti. | Neden: `ResumeProblem`'in öbür nedenleri ve geri yüklemenin düşmesi |
| `resume.new_run_starts` | A new run starts. (P) | Yeni bir sefer başlıyor. | Bildirim, nedenin altı |

Sorular:
1. Teklif hiç olsun mu? Yoksa bugünkü gibi sormadan devam mı (o zaman yalnız bildirim satırları kalır)?
2. "Seferin saklandı" mı, "Seferin kaydedildi" mi, "Kaldığın yerden devam et" mi?

## 3. Arena: altı kahramanın yetenekleri ve yeni etkileri (docs/74, docs/70)

`ArenaRules.SixHeroes` (v3) ve `SharedWeapons` (v4) maçlarında kredilenen 18 yeni etki var. `ArenaText.SkillName` bunlar için boş
döner (koridorda yetenek adı çıkmaz). `ArenaText.Why` ise **istisna fırlatır**: bu tablolar ekrana bağlandığı gün, sonuç ekranı
satırlar ve `case`'ler eklenmeden açılamaz. Bugün yalnız testler ve araştırma bu tabloları kullanıyor.

Yetenek adları, oyundaki yetenek adlarıyla aynı. Satırlar var olan arena kalıbıyla yazıldı ("… {amount} hasar verdi",
"… {amount} hasarı savuşturdu", "… {amount} ekledi").

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `arena.skill.phase_dash` | Phase Dash (=) | Faz Atılımı | Koridordaki yetenek çağrısı (340×56, 40 → 20) ve akış satırı | ~17 (en küçükte ~34) |
| `arena.skill.quicksilver_flurry` | Quicksilver Flurry (=) | Cıva Fırtınası | Aynı | ~17 |
| `arena.skill.mirror_riposte` | Mirror Riposte (=) | Ayna Karşılığı | Aynı | ~17 |
| `arena.skill.molten_guard` | Molten Guard (=) | Erimiş Kalkan | Aynı | ~17 |
| `arena.skill.groundbreak` | Groundbreak (=) | Yer Kıran | Aynı | ~17 |
| `arena.skill.halo_cast` | Halo Cast (=) | Hale Atışı | Aynı | ~17 |
| `arena.skill.overclock` | Overclock (=) | Hız Aşımı | Aynı | ~17 |
| `arena.skill.barrage` | Barrage (=) | Yaylım Ateşi | Aynı | ~17 |
| `arena.skill.coil_anchor` | Coil Anchor (=) | Bobin Çapası | Aynı | ~17 |
| `arena.skill.signal_flare` | Signal Flare (=) | İşaret Fişeği | Aynı | ~17 |
| `arena.skill.piercing_volley` | Piercing Volley (=) | Delen Ok | Aynı | ~17 |
| `arena.skill.scatter_shot` | Scatter Shot (=) | Dağınık Atış | Aynı | ~17 |
| `arena.why.bleed` | Bleeding dealt {amount} (P) | Kanama {amount} hasar verdi | Arena sonucu, "Neden kazandı" satırı (840×100, 40 → 20). {amount} can puanı | ~80 |
| `arena.why.phase_dash` | Phase Dash turned away {amount} (P) | Faz Atılımı {amount} hasarı savuşturdu | Aynı | ~80 |
| `arena.why.quicksilver_flurry` | Quicksilver Flurry dealt {amount} (P) | Cıva Fırtınası {amount} hasar verdi | Aynı | ~80 |
| `arena.why.mirror_riposte` | Mirror Riposte turned away {amount} (P) | Ayna Karşılığı {amount} hasarı savuşturdu | Aynı | ~80 |
| `arena.why.retort` | The halo's flare dealt {amount} (P) | Halenin geri patlaması {amount} hasar verdi | Aynı. Bastion'un pasifi (Retort) | ~80 |
| `arena.why.molten_guard` | Molten Guard turned away {amount} (P) | Erimiş Kalkan {amount} hasarı savuşturdu | Aynı | ~80 |
| `arena.why.groundbreak` | Groundbreak dealt {amount} (P) | Yer Kıran {amount} hasar verdi | Aynı | ~80 |
| `arena.why.halo_cast` | Halo Cast dealt {amount} (P) | Hale Atışı {amount} hasar verdi | Aynı | ~80 |
| `arena.why.conductive` | Arcs dealt {amount} (P) | Arklar {amount} hasar verdi | Aynı. Voltwright'ın pasifi (Conductive) | ~80 |
| `arena.why.overclock` | Overclock added {amount} (P) | Hız Aşımı {amount} ekledi | Aynı | ~80 |
| `arena.why.barrage` | Barrage dealt {amount} (P) | Yaylım Ateşi {amount} hasar verdi | Aynı | ~80 |
| `arena.why.coil_anchor` | Coil Anchor dealt {amount} (P) | Bobin Çapası {amount} hasar verdi | Aynı | ~80 |
| `arena.why.kindle` | Kindling dealt {amount} (P) | Kızışma {amount} hasar verdi | Aynı. Fener Bekçisi'nin pasifi; rolündeki "giderek kızışır" | ~80 |
| `arena.why.signal_flare` | Signal Flare dealt {amount} (P) | İşaret Fişeği {amount} hasar verdi | Aynı | ~80 |
| `arena.why.piercing_volley` | Piercing Volley dealt {amount} (P) | Delen Ok {amount} hasar verdi | Aynı | ~80 |
| `arena.why.scatter_shot` | Scatter Shot dealt {amount} (P) | Dağınık Atış {amount} hasar verdi | Aynı | ~80 |
| `arena.why.pin` | Pins added {amount} (P) | Sabitlemeler {amount} ekledi | Aynı. Çekim Örsü'nün sersemletmesi (docs/74 11) | ~80 |
| `arena.why.mines` | Mine bursts dealt {amount} (P) | Mayın patlamaları {amount} hasar verdi | Aynı. Kor Mayınları | ~80 |

Soru: "Ark" (docs/81'in Ark Tazısı önerisi gibi) mı, rolün kendi kelimesi "sıçrama" mı ("Sıçramalar {amount} hasar verdi")?

## 4. Başarımlar (docs/44 bölüm 4-5, docs/76, `AchievementCatalogue.cs`)

Katalogdaki 60 başarım. Motoru ve (bir geliştirme anahtarının arkasında) ekranı var; Nix, Orr ve Tess'in 26'sı bugün yalnız geliştirme yapılarında kazanılabilir.
Anahtar, docs/60'ın içerik kuralıyla `<id>.name` / `<id>.description` (docs/44 7.4'teki `achievement.*.name` değil). Her
başarımın iki satırı tabloda tek satırda: **ad** — açıklama.

Ad için uzunluk ~24 (bir yetenek kartının adı kadar); açıklama için ~90 (960'lık plakada 34 boyutunda iki satır).
Türkçede yetenek ve kat adları oyundaki gibi; bir özel ada ek kesme işaretiyle gelir ("Ocak Bekçisi'ni"), yer tutucuya hiç gelmez.

### 4.0 Ekran satırları (25, `development/achievements.txt` arkasında, **onaysız taslak**)

Ekranlar yapıldı (`ArtDirection/2026-12-22/achievements-built/`). Bu satırlar ve sahnenin verebildiği 45 başarımın adı ile
açıklaması artık `Strings.txt`'de; dosya anahtarı açık değilken hiçbiri görünmez. Kalan 15 (Nix, Orr ve Tess'in) eksik.

| Anahtar | EN (hepsi P) | TR taslak | Nerede |
|---|---|---|---|
| `achievement.toast` | Achievement: {name} | Başarım: {name} | Oyun sırasında bildirim (saatin altı) |
| `achievement.toast_more` | Achievement: {name} +{n} | Başarım: {name} +{n} | Üç ve fazlası bekliyorsa tek bildirim |
| `achievements.title` | Achievements | Başarımlar | Sayfanın başlığı |
| `achievements.entry` | Achievements {0}/{1} | Başarımlar {0}/{1} | Relic Ocağı'ndaki plaka |
| `achievements.summary` | Earned {0} / {1} | Kazanılan {0} / {1} | Sayfa, sayım satırı |
| `achievements.summary_run` | Earned {0} / {1}  \|  This run +{2} | Kazanılan {0} / {1}  \|  Bu sefer +{2} | Aynı satır, bu sefer kazanılan varsa |
| `achievements.chip` | {0}  {1}/{2} | {0}  {1}/{2} | Süzgeç: kahraman, kazanılan/toplam |
| `achievements.general` | General | Genel | Her kahramanın kazanabildiklerinin süzgeci |
| `achievements.new` | NEW | YENİ | Henüz bakılmamış başarımın etiketi |
| `achievements.earned_this_run` | Earned this run | Bu sefer kazanıldı | Satırın durumu |
| `achievements.earned` | Earned | Kazanıldı | Satırın durumu, seferi bilinmiyorsa |
| `achievements.earned_run` | Earned · run {0} | Kazanıldı · {0}. sefer | Satırın durumu; başarımlar açıldığından beri kaçıncı sefer |
| `achievements.best_run` | Best run | En iyi sefer | İlerleme çubuğunun yanı |
| `achievements.progress` | {0} / {1} | {0} / {1} | Çubuğun sayıları |
| `achievements.hidden` | Secret achievement | Gizli başarım | Gizli başarımın satırı (bugün yok) |
| `achievements.tier_e` | EASY | KOLAY | Zorluk etiketi |
| `achievements.tier_m` | MEDIUM | ORTA | Zorluk etiketi |
| `achievements.tier_h` | HARD | ZOR | Zorluk etiketi |
| `achievements.tier_s` | SECRET | GİZLİ | Zorluk etiketi |
| `achievements.back` | ‹ Back | ‹ Geri | Sayfayı kapatır |
| `result.achievements_title` | This run's achievements | Bu seferin başarımları | Sonuç ekranının kartı |
| `result.achievements_new` | {0} new › | {0} yeni › | Kartın sağ üstü; dokununca sayfa açılır |
| `result.achievements_more` | more | daha | Üçüncü rozetten sonraki "+N"nin altı |
| `result.achievements` | Achievements: {names} | Başarımlar: {names} | Kısa ekranda kartın tek satırı, en çok üç ad |
| `result.achievements_line_more` | Achievements: {names} +{n} | Başarımlar: {names} +{n} | Aynısı, üçten fazlaysa |

**Soru:** "Başarım" ve "sefer" ("1. sefer", "En iyi sefer") doğru kelimeler mi?

### 4.1 Vanguard (9)

| Anahtar (`.name` / `.description`) | EN | TR taslak |
|---|---|---|
| `ach_vanguard_first_shift` | **First Shift** — Survive your first minute as Vanguard. (=) | **İlk Vardiya** — Vanguard olarak ilk dakikanda hayatta kal. |
| `ach_vanguard_proper_form` | **Proper Form** — Defeat 20 enemies with Sword without using a skill. (=) | **Usulüne Uygun** — Hiç yetenek kullanmadan Kılıçla 20 düşman yen. |
| `ach_vanguard_hammer_time` | **Hammer Time** — Hit five enemies with one Forge Burst. (=) | **Çekiç Vakti** — Tek bir Ocak Patlaması ile beş düşmana vur. |
| `ach_vanguard_hard_as_iron` | **Hard as Iron** — Take Iron Skin five times in one run. (C) | **Demir Gibi** — Bir seferde Demir Deri'yi beş kez al. |
| `ach_vanguard_hold_the_door` | **Hold the Door** — Survive 12 seconds within reach of eight foes. (=) | **Kapıyı Tut** — Sekiz düşmanın erişiminde 12 sn hayatta kal. |
| `ach_vanguard_no_easy_debt` | **No Easy Debt** — Clear The Foundry without stepping into an altar. (T) | **Kolay Borç Yok** — Hiçbir sunağa girmeden Dökümhane katını temizle. |
| `ach_vanguard_iron_resolve` | **Iron Resolve** — Prevent 40 damage during a single Iron Resolve. (C) | **Demir İrade** — Tek bir Demir İrade içinde 40 hasar savuştur. |
| `ach_vanguard_a_second_door` | **A Second Door** — Trigger Second Wind, then defeat an elite in the same run. (=) | **İkinci Kapı** — İkinci Nefes'i tetikle, sonra aynı seferde bir elit yen. |
| `ach_vanguard_the_unbroken_watch` | **The Unbroken Watch** — Defeat Forge Warden without taking damage from the boss. (=) | **Bozulmayan Nöbet** — Bosstan hiç hasar almadan Ocak Bekçisi'ni yen. |

### 4.2 Ilya, Cinder Arcanist (9)

| Anahtar | EN | TR taslak |
|---|---|---|
| `ach_ilya_a_spark_of_trouble` | **A Spark of Trouble** — Apply Burn to 10 different enemies in one run. (=) | **Bela Kıvılcımı** — Bir seferde 10 farklı düşmanı tutuştur. |
| `ach_ilya_ash_to_ash` | **Ash to Ash** — Defeat three enemies with Burn damage within four seconds. (=) | **Külden Küle** — Dört saniye içinde yanık hasarıyla üç düşman yen. |
| `ach_ilya_a_little_venting` | **A Little Venting** — Hit five burning foes with one Crucible Vent. (=) | **Biraz Deşarj** — Tek bir Pota Ağzı ile yanan beş düşmana vur. |
| `ach_ilya_hot_footwork` | **Hot Footwork** — Step out of the pit's ring before it erupts, then defeat three enemies with Burn within two seconds. (C) | **Sıcak Adımlar** — Çukur püskürmeden halkasından çık, sonra iki saniye içinde yanıkla üç düşman yen. |
| `ach_ilya_kindling_chain` | **Kindling Chain** — Spread Burn through four enemies from one falling foe. (=) | **Çıra Zinciri** — Düşen tek bir düşmandan yanığı dört düşmana yay. |
| `ach_ilya_too_hot_to_hold` | **Too Hot to Hold** — Defeat an elite while Flame Sigil is active. (=) | **Avuç Yakan** — Alev Mührü etkinken bir elit yen. |
| `ach_ilya_against_the_flame` | **Against the Flame** — Defeat Forge Warden with Burn delivering the final blow. (=) | **Aleve Karşı** — Ocak Bekçisi'ni son darbeyi yanıkla vurarak yen. |
| `ach_ilya_controlled_combustion` | **Controlled Combustion** — Defeat ten foes with one Crucible Vent. (C) | **Kontrollü Yanma** — Tek bir Pota Ağzı ile on düşman yen. |
| `ach_ilya_no_fuel_wasted` | **No Fuel Wasted** — Fell five enemies with the pit's eruptions and clear the floor without being burnt by the pit. (T) | **Boşa Yakıt Yok** — Çukurun püskürmesiyle beş düşman devir, kendin hiç yanmadan katı temizle. |

### 4.3 Nix Vane, Riftblade (8, geliştirme kahramanı)

| Anahtar | EN | TR taslak |
|---|---|---|
| `ach_nix_keep_moving` | **Keep Moving** — Travel 150 units without taking damage. (T) | **Durma** — Hasar almadan 150 birim yol al. |
| `ach_nix_first_cut` | **First Cut** — Open a bleed with the crit your walking primes. (C) | **İlk Kesik** — Yürüyerek hazırladığın kritikle bir düşmanı kanat. |
| `ach_nix_mind_the_gap` | **Mind the Gap** — Avoid a marked Warden slam with Phase Dash. (=) | **Boşluğa Dikkat** — İşaretli bir Ocak Bekçisi darbesinden Faz Atılımı ile kaç. |
| `ach_nix_quick_delivery` | **Quick Delivery** — Defeat a Runner within three seconds of its arrival. (C) | **Hızlı Teslimat** — Bir Koşucuyu ortaya çıktıktan sonra üç saniye içinde yen. |
| `ach_nix_bleeding_edge` | **Bleeding Edge** — Defeat five bleeding enemies within six seconds. (=) | **Kanlı Ağız** — Altı saniye içinde kanayan beş düşman yen. |
| `ach_nix_pinpoint` | **Pinpoint** — Land ten critical hits on one elite. (=) | **Tam İsabet** — Tek bir elite on kritik vuruş indir. |
| `ach_nix_the_clean_escape` | **The Clean Escape** — Extract with less than 25% health after a floor boss. (=) | **Temiz Kaçış** — Bir kat bossundan sonra canın %25'in altındayken çık. |
| `ach_nix_never_there` | **Never There** — Defeat Forge Warden without being hit by any marked slam. (=) | **Hiç Orada Değil** — İşaretli hiçbir darbesi sana inmeden Ocak Bekçisi'ni yen. |

### 4.4 Orr Bramm, Bastion (9, geliştirme kahramanı)

| Anahtar | EN | TR taslak |
|---|---|---|
| `ach_orr_built_to_stay` | **Built to Stay** — Survive 90 seconds as Bastion. (=) | **Yerinden Oynamaz** — Bastion olarak 90 sn hayatta kal. |
| `ach_orr_a_proper_shield` | **A Proper Shield** — Prevent 100 damage with your defenses in one run. (=) | **Gerçek Bir Kalkan** — Bir seferde zırhınla 100 hasar savuştur. |
| `ach_orr_not_a_doorstop` | **Not a Doorstop** — Defeat five enemies with retaliation in one run. (=) | **Kapı Takozu Değil** — Bir seferde halenin geri patlamasıyla beş düşman yen. |
| `ach_orr_ground_rules` | **Ground Rules** — Daze a Grunt Captain with Groundbreak. (C) | **Yerin Kuralı** — Yer Kıran ile bir Piyade Kaptanını sersemlet. |
| `ach_orr_a_wall_with_feelings` | **A Wall with Feelings** — Stand among ten foes for eight seconds, losing less than a tenth of your health. (C) | **Duygulu Bir Duvar** — On düşmanın arasında sekiz saniye dur, canının onda birinden azını kaybet. |
| `ach_orr_reflected_heat` | **Reflected Heat** — Defeat an elite with retaliation damage. (=) | **Yansıyan Isı** — Halenin geri patlamasıyla bir elit yen. |
| `ach_orr_someone_to_protect` | **Someone to Protect** — Prevent 150 damage within one Molten Guard. (C) | **Korunacak Biri** — Tek bir Erimiş Kalkan içinde 150 hasar savuştur. |
| `ach_orr_patient_stone` | **Patient Stone** — Clear The Foundry without using Molten Guard. (C) | **Sabırlı Taş** — Erimiş Kalkan kullanmadan Dökümhane katını temizle. |
| `ach_orr_the_whole_weight` | **The Whole Weight** — Take three Warden slams under Molten Guard, then defeat the Warden. (C) | **Bütün Ağırlık** — Erimiş Kalkan altında üç Ocak Bekçisi darbesi al, sonra onu yen. |

### 4.5 Tess Coil, Voltwright (9, geliştirme kahramanı)

| Anahtar | EN | TR taslak |
|---|---|---|
| `ach_tess_jump_start` | **Jump Start** — Strike five different foes with arcs in one run. (C) | **İlk Kıvılcım** — Bir seferde arklarla beş farklı düşmana vur. |
| `ach_tess_a_closed_circuit` | **A Closed Circuit** — Reach four different enemies with one shell's arcs. (C) | **Kapalı Devre** — Tek bir merminin arklarını dört farklı düşmana ulaştır. |
| `ach_tess_over_my_head` | **Over My Head** — Get 20 successful hits during one Overclock. (=) | **Başımdan Aşkın** — Tek bir Hız Aşımı sırasında 20 kez isabet ettir. |
| `ach_tess_anchor_point` | **Anchor Point** — Strike three foes with one Coil Anchor. (C) | **Çapa Noktası** — Tek bir Bobin Çapası ile üç düşmana vur. |
| `ach_tess_no_loose_ends` | **No Loose Ends** — Defeat six enemies with arcs in one run. (C) | **Yarım İş Yok** — Bir seferde arklarla altı düşman yen. |
| `ach_tess_lightning_rod` | **Lightning Rod** — Defeat an elite within five seconds of deploying Coil Anchor. (=) | **Paratoner** — Bobin Çapası kurduktan sonra beş saniye içinde bir elit yen. |
| `ach_tess_not_in_the_manual` | **Not in the Manual** — Strike eight enemies with one shell's blast and arcs. (C) | **Kılavuzda Yok** — Tek bir merminin patlaması ve arklarıyla sekiz düşmana vur. |
| `ach_tess_all_circuits_live` | **All Circuits Live** — Defeat Forge Warden during Overclock. (=) | **Bütün Devreler Canlı** — Hız Aşımı sırasında Ocak Bekçisi'ni yen. |
| `ach_tess_grounded` | **Grounded** — Clear a floor after escaping one of its hazards without taking its damage. (C) | **Topraklanmış** — Bir katın tehlikesinden hasar almadan kaç ve katı temizle. |

### 4.6 Her kahraman (16)

| Anahtar | EN | TR taslak |
|---|---|---|
| `ach_first_footstep` | **First Footstep** — Enter The Foundry. (=) | **İlk Adım** — Dökümhane katına gir. |
| `ach_the_furnace_remembers` | **The Furnace Remembers** — Open the Anvil after your first defeat. (C) | **Ocak Hatırlar** — İlk yenilginden sonra Örs'ü aç. |
| `ach_a_better_bargain` | **A Better Bargain** — Step into an altar. (T) | **Daha İyi Bir Pazarlık** — Bir sunağa gir. |
| `ach_hot_potato` | **Hot Potato** — Defeat five enemies with one eruption of the pit. (T) | **Sıcak Patates** — Çukurun tek bir püskürmesiyle beş düşman yen. |
| `ach_open_for_business` | **Open for Business** — Use The Forge during a run. (=) | **Dükkân Açık** — Bir sefer sırasında bir Ocak odasını kullan. |
| `ach_what_could_go_wrong` | **What Could Go Wrong?** — Step into two altars on one floor. (T) | **Ne Ters Gidebilir ki?** — Tek bir katta iki sunağa gir. |
| `ach_no_more_waiting` | **No More Waiting** — Defeat Forge Warden for the first time. (=) | **Bekleme Bitti** — Ocak Bekçisi'ni ilk kez yen. |
| `ach_upward_bound` | **Upward Bound** — Reach Quicksilver Vaults. (=) | **Yukarı Yolda** — Cıva Mahzenleri katına ulaş. |
| `ach_one_more_page` | **One More Page** — Evolve a weapon with a matching tome. (=) | **Bir Sayfa Daha** — Bir silahı ona uyan kitapla evrimleştir. |
| `ach_keep_your_receipt` | **Keep Your Receipt** — Extract safely with at least one relic. (=) | **Fişini Sakla** — En az bir kalıntıyla sağ salim çık. |
| `ach_dont_blink` | **Don't Blink** — Escape a Warden slam marker at the last moment. (=) | **Gözünü Kırpma** — Bir Ocak Bekçisi darbe işaretinden son anda çık. |
| `ach_a_quiet_bell` | **A Quiet Bell** — Clear a floor without stepping into an altar. (T) | **Sessiz Çan** — Hiçbir sunağa girmeden bir katı temizle. |
| `ach_another_tomorrow` | **Another Tomorrow** — Survive 45 seconds of the Final Swarm, then walk out. (C) | **Bir Yarın Daha** — Son Sürü'de 45 sn dayan, sonra sağ çık. |
| `ach_double_or_nothing` | **Double or Nothing** — Extract after stepping into three altars in one run. (T) | **Ya Hep Ya Hiç** — Bir seferde üç sunağa girip çık. |
| `ach_found_not_bought` | **Found, Not Bought** — Defeat a floor boss without opening a chest in that run. (=) | **Bulundu, Alınmadı** — O seferde hiç sandık açmadan bir kat bossunu yen. |
| `ach_the_unpaid_debt` | **The Unpaid Debt** — Extract after clearing the first two floors without stepping into an altar. (T) | **Ödenmemiş Borç** — İlk iki katı hiçbir sunağa girmeden temizleyip çık. |

Sorular:
1. "Başarım" mı, "Görev" mi? (docs/44 "başarım" diyor.)
2. Patronun adı özel ad gibi kesmeyle mi yazılsın ("Ocak Bekçisi'ni"), yoksa Muhafız gibi kesmesiz mi ("Ocak Bekçisini")? Bugünkü
   tablo bu eki hep atlatıyor ("Bir Ocak Bekçisi darbesi").

## 5. Paylaşılan silahların evrimleri (docs/63 16, docs/60 14, docs/70)

Yalnız simülasyonda, bir araştırma anahtarının arkasında kurulu; sahnede yok. İlk altısının İngilizcesi ve Türkçesi docs/60
14'ten aynen. Son altısının yalnız adları docs/70'te var; açıklamalar, oyunun var olan evrim satırlarının kalıbıyla yazıldı.

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `evolution_magma_mortar.name` | Magma Eruption (=) | Magma Püskürmesi | Seviye kartı, evrim | ~ `evolution_staff` kadar |
| `evolution_magma_mortar.description` | Kills erupt for {0:0%} damage nearby, and a harder world (=) | Öldürmeler yakına {0:%0} hasarla püskürür ve daha zorlu bir dünya | Aynı | ~ aynı |
| `evolution_forge_bow.name` | Shatter Arrow (=) | Kıymık Oku | Aynı | |
| `evolution_forge_bow.description` | Crits shatter for {0:0%} nearby, and a harder world (=) | Kritikler yakına {0:%0} hasarla parçalanır ve daha zorlu bir dünya | Aynı | |
| `evolution_cinder_saw.name` | Spark Shower (=) | Kıvılcım Yağmuru | Aynı | |
| `evolution_cinder_saw.description` | Kills burst into sparks for {0:0%} damage nearby, and a harder world (=) | Öldürmeler yakına {0:%0} hasarla kıvılcım saçar ve daha zorlu bir dünya | Aynı | |
| `evolution_gravity_anvil.name` | Collapse (=) | Çöküş | Aynı. Tempo ile | |
| `evolution_gravity_anvil.description` | Kills burst for {0:0%} damage nearby, and a harder world (P) | Öldürmeler yakına {0:%0} hasarla patlar ve daha zorlu bir dünya | Aynı | |
| `evolution_ember_mines.name` | Chain Mines (=) | Zincirleme Mayınlar | Aynı. Erim ile | |
| `evolution_ember_mines.description` | A burst's kills burst in turn for {0:0%} damage nearby, and a harder world (P) | Patlamanın öldürdükleri de yakına {0:%0} hasarla patlar ve daha zorlu bir dünya | Aynı | |
| `evolution_searing_lance.name` | Brand (=) | Dağlama | Aynı. İsabet ile | |
| `evolution_searing_lance.description` | Crits splinter for {0:0%} nearby, and a harder world (P) | Kritikler yakına {0:%0} hasarla sıçrar ve daha zorlu bir dünya | Aynı | |

## 6. Bakıldı, anahtarı zaten var

Görevin saydığı gruplardan şunların satırları `Strings.txt`'de zaten var; bu sayfaya alınmadı:
- dört yeni kahramanın yetenekleri (adlar, açıklamalar, dokunma ipuçları; docs/46, docs/69);
- iki yeni patronun sözleri (`bark.choirmaster_nine.*`, `bark.starved_astronomer.*`, docs/71);
- yeni kalabalıklar: 11 düşman adı (docs/72);
- kat 4-5'in ve odalarının adları;
- docs/70'in üç silahı (adlar, açıklamalar, efsun satırları).

## 7. Arena kartlarındaki rol etiketleri (2026-12-22, taslak)

Altı kahramanlı dizilim sayfasının kartlarında (docs/74 bölüm 12, "Layout B") iki kısa etiket var: kahramanın ne yaptığı ve
yakından mı uzaktan mı dövüştüğü. Sekiz satır da `Strings.txt`'de, ama **taslak**: 2026-12-23'ten beri her oyuncu görür (docs/74 bölüm 15),
onayını bekliyor. Son satır, elinde Kor Mayınları olan oyuncuya neden arenada olmadıklarını söyler (docs/95 karar 21). Yukarıdaki 176 satırlık sayıma dahil değil.

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `arena.role.vanguard` | Front line (P) | Ön saf | Vanguard'ın kartı, renkli etiket (125 geniş, 21 kalın → 10) | ~11 |
| `arena.role.cinder_arcanist` | Burner (P) | Yakıcı | Ilya'nın kartı | ~11 |
| `arena.role.riftblade` | Bloodletter (P) | Kanatıcı | Nix'in kartı | ~11 |
| `arena.role.bastion` | Bulwark (P) | Kale | Orr'un kartı | ~11 |
| `arena.role.voltwright` | Artillery (P) | Topçu | Tess'in kartı | ~11 |
| `arena.role.beaconkeeper` | Hunter (P) | Avcı | Sable'ın kartı | ~11 |
| `arena.reach.melee` | Melee (P) | Yakın | Rolün yanındaki gri etiket | ~11 |
| `arena.reach.ranged` | Ranged (P) | Menzilli | Aynı | ~11 |
| `arena.build.no_mines` | Ember Mines have no rule in the arena yet. Your weapon: {weapon} (P) | Kor Mayınları'nın arenada henüz bir kuralı yok. Silahın: {weapon} | "Silah" başlığının yanı, tek satır (776, 26 → 18) | ~75 |

## 8. Yeni oyuncunun ilk seferi (`development/first-run.txt`)

Bu 15 satır `Strings.txt`'de, hepsi **taslak**: anahtar kapalıyken hiçbiri görünmez. Yetenek ipuçları, yeteneğin adından sonra
gelir ("Ocak Patlaması: düşmanlar etrafını sarınca dokun"), bu yüzden küçük harfle başlar. Öteki yeteneklerin docs/57 5.2'deki
satırlarıyla aynı dil. İlk ve üçüncü satırda {0} altın renkle yazılır.

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `first_run.move` | {0} to walk: attacks are automatic (P) | Yürümek için {0}: saldırı otomatik | İlk sefer, ilk saniyeler; ekranın altındaki ipucu bandı (960, 36 → 24) | ~50 |
| `first_run.move_verb` | Drag (P) | sürükle | Üsttekinin {0}'ı | ~10 |
| `first_run.stamina` | {0} is running out: stand still to refill it (P) | {0} bitiyor: dolması için dur | Aynı bant, hareket çubuğu ilk azaldığında. {0} `hud.stamina_label` (HAREKET). Çubuk bugün kapalı, yani satır bugün çıkmaz | ~50 |
| `ability_forge_burst.tap_hint` | tap when enemies surround you (P) | düşmanlar etrafını sarınca dokun | Aynı bant, 1. yetenek ilk işe yarayacağı anda | ~50, adla birlikte |
| `ability_crucible_vent.tap_hint` | tap while enemies near you burn (P) | yakınındaki düşmanlar yanarken dokun | Aynı | ~50 |
| `ability_phase_dash.tap_hint` | tap as a blow comes: dash along the stick (P) | darbe gelirken dokun: kolun yönüne atıl | Aynı | ~50 |
| `ability_molten_guard.tap_hint` | tap when the blows come (P) | darbeler gelince dokun | Aynı | ~50 |
| `ability_overclock.tap_hint` | tap when the crowd closes in (P) | kalabalık yaklaşınca dokun | Aynı | ~50 |
| `ability_signal_flare.tap_hint` | tap with an elite or the boss in reach (P) | bir elit ya da boss menzildeyken dokun | Aynı | ~50 |
| `first_run.risk_extract` | At risk: nothing (P) | Riskte: hiçbir şey | Durak paneli, Çık kartının altı (624, 26) | ~50 |
| `first_run.risk_climb` | At risk: what you earn from here (half if you fall) (P) | Riskte: bundan sonraki kazancın (düşersen yarısı) | Tırman kartının altı, tek satır | ~50 |
| `first_run.next_retry` | Best next step: another run (P) | Şimdi en iyisi: bir sefer daha | İlk sonuç ekranı, "Tekrar dene" düğmesinin içinde (765, 28 → 22) | ~55 |
| `first_run.next_equip` | {0}: ready to equip (P) | {0}: kuşanılmaya hazır | Aynı, "Kalıntı Ocağı" düğmesinin içinde. {0} eşya | ~55 |
| `first_run.next_forge` | Your gold can forge this now: {0} (P) | Altının buna yetiyor: {0} | Aynı. {0} kalıntı ya da yetenek | ~55 |
| `first_run.next_strike` | Your gold can upgrade this now: {0} (P) | Altının güçlendirmeye yetiyor: {0} | Aynı. {0} silah | ~55 |

Soru: "Riskte" kelimesi duraklatma ekranındaki altın satırından geliyor. Durakta da aynı kelime kalsın mı? (Önerim: evet, oyuncu
iki yerde aynı şeyi okusun.)

## 9. Ses satırı (`development/sound.txt`, docs/85)

Bu 3 satır `Strings.txt`'de, hepsi **taslak**: anahtar kapalıyken ya da projede ses modülü yokken görünmez.

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `settings.sound_on` | Sound: on (P) | Ses: açık | Duraklatma ekranı, Devam düğmesinin altında sol düğme (464, 44 → 22) | ~18 |
| `settings.sound_off` | Sound: off (P) | Ses: kapalı | Aynı düğme, kapalıyken | ~18 |
| `settings.volume` | Volume: {percent}% (P) | Ses düzeyi: %{percent} | Sağ düğme; dokundukça 100, 75, 50, 25 | ~18 |

---

## 10. Ayarlar sayfası (`development/settings.txt`, docs/59 bölüm 9)

Bu 15 satır `Strings.txt`'de, hepsi **taslak**: anahtar kapalıyken görünmez. Resimleri: `ArtDirection/2026-12-22/settings-built/`.

| Anahtar | EN | TR taslak | Nerede | Uzunluk |
|---|---|---|---|---|
| `settings.title` | Settings (P) | Ayarlar | Duraklatma ekranındaki ve harita ekranındaki düğme (dar olanı 260, 30 → 15); sayfanın başlığı | ~12 |
| `settings.credits` | Credits and licences (P) | Emeği geçenler ve lisanslar | Sayfada sağ alt düğme, iki satır olabilir (462, 34 → 17); açtığı sayfanın başlığı (430, 50 → 30) | ~28 |
| `settings.credits_intro` | Made with Unity. The game carries the parts below; each one's notice and licence is as its owner wrote it. (P) | Unity ile yapıldı. Oyun aşağıdaki parçaları taşır; her birinin bildirimi ve lisansı sahibinin yazdığı gibidir. | Lisans listesinin ilk satırı; altındaki metinler İngilizce kalır | serbest |
| `settings.version` | Version {version} (P) | Sürüm {version} | Sayfanın en altında küçük satır | ~40 |
| `settings.delete` | Delete my data (P) | Verilerimi sil | Sayfanın altında, uyarı renginde (620, 40 → 20) | ~28 |
| `settings.delete_closed` | Closed during a run. Open Settings on the map screen. (P) | Sefer sırasında kapalı. Ayarlar'ı harita ekranında aç. | Sefer sırasında o düğmenin üstünde (952, 30 → 24), iki satır olabilir | ~120 |
| `settings.delete_title` | Delete all your data? (P) | Bütün verilerin silinsin mi? | Sorunun başlığı (800, 46 → 32) | ~34 |
| `settings.delete_detail` | All your progress and your settings go from this phone, and the game starts as on its first day. This cannot be undone. (P) | Bütün ilerlemen ve ayarların bu telefondan silinir, oyun ilk günkü gibi başlar. Bu geri alınamaz. | Sorunun metni (800×210, 36 → 28) | ~230 |
| `settings.delete_bought` | What you bought comes back from the store. (P) | Satın aldıkların mağazadan geri gelir. | Sorunun altında, yalnız mağaza bir şey satıyorsa (800, 30 → 24) | ~55 |
| `settings.delete_confirm` | Delete everything (P) | Her şeyi sil | Sorunun evet düğmesi, ekranın ortasında (620, 40 → 20) | ~28 |
| `settings.delete_keep` | Keep my data (P) | Verilerim kalsın | Sorunun hayır düğmesi, "Verilerimi sil"in durduğu yerde (620, 42 → 20) | ~28 |
| `settings.failed_title` | Not everything was deleted (P) | Her şey silinemedi | Bir dosya silinemezse sorunun yerine | ~34 |
| `settings.failed_detail` | The phone kept a file. Try again, or close the game, open it and try once more. (P) | Telefon bir dosyayı bırakmadı. Tekrar dene ya da oyunu kapatıp aç ve bir kez daha dene. | Onun metni | ~230 |
| `settings.failed_again` | Try again (P) | Tekrar dene | Onun düğmesi | ~28 |
| `settings.failed_back` | Go back (P) | Geri dön | Oradan çıkış: oyun yeniden yüklenir | ~28 |

Sorular:

1. "Verilerimi sil" mi, "Her şeyi sıfırla" mı? Önerim: "Verilerimi sil"; Google Play'in kullandığı söz bu.
2. "Emeği geçenler ve lisanslar" iki satıra iniyor. "Lisanslar" yeter mi? Önerim: kalsın; adını yazmak istersen yeri hazır.

---

## Note (English): method, what was searched, what was left out

**Method.**
- **The string table.** `Strings.txt`'s 637 keys and their `en` cells were loaded.
- **Literals in code.** Every string literal under `Assets/_Project/Scripts/` (outside `Editor/`) was extracted with a script.
  It dropped literals that equal a table `en` (with `\n` unescaped) and literals on a line, or within three lines after, a `Loc.`
  or `LocText` call. It also dropped the lines of `Debug.Log*`, exceptions, `new GameObject(...)`, `.name =`, `Find`, shader,
  telemetry and PlayerPrefs. What was left (about 580 hits) was read by hand. A second pass listed Title Case literals off any
  `Loc` line. Nearly all hits were object names, log text, map layouts, art ids or rival names (proper names, by design).
- **Views.** The views that write a `Text` or `TextMesh` were read where their text is set: `.text =`, `string.Format`,
  `TextMesh`, IMGUI `GUI.Label`.
- **Scenes and prefabs.** Every `m_Text:` in `.unity`/`.prefab` files was read. Only `Gameplay.unity` has any: 47 empty and
  "MOVE" (`hud.stamina_label`).
- **The docs.**
  - docs/69, docs/71, docs/72 and docs/70: each named word checked against the table's keys.
  - docs/76 and `AchievementCatalogue.cs`: the 60 achievements.
  - docs/74 and `ArenaKinds.cs`, `ArenaText.cs`, `DuelCredits.cs`: the arena's 18 new `ArenaEffect`s.
  - docs/75 sections 7 and 11, plus section 12 on `lead-integrate-67`: the resume, read through section 12; 13-14 came
    later and were not read.
  - docs/44 sections 4, 5 and 7.4-7.5: the achievements' English.
  - docs/60: the style rules and the glossary.
  - docs/81: the pending review.
- **Turkish.** The drafts follow docs/60's rules (sen, imperative; no suffix on a placeholder; % before the number; no plural
  after a number; dotted capitals). They reuse the table's words for the same things: sefer, sunak, çukur/püskürme, kat, elit,
  boss, kritik, yanık, kanamak, savuşturmak, the skills' and enemies' Turkish names, and "{0} zorluğunda".
- **Lengths.** Lengths come from the element's size in code or the scene:
  - the result's cause label: `Gameplay.unity`, 844×128, 32 best-fit to 22;
  - the arena call-out: 340×56 at 40;
  - the arena's why lines: 840×100 at 40, best-fit to 20;
  - `SkillToastView`: 960×84, 36 to 24;
  - `ProfileNoticeView`: 960 wide, 34 to 24.

  Characters per line assume Arial's average glyph at half the font size. Every length is an estimate ("~"); none was measured
  in Unity.

**Release blockers: none found.** No player-visible text in the shipped build bypasses `Loc`. One visible text bypasses it in a
development build: the open map's greybox site letters (`OpenMapGreybox.LabelOf`, "D1", "F", "G", "A1"...). They are drawn only
on an unpainted map, which today means only behind `development/open-map.txt` on floors 1-3 (floors 4-5 have their
stone), and are English initials. They are left out as a
greybox aid, but they would need words or icons if an unpainted map ever ships.

**Found while searching (for the lead).**
- **The result screen blamed the wrong enemy. Done (1e0b4e26):** it now names the bell's toll, the ash and the beam,
  with group 1's three rows in `Strings.txt`. Before, a hero killed by the bell's toll, the ash or the Astronomer's beam gets
  "fell to a {last attacker}" (`RunResultView` reads only `LastHurtByPit`; `CombatSetup.LastHurtByHazard` is telemetry-only).
  Group 1's rows are the words; the view needed a branch.
- **The arena's six-hero view would throw (no longer).** `ArenaText.Why` threw `ArgumentOutOfRangeException` for every `ArenaEffect` from
  `Bleed` (18) on. `SkillName` returns empty for them. Wiring tables v3/v4 to the arena screen needs group 3's rows and cases
  first. `DuelSummary.Line`'s own English also fell back to the enum name for them. **Done in docs/73 task 51:** group 3's 30
  rows are in `Strings.txt` with the drafts above, `ArenaText` and `DuelSummary.Line` have their cases, and nothing throws
  (docs/74 section 12).
- **The Vanguard has no subtitle.** `Hero_Vanguard.asset`'s `_subtitle` is empty, while the other five heroes show their
  person's name; docs/44 names her Edda Vale. That is a content choice, not a missing key, so it has no row.
- **The Beaconkeeper has no achievements.** docs/44 wrote Serel's ten (docs/76 section 6).

**Left out.**
- The 18 achievements docs/76 marks X.
- docs/44's rewards (none exists in the game).
- Codex texts and loading tips (docs/44 3.2-3.5; no feature in code).
- docs/69's dropped "Ground Out" proposal.
- docs/46's Sever (never built).
- Developer-only log lines (`[Climb] ...`, `ResumeProblem`'s reasons).
- The arena's six-hero log events that draw shapes, not words (`Primed`, `Wound`, `Zone`, `Mark`, `Kindle`).
- The `Turned` event's call-out: no doc names a word for it. If the view adds one, it needs a row.
- The resume panel's layout and whether it exists: docs/75 leaves both to the owner. Group 2 is the words it would need.

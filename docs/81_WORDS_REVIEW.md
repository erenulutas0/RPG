# 81 - Kelimelerin gözden geçirilmesi (2026-12-15)

docs/73 görev 36. `Strings.txt`'deki 637 anahtarın hepsi, iki dilde, docs/60'ın sözlüğüne ve üslubuna göre okundu. **Tabloya
dokunulmadı.** Aşağıdakiler öneri; her satırı sahibi seçer. Bir satırı kabul etmek için `Strings.txt`'de o anahtarın Türkçe
sütununu "Önerilen" ile değiştirmek yeter.

## Mekanik kontroller (testler)
`LocalisationChecks` şunları zaten denetliyordu:
- eksik dil;
- yer tutucu adlarının iki sütunda aynı olması;
- zengin metin etiketleri;
- baştaki ve sondaki boşluklar;
- kodun istediği ama tabloda olmayan anahtar;
- hiçbir yerden çağrılmayan anahtar.

Bu görev `Tools/CombatChecks/WordsReviewTests.cs`'e dört test ekledi. Dördü de bugün geçiyor ve bundan sonrasını koruyor:
- **Yer tutucuya ek yapışmaz.** `{0}'da` gibi bir ek her sayıda doğru okunmaz (3'te, 6'da). Bugün hiçbir satırda yok.
- **Sayıdan sonra çoğul gelmez.** "3 düşman" denir, "3 düşmanlar" denmez. Bugün temiz.
- **Metindeki sayı kuralın sabitiyle aynıdır.** Kuralı değişip satırı unutulan metin bu testte düşer:
  - sunağın "+%10"u: `AltarRule.DifficultyCost`;
  - örsün "+9"u: `AnvilTable.MaxLevel`;
  - Kızgın Mızrak'ın "Elitlere +%50"si: `SearingLanceRule.EliteShare`;
  - Nabız'ın "Her 4. vuruş"u: `PulseRule.Every`;
  - Fener Bekçisi'nin "10 sn"si: `HeroUnlock.SwiftEliteSeconds`.

Bunların dışında da okunup kurala uyduğu görülen sayılar şunlar: "+3'e kadar", "Beş satır", "+%20 / +%50", "iki kez", "yarım saniye",
"üç elit", "beş kez", "+10". Kademe setlerinin "+5 / +9"u ise bir yorumdan başka yerde yazmıyor; denetlenemedi.

## Öneriler (bir Türk oyuncunun en çok fark edeceği önce)

| Anahtar | Şimdi | Önerilen | Neden |
|---|---|---|---|
| map.start_catch_up | Kat {0}. {1}. seviyeden başla: önce {1} seviye seç. | Kat {0}: {1}. seviyeden başla; önce {1} seviye seç. | "Kat 3. 31. seviyeden": iki sayı noktası yan yana, "Kat 3." sıra sayısı gibi okunuyor |
| map.start_fresh | Kat {0}. Taze bir kahraman, … | Kat {0}: taze bir kahraman, … | Aynı sorun; üstteki satırla aynı biçim |
| arena.why.health_gear, arena.why.health_lines | … can {amount} fazla dayandı | … can fazladan {amount} hasara dayandı | "can 120 fazla dayandı" cümle olmuyor |
| upgrade_damage.name | Tavlı Ağız | Su Verilmiş Ağız (ya da Çelik Ağız) | Sözlük: Tempered = Su Verilmiş. docs/60 "tavla-"yı reddediyor (tavlamak metali yumuşatır, argoda "kandırmak") |
| arena.boon.force | Güç: +%{value} hasar | Kuvvet: +%{value} hasar | Lütuflar ciltlerin aynası; Kuvvet cildi "Kuvvet" |
| anvil.bag.equipped_mark | (kuşanılı) | (kuşanıldı) | "Kuşanılı" kullanılmıyor; sözlük ve yanındaki düğme "Kuşanıldı" |
| enemy_arc_hound.name | Yay Tazısı | Kavis Tazısı (ya da Hilal Tazısı, Yörünge Tazısı) | "Yay" her yerde silah (Ocak Yayı). İlk öneri "Ark Tazısı" geri çekildi (görev 46): tazı elektrik değil, avlanan pirinç bir kavis (docs/72 11). "Kavis" biçimi söylüyor; "Hilal" ve "Yörünge" Kül Gözlemevi'nin gök diline yaslanıyor |
| weapon_cinder_saw.name (ve üç line_cinder_saw_*) | Kor Testeresi | Kül Testeresi | Sözlük: Cinder = Kül, Ember = Kor (Kor Mayınları). docs/60 13 bunu çalışma adı sayıyor: sözlüğü değiştirmek de olur |
| prototype.result_build_format | Yapı: {0} \| {1} | Dizilim: {0} \| {1} | Arena bir yapıya "dizilim" diyor |
| weapon_staff.description | … Hedefin yakınındaki her düşmana %{2:0} patlama | … Patlaması hedefin yakınındaki her düşmana %{2:0} vurur | Fiil yok; öteki kartlar fiille bitiyor. Özne "patlaması": Magma Havanı'nın satırıyla aynı kalıp |
| anvil.bag.inherit_confirm | … aktar düğmesine dokun. | **Şimdiki kalsın** ("Aktar'a dokun" önerisi geri çekildi, görev 46) | O anda düğmede "Aktar" yazmıyor: `anvil.bag.inherit_move` "{level} aktar\n{gold} altın" gösteriyor. "Efsun'a dokun" adı sabit bir sekmeyi gösteriyor; burada sabit ad yok, "aktar düğmesi" doğru |
| skills.own | İlk seferden beri hazır | İlk seferden itibaren hazır | "Beri" geçmişe bakar; ileriye "itibaren" |
| gear.stat.ability_cooldown, arena.why.ability_cooldown | Yetenek beklemesi / Kısa bekleme süreleri | Yetenek bekleme süresi / Kısalan bekleme süreleri | Tek söz; "beklemesi" tek başına tuhaf. **Sığması telefonda bakılmalı:** önerilen etiket İngilizcenin 1,4 katı (aşağıdaki tablonun altı) |
| gear.stat.pickup_radius | Toplama alanı | Toplama menzili | Aynı listede "Alan" (Area) var; erişim oyunda "menzil" |
| ability_flame_sigil.name, item_gloam_signet.name | Alev Mührü / Loş Mühür | Alev Damgası / Loş Yüzük | Forge Seal'in kısa adı zaten "Mühür"; üç şey aynı adı taşırdı (arena.skill.flame_sigil, arena.why.flame_sigil de değişir) |
| store.purchase_pending | Satın alma bekliyor | Satın alma beklemede | Mağaza dili "beklemede" |
| hero_beaconkeeper.name | Fener Bekçisi | sahibin seçimi (ör. Fenerci) | Sözlük "Bekçi"yi Gardiyan'a (Warden) ayırıyor; ad lead'in kararıydı |

**Yalnız İngilizce (Türkçesi doğru):**
- upgrade_armor.description "armor" diyor, öteki her satır "Armour". Metin Upgrade_Armor varlığından geliyor; düzeltme orada.
- catchup.auto_pick, catchup.summary, catchup.summary_of, prototype.victory_format ve prototype.result_progress_format, sayı 1 olunca "1
  level-ups", "in 1 hits", "1 rooms" diye okunabiliyor.

## Kısa etiketlerde Türkçe İngilizcenin 1,4 katından uzun (sığıyor mu, telefonda bakılmalı)
| Anahtar | Türkçe | Kat |
|---|---|---|
| prototype.pause_title | Duraklatıldı | 2,0 |
| gear.rarity.epic | Destansı | 2,0 |
| arena.result.draw | Berabere | 2,0 |
| skills.title | Kahraman Yetenekleri | 1,8 |
| hud.stamina_label | HAREKET | 1,75 (docs/60 7 zaten "ADIM" öneriyor) |
| ability_barrage.name | Yaylım Ateşi | 1,7 |
| anvil.tab.skills | Yetenekler | 1,7 (186 px'lik sekme, Örs ve Çanta'nın yanında) |
| anvil.efsun.lines | Efsunlar | 1,6 |
| room.star_stair.name | Yıldız Merdiveni | 1,6 |
| prototype.hall_direction | SONRAKİ SALON | 1,4 |

Önerilenlerden biri de bakılacaklara girer: gear.stat.ability_cooldown'ın "Yetenek bekleme süresi"si (22 harf, "Ability cooldown" 16), bugünkü
"Yetenek beklemesi"nden (17) beş harf uzun ve 1,4'e dayanıyor. Eşyanın değer listesinde sığdığı görülmeden satır değişmesin.

`TurkishScreensTests` kendi çizdiği ekranlarda sığmayı ölçüyor; burada Unity yok, çalıştırılamadı.

## Kullanılmayan ve eksik anahtarlar
`LocalisationChecks`'in bulduklarından fazlası yok. Yirmi varlık metninin satırı yok: altı `Development/*Fast` düşman kopyası ve on dört
düşman silahı. docs/60 2 bunların hiçbir ekranda görünmediği için bilerek böyle olduğunu söylüyor.

## Denetlenemeyenler
- Etiketlerin telefonda, Roboto ile sığması.
- Yer tutucu değerlerinin gerçek aralıkları (okunan kodun ötesinde).
- "Her darbenin yarısı" (Iron Resolve) ve "yanık iki kat" (Flame Sigil) sözlerinin zırh ve yanık formülleriyle tuttuğu.

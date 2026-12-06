# Yeni haritalar: gerçekten farklı iki kat (araştırma, 2026-12-06)

Sahibin isteği (2026-12-06): "Haritaları biraz çeşitlendirelim. 3 harita aynı haritanın farklı sürümleri, bu güzel;
ama 2 tane daha, daha farklı harita eklemek istiyorum. Her şeyi toplayıp araştırma raporu yaptır; çizdirip sana
vereceğim."

**Durum:** öneri. Kod, varlık, sahne ve ayar değişmedi. "Ölçüldü" denmeyen her sayı simülasyonun ölçeceği bir
başlangıç değeridir.

**Sınır:** açık harita (docs/65) rafta. Oyun sabit, açılı, dikey (portrait) kamerasını koruyor. Yeni haritalar bu
kamerayla çalışmalı.

---

## 0. Kısa özet

- **Neden aynı hissettiriyor:** üç kat da tek bir haritada oynanıyor (`FoundryMap.Court`). Çukur, adalar, salon
  bölgeleri, kapı ve sunaklar aynı yerde. Farklı olan boya, oda adları, çarpanlar, elit ve boss.
- **Türden ders:** farkı **şekil + katta tek bir kural** yaratıyor (Vampire Survivors). Hades her biyoma kendi
  tasarım ilkelerini veriyor.
- **Bizim kamerada iyi olanlar:** dikey şerit, aşağıdan yükselen tehlike, saatli büyük tehlike, ekrana sığan boss
  odası. **Kötü olanlar:** yatay şerit, karanlık, labirent.
- **Dört aday:** Çarklar Korosu, Kül Gözlemevi, Haraç Adaları, Kazıcılar Yolu.
- **Önerim:** **Çarklar Korosu** (kat 4: "ritimde saklan") ve **Kül Gözlemevi** (kat 5: "yukarı it"). İkisi de
  docs/44'te zaten kat 4 ve kat 5. Rafa kalkan açık haritanın kodunu (OpenMap) kullanıyorlar.
- **İlk adım:** iki gri kutu, yani oynanır kaba harita. Toplam yaklaşık 25 ajan-gün. Sonra sen S23'te oynarsın, sonra
  sanat ve boss'lar gelir.
- Bölüm 5'te iki harita için ChatGPT istemleri var. Bölüm 6'da 5 soru var.

---

## 1. Üç harita neden aynı haritanın sürümleri gibi

Somut olarak ortak olanlar:

| Ortak (üç katta aynı) | Nerede |
|---|---|
| Tek harita sınıfı. Avlunun sınırları, köşe kesikleri, ortadaki çukur, giriş köprüsü ve kapı rampası aynı | `Scripts/Art/FoundryMap.cs` |
| Dört salon bölgesi aynı: atölye, çukur kenarı, doğu avlu, kuzey avlu. Katlar sadece sırayı kaydırıyor | `FoundryMap.RoomSites` |
| İki sunak, kapı sahanlığı ve boss'un çıktığı nokta aynı | `AltarSites`, `PlaceAtGate` |
| Çukur patlaması her katta aynı: 7 sn'de bir, 1,5 sn uyarı, 3 birim erişim | `PitEruptionRule` |
| Horde her katta aynı halkadan gelir (7-12 birim). Düşmanlar aynı 36 düğümlü ağla kovalar | `HordeSpot`, `FoundryPursuit` |
| Katın akışı aynı: 3 salon, Forge, elit, kapı boss'u. Kapı 3:30'da açılır (Bahçeler'de 3:00) | `Floor_*.asset` |
| Sanat bilerek aynı tutuldu: "aynı ustalar, aynı yerleşim". Lav, Kasalar'da cıva ışığına, Bahçeler'de özsuya döndü | docs/49, docs/51 |

Farklı olanlar:

- Renk, ışık ve doku (tema 0, 1, 2).
- Oda adları.
- Düşman gücü: `ClimbScaling` ile can x1, x1,4, x1,96.
- Bir horde rolü: Bahçeler'de Cinder Mite yerine Pollen Wraith geliyor.
- Elit: Grunt Captain, Mirror Sentry, Cinder Bloom.
- Boss: Forge Warden, Glass Regent, Rootmother Myrr.
- Kasalar'da Cursed Gold değiştiricisi var.

**Sonuç:** oyuncu her katta aynı yerde aynı kararı veriyor. Aynı çukurdan kaçıyor, aynı adaların çevresinde düşman
sürüklüyor. Oyunun fiilini gerçekten değiştiren tek şey boss. Boyanın altı aynı.

---

## 2. Bir haritayı farklı hissettiren ne?

### 2.1 Türün iki dersi

- **Vampire Survivors:** çeşitliliğin çoğu **şekilden** gelir: açık alan, yatay şerit, dikey şerit, kayan harita,
  bitişli koridor. Üstüne **katta tek bir kural** eklenir: yükselen su, saatli olaylar, ışınlayıcılar, kollar
  ([K1], [K2], [K3], [K8]).
- **Hades:** her biyomun kendi tasarım ilkeleri var. Asphodel'de magma adaları var ve her düşmanın magmayı geçmenin
  kendi yolu var. Tuzaklar, dalgalar öldükçe açılıyor. Tisiphone'un arenası dövüş sırasında daralıyor
  ([K9], [K10]).

### 2.2 Arketipler ve bizim kameraya uyumu

| Arketip | Örnek (kaynak) | Bizim kamerada |
|---|---|---|
| Açık, sınırsız alan | VS Mad Forest; Megabonk'un haritaları [K5], [K21] | Orta. Bizim avlu zaten buna yakın |
| **Dikey şerit** | VS Gallo Tower: düşmanlar çoğunlukla ekranın üstünden ve altından gelir, 20 sn'de bir harita olayı [K2]. Survivor.io'da dikey bölümler var [K15], [K16] | **Çok iyi.** Tehdit uzun eksenden gelir |
| Yatay şerit, köprü | VS Inlaid Library, Tiny Bridge [K7], [K5] | **Kötü.** Yanlarda sadece 4,5 birim görüyoruz |
| **Aşağıdan yükselen tehlike** | VS Cappella Magna: Drowner sahnenin alt kısmını su ile doldurur, su yavaşça yükselir, suda hasar alırsın [K3] | **Çok iyi.** Ekranın altından gelir, net okunur |
| Bitişli kovalamaca koridoru | VS Holy Forbidden: 5 dakikada koridorun sonuna ulaş, arkandan bir şey gelir [K4] | İyi, ama özel bir kat için |
| Kendi kendine kayan harita | VS Carlo Cart, Hectic Highway: durmak yok, geride kalan ganimet kaybolur [K6] | Dikkat. Oyuncu kontrolü kaybeder |
| Adalar ve köprüler | Hades Asphodel [K9] | Dikkat. Her düşmana geçiş davranışı pahalıdır |
| Ekrana sığan kapalı oda | Archero: her oda tek ekran [K17]; Brotato'nun sabit arenası [K14]; Hades II Rift of Thessaly: her oda tek bir savaş gemisi [K11] | İyi, özellikle boss odası için |
| Daralan arena | Hades, Tisiphone dövüşü [K9] | İyi, ama bir boss evresi olarak |
| Saatli büyük tehlike | VS Gallo: 2 sn uyarılı yıldız düşüşü [K2]; bizim çukur (7 sn, 1,5 sn uyarı) | İyi. Büyük ve yere çizili uyarı şart |
| Kırılabilen duvar, kazı | Deep Rock Galactic: Survivor: kayaya yürüyünce yol açılır; biyomlar kaya yoğunluğuyla ayrışır [K12], [K13] | Dikkat. Çok farklı his, ama pahalı |
| Karanlık, ışık yarıçapı | Spelunky ışık yarıçapı (~5 kare) [K19]. 20 Minutes Till Dawn'ın "Darkness"ı görüş değil, zorluk modu [K18] | **Kötü.** Görüşümüz zaten dar |
| Labirent | VS Mazerella [K8] | **Kötü.** Çıkmaz sokak + kalabalık = sıkışma |
| Seviyeler ve rampalar | Megabonk (3D) [K21]; bizim OpenMap'in seviyeleri (docs/65) | İyi, basamak kuzeye (yukarı) yükselirse |

**Doğrulanamayanlar:** Halls of Torment haritalarının şekli [K20], Survivor.io'nun boss kafesi, Ravenswatch'ın
gece-gündüzü. Bunlara dayanmadım.

### 2.3 Bizim kameranın kuralları (her adayı bunlarla süzdüm)

- **Görüş:** zeminde yaklaşık 9 birim en, 25-30 birim boy. Zemin ekranda y x 0,5 çizilir.
- **Tehdit uzun eksenden gelsin.** Yukarıdan gelen bir şey 12-15 birim önceden görünür. Yandan gelen 4,5 birimde
  ekrana girer.
- **Ekranda dikey hareket yarı hızdadır.** Kahraman zeminde saniyede 3,5 birim yürür. Ekranda yana 3,5, yukarı ise
  1,75 birim gider. Dönen veya kayan tehlikelerin hızını ekrandaki ölçüyle ayarlamak gerekir.
- **Ekranda daire, zeminde 1'e 2 elipstir.** Zeminde yaklaşık 10 en x 20 boy bir oda ekranda yuvarlak görünür ve
  tek ekrana sığar. Boss odaları için iyi bir ölçü.
- **Kalabalık:** S23'te 60 fps'de 30-40 düşman. Düşmanlar saniyede 0,9-3,0 birim yürür; kahraman 3,5. Yollar en az 4
  birim geniş olmalı (OpenMap kuralı V9).
- **Basamak yukarı yükselsin.** Aşağı bakan bir basamak arkasındaki zemini gizler (docs/65 bölüm 2.2).
- **Uyarı süresi:** telefonda en az 0,8-1,2 sn, yere çizili. Uyarı rengi kırmızı-turuncu (`#FF5A3C`) her katta tek
  kalır.

### 2.4 Rafa kalkan açık haritadan kalan teknoloji

Kod main'de, kapalı anahtarların arkasında duruyor (docs/65):

| Parça | Ne verir | Kim kullanır |
|---|---|---|
| `IFloorMap` arayüzü (bölüm 3.7) | Her kat kendi yürünür şeklini, yüksekliklerini, kovalama ve doğma kurallarını taşıyabilir. Sahne ve simülasyon aynı cevabı alır | Dört aday da |
| `OpenMap` hücre ızgarası (4.1-4.4) | Elle çizilen ızgara (en çok 42 x 96). Seviyeler 0-5, rampalar, lav, duvar, kenar ağızları | Dört aday da |
| Mesafe alanı ve kovalama (4.4) | Düşmanlar rampadan dolanarak kovalar; doğma noktası yürüme mesafesiyle seçilir; geride kalanı tasma ile toplar | Özellikle Gözlemevi ve Adalar |
| Doğrulayıcı V1-V11 (4.3) | Her hücreye yürünür mü, iki kaçış yolu var mı, yol genişliği yeterli mi, doğma noktası var mı | Dört aday da |
| Gri kutu çizici (2.5) | Izgaradan düz renkli oynanır harita. Yaklaşık 3.500 vertex (avlu: 161-172 bin) | Dört aday da |

Eksik olan ortak bir parça var: **katın odalarını herhangi bir haritaya taşımak.** Salonların, Forge'un, elitin ve
kapının yeri bugün avlunun sabitleri. Bunu bir kez yapmak gerekiyor (bölüm 4.4).

---

## 3. Aday haritalar

### 3.0 Özet tablo

| Aday | Arketip | İmza mekanik | Kamera uyumu | Gri kutu / tamamı (ajan-gün) | Risk |
|---|---|---|---|---|---|
| **Çarklar Korosu** | Sütun ormanlı uzun nef | Çan dalgası ve sus gölgeleri | İyi | ~8 / ~40 | Orta |
| **Kül Gözlemevi** | Basamaklı kule şeridi | Yükselen Kül Seli | Çok iyi | ~9 / ~45 | Orta |
| Haraç Adaları | Adalar ve köprüler | Saatli asma köprüler | Orta | ~8 / ~38 | Orta |
| Kazıcılar Yolu | Kazılan kabuk | Kahraman kendi tünelini kazar | Orta | ~12 / ~50 | Yüksek |

Hepsine ek olarak bir kerelik ortak temel gerekir: yaklaşık 8 ajan-gün (bölüm 4.4).

---

### 3.1 Çarklar Korosu — The Choir of Gears

**Dünyadaki yeri.** docs/44'ün kat 4'ü: mekanik çanlar, ses dalgaları, ritim tehlikesi. Bellwright Concord'un kalbi;
simgesi "kırık çan içinde güneş". Zaman çizelgesinde kat 4, -12. yıl: The Withholding. Concord deney sonuçlarını
burada sakladı: dokuz tanığı tek bir sese erittiler. Çevresel ipucu: aynı geceye ait, birbirini tutmayan tanıklıklar.
Örneğin dokuz ilahi kâğıdı, dokuz farklı tarih.

**Arketip:** saatli büyük tehlike + siper. Yerleşim, sütun ormanlı uzun bir nef.

**Kaba plan** (kuzey yukarıda; 1 karakter yaklaşık 1 birim en, 1 satır 3-4 birim boy; gerçek planda 8 sütun sırası
var):

```
                ############
                #    GG    #
                ####+##+####
 ########   #########BB#########
 #  E   +---+                  #
 ########   #    oo      oo    #
            #    ::      ::    #
 ########   #                  +---F
 #  3   +---+    oo      oo    #
 ########   #    ::      ::    #
            #                  #   ########
            #    oo      oo    +---+   2  #
            #    ::      ::    #   ########
 ########   #                  #
 #  1   +---+    oo      oo    #
 ########   #    ::      ::    #
            #                  #
            #  A     S      A  #
            ####################
```

- `S` Narteks (giriş), `A` sunak.
- `1`, `2`, `3` şapeller (salonlar). Her biri 8 x 10 birim, tek kapılı.
- `F` Org Balkonu (Forge): yanda, rampayla çıkılan yüksek balkon.
- `E` Çan Kulesi (elit).
- `BB` Büyük Çan. `GG` apsis: Koro Şefi Dokuz (boss). Apsis kapısı 3:30'da açılır.
- `oo` sütun (2 x 2). `::` sus gölgesi: sütunun hemen altındaki şerit.
- Ölçüler: nef 18 birim en, yaklaşık 64 birim boy. Şapellerle birlikte harita yaklaşık 34 x 84 (OpenMap sınırı 42 x 96).
- İki sütun dizisi nefi üç koridora böler: 4, 6 ve 4 birim.

**İmza mekanik: Çan Vuruşu (The Toll).**

- Büyük Çan **12 sn'de bir** çalar. İlki 0:20'de, horde ile birlikte. 1:00'den sonra (baskı evresi) 10 sn'de bir.
- **Uyarı:** çan 1,5 sn sallanır. Bu sırada sus gölgeleri parlar; uyarıda yazı yok.
- **Dalga:** çandan nef boyunca aşağı iner. Hızı 12 birim/sn, kalınlığı 1,5 birim. Ekranın üst kenarından kahramana
  yaklaşık 1,2 sn'de gelir. Çandan uzaklaştıkça uyarı süresi uzar.
- **Sus gölgesi:** her sütunun hemen altında 2 birim en, 3 birim boy bir şerit. Dalga buraya ulaşmaz. Sütun sıraları
  8 birimde bir; uyarı içinde her zaman bir gölgeye yetişilir.
- **Kahramana:** gölge dışındaysa canının %10'u. Bu, çukurun kahramana verdiği payla aynı.
- **Düşmana:** canının %40'ı ve 0,8 sn sersemleme. Bu, çukurun düşmana verdiği payla aynı. Horde gövdeleri ölür.
- **Şapellere dalga girmez.** Salon dövüşü kapalı bir odada, tek kapıdan akan horde'a karşı olur. Avludaki açık
  bölgelerden çok farklı bir his.
- Oyuncu şunu öğrenir: düşmanı açığa çek, sonra gölgeye gir. Çan senin tırpanın olur.

**Koşu nasıl oynanır**

1. 0:00 Narteks. 0:20'de ilk çan ve horde.
2. Şapel 1 (sol alt), şapel 2 (sağ orta), şapel 3 (sol üst): üç salon. Horde şapel kapısından tek tek akar.
3. Org Balkonu (Forge), sağ üstte, rampayla.
4. Çan Kulesi (elit), sol üstte.
5. 3:30 apsis kapısı açılır: Koro Şefi Dokuz.
- Horde şapel duvarlarındaki ve narteksteki kenar ağızlarından girer.
- Oda adı önerileri: Lantern Chapel, Echo Chapel, Witness Chapel, The Organ Loft, The Belfry, The Apse.

**Düşmanlar**

- Yeniden kullanım: Grunt, Cinder Mite, Runner, Tank. Pirinç ve fildişi tonda yeniden boyanır.
- **Yeni 1, Susturucu (Husher)** (docs/44): kukuletalı bir keşiş; elinde pirinç bir kulak borusu var. Yaşadıkça en
  yakın sütunun gölgesini söndürür (6 birim içinde), o sütun artık siper değildir. Baskı evresinde gelir; aynı anda
  en çok 1 tane, 20 sn'de bir. 3 vuruşta ölür. Karşılığı: önce onu öldür ya da başka sütuna geç.
- **Yeni 2, Çan Kölesi (Bell Thrall)** (docs/44), elit: elinde gövdesi kadar bir el çanı taşır. 5 sn'de bir çalar.
  1,0 sn uyarı verir. Dışa doğru büyüyen bir halka 1,5 birimden 5 birime 0,8 sn'de yayılır ve canın %12'sini alır.
  Yanında, 1,5 birim içinde durmak güvenlidir. Fiili: "yanına sokul". Bu Warden'ın tersi: Warden'da çemberden
  kaçıyorsun.

**Boss: Koro Şefi Dokuz (Choirmaster Nine)**

- Dokuz tanığın tek sese eritildiği bir koro makinesi. Org gibi bronz ve ceviz bir gövde, başının çevresinde dokuz
  pirinç boğaz, gövdesinde dokuz küçük ışık var.
- **Vuruş 1-8:** saniyede bir. Her vuruşta kahramanın yakınına küçük bir nabız halkası düşer: yarıçap 1,8, uyarı
  0,8 sn, canın %6'sı.
- **Vuruş 9, "On the ninth beat—kneel.":** dokuzuncu ışık 1,2 sn şişer, yerde diz çökmüş bir figür işareti belirir.
  Bütün apsis 0,6 sn çalar. **Hareket eden kahraman canının %25'ini kaybeder, duran kahraman hiçbir şey kaybetmez.**
  Telefonda başparmağını kaldırman yeter; silahlar ateşe devam eder.
- **Evre 2 (%50):** Dokuz yanlış sayar, bazen 7. vuruşta diz çöktürür. Işıklar doğruyu söyler: ritmi değil, ışıkları
  say. ("We remember differently.")
- Hedef dövüş süresi 45-65 sn (docs/40 bölüm 9.6).
- Replikler docs/44'te hazır: "We remember differently." / "On the ninth beat—kneel." / "There were... ten of us."
- **Fiil karşılaştırması:** Warden'da çemberden çıkarsın, Regent'te şeritten yana kayarsın, Myrr'de yürümeye devam
  edersin. **Dokuz'da ise doğru anda durursun.**

**Renk ve hava:** ağır, mum ışıklı bir katedral-fabrika. Çan sesi gövdede hissedilir.

| Rol | Renk |
|---|---|
| Zemin: sıcak koyu taş, ince fildişi kakma çizgiler | `#3A3531`, kakma `#CFC6B4` |
| Sütunlar: fildişi-gri, koyu bronz bantlı | `#A89F90`, bant `#5E4630` |
| Çanlar ve dişliler: koyu bronz | `#6B4E2E` |
| Sancaklar (yürüme yollarının dışında) | Kan kırmızısı `#5A1F27` |
| Işık: yüksek pencerelerden soğuk ay ışığı, duvarlarda küçük mumlar | `#BFC8E0`, mum `#F2DDA6` |
| Ses dalgası | İnci beyazı `#ECE8F5` |
| Sus gölgesi | Koyu çivit `#262A52`, ince gümüş kenar `#C9D0E8` |

- Mum ışığı altın ganimete yakın bir ton. Mumlar duvarda kalır, koridora inmez.

**Teknik**

- OpenMap'ten: ızgara (sütunlar ve şapel duvarları dolu hücre, balkon rampası), mesafe alanıyla kovalama, kenar
  ağızlarından doğma, doğrulayıcı, gri kutu.
- Yeni: `TollRule`. Saf kod, sahne ve simülasyonda aynı. Dalganın konumu zamana bağlı. Gölge testi ızgarada basit bir
  bakış: kahramanın kuzeyindeki 3 satırda sütun var mı.
- Yeni: Susturucu'nun gölge söndürmesi, Çan Kölesi'nin halkası, Dokuz'un sayacı.
- Zıplama yok, kenar (lip) yok.

**Maliyet:** gri kutu ~8 ajan-gün (harita, çan, oda yerleri, Warden yedek boss). Tamamı ~40 (35-45): iki düşman ~8 +
sanat ~3, Dokuz ~8 + sanat ~3, ortam sanatı ~10, denge onayı ~4.

**Riskler**

- **Çan bedava tırpan olabilir.** Kolları: düşmana verdiği pay ve öldürdüklerinin XP'si. Ölçüt: boss'a varış seviyesi
  bugünkü katlarla aynı kalmalı (docs/62'nin "boss'ta güç eşitliği" ilkesi).
- **Gölgeye yetişememe.** Doğrulayıcıya bir kural eklenir: her koridor hücresi bir gölgeye en çok 8 birim uzakta.
- **Okunurluk.** Dalga ince ve parlak bir cephe olmalı; düşmanı ve ganimeti örtmemeli.
- **Kohortlar.** Dokuz "duran" oyuncuyu ödüllendirir. docs/56'nın kohort kuralıyla ölçülmeli.

---

### 3.2 Kül Gözlemevi — The Ashen Observatory

**Dünyadaki yeri.** docs/44'ün kat 5'i: yıldız saati, uzun menzilli saldırılar, dönen lensler. Kulenin "gök
hesapları" katı. Zaman çizelgesinde -3. yıl: Return Mark protokolü. Çevresel ipucu: motorun göğü gerçekten
kararttığının hesabı. **Bu haritada o kanıt gözle görülür:** motorun külü kuleden yukarı yükselir ve gökyüzünü örter.
Sen de külden kaçarak yukarı tırmanırsın.

**Arketip:** dikey şerit + aşağıdan yükselen tehlike. Seviyeler ve rampalar var.

**Kaba plan** (kuzey yukarıda; her basamak yaklaşık 14 birim boy):

```
            .----------.
          .'     LL     '.
          |    kubbe     |
          '.            .'
            '---====---'
      ##########====##########
  T5  #h         E          h#
      #^^^^______________^^^^#
  T4  #   A      F      A    #
      #____^^^^______^^^^____#
  T3  #h        3       [c] h#
      #^^^^______________^^^^#
  T2  #h    2         [c]   h#
      #____^^^^______^^^^____#
  T1  #h        1           h#
      #^^^^______________^^^^#
  T0  #          S           #
      #~~~~~~~~~~~~~~~~~~~~~~#
```

- `T0`-`T5` seviye 0-5. Her seviye 0,8 ekran birimi yüksek; basamak yüzü yukarıya, ekrana bakar.
- `S` Kül Kapısı (giriş). `1`, `2`, `3` salonlar.
- `F` Pirinç Planetaryum (Forge), yanında `A` sunaklar.
- `E` Mercek Avcısı'nın galerisi (elit).
- `LL` kubbe: Büyük Mercek, Aç Gökbilimci (boss).
- `^^^^` rampa: her basamakta iki tane, sağa sola zikzak yapar. `h` kenar ağızları (horde girişi). `[c]` küle yakın
  sandık cebi. `~~` Kül Seli.
- Ölçüler: yaklaşık 24 en x 96 boy (OpenMap sınırı). Rampalar 4-5 birim geniş.

**İmza mekanik: Kül Seli (Ash Tide).**

- Kül 0:40'ta harita altından (giriş -6) başlar. **9 sn'de bir 4 birim yükselir.** Her yükseliş 3 sn sürer;
  ortalaması 0,44 birim/sn.
- **Bir sonraki durağı her zaman yerde görünür:** ince, noktalı, gümüş bir çizgi. Yükselişten 2 sn önce külün
  kenarı kabarır.
- **Kahramana:** külde saniyede canının %6'sı ve %60 hız. Ölüm değil, itme. Yukarı yürüyerek çıkarsın.
- **Düşmana:** horde gövdeleri ölür, XP vermez. Diğerleri saniyede %10 kaybeder.
- Külün altında 2 sn kalan ganimet kaybolur (VS'nin kayan haritalarındaki gibi [K6]). Mıknatıs burada değerli olur.
- Kül her sahanlığa, tipik bir oyuncu oradaki odayı bitirdikten yaklaşık 20-30 sn sonra varır; bunu simülasyon
  ayarlar. Bu sayılarla T1'e 1:25'te, T5'e 3:49'da ulaşır, kubbenin eşiğinde durur.
- **Horde yukarıdan ve yanlardan gelir, asla külün altından gelmez.** Kahraman tırpanlayarak ilerler; geri kaçarak
  değil. Avlunun tam tersi bir his.
- Bu kural "durup farm yapmayı" doğal olarak bitirir. docs/65'in ilk ölçümünde durup farm yapmak her hedeften
  fazla kazandırıyordu.
- Ayar kolu: salon dövüşü sürerken külü sahanlık kenarında bekletmek. Ölçümle seçilir.

**Koşu nasıl oynanır**

1. T0 Kül Kapısı.
2. T1, T2, T3: üç salon, sahanlıklarda.
3. T4 Pirinç Planetaryum (Forge) ve sunaklar.
4. T5 elit.
5. Kubbe merdiveni kapının saatinde açılır (3:30): Aç Gökbilimci.
- Yol sabit, ama her basamakta iki rampa seçeneği var. Küle yakın ceplerde sandık var: risk ve ödül.
- OpenMap biçimi tohumlu varyant destekliyor (docs/65 4.1: düzen, ayna, yuva seçimi), bu yüzden tekrar oynayınca
  farklı olur.
- Oda adı önerileri: Ash Gate, Sextant Walk, Lens Terrace, Star-Clock Landing, The Brass Orrery, Stalker's Gallery,
  The Great Lens.

**Düşmanlar**

- Yeniden kullanım: Grunt, Cinder Mite, Runner, Tank. Kül grisi, gümüş gözlü. Rampadaki Tank bir tıpa gibidir.
- **Yeni 1, Boşluk Güvesi (Void Moth)** (docs/44), horde: **uçar**, yani basamakları ve rampaları umursamaz; bunu
  yapan tek düşman. Külün içinden 4-5'lik sürüler halinde çıkar, 2,6 birim/sn hızla. Horde gövdesidir, ilk
  sıçramada ölür.
- **Yeni 2, Mercek Avcısı (Lens Stalker)** (docs/44), elit: üst basamakta durur. Kahramanın yerine bir güneş noktası
  odaklar: yarıçap 1,2, 1,0 sn sonra yakar, canın %12'si. Kahraman 3 birime yaklaşınca bir kez rampadan yukarı
  kaçar. Karşılığı: ona tırman. Bu, docs/44'teki "uzun menzil".

**Boss: Aç Gökbilimci (The Starved Astronomer)**

- Sırtından dev bir pirinç teleskop çıkan sıska bir gökbilimci. Gözleri kül rengi bezle bağlı, arasından ışık sızıyor.
- **Kubbe ekranda yuvarlak görünür:** zeminde 10 en x 22 boy, ekranda yaklaşık 10 x 11. Tek ekrana sığar (Archero
  dersi [K17]).
- **Dönen ışın:** mercekten kubbenin kenarına uzanan, 1,4 birim geniş beyaz-altın bir ışın. **16 sn'de bir tur**
  atar. Değerse canın %15'i (geçiş başına bir kez). Uyarı: ışının 25 derece önünde soluk bir ışık dilimi.
- **Evre 2 (%50):** tur 12 sn'ye iner. Turda bir kez yön değiştirir; 1,0 sn önce merceğin halkası parlar. Kül güney
  merdiveninden kubbeye dolar, alanın alt üçte birini kaplar ve arena daralır (Tisiphone örneği [K9]).
- Replikler docs/44'te hazır: "Do not look at the sun." / "The lens has found you." / "It was bright... before we fed
  it."
- **Fiil:** ışının önünde dolaş, dönünce geri dön. Diğer dört boss'tan hiçbiri dönerek gelmiyor.

**Renk ve hava:** gece. Soğuk, sessiz, yüksek. Tek sıcak şey son güneş ışınıdır.

| Rol | Renk |
|---|---|
| Zemin: koyu mavi-siyah bazalt, ince gümüş yıldız haritası çizgileri | `#23222E`, çizgi `#8E95B0` |
| Duvarlar | Koyu arduvaz-mor `#2E2A3A` |
| Aletler: teleskop, armiller, planetaryum | Bakır `#9A5B3C` |
| Kül Seli | Leylak-gri `#6E6672`, içinde soluk gümüş "ölü yıldız" kıvılcımları `#D9D4E6` |
| Gökyüzü | Derin çivit `#10102A`; kül arkasında sönük güneş `#CDBE8E` (Bahçeler'le aynı güneş) |
| Mercek ışını | Beyaz-altın `#FFE8A3` |

- Külde turuncu kıvılcım yok; uyarı rengi tek kalır.
- Kasalar soğuk camgöbeği; Gözlemevi ise çivit ve altın, karışmaz.

**Teknik**

- OpenMap'ten en çok yararlanan aday: seviyeler, rampalar, rampadan dolanan kovalama, yürüme mesafesiyle doğma, tasma,
  doğrulayıcı. V3 "her basamakta iki kaçış", V8 "basamak yukarı yükselir" kurallarına birebir uyar. Seviyeli gri kutu
  zaten var.
- Yeni: `AshTideRule`. Saf kod: zamana bağlı çizgi, hasar ve yavaşlama, altında doğma yok, ganimet kaybı. Kül yürünür
  bir alan olduğu için kovalama ağı değişmez. Ucuz.
- Yeni: uçan düşman hareketi (Güve), Avcı'nın noktası, kubbenin ışın kuralı.
- Zıplama yok, kenar (lip) yok.

**Maliyet:** gri kutu ~9 ajan-gün. Tamamı ~45 (40-50): iki düşman ~10 + sanat ~4, Gökbilimci ~9 + sanat ~3,
basamaklı ortam sanatı ~12, onay ~4.

**Riskler**

- **"Duran" kohort burada yaşayamaz;** bu bilinçli. docs/56'nın kuralı bu kat için liderin kararını ister. Kül
  öldürmez, iter; bu riski yumuşatır.
- **Yukarıdan gelen horde kahramanı tıkayabilir.** Doğmanın çoğu yan ağızlardan olmalı.
- **Ekranda dikey hız yarıdır.** Işının hızı ekrandaki ölçüyle doğrulanmalı (bölüm 2.3).
- **Basamaklı sanatın vertex bütçesi.** Avluya göre daha az zemin var, ama basamak yüzleri ekleniyor.

---

### 3.3 Haraç Adaları — The Tithe Isles (yedek aday)

- **Dünyadaki yeri:** Gilt Collectors (docs/44 1.4), "borç" tahsildarları; simgeleri dört dişli terazi. Harcanmamış
  yarınların tartıldığı, altın sisin üstünde yüzen sayım adaları.
- **Arketip:** adalar ve köprüler (Hades Asphodel [K9]).

```
              [  G  ]
                 |
       [3]=====[   ]=====[E]
                 |
       [2]=====[ F ]=====[A]
                 |
       [1]=====[   ]=====[c]
                 |
              [  S  ]
```

- Plan: 8 ada, her biri 10-12 birim. Köprüler 4 en, 5 boy. Harita yaklaşık 30 x 90. `G` Terazi Adası (boss).
- **İmza: Asma Köprüler.** Her köprü 16 sn iner, 6 sn kalkar. Köprülerin üçte biri sırayla kalkar. 2 sn önce
  zincirler şakırdar.
  - Kalkan köprüdeki kahraman yakın adaya kayar, hasar almaz. Düşman sise düşer.
  - Karşıda kalan düşman kenarda bekler; 2 sn sonra tasma onu toplar (bu kural OpenMap'te var).
  - Fiil: "köprüyü arkanda kaldır, horde'u böl".
- **Düşmanlar:** yeniden kullanım + yeni **Haraç Tazısı (Tithe Hound)**. Köprü kalkıkken 5 birime kadar boşluğu
  atlar; 1,2 sn çömelerek uyarır.
- **Boss: Değerbiçer (The Assessor).** Dev bir terazi. Kahramanın bulunduğu kefeye altın ağırlıklar (daireler)
  bırakır. Üç ağırlıkta o kefe eğilir ve her şeyi sis kenarına doğru kaydırır: 3 sn, 1 birim/sn. Diğer kefeye geç.
- **Renk:** siyah lake, parşömen, mat yaldız; boşlukta altın sis.
- **Teknik:** OpenMap + zamanla değişen hücreler (köprü hücresi boşluk ya da zemin), değişimde mesafe alanının
  yeniden kurulması (deterministik), tasma (var).
- **Maliyet:** gri kutu ~8, tamamı ~38.
- **Riskler:**
  - Altın sis ve altın ganimet karışır; renkte büyük risk.
  - Köprü kalkıkken adada beklemek sıkıcı olabilir; en fazla 6 sn.
  - Doğu-batı köprüleri dar görüşten çıkar; köprüler çoğunlukla kuzey-güney olmalı.
  - Horde'u bölmek katı fazla kolaylaştırabilir.

### 3.4 Kazıcılar Yolu — The Diggers' Way (yedek aday)

- **Dünyadaki yeri:** Ashbound Union. Kat 1'in ipucu "kapatılmış işçi çıkışı; çocuk ölçüsünde iki çizme". -7. yıldaki
  grevde Warden çıkışı mühürledi; işçiler cüruf kabuğunu kazarak kaçtı.
- **Arketip:** kırılabilen duvar, kazı (Deep Rock Galactic: Survivor [K12], [K13]).

```
  ##########################
  #%%%%%%%%%[ G ]%%%%%%%%%%#
  #%%%[ E ]%%%%%%%%%%%[ F ]#
  #%%%%%%%%%%%%[ 3 ]%%%%%%%#
  #%[ 2 ]%%%%%%%%%%%%%%[c]%#
  #%%%%%%%%%[ 1 ]%%%%%%%%%%#
  #%%%%%%%%%%%..%%%%%%%%%%%#
  #%%%%%%%%%%[ S ]%%%%%%%%%#
  ##########################
```

- Plan: `%` cüruf kabuğu, `[ ]` hazır mağaralar (salonlar, Forge, elit, boss), `..` kazılmış tünel. Harita yaklaşık
  30 x 84.
- **İmza: Kazı.** Kabuğa yürüyünce 0,35 sn'de bir hücre kırılır, yani düz bir çizgide yaklaşık 2,9 birim/sn.
  Tünel kahramanın gövdesi kadar, 2 birim geniş açılır.
  - Düşmanlar kazamaz; senin tünelinden tek sıra halinde gelir. Bu bir boğaz noktası ve bir "konga dizisi" yaratır.
  - Fiil: "savaş alanını kendin çiz".
- **Düşmanlar:** yeniden kullanım + yeni **Oyucu (Burrower)**. Baskı evresinde kabuğun içinden çıkar; güvenli cepleri
  bozar.
- **Boss: Mühürcü (The Sealer).** Darbesi zemini halka halinde yeniden kabuğa çevirir. Arena her darbede şekil
  değiştirir.
- **Renk:** koyu kömür, soğumuş cüruf, işçi lambalarının sarı ışığı. Dökümhaneye yakın; ayrışması zor.
- **Teknik:** zamanla değişen zemin, parça başına (12 x 12) mesh yenileme, mesafe alanını yeniden kurma. Asıl zorluk
  şu: simülasyon pilotlarının kazmayı öğrenmesi gerekiyor. Bu yeni bir pilot alışkanlığı demek, pahalı.
- **Maliyet:** gri kutu ~12, tamamı ~50.
- **Riskler:**
  - S23'te mesh yenileme maliyeti.
  - Simülasyonla eşleşme.
  - Yan tüneller dar görüşten çıkar.
  - Tema dökümhaneye çok benziyor; "farklı his" isteğini en zayıf karşılayan aday.

### 3.5 Bakılıp önerilmeyenler

| Fikir | Neden değil |
|---|---|
| Karanlık + ışık yarıçapı | Görüşümüz zaten 9 birim. Yan tehditleri tamamen gizler. Kaynaklarda bu türde güçlü bir örnek yok [K18], [K19] |
| Labirent | Çıkmaz sokak ve 30-40 düşman sıkışma yaratır [K8] |
| Yatay şerit, köprü | Tehdit yanlardan gelir, yanda sadece 4,5 birim görüyoruz [K5], [K7] |
| Kendi kendine kayan harita | Güçlü bir fikir [K6], ama kontrolü elinden alır. İleride 20-30 sn'lik bir olay olarak kullanılabilir |
| Akıntı, konveyör, kayma | Kasalar'ın buzuna çok yakın. Bir haritanın içinde küçük bir tehlike olarak daha iyi |
| Daralan arena | Kat olarak değil, boss evresi olarak kullandım (Gözlemevi evre 2) |

---

## 4. Önerim: Çarklar Korosu ve Kül Gözlemevi

### 4.1 Neden bu ikisi

1. **Dünya hazır.** docs/44 ikisini kat 4 ve kat 5 olarak adlandırıyor; boss'ları, düşmanları ve replikleri yazılı.
   Hikâye sırası bozulmuyor: ses ve tanıklık, sonra gök hesapları.
2. **Her biri tek ve yeni bir fiil getiriyor.** Avlu: "dolaş, çukurdan uzak dur". Koro: **"ritimde saklan"**.
   Gözlemevi: **"yukarı it, geride kalma"**.
3. **Şekilleri tamamen farklı.** Avlu 45 derece dönük açık bir elmas. Koro sütun ormanlı, koridorlu bir nef.
   Gözlemevi basamaklı, seviyeli bir kule.
4. **İkisi de kamerayla çalışıyor.** Tehdit uzun eksenden geliyor: dalga yukarıdan, kül aşağıdan.
5. **İkisi de rafa kalkan açık haritanın kodunu kullanıyor.** Yapılan iş boşa gitmiyor.
6. **Boss fiillerinin setini tamamlıyorlar.** "Dur" ve "dönen şeyin önünde kal" henüz yok.

### 4.2 Beş katın karşılaştırması

| | Avlu (Dökümhane, Kasalar, Bahçeler) | Çarklar Korosu | Kül Gözlemevi |
|---|---|---|---|
| Şekil | Açık elmas, ortada çukur | Sütunlu nef, yan şapeller | Basamaklı kule şeridi |
| Seviye | Tek (kapı rampası süs) | Tek + org balkonu | 6 seviye, rampalar |
| Tehdit yönü | Her yandan | Yukarıdan (dalga), şapel kapılarından | Aşağıdan (kül); horde yanlardan ve yukarıdan |
| Saat | Çukur 7 sn | Çan 12 sn | Kül 9 sn'de 4 birim |
| Fiil | Dolaş | Saklan | Tırman |
| Salon hissi | Açık bölge | Tek kapılı oda, boğaz | Sahanlık, kül arkanda |
| Boss fiili | Çemberden çık / şeritten kay / yürü | Dokuzuncu vuruşta dur | Işının önünde kal, dönünce dön |

### 4.3 Nereye konmalı

**Önerim: Bahçeler'in üstüne kat 4 (Koro) ve kat 5 (Gözlemevi).**

- Güç formülü kendiliğinden verir. `ClimbScaling` ile kat 4'te can x2,74 ve hasar x2,52; kat 5'te can x3,84 ve
  hasar x3,53. Boss odasına ek can: kat 4'te x1,32, kat 5'te x1,52.
- **Final Swarm en tepeye, kat 5'in ardına taşınsın** (docs/44'teki "gezici final"). Her kapıda Çık (Extract) zaten
  var; koşu istenen katta bitebilir.
- **Harita seçimi:** kat 4 ve kat 5 kartları, oraya ulaşılınca açılır (`MapUnlock`). Kat 4'ten başlayan bir oturum
  yaklaşık 12 dakika sürer: kat 4, kat 5, final. Telefon oturumu kısa kalır.
- **Yakalama seviyeleri** kat 4 ve kat 5 için ölçülür (bugün kat 2 için 31, kat 3 için 44; docs/53).
- **Panel:** 5 kart sığar ama küçülür. İki sütunlu kart düzeni daha iyi olur; küçük bir iş.

**Bakılan diğer yol:** aynı derinlikte alternatif katlar. Örneğin kat 2 olarak Kasalar ya da Haraç Adaları. Her koşu
daha çeşitli olur. Ama her harita iki derinlikte dengelenmeli ve hikâye sırası bozulur. Bunu sonraya, Haraç
Adaları için bırakmayı öneriyorum.

### 4.4 Ortak temel ve iş sırası

**Ortak temel (bir kez, ~8 ajan-gün):**

- Katın odalarını (salonlar, Forge, elit, kapı, sunaklar) haritanın kendi işaretlerine taşımak. Bugün bunlar avlunun
  sabitleri.
- `FloorDefinition`'a haritasını seçtirmek: avlu ya da bir OpenMap düzeni. Sahne, kata girerken o haritayı kurar
  (açık haritanın B4b'sindeki gibi tek sahne).
- Harita seçimini 5 kata açmak ve yakalama seviyelerini ölçmek.

**Sıra:**

1. Ortak temel.
2. İki gri kutu. Warden yedek boss olur; dökümhane düşmanları yeniden boyanır. Çan ve Kül kuralları çalışır.
   **Bu ilk kilometre taşı ~25 ajan-gün.**
3. Sen S23'te oynarsın. Beğenmezsen burada döneriz; daha sanat harcanmamış olur.
4. Simülasyonda çan, kül ve tur sayıları ayarlanır (docs/56 kuralı).
5. Yeni düşmanlar, sonra kendi boss'ları (Dokuz, Gökbilimci).
6. Sanat: senin ChatGPT görsellerinden ortam takımları.

İkisinin tamamı yaklaşık 90-95 ajan-gün. Üç ajan ve liderin Unity kapısıyla yaklaşık 30-35 iş günü.

---

## 5. ChatGPT istemleri

**Nasıl kullanılır:** her istemi olduğu gibi yapıştır. Sıra: önce A (hava), sonra B (plan), sonra C ve D.

**Kurallar** (istemlerin içinde de var): boyalı low-poly görünüm, karanlık fantastik bir dökümhane dünyasına uyar;
kamera yukarıdan yaklaşık 45 derece; ışık sol üstten; yazı yok. B planı mimari plan gibi düz yukarıdan çizilir, çünkü
üstüne not alacaksın.

### 5.1 Çarklar Korosu

**A. Hava / ana görsel**

```
Key art for one level of a dark fantasy mobile action roguelite, tall portrait frame (2:3). THE CHOIR OF GEARS: a
cathedral-like hall inside a vast tower-foundry, where nine witnesses were melted into one mechanical voice. Fixed
top-down camera at about 45 degrees, looking up a long nave that runs from the bottom of the frame to the top. Two rows
of thick ivory-grey stone pillars (#A89F90) with dark bronze bands split the nave into three aisles. Warm dark stone
floor (#3A3531) with thin ivory inlay lines. At the top of the frame a colossal dark-bronze bell (#6B4E2E) hangs in a
frame of brass cogs and organ pipes; a pale pearl-white sound wave (#ECE8F5) has just left it and sweeps down the nave
as a bright, thin, slightly curved front. Directly below each pillar (toward the camera) lies a narrow band of deep
indigo shadow (#262A52) with a thin silver rim: the only quiet places. Low arches open into side chapels; oxblood
banners (#5A1F27) hang on the walls, never over the walkways. Cold moonlight falls from high windows; small candle
points only along the walls. A tiny armoured hero stands safe inside one pillar's shadow while a crowd of small
brass-and-stone creatures in the open aisle is caught by the wave. Painted low-poly 3D look with hand-painted
textures, matching a dark fantasy foundry world of stone, iron and brass. Key light from the upper left. The walkways
stay dark, calm and uncluttered so characters read at phone size. No text, no letters, no UI.
```

**B. Yukarıdan plan (üstüne not alacağın)**

```
A top-down layout plan of one game level, for a designer to draw notes on. Seen straight from above like an
architect's floor plan, soft flat shading, clean simple shapes, in a tall portrait frame (2:3): the level is a vertical
strip about 2.5 times taller than wide, centred, with dark empty margins. From bottom to top: a small entrance porch
(the start) with two small altars; a long nave with two columns of eight square pillars, leaving three aisles, the
middle one wider; directly below each pillar a short dark-indigo shadow band; three small square side chapels, each
with one wide doorway into the nave - lower left, middle right, upper left; on the upper right a raised balcony reached
by a straight stepped ramp, with an anvil on it; on the top left a small bell-tower room; just below the top, a giant
bell set into the nave's end wall; at the very top, behind two doorways, a semicircular apse holding a huge organ-like
machine. Dark gaps in the outer walls where enemies enter. Flat colours: floor mid grey, walls near-black, pillars
light ivory, ramps with step lines, the bell bronze. Painted low-poly look, light from the upper left. No text, no
numbers, no labels, no arrows; leave the floor clear for notes.
```

**C1. Çan Vuruşu (tehlike)**

```
A close game scene, painted low-poly 3D, fixed top-down camera at about 45 degrees, light from the upper left, tall
portrait frame: inside a dark cathedral-foundry nave, a pale pearl-white sound wave (#ECE8F5) rolls down the floor from
a swinging dark-bronze bell. Behind one thick ivory-grey pillar, inside its deep indigo shadow band (#262A52, thin
silver rim), a small armoured hero stands safe; in the open aisle small brass-and-stone creatures are thrown back and
stunned, with small sparks. The wave front reads instantly at phone size: a bright thin line with a faint trail, never
hiding the characters. Matching a dark fantasy foundry world. No text, no UI.
```

**C2. Org Balkonu (Forge)**

```
A set piece for a top-down game level, painted low-poly 3D, camera at about 45 degrees, light from the upper left,
portrait frame: THE ORGAN LOFT, a raised stone balcony on the side of a dark cathedral-foundry nave, reached by a
straight stepped ramp. Ranks of tall brass organ pipes line its back wall, some cracked and leaking faint steam; in
the middle a blacksmith's anvil glows soft blue-white on a round ivory inlay, ready for upgrades. Oxblood banners and
candles only at the back wall. The balcony floor stays clear and dark so a hero can stand on it. Matching a dark
fantasy foundry world. No text, no UI.
```

**C3. Yeni düşmanlar: Susturucu ve Çan Kölesi**

```
Enemy design sheet for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, plain
light grey background, same scale, feet on one line, three-quarter front view facing down-left, light from the upper
left, readable at 80 pixels tall. Left: THE HUSHER, a thin hooded monk in ash-grey robes with a long brass ear-trumpet,
one finger raised to where its mouth should be; a faint dark-indigo haze trails from its sleeves. Right: THE BELL
THRALL, a hunched stone-and-brass bell-ringer chained to a hand bell as big as its torso, an ivory mask, oxblood cloth
strips; a pale ring of sound starts a step away from its body. Dark outlines, clear silhouettes. No text.
```

**D. Boss: Koro Şefi Dokuz**

```
Boss concept for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, light from the
upper left, tall portrait frame, plain dark background. CHOIRMASTER NINE: a towering choir machine made from nine
witnesses melted into one voice. A tall body of dark bronze and walnut like a church organ, with NINE brass throats
(pipes) fanned around its head like a choir; a face of nine mismatched ivory masks fused into one, each mouth slightly
open; long thin conductor arms holding an iron baton. Nine small round lights run down its chest: eight glow pale
amber-white, the ninth swells brighter. At its feet a pale floor glyph of a kneeling figure. Show it at large size
from the front three-quarter view, and a smaller second view from the top-down game camera (about 45 degrees) inside
its semicircular apse, with small pale pulse rings on the floor around a tiny hero who stands perfectly still. Clear
silhouette readable at phone size. No text, no letters, no numbers.
```

### 5.2 Kül Gözlemevi

**A. Hava / ana görsel**

```
Key art for one level of a dark fantasy mobile action roguelite, tall portrait frame (2:3). THE ASHEN OBSERVATORY: the
high tower where astronomers proved that the great engine's ash is darkening the sky. Fixed top-down camera at about
45 degrees, looking up a tall climb of stone terraces that step up from the bottom of the frame to the top; each
terrace edge shows a short stone face toward the camera, and wide stepped ramps switch back left and right between
them. Dark blue-black basalt floors (#23222E) engraved with thin silver star-chart lines (#8E95B0). Copper telescopes
and armillary rings (#9A5B3C) stand against the terrace walls. From the bottom of the frame a slow tide of mauve-grey
ash (#6E6672) rises up the lowest ramp, full of tiny pale silver sparks like dead stars; a faint dotted silver line on
the floor above it marks where it will stop next. At the very top, a round dome opens to a deep indigo night
(#10102A); from a great lens inside it a white-gold beam of the last sunlight (#FFE8A3) cuts across the dome floor. A
tiny hero climbs a ramp halfway up; a flock of small grey moths rises out of the ash behind. Painted low-poly 3D look
with hand-painted textures, matching a dark fantasy foundry world of stone, iron and brass. Key light from the upper
left. Walkways stay dark and clear so characters read at phone size; no orange in the ash. No text, no letters, no UI.
```

**B. Yukarıdan plan (üstüne not alacağın)**

```
A top-down layout plan of one game level, for a designer to draw notes on. Seen straight from above like an
architect's floor plan, soft flat shading, clean simple shapes, in a tall portrait frame (2:3): the level is a narrow
vertical strip about four times taller than wide, centred, with dark empty margins. From bottom to top: a band of
mauve-grey ash along the bottom edge; then six stacked terraces of equal height, each a wide rectangle, each one step
higher than the one below, every step drawn as a dark line with a short lighter face; between every two terraces two
stepped ramps, one near the left wall and one near the right wall, offset from the ramps of the next step so the
route zig-zags; on the second, third and fourth terraces from the bottom a round marked fighting area; on the fifth an
anvil between two small altars; on the sixth a raised gallery; two small side pockets with a chest close to the ash;
dark gaps in the side walls where enemies enter; at the very top a round dome with a large lens in its centre,
reached by a short wide stair. Flat colours: terraces in grey shades getting lighter as they rise, ramps with step
lines, the ash mauve-grey. Light from the upper left. No text, no numbers, no labels, no arrows; leave the floor clear
for notes.
```

**C1. Kül Seli'nin kenarı (tehlike)**

```
A close game scene, painted low-poly 3D, fixed top-down camera at about 45 degrees, light from the upper left, tall
portrait frame: the edge of a rising tide of mauve-grey ash (#6E6672) creeping up a wide stepped stone ramp in a dark
observatory tower; the ash surface churns, with tiny pale silver sparks like dead stars and wisps curling ahead of it;
a thin dotted silver line on the dark basalt floor a few steps higher shows where the ash will stop next. A small hero
hurries up the ramp; a dropped glowing blue crystal is half swallowed by the ash. Readable at phone size; no orange or
red in the ash. Matching a dark fantasy foundry world. No text, no UI.
```

**C2. Pirinç Planetaryum (Forge)**

```
A set piece for a top-down game level, painted low-poly 3D, camera at about 45 degrees, light from the upper left,
portrait frame: THE BRASS ORRERY, a terrace landing in a dark observatory tower where a huge copper-and-brass orrery of
planets on long arms slowly turns around a central blacksmith's anvil that glows soft blue-white; star charts are
engraved in thin silver lines into the basalt floor; telescopes lean against the walls; a deep indigo night sky shows
past the parapet. The floor around the anvil stays clear and dark. Matching a dark fantasy foundry world. No text, no
UI.
```

**C3. Yeni düşmanlar: Boşluk Güvesi ve Mercek Avcısı**

```
Enemy design sheet for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, plain
light grey background, same scale, three-quarter front view facing down-left, light from the upper left, readable at
80 pixels tall. Left: THE VOID MOTH, a moth the size of a cat, wings of soot-grey ash with a hole of pure black in each
wing, pale silver dust falling from it, two tiny white eyes; show a flock of four. Right: THE LENS STALKER, a tall thin
figure in a long dark coat stitched with brass rings, its head replaced by a telescope barrel with a glowing
white-gold lens, long fingers holding a brass sextant; a small bright dot of focused light on the ground in front of
it. Dark outlines, clear silhouettes. No text.
```

**D. Boss: Aç Gökbilimci**

```
Boss concept for a 2D top-down action roguelite, painted style matching a dark fantasy foundry world, light from the
upper left, tall portrait frame, plain dark background. THE STARVED ASTRONOMER: a gaunt, very tall astronomer fused to
a giant brass telescope that grows out of his back like a spine; his robe is a faded star chart with most of its stars
burned out; his hands are thin and long, one turning the brass wheel of a great lens; his eyes are bound with ash-grey
cloth, a white-gold glow leaking through. Show him at large size from the front three-quarter view, and a smaller
second view from the top-down game camera (about 45 degrees) at the centre of a round observatory dome: a white-gold
beam (#FFE8A3) from his lens sweeps like a clock hand across the dark floor, a faint pale sector of light just ahead
of it; mauve-grey ash pours in at the bottom edge of the dome. Clear silhouette readable at phone size. No text, no
letters, no numbers.
```

### 5.3 Bana geri ne gönderebilirsin

- **Her istemden beğendiğin 1-2 görsel.** Adları şöyle olabilir: `koro_A1.png`, `koro_B1.png`, `gozlemevi_D2.png`.
- **B planlarının üstüne çiz:** ok, daire, çarpı. Yanına kısa Türkçe not yaz, örneğin "burası daha geniş", "bu şapeli
  sil", "sandık buraya". Planı ızgaraya ben çeviririm; ölçüleri tutturman gerekmez.
- **Beğenmediğin şeyi tek cümleyle yaz:** renk, isim, boss'un görünüşü.
- **ChatGPT yazı koyarsa** "no text" diye tekrar iste. **Zemin fazla parlak gelirse** "darker, calmer floor" ekle.
- **Sonra ne olur:** planları OpenMap ızgarasına çevirip gri kutuyu kurarım, sen telefonda oynarsın. Görseller
  sanat aşamasında takımın kaynağı olur.

---

## 6. Sahibe sorular

1. **Hangi iki harita?** Önerim: **Çarklar Korosu ve Kül Gözlemevi.** Haraç Adaları yedekte kalsın. İsimleri
   değiştirmek istersen burada söyle.
2. **Nereye konsunlar?** Önerim: **Bahçeler'in üstüne kat 4 (Koro) ve kat 5 (Gözlemevi)**, docs/44 sırasıyla.
   Harita seçiminde oraya ulaşınca açılırlar.
3. **Final Swarm nerede olsun?** Önerim: **en tepeye, kat 5'in ardına taşınsın.** Her kapıda Çık zaten var. Kat
   4'ten başlayan bir oturum yaklaşık 12 dakika sürer.
4. **Bu katlarda zıplama olsun mu?** Önerim: **hayır.** Senin kuralın "zindanda zıplama yok". Haritalar zıplamasız
   tasarlanır, kenar (lip) konmaz.
5. **İlk adım bu mu?** Önerim: **evet.** Önce ortak temel ve iki gri kutu (~25 ajan-gün; Warden yedek boss,
   dökümhane düşmanları yeniden boyalı). Sen S23'te oynayınca kendi düşmanlarına, boss'lara ve sanata geçeriz.

---

## 7. Sahibin düzeltmesi (2026-12-06): genişlik ve oynanış avlu gibi

Sahip: "oynanış ve genişlik bağlamında bizim map'e benzesin." Uzun nef ve dar kule bu isteğe uymuyor. İki harita
avlunun ölçüsünde (yaklaşık 44 x 36 birim) ve avlunun oynanışıyla yeniden kuruluyor: geniş, açık bir zemin; ortadaki
bir yapının çevresinde dolaşıp sürüyü sürüklemek; kenarlarda salon bölgeleri; girişte Forge, kuzeyde kapı. Fark, şekil
ve kata özel tek kuraldan geliyor.

| | Avlu (bugün) | Çarklar Korosu (yeni) | Kül Gözlemevi (yeni) |
|---|---|---|---|
| Şekil | Elmas platform, ortada lav çukuru, adalar | Sekizgen salon, ortada çan çukuru, çevresinde 8 sütun | Tam genişlikte üç teras, güneyden kuzeye yükselen |
| Ortadaki yapı | Lav çukuru (7 sn'de bir patlar) | Çan (12 sn'de bir çalar, dalga merkezden duvarlara yayılır) | Gözlemevi kubbesi kuzeyde (boss odası) |
| Kural | Çukurdan uzak dur | Dalga gelince bir sütunun arkasına (gölge şeridine) geç | Kül belli aralıklarla alt terası basar, sonra çekilir; kesik çizgi bir sonraki seviyeyi gösterir |
| Salon bölgeleri | 4 bölge | 4 şapel (batı, doğu, kuzeybatı, kuzeydoğu) | Her terasta yan bölgeler |

İlk sayılar (simülasyon ölçecek): çan dalgası 12 sn'de bir, 1,5 sn uyarı, saniyede 12 birim yayılır, kahramana %10,
düşmana %40. Kül alt terası yaklaşık 40 sn'de bir, 15 sn basar; katın son dakikasında orta terasın kenarına da çıkar.

Atmosfer görselleri malzeme ve ışık için geçerli. Yerleşim yeni üstten planlardan kurulacak
(2026-12-06_chatgpt_gorsel_sirasi_TR.md, adım 2 ve 3). Avlu ölçüsünde oldukları için ortak temel adımı daha da
ucuzlar: salonlar, Forge ve kapı avludaki gibi kenarlarda duruyor.

## 8. Çizimler (2026-12-06): yerleşim onaylı

Şablon (`images/2026-12-06_yeni_haritalar_sablon.png`) üzerinden çizilen iki plan, oyun içi görünümüyle birlikte:
`images/2026-12-06_carklar_korosu_plan.webp` ve `images/2026-12-06_kul_gozlemevi_plan.webp`. İkisi de şablona uyuyor
ve oyunun bugünkü kamerası, kahramanı ve düşmanlarıyla çizilmiş.

- **Kapalı salonlar.** İki harita da duvarlarla çevrili iç mekân. Avlu ise açık, havada duran bir platform. Bu kontrast
  korunacak: farkı artırıyor. Güney (kameraya bakan) duvarlar alçak; oyuncuyu saklamamalı.
- **Çarklar Korosu.** Sütun gölgeleri sütundan duvara kadar uzanan dar ışınlar. Ses gölgesi olarak mantıklı; güvenli
  alanın uzunluğu ve dalganın hasarı simülasyonda ayarlanacak. Düşman girişleri: duvarlardaki parmaklıklı açıklıklar.
- **Kül Gözlemevi.** Üç tam genişlikte teras, aralarında üçer merdiven, kuzeyde kapalı kubbe (boss odası), orta
  terasın batısında Forge. Kesik çizgi en alt terasta: külün ilk sınırı.
- **Eksik:** sunaklar (avluda iki tane var); yerleri gri kutuda belirlenecek.

## Kaynaklar

Dış kaynaklar 2026-12-06'da okundu. Çoğu açılıp okundu; [K3] ayrıca ikinci kez açılıp doğrulandı. [K7], [K15], [K18],
[K20] ve [K21] yalnızca arama özetinden ya da docs/62'den.

- [K1] Vampire Survivors wiki, Stages: https://vampire.survivors.wiki/w/Stages
- [K2] Vampire Survivors wiki, Gallo Tower: https://vampire.survivors.wiki/w/Gallo_Tower
- [K3] Vampire Survivors wiki, Cappella Magna: https://vampire.survivors.wiki/w/Cappella_Magna
- [K4] Vampire Survivors wiki, Holy Forbidden: https://vampire.survivors.wiki/w/Holy_Forbidden
- [K5] RogueRanker, Vampire Survivors stages: https://rogueranker.com/vampire-survivors-stages/
- [K6] RogueRanker, Hectic Highway: https://rogueranker.com/hectic-highway-vampire-survivors/
- [K7] Vampire Survivors wiki (fandom), Inlaid Library: https://vampire-survivors.fandom.com/wiki/Inlaid_Library
- [K8] BlueStacks, Vampire Survivors stages guide: https://www.bluestacks.com/blog/game-guides/vampire-survivors/vps-stages-guide-en.html
- [K9] Ed Gorinstein (Supergiant), Hades level design thread, 2020: https://threadreaderapp.com/thread/1311777010239193088
- [K10] Kotaku, "Hades' level design is less random than it seems": https://kotaku.com/hades-level-design-is-less-random-than-it-seems-1845254545
- [K11] Gamepressure, Hades II Rift of Thessaly: https://www.gamepressure.com/hades-2/rift-of-thessaly/zf1147b
- [K12] PC Gamer, Deep Rock Galactic: Survivor: https://pcgamer.com/deep-rock-galactics-first-spin-off-is-out-now-in-early-access-and-its-the-best-autobattler-since-vampire-survivors
- [K13] ESTNN, Deep Rock Galactic: Survivor biomes: https://estnn.com/deep-rock-galactics-survivors-biomes-full-beginners-guide
- [K14] Brotato wiki, Waves: https://brotato.wiki.spellsandguns.com/Waves
- [K15] Survivor.io chapter map types (video description): https://www.youtube.com/watch?v=CLXNNX_Vkys
- [K16] Naavik, "Survivor.io: In Archero's Footsteps": https://naavik.co/deep-dives/survivorio-archeros-footsteps/
- [K17] Game Developer, "Finding the fun: Archero, part 1": https://www.gamedeveloper.com/design/finding-the-fun-archero-part-1---gameplay
- [K18] 20 Minutes Till Dawn wiki, Darkness: https://20minutestilldawn.wiki.gg/wiki/Darkness
- [K19] Spelunky (Classic) wiki, Light: https://spelunky.fandom.com/wiki/Light_(Classic)
- [K20] Prima Games, Halls of Torment levels: https://primagames.com/tips/how-many-levels-are-in-halls-of-torment-answered
- [K21] Gamer Blurb, Megabonk maps: https://gamerblurb.com/articles/megabonk-how-many-maps-guide

İç kaynaklar: `Scripts/Art/FoundryMap.cs`, `IFloorMap.cs`, `Combat/PitEruptionRule.cs`, `Combat/ClimbScaling.cs`,
`Data/Floors/Floor_*.asset`, docs/27, docs/40, docs/44 (1.4-1.8), docs/48, docs/49, docs/50, docs/51, docs/52,
docs/53, docs/62 (2.1, 9.2), docs/64, docs/65 (2.2, 2.5, 3.7, 4.1-4.4).

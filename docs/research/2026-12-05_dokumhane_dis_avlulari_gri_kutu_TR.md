# Dökümhane Dış Avluları · Gri kutu bölüm tasarımı

5 Aralık 2026 · Cryptforge, ilk kat · Kuzey ekranın üstü

**İlk oynanış testi için A — Vinç Yolu.** Oyuncu girişten çıkışa yönünü korurken batıda sandığı görüp kendi isteğiyle ana yoldan ayrılabilir. Aynı kalkış noktasındaki takipçiye karşı en büyük zaman kazancını A verir. B, oyuncunun kesilen merkez yolunu okuyup halka değiştirmesini sınar. C, aynı sandığın daha kısa bir zaman kazancıyla hâlâ uğramaya değer olup olmadığını sınar.

### Üç düzenin ortak dili

- **Koordinatlar.** Hücre merkezleri batıdan doğuya **x = 1…36**, kuzeyden güneye **y = 1…84**. (x; y) yazımı ondalık virgülle karışmayı önler. İlk ASCII satırı kuzeydir. Kotlar oynanış katmanlarıdır. Perspektif ve sanat ölçüye dahil değildir.
- **Değişmeyen yerler.** Güney eşiği E **(18; 81)**, kuzey merdiveni S **(18; 4)**, merdivenin arkasında yükselen dökümhane kulesinin kaidesi **(21; 9)**, sol halkaya uzanan vincin kaidesi **(11; 25)**. Kule ve vinç ASCII’de katı dekor, renkli planda T ve V’dir. Körük gövdesi B, ped P’dir. Demir iskeleler aşağı kenarı, rampa sahanlıklarını ve merdivenin iki yaklaşmasını çerçeveler. Vinç kolu yürüyüş yolunun üstünden geçer.
- **Yol kesiti.** Tipik ana yol ve rampa ızgarada 5 hücre enindedir. Her kenardan 0,25 birim pay ayırınca kahraman merkezi için **4,50 birim** kalır. Bu pay gri kutu varsayımıdır. Örs meydanları en az 7 × 7 hücredir. Her 2,2 yarıçaplı halka pay dahil zemine sığar. Örs, açık sandık, kasa işareti ve ped merkezleri geçilebilir etkileşim noktalarıdır. Katı sanat parçaları yol genişliğinin dışına alınır.
- **Arazi ve savaş.** Her iki yönde yürünebilen rampalar kot değiştirir. v üzerindeki dişler yalnız güneye, aşağı sıçramayı gösterir. Diğer kot duvarlarında tırmanma yoktur. Düşman her yürüyüş bağlantısını kullanır. Oyuncunun yönünü kesmez ve değince hasar vermez. Bu karar, önceki temellerin B ve J bölümlerindeki sıradan teması sıçrayarak aşma tarifini günceller. Hasar, düşmanın saldırısından ya da aktif alanından gelir. Muhafızın işaretine iniş hâlâ tehlikelidir.
- **Sıçrama ve ped.** Serbest joystick’te çift dokunma veya ayardan açılan düğme aynı 2,4 birim sıçramayı üretir. Başlangıç deneyi 1 şarj, inişten sonra 3,0 sn yenilenmedir. Sıradan sıçramaya açılan lav aralığı 1,0 birimdir. Normal sıçramaya en çok 2,0 birim açık boşluk verilir. Körüğün 3,0 birim genişliğindeki ayrı kanalı sabit bir ped geçişidir. Ped 0,30 sn isteyerek üstünde durunca doğuya 7,0 birim taşır. Karşı sahanlık aynı kottadır.
- **Kat akışı.** Örsleri ve sandıkları toplamak isteğe bağlıdır. Muhafız anahtarı erken çıkışı açar. Çan olağan koşuda yaklaşık 2:40’ta merdiveni açar. Salon dalgasını W üzerinde oyuncu başlatır. S’den sonra Forge ve mevcut tam boy boss sahası gelir. Hedef 4:30’luk kat bütçesi savaşları ve seçimleri içerir. Aşağıdaki E→S süreleri yalnız açık kapıya kesintisiz yürüyüştür.
- **Telefon kamerası.** 9 × 25–30 birimlik görüntü merkezden yalnız 4,5 birim sağa ve sola uzanır. Örneğin başlangıçta x=18’den batı kolunun x=5 zemini görünmez. İlk kavşakta zeminde vinç kancası ve körük ızgarası yönleri ayrılır. Kuzeydeki bacanın ışığı ve merdivenin kenar oku uzağı anlatır. Vinç tarafında önce dişli bordür, hemen altında sandığın kapağı görünür. Kalkış ve iniş aynı ekran sütunundadır.
- **Doğma.** H ağızları dış kenardadır. Yalnız kamera dikdörtgeninin her kenardan 1 birim genişletilmiş sınırı dışında kalan H’den bir grup yürüyerek girer. Köşede görünür hâle gelen ağız bekler. Önce eski 7–12 birimlik doğma bandında uygun ağız aranır. Haritanın ortasında iki kenar da daha uzak olabilir. Böyle bir anda uzaktaki görünmeyen ağızdan önceden yola çıkan grup kullanılır; yoksa bir sonraki dalga gecikir. Bu, önceki mesafe bandına bilinçli bir esneklik getirir. Bell sırasında Muhafız ve salon dalgası dahil toplam 30–40 aktif düşman hedeflenir.
- **Ölçüm.** Yürünebilir hücreler birleştirildi, çevreden 0,25 birim içeri alındı. Bu sürekli zemin çokgeninde birbirini gören köşeler ve hedefler arasında Öklid uzunluğuyla en kısa yol hesaplandı. Rampa mesafesi zemine izdüşümüdür, rampa hız çarpanı 1 kabul edildi. Yürüyüşte sıçrama, ped, tek yönlü iniş ve savaş beklemeleri kapalıdır. Bütün yürüyüş süreleri **3,5 birim/sn** ile hesaplanan tasarım ölçümüdür. Unity, gerçek düşman hızları ve S23 kare süreleri bu çalışmada ölçülmedi.

> **Not · R4 rampası bir sütun genişletildi (5 Aralık 2026, lead kararı; docs/65 §4.4, V10).** Oyunda kahraman ve bütün düşmanlar her kenardan 0,6 birim pay bırakır; bu belgenin ölçüleri 0,25 paylıdır. 0,6 payla takipçinin vinç çıkıntısından sandık cebine yürüyüşü üç düzende 17,91 / 16,71 / 16,30 birimdi, yani V10’un 9–16 birimlik sınırının dışındaydı: yol, dudakla cebi rampadan ayıran iki hücre genişliğindeki lav bloğunu dört köşeden dolanıyordu. Lead’in kararıyla her düzende beş hücre lavdan rampaya çevrildi: (9; y−1) … (9; y+3), y iniş dudağının satırı (A’da 38, B’de 42, C’de 46). R4 artık x=9…14; özgün planda x=10…14’tü. Dudak, lav aralığı, cep ve sandık aynı kaldı; lav bloğunun batı sütunu (x=8) cebi rampadan ayırmaya devam ediyor, yeni bir çıkıntı oluşmadı. E→S yürüyüşü, sıçrama ve Muhafız turu değişmedi. Takipçinin yolu 0,6 payla 15,91 / 14,71 / 14,30 birime indi; sandığı açtıktan sonra kazanılan süre 3,35 / 3,00 / 2,89 sn oldu, yani tasarımın 0,25 payla hedeflediği 3,36 / 2,94 / 2,70 sn’ye denk. Aşağıdaki üç ızgara, R4 satırları ve sandık yürüyüşü ölçüleri genişletilmiş hâli gösterir; aynı 0,25 paylı yöntemle yol 15,97 / 14,49 / 13,64 birimden 13,97 / 12,49 / 11,64 birime indi. Gömülü renkli planlar (plan-A/B/C) hâlâ özgün ızgarayı gösterir; genişletilmiş hâlin çizimleri `images/2026-12-05_openmap_A.png`, `_B.png` ve `_C.png`’dir ve değişen beş hücre orada çerçevelidir. Sahip bu değişikliği reddederse tek bir commit geri alınır.

### Plan anahtarı

| İşaret | Anlam | İşaret | Anlam |
|---|---|---|---|
| . / 1 / 2 | Yürünebilir kot 0 / 1 / 2 | R / v | Rampa / güneye tek yönlü aşağı kenar |
| L / # | Lav / duvar veya katı dekor | E / S | Giriş / kuzey merdiveni |
| A / C / X | Öşür Örsü / sandık / kasa | W / ? / P | Salon dalgası / sır / yönlü ped |
| H / K | Kenar doğma cebi / Muhafız durağı | T / V / B | Yalnız renkli şemada kule / vinç / körük |

Nesne işareti altındaki zemini örter. Kotunu nesne tablosu verir. Numaralar ızgarayı bir hücrede tutmak için yalnız şemada ve tablolarda kullanılır. Planlar dosyaya gömülü PNG’lerdir.

| Düzen | E → S yürüyüşü | Saf yürüyüş süresi | Sandığa uçuş / rampa | Sandığı açtıktan sonra kazanılan süre* |
|---|---:|---:|---:|---:|
| A · Vinç Yolu | 82,02 birim | 23,43 sn | 2,40 / 13,97 birim | 2,79 sn |
| B · Kırık Omurga | 85,27 birim | 24,36 sn | 2,40 / 12,49 birim | 2,37 sn |
| C · Çapraz İskele | 83,83 birim | 23,95 sn | 2,40 / 11,64 birim | 2,13 sn |

\* Takipçi ve oyuncu aynı noktadan aynı anda ayrılır. Karşılaştırma için takipçi de 3,5 birim/sn yürür. Uçuş 0,55 sn ve sandığı açış 0,65 sn düşülür. Bu süre kazanımı, başka yönden gelen bir grubun saldırısından korunmayı garanti etmez. Sandık sütunları R4 genişletildikten sonraki 0,25 paylı ölçüdür (özgün planda 15,97 / 14,49 / 13,64 birim ve 3,36 / 2,94 / 2,70 sn); oyundaki 0,6 payla kazanılan süre 3,35 / 3,00 / 2,89 sn’dir (yukarıdaki not).

## A · Vinç Yolu

Güneyde doğuya açılan alt avlu ile batıya ayrılan vinç yolu farklı eşiklerden başlar. Ortadaki düz yol kuzeyde iki merdiven yaklaşımına da bağlanır. Muhafız vinç ve kuzey iskelesi arasında tur atar. Sandığı öğreten ilk kat için en rahat okunan plandır.

Batı halkasının güney dönüşü y=69, üst omurga köprüsü y=31. Doğu halkası y=74 ile y=58 arasında omurgaya döner. Kuzeyde merkez iskelesi iki merdiven kolunu da besler.

![A düzeninin ölçekli renkli planı. Turkuaz çizgi girişten merdivene, turuncu çizgi takipçinin rampadan sandığa yoludur.][plan-A]

### 36 × 84 ASCII ızgara

```text
####################################
#######2222222222222222222222#######
#######2222222222222222222222#######
#######2222222222S22222222222#######
#######2222222222222222222222#######
#######222222222222222222X222#######
#######22222############22222#######
#######22K22############22222#######
######2222222###########22222#######
######222222222222222222222222222222
######222222222222222222222222222222
######222A2222222K22222222222222222H
222222222222222222222222222222222222
222?22222222222222222222222222222222
H222222222222LL22222LLLLLLL22222####
2222K2222222LLL22222LLLLLLL22222####
222222222222LLL22C22LLLLLLL22222####
##222X2LLLLLLLL22222LLLLLLL22222####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLL#LLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##111111111111111111LLLLLLL11111####
##111111111111111K11LLLLLLL11111####
##11K111111111111111LLLLLLL11111####
##111111111111111111LLLLLLL1X111####
##111111111111111111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##11111LRRRRRRLRRRRRLLLLLLLRRRRR####
##vvvvvLRRRRRRLRRRRRRRLLLLLRRRRR####
##LLLLLLRRRRRRLRRRRRRRLLLLLRRRRR####
##..C..LRRRRRRLRRRRRRRLLLLLRRRRR####
##.....LRRRRRRL.......LLLLL.....####
..............LLL.....LLLLL.....####
..........X...LLL.....LLLLL.....####
H...........P.LLL.....LLLLL.....####
..............LLL.....LLLLL.....####
.......LLLLLLLL.......LLLLL.....####
##.....LLLL#LLL.......LLLLL.....####
##.....LLLLLLLL.......LLLLL.....####
##.....LLLLLLLL.....LLLLLLL...W.####
##.....LLLLLLLL.....LLLLLLL.....####
#.......LLLLLLL.....LLLLLLL.....####
#.......LLLLLLL.....LLLLLLL.....####
#.......LLLLLLL.....LLLLLLL.....####
#...A...LLLLLLL.....LLLLLLL.....####
#.......LLLLLLL.....LLLLLL.......###
#.......LLLLLLL.....................
#.......LLLLLLL.....................
##.....LLLLLLLL..............A.....H
##.....LLLLLLLL.....................
##.X...LLLLLLLL.....................
##.....LLLLLLLL.....LLLLLL.......###
##.....LLLLLLLL.....LLLLLLL.....####
##.....LLLLLLLL.....LLLLLLL.....####
##.....LLLLLLLL.....LLLLLLL....X####
##.....LLLLLLLL.....LLLLLLL.....####
##.....LLLLLLLL.....LLLLLLL.....####
....................LLLLLLL.....####
....................LLLLLLL...C.####
H......X............LLLLLLL.....####
....................LLLLLLL.....####
.....................LLLLLL.....####
#######LLLLLLL......................
#######LLLLLLL......................
#######LLLLLLL...A.................H
#######LLLLLLL......................
##############......................
##############.......###############
###############X....################
###############.....################
###############.....################
###############..E..################
###############.....################
###############.....################
####################################
```

### Nesne ve arazi yerleşimi

| Nesne | (x; y) | Kot | Oyundaki işlev |
|---|---|---|---|
| E | (18; 81) | 0 | Güney girişi. Zemindeki çift şerit ilk yol ayrımını gösterir. |
| S | (18; 4) | 2 | Forge ve Dökümhane boss sahasına merdiven. Çan veya Muhafız anahtarıyla açılır. |
| A1 | (18; 74) | 0 | Güney kavşağı. İlk halka seçimi. |
| A2 | (5; 54) | 0 | Alt avluda örs. |
| A3 | (30; 58) | 0 | Orta avluda örs. |
| A4 | (10; 12) | 2 | Kuzey yaklaşmasında son sapma. |
| C1 | (5; 40) | 0 | Alt terasta ücretsiz hızlı sandık. İşaret sandığın etkileşim merkezi; kapağı yol dışında açılır. |
| C2 | (31; 68) | 0 | Halka üzerindeki keşif sandığı. |
| C3 | (18; 17) | 2 | Merdiven yolunda isteğe bağlı sandık. |
| X1 | (16; 78) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X2 | (8; 69) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X3 | (32; 64) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X4 | (4; 60) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X5 | (11; 43) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X6 | (29; 32) | 1 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X7 | (6; 18) | 2 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X8 | (26; 6) | 2 | Kırılabilir kasa; yürüyüş hattının yanında. |
| W | (31; 49) | 0 | İsteğe bağlı salon dalgasını başlatan zemin mührü. |
| ? | (4; 14) | 2 | Soğumuş cüruf nişi. Yürüyerek açılan sır. |
| P | (13; 44) | 0 | Körük pedi. Doğuya 7 birim, aynı kotta (20; 44) iniş. Sandıktan merdiven omurgasına dönüş. |
| H1 | (1; 69) | 0 | Batı servis ağzı; doğuya giriş. |
| H2 | (1; 44) | 0 | Batı servis ağzı; doğuya giriş. |
| H3 | (1; 15) | 2 | Batı servis ağzı; doğuya giriş. |
| H4 | (36; 74) | 0 | Doğu servis ağzı; batıya giriş. |
| H5 | (36; 58) | 0 | Doğu servis ağzı; batıya giriş. |
| H6 | (36; 12) | 2 | Doğu servis ağzı; batıya giriş. |
| K1 | (18; 30) | 1 | Fenerli Muhafızın 1. devriye noktası. |
| K2 | (5; 31) | 1 | Fenerli Muhafızın 2. devriye noktası. |
| K3 | (5; 16) | 2 | Fenerli Muhafızın 3. devriye noktası. |
| K4 | (10; 8) | 2 | Fenerli Muhafızın 4. devriye noktası. |
| K5 | (18; 12) | 2 | Fenerli Muhafızın 5. devriye noktası. |
| Dökümhane kulesi | (21; 9) | — | Katı kaide. Kule alevi kuzeyi gösterir. |
| Vinç kaidesi | (11; 25) | — | Katı kaide. Kanca batı halkasının üstüne sarkar. |
| Körük gövdesi | (12; 47) | — | Katı makine. Nozulu P’nin doğu yönünü işaret eder. |
| İniş dudağı | x=3…7, y=38 | 1 → 0 | Güney kenarı. Aşağıdaki açık lav şeridi y=39. |
| Ped inişi | (20; 44) | 0 | Omurgaya yürüyerek de erişilir. |
| R1 | x=3…7, y=19…22 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R2 | x=16…20, y=19…22 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R3 | x=28…32, y=19…22 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R4 | x=9…14, y=37…41 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. V10 için bir sütun genişletildi (özgün planda x=10…14; bkz. not). |
| R5 | x=16…22, y=37…40 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R6 | x=28…32, y=37…40 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |

### Rota ölçümleri

- **E → S.** En kısa yürüyüş **82,02 birim / 23,43 sn**. Şemadaki turkuaz çizgi bu güzergâhtır.
- **Vinç çıkıntısı → C1.** Kalkış (5; 37,6), iniş (5; 40). Güneye 0,90 birim üst sahanlık + 1,00 birim açık lav + 0,50 birim alt sahanlık = **2,40 birim**. Yalnız aşağı geçilir. Aynı noktalar arasında en kısa yaya yolu **13,97 birim / 3,99 sn** (R4 genişletilmeden önce 15,97 birim / 4,56 sn). Yolun kırıldığı noktalar sırayla (5; 37,6) → (7,25; 36,25) → (8,75; 36,25) → (8,75; 41,75) → (7,25; 41,75) → (5; 40).
- **Sandığı kaptıktan sonra.** C1’den P’ye 9,02 birim yürü, doğu körüğünü kullan, (20; 44) sahanlığından kuzeye dön. Oradan merdivene yürüyüş 45,25 birim. Takipçi C1’e dönerken ham zaman kazancı 3,44 sn, kapak açıldıktan sonra **2,79 sn** (R4 genişletilmeden önce 4,01 / 3,36 sn; oyundaki 0,6 payla 3,35 sn).
- **Muhafız.** K1 → K2 → K3 → K4 → K5 → K1. Bacaklar sırasıyla 13,04 / 15,00 / 9,43 / 8,95 / 18,00 birim. Toplam 64,42 birim. Duraklar arasında şemadaki kesik mor yürüyüş hattını ve rampaları kullanır.

**Örs çıkışları.** Ölçü merkezi terk ederken başlar. Halka sınırı 2,20 birimdedir. Kaçış ağzı, 7 × 7 örs meydanının dışında ilk tam genişlikteki yol kesitinin merkezidir. Eşit en kısa ağızlardan ikisi aşağıda verilmiştir.

| Örs | En yakın kaçış ağzı | Yol / süre | İkinci açık yön |
|---|---|---|---|
| A1 | kuzey (18; 70) | 4,00 birim / 1,14 sn | güney (18; 78), 4,00 birim |
| A2 | kuzey (5; 50) | 4,00 birim / 1,14 sn | güney (5; 58), 4,00 birim |
| A3 | kuzey (30; 54) | 4,00 birim / 1,14 sn | güney (30; 62), 4,00 birim |
| A4 | kuzey (10; 8) | 4,00 birim / 1,14 sn | güney (10; 16), 4,00 birim |

**Merdivenin son iki yaklaşımı.** Batı (10; 15) → (10; 4) → S. Doğu (27; 12) → (27; 4) → S. Bu iki yürüyüş çizgisinin ortak tek hücresi S’dir.

## B · Kırık Omurga

Merkezdeki lav hendeği alt ve üst omurgayı ayırır. Alt omurgayı izleyen oyuncu doğu körüğüne sapar; batı halkasına erken ayrılan oyuncu üst omurgaya vinç tarafından ulaşır. Muhafız doğu bağlantılarını dolaşırken batıdaki ganimet için zaman doğar.

Batıdaki uzun turun giriş bağlantısı y=74, omurgaya geri dönüşü y=28. Doğuda y=62 ve y=52 geçişleri merkezdeki hendeği dolaştırır. Üst sağ köprü y=32’de yeniden rota değiştirmeye izin verir.

![B düzeninin ölçekli renkli planı. Turkuaz çizgi girişten merdivene, turuncu çizgi takipçinin rampadan sandığa yoludur.][plan-B]

### 36 × 84 ASCII ızgara

```text
####################################
#######2222222222222222222222#######
#######2222222222222222222222#######
#######2222222222S22222222222#######
#######2222222222222222222222#######
#######2222222222222222222222#######
#######22222############22222#######
#######2X222############22222#######
#######22222############22222#######
#######22222###########2222222######
22222222222222222222###2222222######
22222222222222222222LLL2222222######
H2222222222222222222LLL222A222######
22222222222222222222LLL2222222222222
22222222222222222222LLL2222222222222
##22222LLLLLLLL22222LLL222222222222H
##22222LLLLLLLL22222LLLL2222?2222222
##RRRRRLLLLLLLLRRRRRLLLLRRRRRRRRRRRR
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLL#LLLL11111LLLLLLL11111####
##111111111111111111LLLLLLL11111####
##111111111111111111LLLLLLL11111####
#1111111111111111111LLLLLLL11111####
#1111111111111111111LLLLLLL11111####
#11111111111111111111111111111X1####
#111A111LLLLLLL11111111111111111####
#1111111LLLLLLL11K11111111111111####
#1111111LLLLLLL11111111111111111####
#1111111LLLLLLL11C11111111111K11####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##111111111111L1X111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##11111LRRRRRRLRRRRRLLLLLLLRRRRR####
##vvvvvLRRRRRRLRRRRRRRLLLLLRRRRR####
##LLLLLLRRRRRRLRRRRRRRLLLLLRRRRR####
##...C.LRRRRRRLRRRRRRRLLLLLRRRRR####
##.....LRRRRRRL.......LLLLL.....####
..............LLL.....LLLLL.....####
...........X..LLL.....LLLLL.....####
H...........P.LLL.....LLLLL.....####
..............LLL.....LLLL.......###
.......LLLLLLLL.....................
##.....LLLL#LLL..K...........K......
##.X...LLLLLLLL..............A.....H
##.....LLLLLLLL.....................
##.....LLLLLLLL.....................
##.....LLLLLLLLLLLLLLLLLLL.......###
##.....LLLLLLLLLLLLLLLLLLLL.....####
##..W..LLLLLLLLLLLLLLLLLLLL.....####
##.....LLLLLLLLLLLLLLLLLLLL..X..####
##.....LLLLLLLLLLLLLLLLLLLL.....####
##.....LLLLLLLL.................####
##.....LLLLLLLL.................####
##.....LLLLLLL..................####
##.....LLLLLLL......................
##.....LLLLLLL......................
##.....LLLLLLL...A.................H
##.....LLLLLLL......................
##..C..LLLLLLL......................
##.....LLLLLLL.......LLLLLL#########
##.....LLLLLLLL.....LLLLLLL#########
##.....LLLLLLLL.....LLLLLLL#########
##.....LLLLLLLL.....LLLLLLL#########
....................LLLLLLL#########
....................################
H.....X.............################
....................################
....................################
###############...X.################
###############.....################
###############.....################
###############.....################
###############..E..################
###############.....################
###############.....################
####################################
```

### Nesne ve arazi yerleşimi

| Nesne | (x; y) | Kot | Oyundaki işlev |
|---|---|---|---|
| E | (18; 81) | 0 | Güney girişi. Zemindeki çift şerit ilk yol ayrımını gösterir. |
| S | (18; 4) | 2 | Forge ve Dökümhane boss sahasına merdiven. Çan veya Muhafız anahtarıyla açılır. |
| A1 | (18; 65) | 0 | Güney kavşağı. İlk halka seçimi. |
| A2 | (30; 52) | 0 | Alt avluda örs. |
| A3 | (5; 31) | 1 | Orta avluda örs. |
| A4 | (27; 13) | 2 | Kuzey yaklaşmasında son sapma. |
| C1 | (6; 44) | 0 | Alt terasta ücretsiz hızlı sandık. İşaret sandığın etkileşim merkezi; kapağı yol dışında açılır. |
| C2 | (5; 67) | 0 | Halka üzerindeki keşif sandığı. |
| C3 | (18; 34) | 1 | Merdiven yolunda isteğe bağlı sandık. |
| X1 | (19; 77) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X2 | (7; 74) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X3 | (30; 58) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X4 | (4; 52) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X5 | (12; 47) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X6 | (17; 37) | 1 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X7 | (31; 30) | 1 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X8 | (9; 8) | 2 | Kırılabilir kasa; yürüyüş hattının yanında. |
| W | (5; 57) | 0 | İsteğe bağlı salon dalgasını başlatan zemin mührü. |
| ? | (29; 17) | 2 | Soğumuş cüruf nişi. Yürüyerek açılan sır. |
| P | (13; 48) | 0 | Körük pedi. Doğuya 7 birim, aynı kotta (20; 48) iniş. Sandıktan merdiven omurgasına dönüş. |
| H1 | (1; 74) | 0 | Batı servis ağzı; doğuya giriş. |
| H2 | (1; 48) | 0 | Batı servis ağzı; doğuya giriş. |
| H3 | (1; 13) | 2 | Batı servis ağzı; doğuya giriş. |
| H4 | (36; 65) | 0 | Doğu servis ağzı; batıya giriş. |
| H5 | (36; 52) | 0 | Doğu servis ağzı; batıya giriş. |
| H6 | (36; 16) | 2 | Doğu servis ağzı; batıya giriş. |
| K1 | (30; 34) | 1 | Fenerli Muhafızın 1. devriye noktası. |
| K2 | (18; 32) | 1 | Fenerli Muhafızın 2. devriye noktası. |
| K3 | (18; 51) | 0 | Fenerli Muhafızın 3. devriye noktası. |
| K4 | (30; 51) | 0 | Fenerli Muhafızın 4. devriye noktası. |
| Dökümhane kulesi | (21; 9) | — | Katı kaide. Kule alevi kuzeyi gösterir. |
| Vinç kaidesi | (11; 25) | — | Katı kaide. Kanca batı halkasının üstüne sarkar. |
| Körük gövdesi | (12; 51) | — | Katı makine. Nozulu P’nin doğu yönünü işaret eder. |
| İniş dudağı | x=3…7, y=42 | 1 → 0 | Güney kenarı. Aşağıdaki açık lav şeridi y=43. |
| Ped inişi | (20; 48) | 0 | Omurgaya yürüyerek de erişilir. |
| R1 | x=3…7, y=18…21 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R2 | x=16…20, y=18…21 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R3 | x=25…36, y=18…21 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R4 | x=9…14, y=41…45 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. V10 için bir sütun genişletildi (özgün planda x=10…14; bkz. not). |
| R5 | x=16…22, y=41…44 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R6 | x=28…32, y=41…44 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |

### Rota ölçümleri

- **E → S.** En kısa yürüyüş **85,27 birim / 24,36 sn**. Şemadaki turkuaz çizgi bu güzergâhtır.
- **Vinç çıkıntısı → C1.** Kalkış (6; 41,6), iniş (6; 44). Güneye 0,90 birim üst sahanlık + 1,00 birim açık lav + 0,50 birim alt sahanlık = **2,40 birim**. Yalnız aşağı geçilir. Aynı noktalar arasında en kısa yaya yolu **12,49 birim / 3,57 sn** (R4 genişletilmeden önce 14,49 birim / 4,14 sn). Yolun kırıldığı noktalar sırayla (6; 41,6) → (7,25; 40,25) → (8,75; 40,25) → (8,75; 45,75) → (7,25; 45,75) → (6; 44).
- **Sandığı kaptıktan sonra.** C1’den P’ye 8,33 birim yürü, doğu körüğünü kullan, (20; 48) sahanlığından kuzeye dön. Oradan merdivene yürüyüş 49,40 birim. Takipçi C1’e dönerken ham zaman kazancı 3,02 sn, kapak açıldıktan sonra **2,37 sn** (R4 genişletilmeden önce 3,59 / 2,94 sn; oyundaki 0,6 payla 3,00 sn).
- **Muhafız.** K1 → K2 → K3 → K4 → K1. Bacaklar sırasıyla 12,17 / 19,00 / 12,00 / 17,00 birim. Toplam 60,17 birim. Duraklar arasında şemadaki kesik mor yürüyüş hattını ve rampaları kullanır.

**Örs çıkışları.** Ölçü merkezi terk ederken başlar. Halka sınırı 2,20 birimdedir. Kaçış ağzı, 7 × 7 örs meydanının dışında ilk tam genişlikteki yol kesitinin merkezidir. Eşit en kısa ağızlardan ikisi aşağıda verilmiştir.

| Örs | En yakın kaçış ağzı | Yol / süre | İkinci açık yön |
|---|---|---|---|
| A1 | kuzey (18; 61) | 4,00 birim / 1,14 sn | güney (18; 69), 4,00 birim |
| A2 | kuzey (30; 48) | 4,00 birim / 1,14 sn | güney (30; 56), 4,00 birim |
| A3 | kuzey (5; 27) | 4,00 birim / 1,14 sn | güney (5; 35), 4,00 birim |
| A4 | kuzey (27; 9) | 4,00 birim / 1,14 sn | güney (27; 17), 4,00 birim |

**Merdivenin son iki yaklaşımı.** Batı (10; 13) → (10; 4) → S. Doğu (27; 16) → (27; 4) → S. Bu iki yürüyüş çizgisinin ortak tek hücresi S’dir.

## C · Çapraz İskele

Girişten bakınca yol doğuya kayar, sonra üst omurgaya geri döner. Batıdaki sandık kenarı yürüyen sürüye en kısa dolanmayı verir. Muhafız güneydoğu halkasında görüldüğü için ilk örste kalmak ile batıya erken açılmak farklı riskler taşır.

Batıdaki uzun turun güney bağlantısı y=68, kuzey köprüsü y=37. Doğu halkası y=73 ile y=60 arasında kapanır. Ortadaki dönüş y=57’de x=22 hattından x=18 hattına geçer.

![C düzeninin ölçekli renkli planı. Turkuaz çizgi girişten merdivene, turuncu çizgi takipçinin rampadan sandığa yoludur.][plan-C]

### 36 × 84 ASCII ızgara

```text
####################################
#######2222222222222222222222#######
#######2222222222222222222222#######
#######2222222222S22222222222#######
#######2222222222222222222222#######
#######2222222222222222222222#######
#######22222############22222#######
#######22222############22222#######
#######22222############2X222#######
######2222222###########22222#######
######2222222LL222222222222222222222
######2222222LL222222222222222222222
######222A222LL22222222222222222222H
2222222222222LL222222222222222222222
2222222222222LL222222222222222222222
H222222222222LL22222LLLLLLL22222####
2222?2222222LLL22222LLLLLLL22222####
222222222222LLL22222LLLLLLL22222####
##22222LLLLLLLL22222LLLLLLL22222####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##RRRRRLLLLLLLLRRRRRLLLLLLLRRRRR####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLL#LLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL1X111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11C11LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLL1111111###
##111X1LLLLLLLL11111LLLLLL1111111###
##11111LLLLLLLL11111LLLLLL1111111###
##111111111111111111LLLLLL111A111###
##111111111111111111LLLLLL1111111###
##111111111111111111LLLLLL1111111###
##111111111111111111LLLLLL1111111###
##111111111111111111LLLLLLL11111####
##11111LLLLLLLL11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##111111111111L11111LLLLLLL11111####
##11111LRRRRRRLRRRRRLLLLLLLRRRRR####
##vvvvvLRRRRRRLRRRRRRRLLLLLRRRRR####
##LLLLLLRRRRRRLRRRRRRRLLLLLRRRRR####
##....CLRRRRRRLRRRRRRRLLLLLRRRRR####
##.....LRRRRRRL.......LLLLL.....####
..............LLL.....LLLLL.....####
..........X...LLL.....LLLLL.....####
H...........P.LLL.....LLLLL.....####
..............LLL.....LLLLL.....####
.......LLLLLLLL.......LLLLL..W..####
##.....LLLL#LLL.........LLL.....####
#..X....LLLLLLL.........LLL.....####
#.......LLLLLLL.........LLL.....####
#.......LLLLLLL.....................
#...A...LLLLLLL.....................
#.......LLLLLLL....................H
#.......LLLLLLL..............K......
#.......LLLLLLL......K..............
##.....LLLLLLLL####.....LLL.....####
##.....LLLLLLLL####.....LLL.....####
##.....LLLLLLLL####.....LLL..C..####
........................LLL.....####
........................LLL.....####
H......X................LLL.....####
........................LLL.....####
.........................LL...X.####
#######LLLLLLLL.....................
#######LLLLLLLL......K..............
#######LLLLLLLL......A.......K.....H
#######LLLLLLLL.....................
#######LLLLLLLL.....................
###############..........###########
###############.....################
###############.X...################
###############.....################
###############.....################
###############..E..################
###############.....################
###############.....################
####################################
```

### Nesne ve arazi yerleşimi

| Nesne | (x; y) | Kot | Oyundaki işlev |
|---|---|---|---|
| E | (18; 81) | 0 | Güney girişi. Zemindeki çift şerit ilk yol ayrımını gösterir. |
| S | (18; 4) | 2 | Forge ve Dökümhane boss sahasına merdiven. Çan veya Muhafız anahtarıyla açılır. |
| A1 | (22; 73) | 0 | Güney kavşağı. İlk halka seçimi. |
| A2 | (5; 59) | 0 | Alt avluda örs. |
| A3 | (30; 35) | 1 | Orta avluda örs. |
| A4 | (10; 13) | 2 | Kuzey yaklaşmasında son sapma. |
| C1 | (7; 48) | 0 | Alt terasta ücretsiz hızlı sandık. İşaret sandığın etkileşim merkezi; kapağı yol dışında açılır. |
| C2 | (30; 65) | 0 | Halka üzerindeki keşif sandığı. |
| C3 | (18; 30) | 1 | Merdiven yolunda isteğe bağlı sandık. |
| X1 | (17; 78) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X2 | (8; 68) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X3 | (31; 70) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X4 | (4; 56) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X5 | (11; 51) | 0 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X6 | (29; 28) | 1 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X7 | (6; 33) | 1 | Kırılabilir kasa; yürüyüş hattının yanında. |
| X8 | (26; 9) | 2 | Kırılabilir kasa; yürüyüş hattının yanında. |
| W | (30; 54) | 0 | İsteğe bağlı salon dalgasını başlatan zemin mührü. |
| ? | (5; 17) | 2 | Soğumuş cüruf nişi. Yürüyerek açılan sır. |
| P | (13; 52) | 0 | Körük pedi. Doğuya 7 birim, aynı kotta (20; 52) iniş. Sandıktan merdiven omurgasına dönüş. |
| H1 | (1; 68) | 0 | Batı servis ağzı; doğuya giriş. |
| H2 | (1; 52) | 0 | Batı servis ağzı; doğuya giriş. |
| H3 | (1; 16) | 2 | Batı servis ağzı; doğuya giriş. |
| H4 | (36; 73) | 0 | Doğu servis ağzı; batıya giriş. |
| H5 | (36; 60) | 0 | Doğu servis ağzı; batıya giriş. |
| H6 | (36; 13) | 2 | Doğu servis ağzı; batıya giriş. |
| K1 | (30; 61) | 0 | Fenerli Muhafızın 1. devriye noktası. |
| K2 | (22; 62) | 0 | Fenerli Muhafızın 2. devriye noktası. |
| K3 | (22; 72) | 0 | Fenerli Muhafızın 3. devriye noktası. |
| K4 | (30; 73) | 0 | Fenerli Muhafızın 4. devriye noktası. |
| Dökümhane kulesi | (21; 9) | — | Katı kaide. Kule alevi kuzeyi gösterir. |
| Vinç kaidesi | (11; 25) | — | Katı kaide. Kanca batı halkasının üstüne sarkar. |
| Körük gövdesi | (12; 55) | — | Katı makine. Nozulu P’nin doğu yönünü işaret eder. |
| İniş dudağı | x=3…7, y=46 | 1 → 0 | Güney kenarı. Aşağıdaki açık lav şeridi y=47. |
| Ped inişi | (20; 52) | 0 | Omurgaya yürüyerek de erişilir. |
| R1 | x=3…7, y=20…23 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R2 | x=16…20, y=20…23 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R3 | x=28…32, y=20…23 | 1 ↔ 2 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R4 | x=9…14, y=45…49 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. V10 için bir sütun genişletildi (özgün planda x=10…14; bkz. not). |
| R5 | x=16…22, y=45…48 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |
| R6 | x=28…32, y=45…48 | 0 ↔ 1 | R hücrelerinin dış sınırı. Yokuş kuzeye çıkar. |

### Rota ölçümleri

- **E → S.** En kısa yürüyüş **83,83 birim / 23,95 sn**. Şemadaki turkuaz çizgi bu güzergâhtır.
- **Vinç çıkıntısı → C1.** Kalkış (7; 45,6), iniş (7; 48). Güneye 0,90 birim üst sahanlık + 1,00 birim açık lav + 0,50 birim alt sahanlık = **2,40 birim**. Yalnız aşağı geçilir. Aynı noktalar arasında en kısa yaya yolu **11,64 birim / 3,33 sn** (R4 genişletilmeden önce 13,64 birim / 3,90 sn). Yolun kırıldığı noktalar sırayla (7; 45,6) → (7,25; 44,25) → (8,75; 44,25) → (8,75; 49,75) → (7,25; 49,75) → (7; 48).
- **Sandığı kaptıktan sonra.** C1’den P’ye 7,94 birim yürü, doğu körüğünü kullan, (20; 52) sahanlığından kuzeye dön. Oradan merdivene yürüyüş 54,73 birim. Takipçi C1’e dönerken ham zaman kazancı 2,78 sn, kapak açıldıktan sonra **2,13 sn** (R4 genişletilmeden önce 3,35 / 2,70 sn; oyundaki 0,6 payla 2,89 sn).
- **Muhafız.** K1 → K2 → K3 → K4 → K1. Bacaklar sırasıyla 8,06 / 10,00 / 8,06 / 12,00 birim. Toplam 38,12 birim. Duraklar arasında şemadaki kesik mor yürüyüş hattını ve rampaları kullanır.

**Örs çıkışları.** Ölçü merkezi terk ederken başlar. Halka sınırı 2,20 birimdedir. Kaçış ağzı, 7 × 7 örs meydanının dışında ilk tam genişlikteki yol kesitinin merkezidir. Eşit en kısa ağızlardan ikisi aşağıda verilmiştir.

| Örs | En yakın kaçış ağzı | Yol / süre | İkinci açık yön |
|---|---|---|---|
| A1 | kuzey (22; 69) | 4,00 birim / 1,14 sn | batı (18; 73), 4,00 birim |
| A2 | kuzey (5; 55) | 4,00 birim / 1,14 sn | güney (5; 63), 4,00 birim |
| A3 | kuzey (30; 31) | 4,00 birim / 1,14 sn | güney (30; 39), 4,00 birim |
| A4 | kuzey (10; 9) | 4,00 birim / 1,14 sn | güney (10; 17), 4,00 birim |

**Merdivenin son iki yaklaşımı.** Batı (10; 16) → (10; 4) → S. Doğu (27; 13) → (27; 4) → S. Bu iki yürüyüş çizgisinin ortak tek hücresi S’dir.

## Kontrol listesi ve ilk telefon denemesi

| Ölçüt | A | B | C | Kontrol yöntemi |
|---|---|---|---|---|
| Her hedefe yürüyerek gidilip geri dönülüyor | ✓ | ✓ | ✓ | Zıplama, tek yönlü iniş ve ped kapalıyken E’den her yürünebilir hücreye komşu zeminle erişim. S dahil tüm hedef merkezlerinde ayrıca 0,25 paylı sürekli zemin kontrolü. |
| Güvenli balkon bulunmuyor | ✓ | ✓ | ✓ | Bütün üst teraslar aynı çift yönlü yürüyüş ağına bağlı. Farklı kotta komşu geçilebilir hücreler yalnız rampada birleşiyor. Takipçi C1’e iki kot arasında rampa üzerinden ulaşıyor. |
| S’ye iki bağımsız son yaklaşım var | ✓ | ✓ | ✓ | Batı ve doğu son yaklaşımlarının hücre kesişimi yalnız merdiven. |
| Sandık düzeni menzil ve dolanma sınırında | ✓ | ✓ | ✓ | Aynı uçlar, 2,40 birim sıçrama, 1,00 birim açık lav, 10–16 birim yaya dönüşü. |
| 4 örs, 3 sandık, 8 kasa, 1 salon, 1 sır, 1 ped, 6 kenar cebi ve tek Muhafız | ✓ | ✓ | ✓ | ASCII işaretleri sayıldı. K işaretleri aynı Muhafızın durakları. Her örs halkasının tamamı yürünebilir alanda. |

**A’da ilk deneme.** Bir oyuncuya yalnız “sandığı alıp merdivene çık” denir. Oyuncu bordürü gördüğünde alt sahanlığı okuyabiliyor mu, ilk atlayışta sandığa iniyor mu, kapağı açtıktan sonra körüğün doğuya gittiğini anlıyor mu? Sonra aynı yol sıçrama kapalıyken tekrar yürünür. İki denemede de ilk takipçinin C1’e geliş zamanı ile sandığın açılma zamanı kaydedilir. Sürünün yakına gelmesi kendi başına hasar sayılmaz. İşaretli saldırı başlar veya iniş alanını kaplarsa ayrıca kaydedilir.

B’de oyuncunun merkez hendeğinde durduğu süre, C’de ise kısa dolanma yüzünden sandıktan vazgeçip geçmediği karşılaştırılır. Son cihaz testi iki kahramanla, 9 birim sabit en ve hem 25 hem 30 birim kamera boyunda yapılır. Kenar ceplerinin gerçekten görüntü dışında kalması, 30–40 düşmanın rampaları kullanması ve S23’te Bell anındaki kare süresi burada doğrulanacak başlıklardır.


[plan-A]: images/2026-12-05_outworks_plan-A.png

[plan-B]: images/2026-12-05_outworks_plan-B.png

[plan-C]: images/2026-12-05_outworks_plan-C.png

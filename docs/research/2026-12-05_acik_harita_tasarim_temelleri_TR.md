# Cryptforge · Açık harita tasarım temelleri

5 Aralık 2026 · Tasarım kararı: 1B, 2B, 3B, 4A, 5B, 6A, 7B, 8B. İlk oynanabilir dünya Dökümhane Dış Avluları. Hedef deneyim: **Sürüyü sol halkaya çek, alt terasa sıçra, sandığı kap ve onlar rampayı dönerken merdivene yetiş.** Aynı sıçrayışla sıradan düşmanların arkasına geçebilirsin. Muhafızın işaretli ateşine inersen yanarsın.

**Sayıları okuma anahtarı.** Aksi belirtilmedikçe önce başlangıç ayarı, parantezde prototipte taranacak aralık verilir. Sabit kullanıcı kararları, ölçülmüş geçmiş sonuçlar, kaynak verileri ve aritmetik sonuçlar ayar aralığı değildir. Bütün mesafeler yürünebilir zemin üzerindedir. Üç katta da yürüyüş **3,5 birim/sn** (2,5 × 1,4). Kamera **9 × 25–30 birim** görür. Dolayısıyla bir ekran enini geçmek **2,57 sn**, boyunu geçmek **7,14–8,57 sn** sürer. Yerleşim kararları en kısa düz çizgiyle, oynanış süresi ise engeller ve dövüş dahil gerçek güzergâhla ölçülür.

## A. Bir katın akışı

| Olağan ilk kat · örnek saat | Oyuncunun verdiği karar | Başlangıç bütçesi ve nedeni |
|---|---|---|
| 0:00–0:30 | Çatallanmadan önce örsü, rampayı ve uzaktaki merdiven ışığını görür. Solda ganimet, sağda güvenli çıkış yolu. | Tanışma 30 sn (20–35). İlk sapmanın sonucunu bir ekran içinde göstermek yön öğretir. |
| 0:30–1:30 | İlk kartını kullanır, örsü savunur veya fenerli Muhafızın izini sürer. | 60 sn (45–70). Silah tercihi rotayı etkilesin: yakın dövüşçü dar geçidi, alan hasarı kuran oyuncu geniş halkayı kullanabilsin. |
| 1:30–2:40 | İkinci halkayı dolaşır, kestirmeden sandığa iner veya anahtarla erken çıkar. | Çan başlangıçta 2:40 (2:25–2:55). P0a’daki 1:45 küçük avlu içindi. Yeni süre uzak bir hedef seçip geri dönmeye yer açar. |
| 2:40–3:05 | Çan çalar, merdiven açılır. Kimi hemen kaçar, kimi son sandığa sapar. | Olağan kaçış 25 sn (15–35). İsteğe bağlı uzun sapma olağan rotaya **toplam** 35 sn (30–45) ekler, çanı durdurmaz. |
| 3:05–3:20 | Merdivenden boss sahasına çıkar, girişte Forge kararını verir, boss ilk saldırısını gösterir. | Geçiş ve hazırlık 15 sn (8–20). Forge'u pas geçen oyuncu hemen savaşabilmeli. |
| 3:20–4:30 | Boss’un alan hareketini okuyup mevcut haritada savaşır, ardından çıkış veya tırmanışı seçer. | Savaş ve kontrol noktası 70 sn (55–85). Süreyi sırf doldurmak için kapı bekletilmez. |

**Toplam kontrolü.** Merkez bütçe 160 + 25 + 15 + 70 = **270 sn**. Üç olağan kat ve mevcut yaklaşık 65 sn’lik tepe sürüsü **14:35** eder. Bir uzun sapmayla yaklaşık 15:10, üç kez 45 sn sapmayla 16:50 olur. Hedef **tipik tam koşu 13–16 dk**; her ödülü toplayan koşu için sert kesme kullanılmaz. Seçim ekranında beklenen gerçek süreyi aktif savaş saatinden ayrı raporla. Mobil oturum hedefini oyuncunun yaşadığı toplam süreyle değerlendir.

**Boss’a varış gücü.** Üç salonun XP ve altın bütçesi açık alana taşınır. Aynı kahraman, zorluk, başlangıç katı ve tohumda bugün boss kapısına gelen oyuncunun seviye, can yüzdesi, birikmiş altın ve ana silah gelişimini temel al. Medyan seviye farkı hedefi 0 (kabul ±1–2 seviye), medyan can farkı 0 (±3–5 yüzde puanı). Canın alt çeyreği ile boss’a erişemeden ölenleri ayrıca incele. Erken anahtar rotası olağan rotadan az XP verebilir; isteğe bağlı sandığın da karşılığı olmalı. Rotaya göre ayrı sonuç yayımla. Önce sürünün XP payını, sonra örs/sandık sıklığını ayarla; boss canını ilk denge aracı yapma. docs/62 §12’deki %40 sürü XP payı yalnızca eski salonların da bulunduğu deneyin ayarıdır.

## B. Çift dokunuşla zıplama ve hareket

**Serbest joystick sözleşmesi.** HUD dışındaki ilk temas kendi olduğu yerde joystick’i kurar. Parmağı kaldırınca yürüyüş hemen durur. Son yön kısa süre hatırlanır, kahraman parmak havadayken yürütülmez. Böylece koşarken hassas bir lav kenarında durabilirsin.

| Girdi | İlk ayar (deneme aralığı) | Oyundaki sonuç |
|---|---|---|
| Birinci dokunuş | Basış–bırakış en çok 130 ms (100–160). Parmak yolu en çok 8 dp (6–12). | Temas boyunca bu sınırı aşan bir sürükleme, başladığı noktaya dönse bile tap sayılmaz. Önceki yürüyüş sürüklemesinin bırakılması birinci tap değildir. |
| İki tap arası | İlk bırakıştan ikinci basışa en çok 200 ms (160–250). İki basış merkezinin uzaklığı en çok 32 dp (24–40). | Düğmesiz alanın herhangi bir yerinde çalışır. Ayrı bölgelerde iki hızlı joystick kurmak zıplatmaz. Piksel yerine yoğunluktan bağımsız ekran mesafesi kullanılır. |
| İkinci dokunuş | İkinci temas başlangıcında 35 ms (20–50) kararlılık penceresi. Bu pencerede aynı 8 dp sürükleme sınırı. | Kısa ikinci tap en çok 130 ms (100–160). İkinci temas daha uzun tutulursa yalnızca başlangıcı tap olarak tanınır; devamı aynı parmakla joystick’tir. Kararlılık sonunda veya geçerli kısa bırakışta **bir kez** kalkış. Bırakışta tekrar zıplama yok. |
| Yön ve iptal | Son yürüyüş yönünü 450 ms (350–600) sakla. | Süre geçtiyse dururken çift tap dikey yerinde sıçratır. Hareket ederken son yönü kullanır. İlk parmak hiç kalkmadan yapılan zikzaklar, iki parmaklı temas, HUD/skill dokunuşu, kart seçimi, duraklatma ve sahne geçişi bekleyen tapı siler. Cooldown sırasında girilen komut sonradan çalışmaz. |

**Erişilebilirlik.** Ayarlarda “Zıplama düğmesi” açılabilir. Açık dünyada sağ veya sol alt tarafta yaklaşık 52 dp (48–60) dokunma alanı kullanır. Oyuncu hareket alanındaki çift tapı açık tutabilir veya yalnız düğmeyi seçebilir. Düğme son yürüyüş yönüyle aynı sıçrayışı kullanır. Zindanda iki giriş de devre dışıdır ve düğme gizlenir. Açık dünyada ikonun çevresi yeniden doldukça bir sonraki sıçramanın hazır oluşu okunur.

**Yay ve risk.** Başlangıçta tek şarj (deneme: 1–2), inişten itibaren 3,0 sn yenilenme (2,5–4). Uçuş 0,55 sn (0,45–0,65), yatay menzil 2,4 birim (2,0–2,8), görsel tepe 0,8 birim (0,6–1,0). Örneğin 2,4 / 0,55 ≈ 4,36 birim/sn yatay uçuş hızıdır; bu hız inişle biter. Havada yön en çok 25° (15–35°) düzeltilir. Normal silah ritmi sürer. Shield Rush ile havada ikinci bir hareket başlatılmaz; Ilya da aynı geçitlere ulaşır. İnişten sonra sürüklenen parmak varsa yürüyüş hemen döner, yoksa durulur.

- Sıradan düşman gövdesi ve temas hasarı yalnız havadayken aşılır. Mermi, Muhafız darbesi ve aktif alan işareti kahramanın zemindeki gölge konumunda çözülür. İnişte dokunulmazlık verilmez. Keeper’ın ateşi erken işaretlenmişse içine iniş hasar verir.
- Kalkışta hedefte zemin yoksa son geçerli **aynı taraftaki** basış noktasında kal, kenarı kısa bir toz işaretiyle göster, şarj harcama. Duvarın veya geniş çukurun öte yanına otomatik taşıma yok. Geçerli inişe sonradan düşman girerse oyuncuyu güvenli bölgeye ışınlama; normal temas ve ayrışma devam eder. Tek yönlü alçak çıkıntıda sıçrama aşağı rotayı açar, yukarı dönüş rampadandır.
- Gölge ayakta kalır, gövde yükselir, kamera zemini takip eder. İlk gri kutuda mevcut sekiz yön karesiyle **0 yeni kare**; gölge daralması ve iniş tozu yeterlilik testine girer. Sanat geçişinde tek hava pozu = **2 × 8 × 1 = 16** yeni kare; kalkış/hava/iniş ayrıysa **48**. İlk sanat bütçesi 16 (16–48). Silahı ayrıca her yönde yeniden çizmek gerekirse bu hesabın üstüne çıkar.
- İlk sürümde ortak sıçrama, rampa ve isteyerek kullanılan yönlü ped yeterli. Ped uzun engelde 7 birim (6–9) taşır, merkezde 0,30 sn (0,22–0,40) durarak çalışır; yürürken tetiklenmez, Bell’de açık kalır. İkinci zıplama, elle kayma, bunny hop ve biriken hız ilk sürüm dışında. Sonradan tek bir biyomda sabit hedefli halat veya kısa süzülme denenebilir. Kritik rota kalıcı hareket tome’una veya özel kahramana bağlanmaz.

## C. Harita biçimi ve yön bulma

Gri kutu için izdüşümün yatay/dikey zemin eksenlerinde **36 × 84 birim** (32–42 × 72–96) başlangıç zarfı öneriyorum. Bu, merkez ayarda **4 ekran eni × 2,8–3,36 ekran boyu**. Engelsiz en geçişi 10,3 sn, boy geçişi 24 sn. Üç dakikaya yakın oynanışı sağlayan şey yürüme mesafesini şişirmek değil; sürü, örs, sandık ve rotadan vazgeçme kararlarıdır. Merdivene doğrudan yürünüp çan orada bekleniyorsa boyutu artırmadan önce hedef dağılımını düzelt.

**İki halka.** Güney eşiğinden iki yana çıkılır. Sol halkada yukarı çıkan servis rampası, alt sandığa bakan çıkıntı ve vinç görünür. Sağ halkada daha açık bir meydan, örs ve dönüş rampası vardır. Halkalar ortada buluşur ve kuzeydeki merdivene ikinci bir geçişle bağlanır. Ana yollar 4,5 birim (3,5–5,5) genişlikte olur. Her zorunlu hedefe yürüyerek erişilir. Gizli sandığa zıplamak yolu kısaltır; sırra girmemek katı kilitlemez.

**Sürü–kenar–sandık testi.** Sol çıkıntıdan sandık yanına atlama 2,4 birim; yürüyen takipçi yaklaşık 12 birim (10–16) rampadan döner. Eşit hızda kıyas için 12 / 3,5 − 0,55 ≈ **2,9 sn** avantaj. Sandığı açmak 0,65 sn (0,4–0,9) sürerse çıkış için yaklaşık 2,2 sn kalır. Bu yalnız geometrik tahmin; gerçek düşman hızları ve farklı yönlerden gelen sürülerle hedef avantaj 2,5 sn (1,5–4). Kenarı kaçıran oyuncu rampadan dönebilir. Düşmanı bekleten kalıcı güvenli balkon oluşmamalı.

**Okunurluk.** Üst kenarda aydınlık bordür, alt yüzde gölge, rampada zemine gömülü yön çizgisi kullan. Güvenli iniş cebi yaklaşık 2 birim çapında (1,6–2,5) olur; tehdit işareti bu işaretten daha baskın çizilir. Merdiven ışığı ve oku baştan görünür. En çok 3 kenar işareti (2–4), öncelik merdiven, seçili hedef, yakındaki fırsat. Çakışan aynı ikon birleşir. İlk sürümde sürekli mini harita yerine iki halkayı temsil eden ayırt edici siluetler kullan. Yön bulma testini geçemezse duraklatmada basit rota krokisi aç.

**Üretim ve biyom.** El yapımı kavşak, iniş, rampa ve geçiş parçalarından 3 doğrulanmış bağlantı düzeniyle (2–4) başla. Oyuncu vinç veya kapının anlamını öğrenir, her seferinde aynı sırada örs bulmaz. Dökümhane geniş lav yarığı ve körük pediyle “atla veya dolan” öğretir. Vaults için öneri kısa buz şeridinde işaretli kayma çıkışı; normal zeminde bırakınca hemen durma kuralını bozma. Gardens için öneri yaklaşınca açılıp kapanan kök geçidi ve alternatif sarmaşık rampası. Her biyomda başta 1 özgün arazi etkileşimi (1–2) yeterli.

## D. Hedefler, sürü ve ekonomi

| İçerik | Başlangıç (tarama aralığı) | Karar ve denge |
|---|---|---|
| Öşür Örsü | 4 adet (3–6), halka yarıçapı 2,2 (1,8–2,5), dolum 5 sn (4–6), dışarıda yarı hızda çözülme (%35–65) | Oyuncu halka içinde dolaşabilmeli. Ödül mevcut üçlü kart seçimi. Tam kapasitede yeni baskı yaratmak için mevcut sürüyü yönlendir. |
| Muhafız | 1 (1–2), ilk görünüş 45 sn (35–60), tipik çatışma 20 sn (14–26) | Feneri ve devriye yolu okunur. Anahtar + sınırlı ganimet verir. Grunt Captain veya biyoma uygun Cinder Bloom gibi elitler burada ya da isteğe bağlı mücadelede kullanılır. |
| Sandık ve kırılabilir | 3 sandık (2–4), 8 kasa (5–12) | Kestirme sandığı serbest ve ücretsiz. Kasalar küçük XP/altın kümeleri verir; tek tek kasa taramak boss’a yürümekten sürekli daha kârlı olmamalı. |
| İsteğe bağlı mücadele ve sır | 1 salon dalgası (0–2), 1 sır (0–2) | Dalgayı oyuncu başlatır. Sandık veya alternatif kart verir. Risk örsü, mıknatıs örsü ya da tüccar daha sonra aynı fırsat yuvasında dönüşümlü denenir. Tüccar başlangıçta 0 (0–1), fiyat deneyi o ana kadarki tipik koşu altınının %20’si (%15–30). |

İlk 30 sn’de 12 aktif düşman (8–16), orta bölümde 25 (20–30), Bell’de 36 (30–40) hedefle. **40 toplam aktif tavanına** Muhafız, refakatçi ve etkinlik düşmanları da dahildir. Doğum uzaklığı mevcut 7–12 birim bandında; dikeyde bu bant ekrana girebildiği için görünür zeminde sessiz belirme yasak. Yandan yürüyerek giriş veya işaretli giriş cebi kullan. Bell baskısının yaklaşık %30’u (%20–40) merdiven tarafındaki yaklaşmalardan gelsin. Tek güvenli iniş cebini veya iki kaçış yolunu birden kapatma. Sıradan sürü rampaları takip eder; ilk sürümde zıplayan takipçi yok.

Üç salonun mevcut medyan toplam XP’sini 100 kabul ederek ilk dağılım **%65 sürü / %25 hedef / %10 keşif** (sırasıyla %55–75 / %15–35 / %5–15; seçilen dağılım toplam 100). Kart ayrıca güç veriyorsa XP’yi ikinci kez ödüllendirme. Benzer şekilde kat başına çıkarılabilir altın hedefi eski medyanın %100’ü (%90–110). Muhafız, sır ve eski salon dalgasını aynı koşuda yapanların P90 gelirini ayrıca ölç. Bell sonrasında sınırsız XP/altın çiftçiliği oluşursa ilk değişken ödül verimidir. Extract yalnız boss sonundadır.

## E. Merdiven, geçiş ve yaşayan boss odası

Anahtar alınınca veya çan çalınca aynı merdiven açılır. Işık kapalıyken sabit, açıkken yukarı akar. Basamakta 0,7 sn (0,5–1,0) durunca geçilir; istemsiz geçişi önlemek için işaret önce dolar. Forge seçimi girişte sunulur. Zıplama simgesi söner, ilk karşılaşmada kısa “Zindanda zemini kullan” ipucu görünür. Boss oyuna giriş köprüsünden yaklaşırken bile görünür veya ilk alan işaretini verir; avlunun öbür ucuna yürümek karşılaşmayı başlatma şartı olmaz.

| Boss | Tam haritanın savaşa katılması | Kaçışın adil kalması |
|---|---|---|
| Forge Warden | Çukurun havalandırma ağı sırayla kenarları ısıtır, vinç yükü zemine düşeceği alanı gölgeyle bildirir. Warden merkezden çalışma alanına baskı kurdukça köprü, vinç ve kapı önü dönüşümlü dövüş alanı olur. | Vinç darbesi 1,5 sn (1,2–2,0) önce işaretlenir. Sığınmak için çukurun üzerinden atlamak gerekmez. |
| Glass Regent | Kapıdan başlayıp avlu ve köprüye uzanan cıva şeritleri, çukurun iki yanından dönüşümlü geçer. Vinç ayağı veya taş payanda hat kıran bir siper olur. | Şerit öncesi zeminde akış 1,6 sn (1,3–2,2). Yürüme yoluyla erişilebilir açıklık hedefi 3 birim (2,5–4); oyuncunun bulunduğu yerden bu açıklığa mesafe ayrıca sınanır. |
| Rootmother Myrr | Kökler çukur kenarından raylara, vinç kaidesine ve kapı yoluna yayılır. Bir kol kapanırken önceki kol çözülür; güvenli taraf değişince savaş avlu boyunca taşınır. | Yeni kök 1,8 sn (1,4–2,4) önceden zemini çatlatır. Köprüde veya ölü uçta başlayan kahramana en az bir yürünebilir kaçış bırakılır. |

Boss alanının tamamı kullanılabilir; aynı anda tamamı tehlikeli olmaz. Başlangıçta yaklaşık 15 sn’de bir (12–22) savaşın ağırlığı komşu bölgeye kayar. Kaçış testi **gerçek yürüyüş mesafesi ≤ 3,5 × (uyarı süresi − tepki payı)**. Örneğin 1,5 sn uyarıdan 0,35 sn (0,25–0,5) tepki payı çıkınca yol en çok 4,0 birimdir. Çukur çevresinde kuş uçuşu mesafe bu testi karşılamaz. Boss takibi veya uzaktan baskısı oyuncuya erişmeli. Koşuda en az 2 bölgenin (2–3) anlamlı kullanımı gözlenmeli; bölgeyi ziyaret etmeyi zorunlu görev yapma.

## F. Tekrar oynanabilirlik ve ilerleme

Her tohumda bağlantı düzeni, örs dağılımı, Muhafız devriyesi ve sandık yönü birlikte seçilir. Bir turda sol dönüş sandık kestirmesiyken diğerinde sağda mücadele örsü belirir. Kritik merdiven her düzen için yürüyerek erişilebilir. Kalıcı açılım başlangıçta yeni bir rota işareti veya farklı ödül seçeneği olabilir; temel sıçrama iki kahramana da ilk girişte verilir. +0…+9 ve efsun ekonomisine yeni zorunlu para birimi eklenmez.

Forged önce ayarlanır. Tempered, Inferno ve Abyssal mevcut ölçeklemeyle tekrar ölçülür. Sonraki deneyde aynı anda yalnız bir yapısal zorluk değişkeni dene; örneğin üst kademede Bell’i 10 sn (5–15) erkene almak. Alt katı geçerek üst başlangıcı açma ve derin başlangıçtaki telafi seviyeleri korunur.

**İlk yayında harita seçimi:** Dökümhane kartında **“Dış Avlular → Forge Warden”**, kısa açıklamada “Açık keşif · çift dokunarak zıpla” yazsın. Diğer kartlarda **“Quicksilver Vaults · Salon rotası”** ve **“Gloam Gardens · Salon rotası”**, altlarında “Üç salon → Forge → elit → kat boss’u” yazsın. Oyuncu Kat 1’den devam edince merdiven geçişinde de “Sıradaki: Vaults · Salon rotası” görsün. Doğrudan Kat 2/3’ten başlayanlar mevcut başlangıç güçleriyle bu rotaya girer. Kartta kilit, beta veya yakında etiketi kullanmak oynanabilir katı kapalı gibi gösterebilir. İlgili açık dünya tamamlandığında o kartın rota tarifi değiştirilir.

## G. Referans analizi ve doğrulama sınırı

Aşağıdaki kaynakların web kontrol tarihi **5 Aralık 2026**. “Doğrulandı” ifadesinin yanında kaynağın türü verilmiştir. Topluluk verisi geçen satırlar ilgili sürümle sınırlıdır. Son sütun Cryptforge için tasarım varsayımıdır.

| Konu | Durum ve kaynak | Bizim kararımız |
|---|---|---|
| Megabonk’un çekirdeği ve harita boyutu | **Doğrulandı, geliştirici mağazası:** üretilen haritalar, ganimet ve giderek güçlenen sürüler. Çıkış 18 Eylül 2025. **Varsayım:** güvenilir, birim ölçeği tanımlı fiziksel en/boy karşılaştırması bulunamadı. [Steam](https://store.steampowered.com/app/3405340/Megabonk/) | Boyutu PC ekranından ölçeklemek yerine bir sandık sapmasının saniye maliyetiyle seç. |
| Süre ve Final Swarm | **Doğrulandı, sürüme bağlı topluluk veri incelemesi:** Forest/Desert için 10/9/8 dk etap saatleri, Graveyard için ayrı süre; final sürüsünün baskısı zamanla artıyor. [Harita tabloları](https://bonk.wiki/maps.html) · [Kaynağın sürüm ve yöntem notu](https://bonk.wiki/) | Kat çanını kısa bir çıkış baskısı, kule tepesini ayrı doruk olarak tut. Aynı finali üç kez oynatma. |
| Sunaklar, sandık ve tüccar | **Doğrulandı, topluluk verisi:** şarj, mıknatıs, mücadele ve boss laneti gibi farklı etkileşimler; açılan sandık sayısıyla değişen fiyat ve Shady Guy teklifleri var. [Ekonomi tabloları](https://bonk.wiki/economy.html) · [Yerleşim sınırları](https://bonk.wiki/faq.html) | Örs konumsal risk, sandık kestirme ödülü olsun. İlk sürümde sandığı ücretsiz tutmak koşu altınının Forge ve Extract değerini korur. |
| Sıçrama, kayma ve momentum | **Doğrulandı, topluluk:** engebeli zeminde hareket, zıplama ve ilave zıplamalar var. Kayma ve art arda sıçrama oyuncu rehberlerinde tarif ediliyor. **Varsayım:** bu tekniklerin kendi başına sürekli hız kazandırdığı ve aynı girdilerin mobilde iyi hissettireceği. Rehberlerin hızlanma açıklamaları ayrışıyor. [Hareket özeti](https://bonk.wiki/game.html) · [Hız rehberi](https://steamcommunity.com/sharedfiles/filedetails/?id=3580446535) · [Diğer oyuncu rehberi](https://steamcommunity.com/sharedfiles/filedetails/?id=3575226808) | Araziden zaman kazanmayı al. Aynı başparmağa seri tap, sürekli kayma ve üç skill yükünü birlikte verme. |
| Survivor.io | **Doğrulandı, yayıncı:** tek elle harita temizleme ve aşamalı düşman baskısı mağaza tanımında yer alıyor. [Google Play](https://play.google.com/store/apps/details?id=com.dxx.firenow) | Sürekli sürükleme ana eylem olsun. Örs ve sandık için ek etkileşim düğmesi gerekmesin. |
| Archero 2 | **Doğrulandı, yayıncı:** farklı aşama tasarımları ve geri sayımlı hayatta kalma modu var. [Google Play](https://play.google.com/store/apps/details?id=com.xq.archeroii) | Çanı görünür yap. Her eski salonu zorunlu aşama olarak yeniden eklemek bu projenin rota seçimini daraltır. |
| Vampire Survivors mobil | **Doğrulandı, yayıncı ve topluluk:** mobil sürümde otomatik saldırı çevresinde konumlanma ve aşamaya özgü yer etkileşimleri bulunuyor. [Mobil mağaza](https://play.google.com/store/apps/details?id=com.poncle.vampiresurvivors) · [Aşama etkileşimleri](https://vampire.survivors.wiki/w/Stage) | Bir arazi işaretini oyuncunun geri dönmek isteyeceği hedef yap. Telefonun kenarını kalıcı ikon dizisine dönüştürme. |
| Soul Knight | **Doğrulandı, yayıncı:** mobil zindan nişancısı, tek veya birlikte oynanan hızlı çatışmalar ve farklı kahramanlar. [Google Play](https://play.google.com/store/apps/details?id=com.ChillyRoom.DungeonShooter) | Kapı eşiğini tempo değişimi olarak kullan. Üç katı aynı dövüş alanının renk değişimine indirgeme. |

## H. Riskler ve erken uyarılar

| Risk | Gözlem ve ilk müdahale |
|---|---|
| Yanlış sıçrama veya hareketin takılması | Hızlı yön değiştirme, joystick’i yeniden kurma ve art arda skill kullanımını ayrı say. Hedef 100 sıradan manevrada en çok 1 yanlış sıçrama (0–2); amaçlanan sıçramada ilk denemede başarı %90 (%85–95). Önce tap mesafesini ve zaman penceresini ayarla. |
| Kamera yaklaşan tehlikeyi saklıyor | Oyuncu inerken gerçekte nereye bastığını görebilmeli. Gölgeyi lav ve buz üzerinde ayrı test et. İşaretli alan ve eşya aynı yerdeyse tehlike önde okunmalı. |
| S23’te akıcılık veya ısınma | Referans 60 fps, 16,7 ms kare bütçesi. Docs/62’nin S23 kontrolü p95 ≤20 ms. Tasarım hedefi p95 18 ms (16,7–20), p99 30 ms (25–33). Bell + teras değişimi + 30–40 aktif düşmanda yaklaşık 15 dk (13–20) oyna. Geçişte ve soğuk ilk zıplamada en kötü kareyi ayrıca kaydet. Önce görünmeyen dekor, parçacık ve rota yenileme maliyetini azalt. |
| Zayıf oyuncu boss’a eksik veya fazla güçlü geliyor | Yalnızca tamamlayanlara bakmak yanıltır. Muhafızı atlayan, uzun sapmaya giden ve merdiveni bekleyenleri ayrı raporla. Ölüm yeri, can, XP ve ödül/dk dağılımını birlikte oku. |
| Animasyon ve üç biyom üretimi büyüyor | İlk oynanabilir testte iki kahramanı aynı hareket kurallarıyla dene. 16 yeni pozun faydası düşükse önce gölge/iniş işaretini iyileştir. Dökümhane onay almadan iki yeni arazi setinin üretimine geçme. |

## I. Aşamalı plan ve kabul ölçütleri

1. **P0a ek deneyi · mevcut avlu.** Serbest joystick sıçramasını, isteğe bağlı düğmeyi ve bir işaretli iniş tehlikesini dene. Her kahramanla yaklaşık 20 kasıtlı sıçrama (15–30) ve 100 normal manevra (80–120). Sağ/sol elle ve farklı ekran yoğunluklarında H’deki girdi hedefini ara. Bir oyuncu “neden hasar aldım?” sorusuna “ateşli yere indim” diyebilmeli. Mevcut P0a görselleri rota okunurluğu için başlangıçtır, yeni kontrolün cihaz kanıtı değildir.
2. **P0b · Dökümhane gri kutusu.** İki halka, aşağı kenar, rampa, sandık, Muhafız, Bell ve gerçek boss alanını baştan sona bağla. Eski ve yeni sürümü aynı tohumlarla, iki kahramanla, dikkatli/beceriksiz/ilk kart/duran pilotlarla karşılaştır; ayrıca otomatik çiftçilik pilotuyla sömürü ara. İlk tarama 200 tohum (100–300), ardından bağımsız bir doğrulama bloğu; iki kahraman × dört pilot × 200 tohum = varyant başına 1.600 koşu. docs/56’nın yürürlükteki eşikleri önceliklidir. Köprüde sıkışan sürüleri, Bell’den sonra merdiveni terk etmeyen oyuncuları ve her tohumda iki halkadan yürüyerek çıkılabildiğini kontrol et.
3. **P1 · ilk sürüm.** Sanat, ses ve HUD eklenince aynı ölçümü yenile. Tipik kat yaklaşık 4:30 (4:10–4:50), tipik tam tırmanış 13–16 dk, boss giriş gücü A’daki bant içinde. Gerçek S23’te özellikle vinç altından sıçrama ve Bell kaçışı H’deki kare sürelerini karşılamalı. Sahip, yönlendirme almadan iki hedef anı da oynayıp “bu sandık için tekrar risk alırım” diyebilmeli. Doğrudan 2. ve 3. kat başlangıcını ve Kat 1’den salon rotasına geçişi ayrı dene.
4. **P2 · Vaults ve Gardens.** Her biyom için bir özgün hareket özelliği, bir tam alan boss düzeni. Regent şeridi ve Myrr kökünden **iki kahramanla yürüyerek** çıkışı ölç. Derin başlangıcı hem tek kat hem tam tırmanış verisiyle kıyasla; telafi seviyelerini yalnız ölçüm ihtiyaç gösterirse değiştir. Düşük/orta sınıf gerçek Android cihazı için ayrı profil al.

**P0a’nın dersi:** docs/62 §12’de küçük avludaki 910 Bell girişinde ölüm görülmemişti. Bu, yeni çanı daha öldürücü yapma hedefi değildir. Önce merdivene kaçış süresini, oyuncunun gerçekten terk ettiği ödülü ve kullandığı alternatif yolu ölç. Aynı raporda zayıf pilotların bazı kazanımları temel dengeden ayrılıyor. Eski deneyde iyi çıkan toplam süre, yeni geniş dünya ve kaldırılan salonlar için otomatik onay sayılmaz.

## J. Sahip kararları ve kalan tasarım tercihleri

| Karar | Seçilen yön | Tasarımdaki karşılığı |
|---|---|---|
| 1B · Yayın | İlk sürümde açık Dökümhane | Vaults ve Gardens seçilebilir salon rotası olarak açıkça tanıtılır. |
| 2B · Süre | Olağan 4:30, isteğe bağlı 30–45 sn | Tüm ganimeti almak ile hızlı çıkmak farklı rotalardır. |
| 3B · Şekil | Birbirine bağlanan iki halka | Sol çıkıntı–alt sandık–merdiven güzergâhı ilk kabul sahnesidir. |
| 4A · Girdi | Serbest joystick alanında çift dokunma | Parmağı kaldırınca durulur, yön hafızası ve isteğe bağlı düğme vardır. |
| 5B · Hasar | Sıradan teması aş, işaret ve mermiden hasar al | Tek şarjlı başlangıç, inişten sonra bekleme. |
| 6A · Çıkış | Bell herkese, anahtar erken çıkmak isteyene | Zayıf oyuncu için zorunlu Keeper savaşı yoktur. |
| 7B · Salonlar | Salonlar isteğe bağlı mücadele, Forge ve boss doğrudan | Boss bütün mevcut sahaya baskı kurar. Elit açık dünyada değer kazanır. |
| 8B · Değişkenlik | El yapımı parçalarla sınırlı tohumlu düzenler | Sabit simgeler, değişken bağlantı ve hedefler. |

**docs/62 ile açık farklar.** §2’deki 2,5 birim/sn yerine üç katta 3,5 kullanıldı. Otomatik kısa atlama yerini çift dokunuşa bıraktı; isteğe bağlı uzun ped ayrı işlevde kaldı. Uzun teras şeridi iki dolaşım halkasına dönüştü. §1’deki salonları dünyaya taşıma fikri korunuyor; §12’de gerçekten denenmiş “açık bölüm + üç salon” sırası kaldırılıyor. Zorunlu elit ön odası yerine tam sahaya yayılan boss seçildi. Kasım’daki yayın sonrası tam dünya kararından farklı olarak ilk sürümde bir açık biyom var. 1:45 P0a çanı ve 3:30 eski kapı kilidi yeni haritanın kabul koşulu değildir.

**Sonraki sahip kararları prototip görüldüğünde verilebilir.** (i) Sıçrama fazla güvenliyse ilk tercih süreyi uzatmak (3→4 sn); alternatif menzili azaltmak. (ii) Çan kaçışı telaşsızsa ilk tercih merdivene iki farklı yaklaşma oluşturmak; alternatif sürü baskısını artırmak. (iii) Oyuncular halkaları karıştırıyorsa önce vinç, ışık ve yön işaretlerini güçlendirmek; alternatif duraklatma krokisi. Bunlar işe başlama önkoşulu değildir. İki ana sahne tek başparmakla okunup keyif verdiğinde sanat ve diğer biyomlar için karar verilir.

**Proje dayanağı:** 5 Aralık tarihli sahip brifi ve hız düzeltmesi; handoff içindeki docs-62 (§1–§2, §12 ve §12.9), docs-40 (araştırma ve kaynak sınırları), üç katın genel/oyun içi görüntüleri ile P0a örs, Muhafız, ped, Bell ve merdiven görüntüleri. Önerilen açık dünya ve boss alanı değerleri yeni ölçüm sonuçları değildir.

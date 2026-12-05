# Tasarım brifi: her katın altına Megabonk tarzı açık harita, mevcut haritalar boss odası (2026-12-05)

> Bu brifi, aynı klasördeki dosyalarla birlikte ChatGPT'ye (Astra) ver. Ondan istenen, aşağıdaki "İstenen çıktı"
> bölümündeki **tasarım temelleri dokümanı**. Kod istemiyoruz. Sonucu (dokümanı ve varsa ekleri) bu projeye geri
> getirdiğinde, Claude (Opus/Fable) onu mevcut kodla, simülasyonla ve ölçümle karşılaştırıp uygulama planına çevirecek.
> Bir öneri mevcut bir dokümanla çelişiyorsa, ChatGPT bunu açıkça yazsın.

## 1. Oyun (kısa bağlam)

- **Cryptforge:** Android için dikey (portrait) bir roguelite, kalabalık düşmanlarla geçen "survivor" türü. İlk hedef
  Türkiye pazarı. Hedef cihaz Samsung Galaxy S23; daha zayıf telefonlarda da akıcı olmalı.
- **Motor:** Unity 6 (6000.0 LTS), Built-in Render Pipeline, eski uGUI arayüzü. Tek geliştirici artı yapay zekâ kod
  ajanları (Claude).
- **Kontrol:** tek başparmakla sanal joystick (yalnızca hareket). Silahlar kendiliğinden saldırır. Her kahramanın 3
  yetenek (skill) butonu var. Şu an zıplama butonu yok.
- **Kamera:** yukarıdan bakan, ortografik. Ekran genişliğinde **9 dünya birimi** görünür. Zemin yarım yükseklikte
  çiziliyor (y × 0,5), bu yüzden dikey telefonda yukarı doğru **25-30 birim** görünür; ekranın yukarısı yanlarına göre
  yaklaşık 3 kat daha uzağı gösterir. Kahraman üç katta da **3,5 birim/sn** yürür (temel 2,5 × dökümhane bölgesinin 1,4 çarpanı;
  docs/62 2,5 der, o sayı eski salonun): ekranın genişliği yaklaşık 2,6 sn, yüksekliği 7-8,5 sn yürüme. Joystick
  serbesttir: düğme olmayan herhangi bir yere basılan parmak çubuk olur, parmak kalkınca kahraman durur. Sürü kahramanın 7-12 birim ötesinden gelir.
- **Koşu (Tırmanış / Ascent):** 3 kat ve en üstte Final Swarm. Her kat bir boss ile biter:
  - Kat 1: Dökümhane (Ember Halls, lav ve demir). Boss: Forge Warden.
  - Kat 2: Quicksilver Vaults (buz ve cıva). Boss: Glass Regent.
  - Kat 3: Gloam Gardens (karanlık bahçe). Boss: Rootmother Myrr.

  Üç katın haritası bugün büyük ölçüde **aynı yerleşimin** (avlu, lav çukuru, vinç, kapı) üç farklı teması; sahibin
  "her oda aynı" eleştirisi buradan geliyor.
  Bugün bir kat yaklaşık **4:30**, bütün tırmanış **13-16 dakika**. Kat sonunda oyuncu ya altınını alıp çıkar (Extract)
  ya da bir üst kata çıkar.
- **Kahramanlar:**
  - **Vanguard:** kılıç ve kalkan. Skilleri Forge Burst, Iron Resolve, Shield Rush (kısa bir hamle).
  - **Ilya (Cinder Arcanist):** asa. Skilleri Crucible Vent, Flame Sigil, Cinder Ward.
- **İlerleme:**
  - koşu içinde: seviye atlayınca 3 kart (silah, tome, yükseltme), 3 silah yuvası, relicler;
  - kalıcı: Örs'te ekipman (basma +0..+9, efsun satırları);
  - zorluk kademeleri: Forged, Tempered, Inferno, Abyssal;
  - harita seçimi: hangi kattan başlanacağı.
- **Kalabalık ve performans:** S23'te ekranda 30-40 aktif düşman. Ölçüm: 60 fps, kare başına 16,7 ms.
- **Denge kuralı (docs/56):** her oynanış değişikliği, dört oyuncu tipiyle (beceriksiz, dikkatli, ilk kartı seçen,
  duran) binlerce koşuluk bir simülasyonda ölçülüyor ve bir eşiği geçmesi gerekiyor. Bu yüzden tasarım **sayılarla**
  verilmeli: saniye, birim, adet ve yüzde.
- **Görseller:** ortamlar düşük poligonlu 3D ve boyalı dokular. Karakterler ve düşmanlar **8 yönlü, önceden render
  edilmiş sprite kareleri** (Blender'da). Zıplama gibi her yeni hareket, her kahraman için 8 yönde yeni animasyon
  kareleri demek; maliyeti yüksek.

## 2. Şimdiye kadar yapılanlar

- **docs/40:** Megabonk araştırma raporu (Ekim 2026).
- **docs/62:** açık dünya önerisi (22 Kasım 2026). Her kat için şu üç bölüm önerilmişti:
  - Megabonk tarzı bir **dünya**;
  - sürünün yükseldiği **Bell** anı;
  - bugünkü el yapımı haritanın **sanctum** (boss bölümü) olarak kullanılması.

  Önerinin aşamaları ve 22 Kasım kararları:
  - P0a: mekanik denemesi;
  - P0b: 1. kat için gri kutu dünya;
  - P1: 1. katın çizimleri;
  - P2: diğer katlar;
  - kararlar: otomatik zıplama, dünya "3 salona ek olarak" gelir, tam dünya ilk yayından sonra.

  Bu kararların bir kısmı aşağıdaki yeni kararlarla değişti.
- **P0a (yapıldı, geliştirici ayarının arkasında):** mevcut Dökümhane avlusunda küçük bir deneme. İçeriği:
  - 3 **Tithe Anvil** (ele geçirilen sunak: halkanın içinde 5 sn kal, ödül al);
  - dolaşan bir mini boss olan **Keeper** (yenince anahtar düşer ve çıkış erken açılır);
  - lav çukurunun üstünden geçiren **otomatik zıplama pedleri**;
  - 1:45'te çalan **Bell** (sürü yükselir);
  - çıkış olarak **Ascent Stair**;
  - ekran kenarında hedefleri gösteren oklar.

  Ölçülen sonuç: kat 4:20-4:34, tırmanış 13:47-14:34. Ekran görüntüleri klasörde (`p0a-*.png`).

## 3. Sahibin yeni kararları (2026-12-05): bunlar sabit

1. **Mevcut el yapımı haritalar** (Dökümhane, Quicksilver Vaults, Gloam Gardens) her katın **boss odası** olur
   ("zindan").
2. Her katın **altına yeni, Megabonk tarzı, geniş bir açık harita** gelir. Katın asıl oyunu burada geçer, sonra boss
   odasına çıkılır (tırmanış kurgusu ile uyumlu).
3. Açık haritada kahraman **ekrana çift dokununca zıplar.** Başka hareket yetenekleri de eklenebilir. **Zindanda ve boss
   odasında zıplama yok.**
4. **PvP ilk sürümden sonraya** kaldı; bu brifin konusu değil.

22 Kasım'daki "otomatik zıplama, yeni giriş yok" kararının yerini 3. madde alıyor. Bugünkü 3 salonun (hall) ne olacağı
açık bir soru: kalkabilirler, kısalabilirler ya da boss odasının öncesine taşınabilirler. ChatGPT bir öneri yapsın.

## 4. İstenen çıktı: "Açık harita tasarım temelleri" dokümanı

Türkçe, Markdown, numaralı başlıklarla. Her öneri bir **gerekçe** ve mümkünse **sayı** ile verilsin. Başka oyunlar
hakkındaki iddialar **kaynaklı** olsun ve "doğrulandı" ya da "varsayım" diye işaretlensin.

### A. Bir katın akışı
- Dakika dakika akış: açık harita, geçiş, boss odası. Kat ve toplam tırmanış süresi için hedef: bugünkü 4:30 ve 13-16
  dakika korunsun mu, uzasın mı? Öneri ve gerekçe.
- Bugünkü haritanın hangi kısımları boss odası olarak kalır (Forge, elite, gate boss)? 3 salon ne olur?
- Boss'a **beklenen güçte** varmak (seviye ve can). Açık harita, kahramanı boss'a bugünkü kat kadar güçlü getirmeli;
  yoksa bütün boss dengesi yeniden kurulur. Bu nasıl sağlanır?

### B. Zıplama (çift dokunuş) ve hareket
- **Giriş:** başparmak joystickteyken çift dokunuş nerede algılanır: joystickin üstünde mi, ekranın boş yerinde mi,
  ikinci parmakla mı? Yanlışlıkla tetiklenme ve skill butonlarıyla çakışma nasıl önlenir? İsteyen için tek dokunuşluk bir
  zıplama butonu seçeneği olmalı mı?
- **Fizik ve his:**
  - süre, yükseklik ve menzil (birim olarak);
  - havada yön kontrolü;
  - bekleme süresi ya da şarj sayısı;
  - havadayken hasar alınır mı (dokunulmazlık penceresi), iniş nasıl olur;
  - yukarıdan bakan kamerada yükseklik nasıl okunur (gölge, ölçek, toz).
- **Ne işe yarar:**
  - çukur ve boşlukların üstünden geçmek;
  - sürünün arasından ya da üstünden kaçmak;
  - kısa yollar ve yüksek yerler;
  - gizli ödüller.

  Düşmanlar zıplayabilir ya da takip edebilir mi?
- **Megabonk'un hareketinin mobil dikey uyarlaması:** zıplama, çift zıplama, kayma (slide), bunny hop, hız birikimi.
  Hangisi tek başparmakla çalışır, hangisi çalışmaz?
- **Diğer hareket yetenekleri:** atılma (dash), kayma, tırmanma, süzülme, pedler, ip/zipline gibi. Hangileri ilk sürüme,
  hangileri sonraya? Kahramana özel mi olurlar, yoksa yükseltme veya tome ile mi açılırlar?
- **Zindanda neden yok, yerine ne var:** boss odalarında zıplamanın olmaması boss mekaniklerini nasıl korur?
- **Animasyon maliyeti:** 2 kahraman × 8 yön için en az kaç kare gerekir? Gölge ve ölçek hilesiyle kare sayısı
  azaltılabilir mi?

### C. Haritanın yapısı
- **Boyut:** ekran sayısı olarak (bir ekran 9 × 25-30 birim) ve yürüme süresi olarak.
- **Şekil:** dikey uzun bir şerit mi (tırmanış kurgusu ve kamera bunu destekler), geniş bir alan mı, karışık mı?
- **Yükseklik:** teraslar, rampalar, tek yönlü kenarlar. Yukarıdan bakan kamerada nasıl okunur?
- **Yön bulma:** mini harita, kenar okları, işaret noktaları (landmark).
- **Üretim yöntemi:** el yapımı parçaların her koşuda karıştırılması mı, prosedürel üretim mi? (docs/62'nin önerisi:
  parçalar el yapımı, sıralamaları her koşuda karışık.)
- **3 biyomun farkı:** lav, buz ve bahçe. Biyoma özel hareket etkileşimleri (buzda kayma, bahçede sarmaşık, lavda pedler
  gibi).

### D. Haritanın içeriği
- **Hedefler:** sunaklar ve türleri, Keeper ya da gezen elitler, sandıklar, kırılabilir nesneler, olaylar (event),
  tüccar, sırlar.
- **Sürü kuralları:** yoğunluk (30-40 aktif sınırı içinde), düşmanların nereden doğduğu, zamanla nasıl arttığı,
  zıplamanın sürüyle ilişkisi.
- **Ekonomi:** ödül, deneyim (XP) ve altın dengesi.

### E. Geçiş ve boss odası
- Boss odasına geçiş nasıl olur (portal ya da merdiven)? Ne zaman açılır: süreyle mi, görevle mi, anahtarla mı?
- Boss odalarında çeşitlilik: her katta önce bir mini boss, sonra boss mu? Zindanın kendine özel kuralları.

### F. Tekrar oynanabilirlik ve ilerleme
- Koşudan koşuya ne değişir?
- Kalıcı açılımlar (örneğin yeni hareket yetenekleri).
- Zorluk kademeleri ve harita seçimiyle (2. kattan başlama) ilişkisi.

### G. Referans analizi
- **Megabonk:** harita boyutu, süre, sunak türleri, hareket, Final Swarm, tüccar, sandık ekonomisi.
- **Mobil örnekler:** Survivor.io, Archero 2, Vampire Survivors (mobil), Soul Knight ve benzerleri. Hareket ve harita
  hissi açısından ne alınır, ne alınmaz?
- Kaynaklı ve tarihli olsun.

### H. Riskler
- Tek başparmakla okunabilirlik.
- Daha büyük harita ve 30-40 düşmanla performans.
- Animasyon maliyeti.
- Denge.
- Kapsam (tek geliştirici ve yapay zekâ ajanları).

### I. Aşamalı plan
- Gri kutu prototip (önce mevcut P0a'ya çift dokunuşla zıplama), sonra ilk katın açık haritası, sonra diğer katlar.
- Her aşama için "başarılı sayılır" ölçütü (örnek: kat süresi, boss'a varıştaki seviye, S23'te kare süresi, sahibin
  "eğlenceli" onayı).

### J. Sahibe sorular
- Karar gerektiren noktaların listesi. Her biri için 2-3 seçenek ve bir öneri.

## 5. Klasördeki dosyalar

| Dosya | Ne |
|---|---|
| `00_BRIEF.md` | bu brif |
| `docs-62_OPEN_WORLD_FLOOR_PROPOSAL.md` | açık dünya önerisi ve P0a'nın ölçümleri (en önemli dosya) |
| `docs-40_MEGABONK_RESEARCH_REPORT.md` | Megabonk araştırması |
| `docs-57_HERO_SKILLS.md` | kahraman skilleri (Shield Rush gibi hareket skilleri zıplamayla etkileşir) |
| `docs-53_MAP_CHOICE.md` | harita seçimi (hangi kattan başlanır) |
| `docs-47_DESCENT_LENGTH_RESEARCH.md` | kat ve tırmanış süresi araştırması |
| `docs-49_ICE_MAP_ART_DIRECTION.md`, `docs-51_GLOAM_GARDENS_ART_DIRECTION.md` | 2. ve 3. katın görsel yönü |
| `docs-44_LORE_BIBLE.md` | hikâye ve dünya (isteğe bağlı okuma) |
| `floor1-*.png`, `floor2-*.png`, `floor3-*.png` | bugünkü üç haritanın tamamı ve oyun içi görünümü (bunlar boss odası olacak) |
| `p0a-*.png` | P0a denemesinden ekranlar (sunak, Keeper, ped, Bell, merdiven) |
| `horde-arrival.gif` | sürünün gelişi, oyun hissi |

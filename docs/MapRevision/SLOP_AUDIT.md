# Slop Denetimi — 23 Amiral Harita

Tarih: 2026-11-24. Yöntem: `MapAuditShots` (PlayMode, Explicit) her modu amiral haritasında 8 botla oynattı, oyun kamerasından ve HUD ile birlikte 3, 12 ve 24. saniyelerde görüntü aldı, sonra haritanın ışık değerlerini ölçtü.
- Görüntüler: `Recordings/MapRevision/_audit/`. Kontak sayfaları: `Recordings/MapRevision/_sheets/`.
- Ölçümler: `_audit/lighting_audit.txt`.

**Sınırlamalar**
- **Dyno:** kamera `Camera.main` değil, kendi dyno kamerası. Bu yüzden görüntüler sadece gökyüzünü gösteriyor; Dyno görsel olarak denetlenemedi (Faz 7'de kendi kamerasıyla yapılacak).
- **Gece Avı:** görüntüler yaratığın bekleme fazına denk geldi. Ekran bilerek karartılıyor olabilir, ama 24. saniyede de görüntü neredeyse siyah.
- **Tek oyun:** her harita sadece bir oyunda, tek bir kamera açısından görüldü. Bulgular "oyun kamerasından ilk izlenim" düzeyinde.

## 1. Haritalar arası tutarsızlık (en büyük slop kaynağı)

Postprocess zaten tek elden yönetiliyor (`PartyAtmosphere`: ACES, bloom 0, kontrast 10, doygunluk 20; üstünde `ModeGrading`). Tutarsızlığın kaynağı **ışık, sis ve zemin malzemesi**: haritaların yaklaşık 15'i bunları kendisi ve birbirinden bağımsız ayarlıyor.

| Harita | Güneş rengi × şiddet | Güneş açısı (eğim, yön) | Sis yoğunluğu | Not |
|---|---|---|---|---|
| Yüzen Pazar | #FFEBC7 ×1.60 | 30°, 302° | 0.0026 | |
| Sirk Çadırı | #7380CC ×0.06 | 70°, 30° | 0.0055 | iç mekân; sahne ışığı 60 lokal ışıktan |
| Plaj Kupası | #FFF0D1 ×1.35 | 62°, 210° | 0.0011 | |
| Grand Prix | taban ×1.35 | 42°, 325° | 0.0012 | taban görünüm |
| Bomba Fabrikası | taban ×1.35 | 42°, 325° | 0.0012 | taban görünüm |
| Askeri Poligon | #FFF5DB ×1.60 | **74°**, 325° | 0.0011 | öğle güneşi: gölge yok, düz |
| Kapadokya | #FFCC99 ×1.55 | 26°, 40° | 0.0012 | |
| Korsan Koyu | #FFB56E ×**1.70** | **17°**, 295° | 0.0022 | |
| Kolezyum | taban ×**1.85** | 66°, 328° | 0.0011 | aşırı parlak |
| Turnuva Meydanı | taban ×1.70 | 54°, 322° | 0.0011 | |
| Mısır Tarlası | #FFD194 ×1.55 | 24°, 300° | lineer 8–28 m | üstten kamera, sis gerekçeli |
| Savana | #FFA357 ×**1.85** | **15°**, 155° | 0.0016 | tek renk turuncu |
| Holi Festivali | #FFBD7A ×1.35 | 26°, 62° | **0.0032** | turuncu filtre, pus |
| Saat Kulesi | #FFCC8F ×1.45 | 24°, 20° | 0.0018 | turuncu |
| Cam Sera | #FFF5D6 ×1.55 | 62°, 320° | 0.0014 | |
| Yarışma Stüdyosu | #FFF7EB ×1.25 | 62°, 25° | 0.0016 (lacivert) | iç mekân |
| Lanetli Köy | güneş 0 | – | **0.0200** | neredeyse simsiyah |
| İstanbul Mah. | #FFB875 ×1.30 | 22°, 58° | 0.0013 | 204 lokal ışık |
| AVM Otoparkı | #FFB87A ×**2.00** | 16°, 325° | kapalı | kendi Volume'ü ve gökyüzü var (baked) |
| Lale Bahçeleri | #FFEDC7 ×1.40 | 34°, 308° | 0.0014 | |
| Liman (Drift) | taban ×1.35 | 42°, 325° | 0.0012 | taban görünüm |
| Retrowave | #FF8F75 ×0.95 | 14°, 180° | 0.0007 | neon, gerekçeli |
| Dyno | taban | – | – | denetlenemedi |

Çıkan sonuçlar:
- **Güneş şiddeti** 0.95 ile 2.0 arasında değişiyor. 1.6'nın üstündekiler (Kolezyum, Savana, Korsan, Turnuva, Otopark) açık zeminlerde patlıyor; arabalar zeminden ayrılmıyor.
- **Güneş eğimi** 14° ile 74° arasında. 74° (Poligon) neredeyse gölgesiz ve düz; 15–17° (Savana, Korsan) her şeyi turuncuya boyuyor.
- **Güneşin yönü** her haritada farklı. Bu tek başına sorun değil, ama gölgelerin oyun kamerasına göre konumunu belirleyen bir kural yok.
- **Golden hour fazla kullanılmış:** turuncu tonlu 8 harita var (Kapadokya, Korsan, Savana, Holi, Saat Kulesi, İstanbul, Otopark, Pazar). Oyunun yarısı aynı turuncu filtreden görünüyor.
- **Sis yoğunluğu** 0.0007 ile 0.02 arasında. 0.003'ün üstü gündüz haritasında pus etkisi yapıyor (Holi, Pazar).

## 2. Harita harita bulgular (etki sırasıyla)

Format: **gözlem → oyuna etkisi → öneri.**

### Sahne haritaları

**Plaj Kupası (Futbol)**
1. Ekranın %70'i neredeyse beyaz, düz kum → arabalar ve çizgiler kaybolmuyor ama sahne soluk ve ucuz görünüyor; derinlik hissi yok → kumu orta tonlu, sıcak bir değere çek (örn. #E4C99A), dalga ya da rüzgâr izleriyle 2 tonlu büyük lekeler ekle; sahayı daha koyu, ıslak bir kum bandı çerçevelesin.
2. Duvarlar alçak ve düz tahta şerit; arka planda tekrarlanan palmiyeler → hero landmark yok → bir yanda iskeleli cankurtaran kulesi ve büyük şezlong/şemsiye kümesi, diğer yanda kayalık burun; palmiyeleri gruplar halinde ve farklı boylarda diz.
3. Kale ağı ve çizgiler mavi, takımlar kırmızı/mavi → kırmızı kalenin takım rengi zayıf → kale çerçevesine takım rengi ve şekil (üçgen/daire ikonu) ekle.

**Yüzen Pazar (Sumo)** (en iyi temel)
1. Aynı ayaklı ev modeli 4 kez, aynı aralık ve yönde → damga hissi → yükseklik, yön ve çatı rengi varyantlarıyla 2–3'lü gruplar oluştur.
2. Zeminde rastgele beyaz ve teal kâğıt parçaları, pembe çiçek desenleri → oyun alanında gürültü → kaldır ya da sadece kenar halkasında, düzenli bunting/çiçek tablası olarak bırak.
3. Arka plandaki silindir dağlar yatay bantlı → ucuz doku → düz renkli, faset gölgeli dağ siluetleri.
4. Sis 0.0026, güneş 1.6 → hafif pus → `Day` preseti.

**Sirk Çadırı (Taç Kapma)**
1. Çok karanlık (güneş 0.06, mor ortam ışığı) → arabalar ve halka okunmuyor → `Interior` preseti ve ringe sıcak bir spot havuzu; çadır içi pembe/kırmızı-krem çizgili, orta değerli olsun.
2. Seyirciler siyah kutu dizileri → primitif, damga → 2–3 tonlu "kalabalık kartları", bloklar halinde.
3. Ön planda kamerayı kesen dev direk → görüş engeli → direği daha ince yap ya da kameranın göremeyeceği yere al.

**Grand Prix (Yarış)**
1. Asfaltın çevresi boş; arka planda aynı çam ağacının ızgara düzeninde tekrarı → damga ve ölü alan → ağaçları kümeler ve açıklıklar halinde, farklı boylarla yerleştir; bir hero landmark ekle (köprü tribün ya da kule).
2. Tribündeki seyirciler rastgele renkli piksel gürültüsü → yakından bakınca noise → 2–3 tonlu kalabalık kartları.
3. Gökyüzü bej ve puslu → `Day` preseti (zaten taban).

**Askeri Poligon (Savaş Yarışı)**
1. Güneş 74° ve 1.6 şiddette; zemin ve yol aynı bej-gri → gölge yok, düz ve soluk; yol zeminden ayrılmıyor → `Day` (42°); asfaltı graphite tonuna, zemini kum-haki tonuna ayır.
2. Çevre boş → hero yok → radar kulesi, hangarlar, kamuflaj ağı kümeleri.

**Liman (Drift)**
1. Konteyner yığınları iyi; ama asfalt ve rıhtım aynı gri ve geniş, boş → ölü alan → rıhtım betonunu warm chalk tonuna çek, şerit ve kerb dilini netleştir.
2. Görüntülerin ortasından geçen direk ve kablo → görüş engeli.

**Kapadokya (Hırsız Polis)**
1. Zemin büyük üçgen fasetlerden oluşuyor ve her fasetin tonu farklı → dev bir dama gürültüsü; yol okunmuyor → zemin fasetlerini 2 yakın tonla sınırla, yollar düz renk ve net kenarlı olsun.
2. Peri bacaları tekrarlanıyor, turuncu filtre → `GoldenHour` kalabilir ama sis ve ortam ışığı preset değerine çekilmeli.

**AVM Otoparkı (Park Ustası)**
1. Baked ışık iyi, okunurluk iyi. Güneş 2.0 ve kendi Volume'ü var → presetten bağımsız → `Interior` ile kendi Volume'ünü hizala, baked ışığı yeniden bake etmeden önce dene.
2. Kolonların dibinde siyah beton kütleler tekrar ediyor → küçük.

**Motorsport Atölyesi (Dyno)**: denetlenemedi (yukarıya bak).

### Kod arenaları

**Bomba Fabrikası (Bomba)**
1. Zemin neredeyse siyah asfalt; duvar üstleri ve rampalar parlak sarı → sarı dekor için harcanmış; sarı kuralı bozuluyor → sarıyı sadece tehlike ve kenar uyarısında bırak; duvarları endüstriyel teal ya da pas-turuncu yap; asfaltı #3A3F48'e aç.
2. Gökyüzü/void görünüyor → arka planda fabrika binaları, bacalar, vinç siluetleri (y=300 altına zemin eteği).

**Cam Sera (Çöken Zemin)**
1. Hücre ızgarası beyaz-yeşil ve yüksek kontrastlı; beyaz hücreler parlıyor → gözü yorar → hücreleri orta tonlu yap, çatlak ve uyarı durumunu renk değeri ile ayır.
2. Merkezdeki saksı iyi bir hero. Kenarlarda serbest dağılmış renkli çakıl ve konfetiler → gürültü.

**Yarışma Stüdyosu (Sayı Kapmaca)**
1. Her yer sarı-siyah tehlike çizgili, yanında kırmızı/mavi bloklar → hiyerarşi yok; sayı hücreleri okunuyor ama göz yoruluyor → zemin koyu lacivert, sadece aktif hücre çerçevesi sarı; çizgileri kaldır.
2. Seyirci rastgele renkli piksel bloğu → kalabalık kartları.

**Lale Bahçeleri (Kırmızı Işık)**
1. İyi temel: yeldeğirmeni hero, net şerit. Kırmızı tuğla yol çok doygun → kırmızı ışık sinyaliyle karışıyor → yolu terra/kahve tonuna çek.
2. Kenar şeritlerindeki lale tarlaları gürültülü piksel → büyük renk bantları halinde.

**Korsan Koyu (Bayrak Kapma)**
1. Turuncu-kahve tek ton; güneş 17° ve 1.7 → her şey turuncu; takım renkleri kayboluyor → `Day` preseti; kumu açık sarı-krem, ahşabı orta kahve, suyu teal yap.
2. Ahşap duvarlar ve dar koridor; kamera duvara gömülüyor → görüş engeli.

**Gladyatör Kolezyumu (Derby)**
1. Güneş 1.85 → kum neredeyse beyaz; sarı lekeler zeminde rastgele → patlamış görüntü → `Day` (1.35), kumu orta ton terra/kum yap, sarı lekeleri kaldır.
2. Seyirci duvarı rastgele renk gürültüsü → kalabalık kartları.

**Turnuva Meydanı (Kral Arabası)**
1. Kale duvarları ve çadırlar iyi bir tema. Zemin tek düze kum → ölü alan → turnuva çitleri, bayrak hatları, saman balyası kümeleri.
2. Güneş 1.7 → `Day`.

**Mısır Tarlası (Labirent)**
1. Üstten kamerada mısır yaprakları kocaman ve tekrarlı, zemin kahve faset → okunuyor ama kaba → yaprak ölçeğini küçült, zemin yolunu düz renk yap.
2. Lineer sis 8–28 m (mod gereği) → kalabilir.

**Savana (Mayın Tarlası)**
1. Tek renk turuncu (güneş 15° ve 1.85, turuncu sis) → hücreler ve mayınlar okunmuyor; bu oyunun ta kendisi → `GoldenHour` (24° ve 1.25); zemini sarı-kuru ot ve kırmızı toprak olarak 2 tona ayır.
2. Akasya ve çit iyi motifler.

**Holi Festivali (Boya Savaşı)**
1. Turuncu pus (sis 0.0032) ve turuncu grade, üstüne kırmızı ve yeşil boya → boya renkleri ortamla yarışıyor; oyun boya renklerini okumak üzerine kurulu → `Day` preseti; zemini nötr warm chalk yap, boyalar tek doygun öğe olsun.
2. Duvar cephesi çok detaylı ve kırmızı → arka planı bir ton geri çek.

**Retrowave (Tron)**: neon tema iyi, okunur. `Night` presetinden türeyen neon bir ayar yeterli. Hafif öncelik.

**Lanetli Köy (Gece Avı)**: Sis 0.02 ve sıfır güneş → saklanan tarafta bile hiçbir şey okunmuyor → `Night`; ay ışığı 0.35 ve sis 0.0045–0.008; ev pencerelerinden sıcak ışık havuzları.

**İstanbul Mahallesi (Trafik)**
1. Tema güçlü (kırmızı ahşap evler, Boğaz). `IstanbulGround` mesh'inde UV0 yok (log'da hata) → düzeltilecek.
2. 204 lokal ışık → performans riski → kontrol edilecek.

**Saat Kulesi (Akrobasi)**
1. Turuncu-pirinç tek ton, dişliler iyi → pist mor-lacivert asfalt; okunur ama her şey sıcak → kule taşını warm chalk, dişlileri pirinç yap; turuncu sisi azalt.

## 3. Ortak slop kalıpları (bible'a kural olacak)
1. **Rastgele renkli piksel kalabalıklar** (GP, Kolezyum, Stüdyo, Sirk): kalabalık kartları kuralı.
2. **Aşırı parlak / beyaz zeminler** (Plaj, Kolezyum, Cam Sera) ve **simsiyah zemin** (Bomba): zemin değeri L* 35–75 arasında olmalı.
3. **Tek renk turuncu sahneler** (Savana, Korsan, Holi, Saat Kulesi): golden hour en fazla 4 haritada.
4. **Damga tekrar** (Pazar evleri, GP ağaçları, Kapadokya bacaları): gruplama ve varyasyon kuralı.
5. **Dekor için sarı** (Bomba, Stüdyo, Kolezyum): sarı sadece oyun bilgisi.
6. **Zemin gürültüsü** (Pazar kâğıtları, Kapadokya fasetleri, Cam Sera çakılları): oyun zemini sakin olmalı.
7. **Kamerayı kesen direk ve duvar** (Sirk, Liman, Korsan): oyun kamerası koridoru boş kalmalı.

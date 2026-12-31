# Şehir Üretici v2 (CityGen): Tasarım Planı

Durum (2026-12-17): **C1-C4 yazıldı.** Hırsız Polis yalnızca üretilen şehirleri oynar (`Map_Cops_Gen_*`; bugün Kıyı Mahallesi). Eski modelli haritalar (Map_City, Altına Hücum, Hapishane Adası) silindi. Oyunda henüz denenmedi. **Trafikte Saklambaç'a bağlanmayacak** (kullanıcı kararı), bu yüzden C5 beklemede. Küçük kesit yapılmadı. Serbest sürüş: **Car Party → City Generator → 1. Open City Lab**. Kod: `Assets/_Game/CityGen/`.
İlgili belgeler: `ART_DIRECTION.md`, `SURFACES.md`, `RaceTrackGenerator.md`.

## 1. Hedef

Gerçek şehirlerin sokak dokusundan esinlenen, araba oyunu için ayarlanmış şehirler. Gerçek planın düzeni alınır, birebir kopyası değil:
çıkmazlar azaltılır, kaçış halkaları ve kestirmeler eklenir, yollar kaymaya yer bırakacak kadar geniş tutulur.

**Başarı ölçütü:**
- Tepeden bakınca ızgara değil, bir şehir gibi görünür.
- Oyuncu iki turda yönünü bulur: ana cadde, meydan ve simge yapı ona yer gösterir.
- Kovalanan oyuncunun her kavşakta en az iki anlamlı seçeneği vardır.
- Aynı seed her makinede aynı şehri verir.

### Eski sistemden ne kalır

| Kalır | Yeniden yazılır |
|---|---|
| Seed ve ayar asset'i fikri, editör penceresi, 2D plan görünümü | Yol ağı (dört köşeli blok ve düz yol varsayımı) |
| `CityGen*` ve `Traffic*` modelleri | Blok, parsel ve bina dizilimi |
| Hırsız Polis bağlantıları (`MapLinks`), sahne kaydı, dil tabloları | Zemin mesh'i, kaldırım, zemin türleri |
| `CityGenCheck` içindeki denetim mantığı | Trafiğe aktarılan şeritler |

## 2. Harita boyutu

### Ölçüler
Arabanın taban azami hızı 29 m/s. Şehir içinde virajlarla ortalama 15 m/s varsayıldı; bu bir tahmindir, ilk sürüşte ölçülür.

| Harita | Boyut | 8 kişide kişi başı alan |
|---|---|---|
| Altına Hücum (Hırsız Polis) | 254 × 198 m | 6.300 m² |
| Merkez Şehir (Saklambaç) | yaklaşık 454 × 454 m | 25.800 m² |
| **Yeni şehir, tam** | **340 × 340 m** | **14.450 m²** |
| **Yeni şehir, küçük kesit** | **240 × 240 m** | 4 kişide 14.400 m² |

### Karar: tek şehir, iki kesit

| Oyuncu (botlar dahil) | Oynanan alan | Uçtan uca |
|---|---|---|
| 2-4 | 240 × 240 m | yaklaşık 16 sn |
| 5-8 | 340 × 340 m | yaklaşık 23 sn |

- İki kesitte de kişi başı alan 4 ve 8 kişide aynıdır. 2 kişi küçük kesitte de seyrek kalabilir; testte bakılır.
- Küçük kesit aynı şehrin merkezidir. Dışa çıkan sokaklar yol çalışması bariyeriyle kapanır. Oyuncu aynı haritayı öğrenir.
- Kesiti tur başında host seçer, herkese harita numarasıyla gider (`MapChoiceForOption` buna izin veriyor). Tur içinde değişmez.
- Alanın çevresine 40-60 m'lik, girilmeyen dekor şeridi eklenir. Deniz ya da tepe, düz duvardan iyi bir sınırdır.
- **Teknik sınır:** `TrafficSim` konumu merkezden ±256 m'ye kadar gönderir. Oynanan alan 480 m'yi geçemez. Eski 10×10 şehir (742 m) bu sınırı aşıyordu.

### Moda göre hedef mesafeler

| Ölçü | Hırsız Polis (180 sn) | Saklambaç (240 sn) |
|---|---|---|
| Karakol ile sığınak arası (yol boyunca) | 180-260 m | yok |
| Ganimetten sığınağa | 80-200 m | yok |
| Kaçakların polise ilk uzaklığı | yok | en az 80 m |
| İki kavşak arası | 35-80 m | 35-80 m |

Küçük kesitte mesafeler yaklaşık 0,7 ile çarpılır. İki mod aynı yol ağını kullanır, noktaları ayrı yerleşir.

## 3. Üç ayrı kavram: iskelet, biyom, semt

Birbirinden bağımsız üç veri. Yeni bir şehir çoğunlukla yeni kod değil, yeni bir birleşim demektir.

| Kavram | Neyi belirler | Asset |
|---|---|---|
| **İskelet** | Yolların biçimi, kademesi, meydanlar | `CitySkeleton` |
| **Biyom** | Çevre ve görünüm: kıyı, tepe, bitki, bina takımı, renk, ışık | `CityBiome` |
| **Semt** | Bir bloğun işlevi ve yoğunluğu | `CityDistrictRule` |

### 3.1 İskeletler

| İskelet | Referans | Ayırt edici öğe | Yükseklik |
|---|---|---|---|
| **Kıyı mahallesi** (ilk) | Moda, Kadıköy | Kıvrımlı sahil yolu, düzensiz küçük bloklar | Düz |
| **Işınsal merkez** | Place de l'Étoile, Paris | Dönel kavşak, ışınsal bulvarlar, üçgen bloklar | Düz |
| **Yamaç şehri** | Monte Carlo | Keskin virajlar, üst üste yol, tünel | 0-25 m |
| **Tepeli ızgara** | Russian Hill, San Francisco | Düz uzun yokuşlar, bir zikzak yol | 0-20 m |

Projede zaten bir İstanbul Mahallesi haritası var (tramvaylı cadde, 7×7 düzen). Kıyı mahallesi onu tekrar etmez: kimliği kıyı eğrisi ve
düzensiz ara sokaklardır.

### 3.2 Biyomlar

| Biyom | Sınır | Bitki | Bina | Işık |
|---|---|---|---|---|
| Kıyı | Deniz, rıhtım, sahil parkı | Çam, az palmiye | Apartman, dükkân | Gündüz |
| Avrupa merkezi | Nehir ya da bina sırası | Sıra ağaç | Bitişik nizam, köşe binaları | Akşam |
| Akdeniz yamacı | Deniz ve kaya | Çam, selvi | Teraslı yapılar | Gündüz |
| Körfez tepeleri | Tepe ve uzak siluet | Çam | Sıra ev, ofis kuleleri | Gündüz |

İlk aşamada yalnızca **Kıyı** yapılır. Gece ve hava durumu ayrı biyom değil, ışık ayarıdır.

### 3.3 Semtler

| Semt | Pay (kıyı mahallesi) | Yer | Oynanış karşılığı |
|---|---|---|---|
| Konut | %45 | Her yer | Dar sokak, saklanma |
| Çarşı | %20 | Ana cadde boyu | Geniş yol, hızlı kovalamaca |
| Merkez | %10 | Meydan çevresi | Simge yapı, yön bulma |
| Park ve meydan | %12 | Merkez ve kıyı | Açık alan, içinden kestirme |
| Otopark | %5 | Çarşının arkası | Saklanma, iki çıkış |
| Sanayi ya da liman | %8 | Kenar | Konteyner aralarında dar geçit |

Komşuluk kuralı: sanayi merkeze bitişik olmaz, park sanayiyle ev arasına tampon olabilir. Karakol ve sığınak semt değil, zıt uçlara konan özel parsellerdir.

## 4. Yol kademeleri

| Kademe | Taşıt yolu | Kaldırım (her yan) | Şerit | Ağdaki payı | Trafik |
|---|---|---|---|---|---|
| **Bulvar** | 18 m + 2 m orta refüj | 4 m | 2+2 | %20 | Yoğun |
| **Cadde** | 13 m | 3,5 m | 1+1 | %35 | Normal |
| **Sokak** | 9 m | 2 m | 1+1, dar | %30 | Seyrek |
| **Ara geçit** | 5-6 m | yok | yok | %15 | Yok, yalnızca oyuncu |

- 2,4 m'lik eski bina arası bırakılmaz: aralık ya bitişik nizamla kapanır ya da en az 5 m'lik gerçek bir geçit olur.
- Bulvar haritayı bir uçtan öbürüne geçer ama dümdüz değildir. Kıyı yolu ya da halka yol büyük döngüyü kurar.
- Ara geçidin iki ucu da açıktır. Girişi zemin rengi ve kaldırım kesintisiyle uzaktan belli olur.
- Virajın orta hat yarıçapı: bulvar en az 40 m, cadde 22 m, sokak 14 m. Zikzak yol özel parçadır ve kendi ölçüsünü kullanır.
- Yolu kapatan tek parça süs konmaz. Devrilebilen parçalar yalnızca kaldırımda ve meydanda durur.

### Kavşaklar

| Tür | Hedef pay | Not |
|---|---|---|
| T | %50 | Gerçek mahallelerin temel kavşağı |
| Dört yol | %25 | Bulvar ve cadde kesişimi |
| Y ve eğik | %20 | Kolların arası en az 35° |
| Dönel kavşak | 1-2 adet | Orta ada yarıçapı en az 9 m, tek yönlü halka |

Kavşak yüzeyi tek parça çokgendir, köşeleri 5-8 m yuvarlatılır. Yollar kavşakta üst üste binmez, böylece titreşen yüzey ve çift çizgi olmaz.

## 5. Üretim hattı

Her adım öncekinin verisini okur, kendi `System.Random` akışını kullanır ve tek başına test edilir.

1. **İskelet.** Referansa bakarak çizilen kontrol noktaları ve yol kademeleri (metre cinsinden).
2. **Çeşitleme.** Seed bazı noktaları en fazla 6-10 m oynatır, isteğe bağlı sokakları açıp kapatır, haritayı aynalayabilir. Ana karakter bozulmaz.
3. **Yol grafiği.** Yollar kesişimlerden bölünür. Çok yakın kavşaklar birleşir, çıkmazlar bağlanır ya da silinir.
4. **Kavşaklar.** Türü, çokgeni, durma mesafesi ve dönüş yolları hesaplanır.
5. **Bloklar.** Grafiğin kapalı yüzeyleri çıkarılır. Blok 3-12 köşeli ya da kavisli kenarlı olabilir.
6. **Semtler.** Merkeze uzaklık, yol kademesi ve kıyıya göre atanır.
7. **Parseller.** Blok, sokağa dik çizgilerle 12-28 m cepheli parsellere bölünür. Üçgen uçlar köşe binası, küçük park ya da meydan olur.
8. **Geçit ve avlular.** Uzun bloklar (90 m üstü) ara geçitle delinir.
9. **Binalar.** Kendi sokağına paralel döner, cephe çizgisine oturur. Yükseklik merkeze doğru artar.
10. **Sokak eşyası.** Lamba, ağaç, durak ve park etmiş araba. Kavşak görüş üçgeni boş kalır.
11. **Mod noktaları.** Karakol, sığınak, ganimet, kaçış, geri koyma, kaçak başlangıcı ve bot noktaları.
12. **Denetim.** Bölüm 9. Başarısız plan sahneye dönüşmez; hata editörde yerini gösterir.

**Yöntem (2D denemede seçildi, 2026-12-15):** yalnızca arterler elle çizilir. Arterlerin arasındaki her bölge, hedef blok alanına inene kadar uzun
kenarına dik sokaklarla art arda bölünür. Böylece her mahalle kendi yönünü alır ve T kavşaklar kendiliğinden çıkar. Bölen sokak iki yola da
bağlandığı için çıkmaz oluşmaz. Yeni sokak karşıdaki kavşağa 20 m'den yakın düşerse ona hizalanır.
Oynanan alanın sınırı kare değildir: kıyı, dere ve arterler çizer; doku sınırın dışında dekor olarak sürer.
Deneme betiği `ArtSource/CityGen/kiyi_mahallesi_plan.py`, sonuç `citygen/kiyi_mahallesi_plan_v3.png`.

**Sokak düzeni ve sınır (2026-12-28, `CityPlanner.Streets.cs`):**
- Yaya geçidi, iki kaldırımı da düz giden ilk yere konur. Üç arterin birleştiği yerde trafik ışığı ve sarı taralı kavşak, cadde ağzında dur tabelası
  vardır. Dur çizgisinden önce şerit çizgisi kesintisizdir, geniş yolda dönüş okları bulunur. Kaldırım kenarındaki arabalar çizili ceplerde durur.
- Oynanan yola dışarıdan sokak bağlanmaz: karşı kenarı evler kapatır. Kalan yol ağızları sırayla **polis kordonu** ve **yol çalışması** ile kapanır;
  beton blokların üstünde görünmeyen 6 m'lik duvar vardır. Kaçış noktaları yol çalışması tarafına konur. Karada son evlerin ardında tepeler yükselir
  (`Hinterland`, tek mesh, çarpışmasız).
- Otopark: kulübe, iki giriş ve bir çıkış kapısı, tel çit, bilet makinesi, kenar boyunca park yerleri. Semtin halı sahası ve şantiyesi de
  iskeletin `specials` listesindedir. Otopark, halı saha ve şantiye girişinde kaldırım **rampaya iner** (`CityDriveway.dropped`, `CityMeshBuilder.Dip`): bordür yola 4 cm kalana
  kadar alçalır, döşeme oradan arsaya eğimle çıkar, iki yanda 1,3 m'de kendi yüksekliğine döner. Görünen döşeme ve üstünde sürülen collider aynı
  fonksiyondan bükülür. Üstü kiremit renkli kilit taşı, kenarı açık renk sıradır (`CityLook.Ways`, `Cities/City_Ways.mat`): yoldan ve
  kaldırımdan uzaktan ayrılır. Polis merkezi ve sığınağın geniş çıkışı asfalt kalır.
- Polis merkezi ve sığınak (`CityPlanner.Yards.cs`): arsaları düzlenir (`CityPlan.pads`, çevredeki yokuşa 34 m'de karışır), bina arkaya yaslanır ve
  8 arabalık sıra sığana kadar küçülebilir (en çok %60'a). Arabalar bu park yerlerinde **yan yana, burunları yola dönük** başlar (`CityStall.side`);
  sıranın önü yola kadar boştur, kaldırım sıra boyunca asfaltla geçilir. Merkezin yerleri mavi zeminlidir; çit, nöbetçi kulübesi, POLİS tabelası, bayrak,
  projektörler ve boşta iki devriye arabası sıranın yolunun dışında durur. Sıra sığmazsa kalanlar kimsenin arkasına düşmeyen boş yerlere konur.
- Şantiye ve yol kazıları düz boya değil topraktır (`CityLook.Site`, `City_Site.mat`): kamyon yolunda (`CityPlan.tracks`) tekerlek izi, kenarında taş.
  Kum ve hafriyat yığınları, tuğla paletleri ve borular geçiş yolunun dışında durur; tuğla duvarlar Ayrıntı ayarı "Düşük" iken de tuğla görünür.
- Fıskiye (`CityFountain.prefab`): taş gövde, çini bant, tek mesh'te akan su (`CarParty/City Fountain`). Kutusu yoktur; yuvarlak havuzun ve ortadaki
  gövdenin kendi biçiminde iki collider'ı vardır (kum yığınları da böyle). 45 m'den sonra hafif modeli çizilir.
- Kendi eşyaları `CityGen/Props` altındaki prefab'lardır ve `CityPropKit` üretir (menü: *Build Street Props*). Lamba `TrackFloodlight` ile, trafik ışığı
  `CitySignal` ile çalışır: saat gece ya da gün batımı olduğunda ek bir ayar istemez. Trafik ışığı ortak saate (`PortClock`) bağlıdır, ağdan bir şey gönderilmez.
  Yalnızca direkler: menü *Build Street Poles Only*.
- Çit paneli, kapı kolu, tabelalar, **sokak lambaları ve trafik ışıkları** `CityKnockable`'dır: hızlı çarpınca kopar, geri sayımda yerine döner.
  Direkler yerden tepeye 14 cm'dir, kalın tabanı yoktur, tampon hizasında sarı bilezik taşır. Devrilince ışığı söner (`CityPole`), başı o zaman katılaşır.
  İki modeli vardır: 28 m'ye kadar yuvarlak, sonra hafif; lambanın camı ve trafik ışığının yanan rengi ikisinde de durur.
- Arsa (`plot`) kaldırım çizgisinden (`kerb`) dışarı taşamaz: köşesi daha sıkı yuvarlandığı için taşarsa kaldırımla aynı yarıçapta yuvarlanır
  (`CityPlanner.Spills`). Sahil parkının çimi böyle yola sarkıyordu.

**Neden hazır iskelet, neden tam rastgele değil:** elle kurulmuş omurga karakteri ve oynanışı garanti eder, seed tekrarı azaltır. Yeni bir şehir
tipi yeni bir asset'tir.

**Referanslar:** harita görüntüleri yalnızca düzeni anlamak içindir; üstünden çizilmez, görüntü ya da doku oyuna girmez. Gerçek yol verisi gerekirse
OpenStreetMap kullanılır ve lisansındaki atıf şartı karşılanır.

## 6. Zemin, yol mesh'i ve materyaller

Modeller şimdilik var olanlardır. Zemin ise baştan doğru kurulur, çünkü sürüşü belirler.

| Parça | Geometri ve çarpışma | Görünüm | `DriveSurface` |
|---|---|---|---|
| Taşıt yolu, kavşak | Tek parça mesh, `MeshCollider` | `Map Track Palette` asfalt | Asphalt |
| Kaldırım | **12 cm** yüksek, görünen kenarı pahlı ve çarpışmasız; araba görünmeyen **18°'lik rampaya** çıkar (`CityMeshBuilder.Ramp`); otopark girişinde 4 cm'ye iner (`Dip`) | Palet, açık gri | Concrete |
| Meydan | Kaldırımla aynı kot | Palet, krem taş | Stone |
| Park | Çim | `Palette_Track_Meadow` | Grass |
| Sahil parkının yolu | Yol kotunda toprak şerit, iki yanında 2,4 m kaldırım; parkın çevresinde kaldırım hiç kesilmez, 10 m'de bir bank vardır (`Seats`) | `Cities/City_Earth.mat` (`Combat Dirt`, kenarı köşe saydamlığıyla dağılır) | Dirt |
| Patika, ağaç altı, çay bahçesi | Çimin üstünde ince toprak katman | `City_Earth.mat` | Dirt |
| Çarşı sokağı, ara geçit | Yol kotunda parke taşı, kenarında ve birkaç metrede bir açık renk şerit | `Cities/City_Setts.mat` (`City Setts`) | Stone |
| Ev bloğu | Taş döşeme; bahçe tarhları ve bloğun ortası yeşil | Palet | Stone |
| Çizgi, yaya geçidi | İnce mesh, çarpışmasız | Palet beyazı ve sarısı | yok |
| Kerb | Yalnızca keskin viraj ve dönel ada | `Park_Kerb` | yok (görsel) |
| Deniz | Altında kurtarma alanı | `Map Water` | yok |

- Her zemin türü ayrı collider'dır ve `DriveSurfaceTag.Set` alır. Üretim bitince `DriveSurfaces.Forget()` çağrılır.
- `CarController` 42 cm'ye kadar kaldırıma çıkabiliyor. 12 cm yine de pahlı yapılır ki kovalamaca takılmasın.
- Gerçekçi kir, leke ve çatlak dokusu kullanılmaz. Ton farkı paletten gelir.
- Binalar `Palette_Track` kullanır. Eski `ArenaKit.Lit` zemini yeni şehirde kullanılmaz.

### Evlerin önü ve sahil parkı (2026-12-28)
Kaynak: Kadıköy ve Moda fotoğrafları (yalnızca bakıldı). Kod: `CityPlanner.Gardens.cs`.
- Ev artık çimin üstünde durmaz. Ana caddede ev kaldırıma dayanır; ara sokakta 2,7 m geride durur, önünde alçak çit ya da duvar, her kapıda
  demir bahçe kapısı, kapıya giden taş yol ve çalılı tarh vardır. Kapının yeri `CityKit.Building.door`'dan gelir.
- Alçak bahçe kenarı ve kapısı göründüğünden yüksek bir engeldir (`CityWall.solid`): araba evle çit arasına düşüp kalmaz.
- Çarşı sokağında bazı cepheler 2,3 m geride: şemsiyeli masalar, menü tahtası, saksılar. Kaldırım kenarında araba çarpınca devrilen babalar.
- Sahil parkı: toprak yol, patikalar, kendi toprak zemininde ağaç kümeleri, denize bakan banklar, çay bahçesi ve tuğla şeritli kıyı yolu.
  Çim öbekleri toprağın üstüne serpilmez (`CityPlan.Bare`).

### Geçici modeller
Her model `CityKit` asset'inde bir **role** bağlanır (KöşeBinası, SıraEv, Dükkân, Simge, Lamba, Ağaç...). Kod model adı bilmez; sonradan yalnızca asset değişir.

| Rol | Şimdilik |
|---|---|
| Konut | `ModaApartment`, `ModaGardenFlats`, `ModaCumba`, `ModaStone`, `ModaBlock`, `ModaMansion` (`CityHouseKit`, menü: *Build Houses*), `CityGenMidrise` |
| Çarşı, köşe | `ModaShop`, `ModaCafe`, `CityGenBank` |
| Merkez | `TrafficOffice`, `TrafficTowerA/B` |
| Sanayi | `CityGenWarehouse`, `CityGenContainer`, `CityGenWaterTower` |
| Özel | `TrafficPoliceStation`, `CityGenHideout`, `CityGenTunnelPortal` |
| Ağaç | TrackGen çamları (`Pine0-2`, `Spruce0-1`) |

**Görünüm (2026-12-17):**
- Evlerin camı ortak pencere shader'ıdır (`CarParty/Building Facade`, `Cities/City_Windows.mat`). Kit kurulurken her evin palet camı
  (hücre 5,3) ikinci alt mesh'e ayrılır (`CityFacades.Split`): tek cam bir pencere, duvar arkasındaki büyük cam çekirdek bir oda ızgarası olur.
- Modellerin malzemeleri (2026-12-28, `CityDress`): zemin `City_Palette`, modeller `City_Paint` kullanır. İkisi aynı palettir; fark, `City_Paint`'te
  yatık yeşilin çim çizmemesidir (`_Grass 0`). Kit kurulurken modelin camı `City_Pane` (saydam), gece yanan yerleri ortak ışıklı kaplama
  (`M_Map_CoatLit`) olan ayrı alt mesh'lere ayrılır; hangi hücrenin yanacağı `CityDress.Lamps` tablosundadır. Bunlar yalnızca parlar, çevreyi
  aydınlatmaz ve ek ışık maliyeti yoktur. Kıyı kayaları `City_Rock` alır; drift geçidinin koyu kayası değişmez.
- Tuğla için paletin tuğla hücreleri (7,3 · 6,3 · 10,0) kullanılır; 13,15 aynı renkte ama **ahşap** kaplamadır.
- Ağaç, çalı, çit ve çim yaprakları tek tek seçilen stilize modellerdir (`CityFlora`, `Art/Flora`): keskin yüzlü koyu bir göbek, üstünde
  ortadan katlanmış yapraklar, iki ton yeşil, rüzgârda salınır (`Map Foliage`, iki yüzü çizilir). Çim alanlarına 60 m'ye kadar çim öbekleri
  serpilir. Çit kaldırımdan içeride ve evlerin önünde biter, parçaların yüksekliği farklıdır (titreşmez). Parklarda çamlar yapraklılarla karışıktır.
- Park eden arabalar Park It'in park arabaları gibi giydirilir (`TrafficCar.Dress`, sokak boyası, `CarLodTable`); 80 m'den sonra çizilmez.
- Cami ve uzaktaki camili siluet kaldırıldı (sahibinin kararı, 2026-12-17).
- Çarpışma: durak, çöp konteyneri, bank, hidrant, saksı, simitçi ve şemsiye sert çarpınca yerinden çıkar (durak ve simitçi parçalanır),
  park eden araba sallanır ve itilir (`CityKnocks.cs`). Ağdan veri gitmez: her makine bütün arabaların gövdesini süpürür (savaş yarışının
  `RailingSweep` deseni), yerinden çıkan şey `LightProp` olur ve hiçbir arabayı durdurmaz. Tur geri sayımında hepsi yerine döner.
- Menü: **Car Party → City Generator → Update Shore Kit** kiti yeniden kurar (iskelete dokunmaz); **Capture Player Views** aynı
  noktalardan oyuncu kamerası kareleri ve yük tablosu çıkarır.

Modeller bugün kutuya sığsın diye esnetiliyor. Yeni sistemde esneme en fazla %15 olur; sığmazsa başka model seçilir ya da boşluk bahçe olur.
Üçgen parsel ve üst üste yapı için ileride yeni model gerekecek.

## 7. Diğer sistemlerle bağlantı

### 7.1 Modül yapısı

| Assembly | İçerik | Bağımlılık |
|---|---|---|
| `CarParty.CityGen` | Grafik, blok, parsel, mesh, denetim | TrackGen çekirdeği |
| `CarParty.CityGen.Game` | Modlara ve trafiğe aktarım | CityGen, Runtime |
| `CarParty.CityGen.Editor` | Pencere, iskelet düzenleyici | hepsi |
| `CarParty.CityGen.Tests` | EditMode testleri | CityGen |

CombatGen ile aynı desen: oyun, üreticiyi bilmez. Bugün `TrafficHuntMode` doğrudan `CityMapDefinition` istiyor. Bunun yerine Runtime'a küçük bir soyut
asset sınıfı konur (`TrafficCitySource.Build(city, library)`), şehir tarafı onu uygular. `generatedCities` listesi şu an boş, yani kaybolacak bağlantı yok.

### 7.2 TrackGen'den alınanlar
`TrackSpline`, `ArcLengthTable` ve `TrackSampler` doğrudan kullanılır. `RoadMeshBuilder` tek yol içindir: kavşak bilmez, bu yüzden örnek alınır ama şehir yolu
kendi mesh kurucusunu yazar. Pit, tribün, bariyer ve yarış verisi kullanılmaz.

### 7.3 Sistem sistem

| Sistem | Gereken iş | Risk |
|---|---|---|
| **Trafik** (`TrafficSim`) | `Lane`'e isteğe bağlı ara nokta dizisi, başlangıç ve bitiş yönü. Boşsa eski davranış aynen sürer | **Yüksek** |
| **En yakın şerit** (`NearestLanePose`) ve kaçak botları (`DriveLanes`) | Düz çizgi yerine eğri boyunca mesafe | Orta |
| **Dönel kavşak** | Halkada tek yönlü şeritler, küçük düğümler | **Yüksek** |
| **Kavşak kilidi** | Bugün kavşakta tek araba olabiliyor. Bulvarda yetersiz kalırsa çakışmayan dönüşlere izin verilir | Orta |
| **Yol genişliği** | `RoadHalf` sabiti kenara çekme hareketinde kullanılıyor; şeritten okunmalı | Düşük |
| **Bot yolu** (`BotNavGraph`) | Noktalar düz görüşle bağlanıyor. Eğri yola 20-25 m'de bir nokta konur; kurulum süresi ölçülür | Orta |
| **Hırsız Polis** | `MapLinks` aynı kalır, yalnızca noktalar yeni plandan gelir | Düşük |
| **Ağ (P2P)** | Harita gönderilmez, seed yeter. Konumlar 1 cm'ye yuvarlanır. Plan özeti (hash) host ile karşılaştırılır, fark varsa hata yazılır | Orta |
| **Düşme ve kurtarma** | Hırsız Polis'te düşme sınırı y = -5. Bütün yollar y ≥ 0 | Düşük |
| **Dil** | Saklambaç'ta harita adı "#5" çıkıyor; ad kaynaktan okunur | Düşük |
| **Zemin, toz, iz, ses** | Bölüm 6 | Düşük |

Trafik değişikliği eski dört Saklambaç haritasını etkilememeli. Ara noktası olmayan şerit için yol listesinin birebir aynı çıktığı test edilir.

### 7.4 Yükseklik
**Uygulandı (2026-12-15):** iskelette tepeler (`CitySkeleton.hills`) var; yol, kaldırım, bina temeli, duvar ve eşya hepsi `CityPlan.Height` üzerinden
araziyi izler. Kıyı mahallesinde en yüksek yol yaklaşık 20 m, en dik yer %15. Aşağıdaki üst üste yol hâlâ yapılmadı.

Veri baştan `Vector3` tutulur, ilk iki şehir düz yapılır. Yükseklik yamaç şehriyle gelir: en fazla %12 eğim (zikzakta %16), köprü altında en az 5 m açıklık.
Trafik yola göre yüksekliği zaten takip ediyor ve 4,5 m'den uzak katları ayırıyor.

## 8. Oynanış yerleşimi

- **Halkalar:** büyük dış halka, orta halka ve mahalle içi küçük halkalar.
- **Kestirme:** tam kesitte 6-10 ara geçit, 2-3 park ya da meydan geçişi.
- **Simge yapı:** en az iki tane, farklı uçlarda ve çatıların üstünden görünür. Kıyı mahallesinde iskele ve saat kulesi.
- **Karakol ve sığınak:** zıt semtlerde, ikisinin de en az iki çıkışı var. Küçük kesitte ikisi de merkezin içinde kalır.
- **Ganimet:** %40 açık alan, %40 cadde, %20 ara geçit. Her noktaya en az iki yönden varılır.
- **Kaçış:** tam kesitte 2, küçük kesitte 1. Karakolun tam yanında olmaz.
- **Saklambaç:** park etmiş araba ve otopark saklanmayı besler. Ara geçide trafik girmez, orada görünmek kaçağı ele verir.

## 9. Otomatik denetim

| Denetim | Sınır |
|---|---|
| Bütün yollar birbirine bağlı, çıkmaz yok | Kesin |
| Tek yolun kapanması haritayı ikiye bölmez | Kesin |
| Kavşaklar arası | En az 28 m, hedef 35-80 m |
| Kollar arası açı | En az 35° |
| Yol üstünde katı cisim yok | Kesin |
| Başlangıç ve ganimet bina içinde değil | Kesin |
| Karakol ve sığınak mesafesi | Bölüm 2 |
| Yollar ve bloklar üst üste binmiyor | Kesin |
| İki kesit ayrı ayrı geçerli | Kesin |
| Trafik alanı | Merkezden en fazla 240 m |
| Kavşak sayısı | `TrafficCity` sınırı 640, hedef 35-60 |
| Aynı seed, aynı özet | Kesin |

## 10. Performans hedefleri

Hedefler başlangıç değeridir, 8 arabalı en kötü sahnede ölçülüp düzeltilir.

- Yol ve zemin 60-80 m'lik parçalara bölünür ve malzemeye göre birleştirilir.
- Binalar semt parçası olarak birleşir, uzak görünüm için basit hâl (LOD) kullanır.
- Küçük sokak eşyası 80-100 m sonra çizilmez.
- Bina çarpışması kutu olarak kalır; `MeshCollider` yalnızca zemindedir.
- Plan 50 ms, bütün kurulum 2 saniyenin altında.

## 11. Aşamalar

Her aşama, kapısı geçilmeden bitmiş sayılmaz. Oyunu başlatıp sürmek kullanıcıdadır.

| # | İş | Geçiş kapısı |
|---|---|---|
| **C1** | Modül, yol grafiği, kıyı mahallesi iskeleti, pencerede 2D yol planı | Kullanıcı tepeden planı onaylar |
| **C2** | Bloklar, semtler, parseller, ara geçitler, iki kesit | 2D'de 10 seed inandırıcı, denetim temiz |
| **C3** | Yol, kavşak ve kaldırım mesh'i, zemin türleri, kutu binalar | **Kullanıcı sürer**: boyut, genişlik ve viraj onayı |
| **C4** | Hırsız Polis bağlantısı, bot noktaları | Bir tur baştan sona oynanır |
| **C5** | Eğri şerit, dönel kavşak, Saklambaç bağlantısı | Trafik takılmaz, eski haritalar aynı |
| **C6** | Geçici modellerle görünüm, kıyı biyomu, performans | `ART_DIRECTION.md` kontrol listesi |
| **C7** | Işınsal merkez iskeleti | Yeni kod az, yeni veri çok |
| **C8** | Yükseklik, sonra yamaç şehri ve tepeli ızgara | Kullanıcı sürer |

C3 en önemli kapıdır: boyut ve yol genişliği, görselliğe emek vermeden önce kutu binalarla kesinleşir.

## 12. Riskler

| Risk | Önlem |
|---|---|
| Dar açılı kavşakta bozuk mesh | 35° alt sınır, kavşak kurucusuna ayrı testler |
| Eğri trafik eski haritaları bozar | Ara nokta isteğe bağlı, eski davranış testi |
| Şehirler birbirine benzer | Çeşidi seed değil iskelet taşır; dört ayrı iskelet |
| Büyük ve boş his | C3'te sürüş testi, iki kesit |
| Var olan modeller eğri cepheye uymaz | Cephe düz parçalara bölünür, boşluk bahçeyle kapanır |
| Farklı bilgisayarda farklı şehir | 1 cm yuvarlama, özet karşılaştırması |

## 13. Açık kararlar

| Karar | Öneri |
|---|---|
| Boyut | 340 × 340 m ve 240 × 240 m kesit; C3'te kesinleşir |
| İlk şehir | Kıyı mahallesi (Moda) |
| İki mod aynı şehirleri mi kullansın | Evet, noktaları ayrı |
| Oyuncu seed görsün mü | Hayır; beğenilen seed'ler hazır harita olur |
| Trafik Hırsız Polis'te de olsun mu | Şimdilik hayır |

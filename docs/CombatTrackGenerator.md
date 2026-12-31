# Savaş Yarışı Harita Üretici (CombatGen): Tasarım Belgesi

Durum: **C1–C4 ve C6 yazıldı, C5 (yan yollar) iptal.** İki harita savaş yarışının listesinde: `Map_Combat_Gen_Meadow` (Çayır Geçidi: çayır, karışık
yol, köprüsüz tarif) ve `Map_Combat_Gen_Summit` (Zirve Geçidi: PineHills, 40 m tepeler, asfalt profil, dağ tarifi, vadi
üstünde köprü).
Test sahnesi: `Car Party/Combat Generator/Test Map (Meadow)` → `Assets/_Game/CombatGen/Scenes/CombatGen_Test.unity`. Temalar (bölüm 10) ileriye dönük bir fikir; şimdiki kapsamda **yok**. Sistem
onları sonradan ekleyebilecek şekilde kuruluyor (bölüm 2.3). Kod yeri (planlanan): `Assets/_Game/CombatGen/`.
Kardeş belge: [RaceTrackGenerator.md](RaceTrackGenerator.md) (TrackGen). Bu belge, TrackGen'in çekirdeğini kullanan ama
ona bir şey eklemeyen ayrı bir modülü anlatıyor.

---

## 1. Vizyon

`CombatRaceMode` için **eğlenceli bir oyun alanı** üretmek. Hedef etkileyici bir pist mekânı değil. Oyuncu powerup
topluyor, öndekini vuruyor, arkadakini yavaşlatıyor. Harita bu kararları ilginç kılmalı:

- **Nerede vurulurum, nerede kaçarım?** Uzun düzlükler, siperler, dar geçitler.
- **Hangi yoldan giderim?** Riskli kısa yol ya da güvenli uzun yol.
- **Havaya mı kalkarım?** Rampa hız ve kutu kazandırır ama havadayken savunmasızsın.
- **Nereden kutu alırım?** Kutular rastgele dizilmez, haritanın akışına göre konur.

Görünüş doğal: toprak ve asfalt karışık bir yol, kerb yok, çizgi yok, armco yok. Yol, araziye doğal şevler,
kayalar ve setlerle karışıyor. Görünüş şimdilik mevcut TrackGen biyomlarından geliyor. İleride temalar (askeri bölge, dinozor vadisi...) eklenebilir (bölüm 10).

### Başarı ölçütü
1. Üretilen sahne `CombatRaceMode` ile elle düzeltme gerekmeden oynanıyor (kapılar, grid, path, kutular, botlar).
2. Tur uzunluğu Dinozor Vadisi haritası kadar: **yaklaşık 4,8 km** (ölçüldü: 602 noktalı path, alan yaklaşık
   1,2 × 0,9 km). Tur sayısı lobide seçiliyor (`MatchRules.CombatLaps`). 6–8 arabayla turun her bölümünde bir karar var.
3. Aynı tarif + farklı seed: tanınabilir şekilde farklı ama aynı oranda eğlenceli haritalar.

---

## 2. Şişme sorunu: mimari kurallar

TrackGen şu an yaklaşık 14 bin satır, `TrackGenerator.cs` tek başına 1073 satır ve içinde pist mekânına özgü
birçok şey var (pit, tribün, direk, şehir). Savaş yarışını oraya eklemek ikisini de bozar. Kurallar şunlar:

| Kural | Anlamı |
|---|---|
| **Ayrı modül** | `Assets/_Game/CombatGen/` altında, kendi assembly'leriyle: `CarParty.CombatGen` (runtime), `.Editor`, `.Game`, `.Tests` |
| **Tek yönlü bağımlılık** | CombatGen → TrackGen çekirdeği. TrackGen CombatGen'i **hiç bilmez**. Oyun (`CarParty.Modes`) ikisini de bilmez: TrackGen'deki `TrackGen.Game` deseni burada da geçerli, oyun verisini `.Game` assembly'si doldurur |
| **Çekirdek kullanılır, koordinatör kullanılmaz** | `TrackGenerator` MonoBehaviour'u ve pist mekânı katmanı (kerb, armco, pit, tribün, venue) kullanılmaz. CombatGen kendi koordinatörünü yazar ve çekirdeğin **statik** builder'larını çağırır |
| **Tema = veri, kod değil** | İleride her savaş teması (bölüm 10, şimdilik kapsam dışı) bir `CombatTheme` asset'i + onun gösterdiği bir `TrackBiome` asset'i. Yeni tema eklemek kod yazmak demek değil. Temaya özel kod yalnızca imza tehlikesi (bölüm 10.4) ve o da tema başına tek, küçük bir component |
| **TrackGen'e dokunuş sınırlı ve listeli** | Sadece bölüm 2.2'deki değişiklikler. Her biri geriye uyumlu, mevcut pistlerin çıktısını değiştirmez |

### 2.1 Çekirdekten kullanılanlar (yeniden yazılmayacak)

| TrackGen parçası | CombatGen'deki işi |
|---|---|
| `TrackSketch` (Straight / Arc / rise / bank) | Set parçalarının yerel geometrisi |
| `CentripetalCatmullRom`, `ArcLengthTable`, `TrackSampler`, `TrackLine` | Spline ve örnekleme, ana yol + yan yollar |
| `TrackAnalyzer`, `CornerDetector`, `SpeedProfile`, `RacingLine` | Viraj, hız, tur süresi. Rampa ve kutu yerleşimi hız profiline dayanıyor |
| `BandAssigner` / `CrossSection` / `RoadMeshBuilder` | Yol meshi. Kerb ve çizgi genişliği 0, bantlar doğal profile ayarlı (bkz. 4) |
| `TrackDistanceField`, `TrackTerrainBuilder`, `TerrainErosion` | Arazi, kesme/dolgu, doğal şevler |
| `BridgeBuilder` | Köprü parçası |
| `ScatterPlanner` + `TrackBiome.scatter` | Ağaç, kaya, çim; görüş hattı kuralları |
| `TrackValidator` | Temel geometri kontrolleri (eğim, katlanma). Savaş ölçüleri ayrı bir validator'da |
| `RaceLayoutPlanner` | Kapılar, grid, path, `fallY` |
| `TrackDebris` (statik izler) | İsteğe bağlı; lastik izi, toz |

### 2.2 TrackGen'de yapılacak küçük değişiklikler

1. **Arazi şekillendirici kancası:** `TrackTerrainSettings`'e opsiyonel bir `ITerrainShaper` (yol çevresindeki hedef
   yüksekliği değiştiren fonksiyon) eklenir. Kanyon duvarları ve köprü altındaki vadi buradan gelir. Null ise
   bugünkü davranış aynen kalır.
2. **Birden çok yol hattı:** `TrackDistanceField` bugün tek `TrackLine` alıyor. Yan yollar için birden çok hattı
   kabul etmeli: her hücre en yakın hattı alır. Tek hatlı çağrı bugünkü gibi çalışır.
3. **Gerekirse birkaç builder'ı `public` yapmak.** Davranış değişmez.

Tahmini boyut: CombatGen 3,5–4,5 bin satır. TrackGen'e +150–250 satır. Oyuna (`RaceMode`, `CombatRaceMode`) +250–350 satır.

### 2.3 Ölçeklenebilirlik: genişleme noktaları
Sistem baştan **yeni bir şey eklemek = yeni bir dosya ya da asset** olacak şekilde kuruluyor. Koordinatöre ya da
diğer parçalara dokunmak gerekmiyor.

| Genişleme noktası | Arayüz / veri | Yeni bir tane eklemek |
|---|---|---|
| Set parçası | `ICombatPiece` (`Fits`, `ShapeLine`, `ShapeTerrain`, `Props`, `CombatData`, `Validate`) + `[CombatPiece("id")]` niteliği | Bir sınıf. Kayıt otomatik (reflection), tarif onu id ile çağırır |
| Sınır türü | `IEdgeKind` (`Profile(s)`, `ShapeTerrain`, `Scatter`) | Bir sınıf: yamaç, set, ağaç kümesi, düşüş, açık alan |
| Yan yol tipi | `IForkKind` | Bir sınıf |
| Tarif | `CombatRecipe` asset'i | Bir asset, kod yok |
| Kaplama (görünüş) | `ICombatSkin`: rol → prefab / malzeme. Şimdilik tek bir **nötr** skin var | İlerde tema: bir asset (bölüm 10) |
| Doğrulama kuralı | `ICombatRule` | Bir sınıf; validator hepsini çalıştırır |
| Oyun verisi | `CombatTrackData` (oyun assembly'si): kutu noktaları, boost pad'leri, koridor | Yeni alan eklenebilir; okumayan mod etkilenmez |

Kurallar:
- Parçalar birbirini tanımaz. Konuşmaları sadece ortak veri üstünden: `PieceSpan` listesi, `EdgeProfile`,
  `CombatTrackData`, `Occupancy` (kim nereyi kaplıyor).
- Her parça kendi alt seed'ini alır (`seed ^ hash(parçaId, sıra)`). Yeni bir parça eklemek eski haritaların
  diğer parçalarını değiştirmez.
- Parçanın görünüşü kodda değil, skin'de. Parça "siper koy" der, hangi prefabın konacağını skin söyler. Bugün
  nötr skin (TrackGen kayaları, `Art/Resources/Party` objeleri), ilerde temalar.

---

## 3. Genel mimari

```
CombatTrackDefinition (ScriptableObject)
   │  seed, tarif (CombatRecipe), biyom (TrackBiome), skin (ICombatSkin, şimdilik nötr), boyut, tur hedefi, elle yapılmış düzeltmeler
   ▼
CombatTrackGenerator (koordinatör; MonoBehaviour, TrackGenerator gibi buildOnLoad destekli)
   1. Skeleton        → seed'den kapalı, kendini kesmeyen ana döngü (kontrol noktaları)
   2. Span planning   → tarifteki parçalar döngünün uygun aralıklarına yerleşir (PieceSpan listesi)
   3. Piece apply     → her parça kontrol noktalarını, genişliği, yüksekliği ve arazi şekillendiriciyi düzenler
   4. Branches        → yan yolların spline'ları (ayrım / birleşme noktalarıyla)
   5. Spline + sample → ana yol + yan yollar (TrackGen çekirdeği)
   6. Analysis        → viraj, hız profili, tur süresi (TrackGen çekirdeği)
   7. Validation      → TrackValidator + CombatValidator (bölüm 11)
   8. Road meshes     → doğal kesitle
   9. Terrain         → çok hatlı distance field + shaper (kanyon, vadi, set)
  10. Piece props     → rampa meshleri, siperler, köprü, tünel ağızları, boost pad'leri
  11. Scatter         → biyomun ağaç / kaya kuralları + sınır katmanlarının istediği kümeler, parçaların istediği boş alanlara dokunmadan
  12. Race data       → RaceTrackSet.Track (kapılar, grid, path, yan yollar)
  13. Combat data     → CombatTrackData (kutu noktaları, boost pad'leri, siperler)
```

Adım 1–7 saf veri ve Unity sahnesi olmadan EditMode unit testleriyle test ediliyor (TrackGen'deki gibi).
PlayMode testi ve uzun oyun oturumu yok (RAM sınırı). Oyun testini kullanıcı yapıyor.

### 3.1 Çalışma zamanı ve ağ
TrackGen'deki gibi: sahne sadece generator component'ini ve definition'ı tutar. Yüklemede her makine **aynı seed'le aynı
haritayı** üretir. Ağ üzerinden harita gönderilmez. Kutular, mermiler ve boost'lar zaten host'ta çalışıyor ve
`CombatRaceNet` ile gösteriliyor; değişen tek şey kutuların nereye konduğu.

Determinizm kuralı: Üretimde `UnityEngine.Random` kullanılmaz. Her adım kendi `System.Random(seed ^ adımSabiti)`'ini
alır. Böylece bir adımı değiştirmek diğerlerinin sonucunu kaydırmaz.

---

## 4. Doğal yol

### 4.1 Kesit
| Bant | Pistte | Savaş yolunda |
|---|---|---|
| Çizgi (EdgeLine) | beyaz | **yok** (genişlik 0) |
| Kerb | kırmızı-beyaz | **yok** |
| Yol (Asphalt slotu) | asfalt | asfalt, sıkışık toprak ya da ikisi karışık (bkz. 4.3) |
| Çim (Grass) | düz çim şeridi | 1–3 m dağınık kenar, araziye karışıyor |
| Dış bant (Gravel slotu) | çakıl havuzu | **gevşek toprak / mıcır** omzu: yavaşlatır ama durdurmaz |
| Bariyer | armco, lastik, beton | **yok**: yerine katmanlı doğal sınır (4.4) |

`BandType` enum'u değişmiyor, sadece malzeme slotları farklı kullanılıyor. Yüzey fiziği `DriveSurface`'ten:
Asphalt / Dirt / Gravel / Grass.

### 4.2 Genişlik bilerek değişir
| Sınıf | Yarı genişlik | Rol |
|---|---|---|
| Boğaz | 4–5 m | Mayın ve yağ ölümcül, sollama zor |
| Normal | 6–8 m | Akış |
| Çatışma alanı | 12–18 m | Kaçış, yan yana kapışma, kutu sıraları, siperler |

Genişlik geçişleri en az 40 m'ye yayılır: ani daralma huni gibi hissettirmeli, duvar gibi değil.

### 4.3 Yol yüzeyi: tek tip ya da karışık (karar 1)
`CombatTrackDefinition.surface`: **Asphalt**, **Dirt** ya da **Mixed**. Üçü de desteklenir.
- Tek tip haritalarda bütün yol aynı malzeme ve aynı `DriveSurface`.
- **Mixed**'de yüzey parça başına seçilir. Örneğin start ve çatışma alanı asfalt, kanyon ve orman yan yolu toprak.
  Parçasız bölümlerde gürültüyle uzun (300 m +) bloklar hâlinde değişir. Sık sık değişmez.
- Yol meshi zaten 100 m'lik parçalara bölünüyor. Mixed'de parça sınırları yüzey değişim noktalarına hizalanır,
  böylece her parça tek malzemeli kalır.
- Dikiş yerinde toprak asfaltın üstüne ince, yarı saydam bir katman olarak devam eder (aynı doku, vertex alpha):
  önü gürültüyle düzensiz, teker izlerinde daha uzağa uzanır (`SeamBlend`). Keskin bir çizgi görünmez.
- Start'ın iki yanında 240 m her zaman asfalt.
- Sürüş fiziği: yüzey sağlayıcısı örneğin parçasına bakıp Asphalt ya da Dirt döndürür (TrackGen'deki provider deseni).

### 4.3b Yol profilleri (`CombatRoadStyle`)
Her harita bir yol profili seçer (asset, kod yok): yüzey (asfalt / toprak / karışık), yol ve omuz malzemeleri, omuz genişliği
ve derinliği (0: omuz yok), yol kenarı boya çizgisi, kenar bölgesinin tümseği ve arazide yol boyunca boyanan toprak genişliği.
Hazır üç profil (`Definitions/RoadStyles`):
| Profil | Yüzey | Omuz | Çizgi | Kenar tümseği |
|---|---|---|---|---|
| Country (kırsal) | karışık | 0,6–1,4 m sıkışık toprak, yolla aynı hizada | yok | 0,08 m |
| Paved (asfalt) | asfalt | yok | 0,2 m beyaz | 0,02 m |
| Dirt (toprak) | toprak | 0,4–1 m | yok | 0,12 m |
Omuz artık açık renkli çakıl değil, toprak dokusunda ve arazinin yol kenarı toprak boyasıyla aynı tonda: yoldan araziye
geçiş yumuşak. Omuz genişliği tek ve yavaş bir dalgayla değişir (kısa dalga kenarı tırtıklı gösteriyordu).

**Eskimiş asfalt** (`Shaders/WornRoad.shader`, `CarParty/Worn Road`): prosedürel, ekstra doku yok. Solmuş gri lekeler,
düzensiz kenarlı tamir yamaları, katran dolgulu çatlak ağları ve kenara paralel uzun çatlaklar, aşınmış orta (kesik) ve
kenar çizgileri, kenardan düzensiz dillerle içeri giren toprak (omuzla aynı doku: asfalt-omuz arasında çizgi yok).
Generator yol meshlerine UV2 yazar: (kenardan içeri metre, yolun gerçek ortasına uzaklık). Üç seviye malzeme:
`M_CombatGen_WornAsphalt_Light/Medium/Heavy`; Country profili Medium, Paved profili Light kullanır.
Açık iş: oyunun ortak bir shader ısıtma sistemi yok (harita yükleme ekranında kurulduğu için ilk çizim yükleme sırasında
oluyor); mobil ve web build'de denenmedi.

**Kutular** her yerde 3'lü sıra (ödül sıraları ve tepe üstündeki havadaki sıra dahil). **Kayalar** 22°'den dik zeminde
yok (terrain ağacı yamaca göre eğilemez, dik yamaçta düşecek gibi duruyordu) ve daha gömülü; siperler tek esnetilmiş taş
değil, dibinde küçük taşlarıyla doğal kaya öbekleri.

### 4.4 Oyun alanının sınırı: duvar yok, katmanlar var

Amaç: Oyuncu yolun nerede bittiğini her an **görmeli ve hissetmeli**, ama bunu bir duvar söylemesin. Sınır, yoldan
dışarı doğru giderek sertleşen **katmanlardan** oluşuyor. Her katman bir öncekinden biraz daha cezalandırıcı.

```
 yol │ omuz │   kenar bölgesi    │   doğal sınır      │    vahşi bölge     │ dünya
     │ 0–3m │      3–12 m        │     12–30 m        │      30 m +        │
     │ mıcır│ çim/kum, tümsek,   │ yükselen arazi,    │ oynanmaz; uzakta   │ ufka kadar
     │ hafif│ küçük kaya/çalı;   │ setler, sık ağaç,  │ dışarıda kalırsa   │ tepeler ve
     │ yavaş│ sürülebilir, yavaş │ kaya kümeleri      │ son kapıya dönüş   │ manzara
```

**1. Omuz (0–3 m):** Mıcır ya da gevşek toprak, `DriveSurface` Gravel/Dirt. Biraz yavaşlatır, toz çıkarır. Oyuncuya ilk
uyarı yüzeyden gelir: ses, titreşim, toz.

**2. Kenar bölgesi (3–12 m, yere göre değişir):** Sürülebilir ama yavaş: çim ya da kum, hafif tümsekli arazi, tek tük
küçük kayalar ve çalılar. Burası "ceza alanı", yasak değil. İtilen araba burada yarışa devam eder, sadece zaman kaybeder.
- Viraj **dışında** geniş (8–12 m): savrulan araba buraya düşer, sıkışmaz.
- Viraj **içinde** dar (2–4 m) ve tümsekli: köşe kesmek cazip olmasın.
- Düzlüklerde orta.

**3. Doğal sınır (12–30 m):** Arabayı oyun alanına geri gönderen şey burada. Bir tür değil, **yer yer değişen birkaç tür**:
| Tür | Nasıl yapılır | Nerede |
|---|---|---|
| **Yükselen yamaç** | Arazi 25–40° eğimle yükselir. Araba tırmanmaya çalışır, kayar, yola geri döner | Kesme bölümler, vadi içi, kanyon |
| **Yuvarlak set** | 1–2,5 m yüksek, geniş tabanlı toprak set. Çarpan arabayı yatırıp yola döndürür | Viraj dışları, çatışma alanı kenarları |
| **Ağaç / kaya kümesi** | Aralıkları araba genişliğinden dar (≤ 1,8 m) sık ağaç ya da kaya grupları. Uzaktan orman, yakından geçilmez | Düzlükler, orman bölümleri |
| **Düşüş** | Uçurum, köprü kenarı, dere yatağı. Düşen `fallY` ile son kapıya döner | Köprü, sırt yolu, yamaç yolu |
| **Açık alan** | Sınır yok, sadece daha yavaş zemin ve uzaklık. Gerçek sınır 4. katmandaki dönüş | Çatışma alanı, düz ova |

Çeşitlilik kuralları (duvar hissini kıran şey bu):
- **Aynı tür en fazla 150 m sürer**, sonra başka bir türe geçer. Geçişler 20–40 m'de karışır.
- Set yüksekliği, kenar genişliği ve ağaç sıklığı yol boyunca **düşük frekanslı gürültüyle** oynar. Hiçbir yerde cetvelle
  çizilmiş bir çizgi olmaz.
- İki yan aynı olmaz: bir tarafta yamaç, diğer tarafta açık alan ya da düşüş. Böylece hem kapalılık hem manzara olur.
- Doğal sınırda yer yer **manzara boşlukları** bırakılır: ağaç sırasında aralık, setin alçaldığı yer. Arkasında düşüş
  ya da yamaç varsa oyuncu oradan çıkamaz ama dışarıyı görür.
- Parçalar kendi sınırını ister: kanyon → yamaç, köprü → düşüş, çatışma alanı → set + açık alan, boğaz → kaya.
  Parçasız bölümlerde generator gürültüyle seçer.

**4. Vahşi bölge ve dünya (30 m +):** Oyun alanı değil, ama boş da değil. Arazi ufka kadar devam eder (TrackGen'in
`Hills`'i), uzak ağaçlar ve kayalar seyrekleşerek sürer. Harita bir ada gibi değil, bir dünyanın parçası gibi görünür.
- Bir araba yine de buraya gelirse (itildi, uçtu, bir açık buldu): **koridor dışı uyarısı ve ışınlama** (karar 6).
  - Host her 0,25 sn'de arabanın en yakın yola (ana yol + yan yollar) uzaklığına bakar. O noktadaki yol yarı
    genişliği + 30 m aşılırsa araba **koridor dışı** sayılır.
  - Oyuncunun ekranında uyarı çıkar: "YOLA DÖN" ve 10'dan geri sayım. Uyarı sadece o oyuncuda (HUD), sesli bir
    ikaz da var.
  - 10 sn içinde koridora dönerse uyarı kalkar, hiçbir şey olmaz.
  - 10 sn dolarsa araba **ana yola ışınlanır**: bulunduğu bacaktaki (son geçilen kapı ile sıradaki kapı arası,
    `ClosestOnLeg`) en yakın ana yol noktasına, yol yönüne bakarak, hızı sıfırlanmış hâlde. Kapı atlatmaz, ilerleme
    kazandırmaz.
  - Düşme (`fallY`) bundan ayrı: düşen araba bugünkü gibi hemen son kapıya döner.
  - Botlar da aynı kurala tabi (bugünkü "takıldı" sıfırlamasına ek).
  - Traverten haritasında benzer bir fikir zaten çalışıyor (`CombatTravertineShow.OffTheRoute`). Burada genel ve
    veriye bağlı hâli yazılır (`CombatTrackData` koridoru taşır, kontrol `CombatRaceMode`'da).
- **Görünmez duvar yok.** Tek istisna haritanın en dış kenarı (arazinin bittiği yer), oraya zaten ulaşılamaz.

**Okunabilirlik:**
- Yol ile kenar bölgesi arasında renk ve doku kontrastı olur (koyu yol, açık omuz, yeşil/sarı kenar). Kamera
  yüksekliğinden "nereye gidebilirim" tek bakışta anlaşılmalı.
- Doğal sınırdaki objeler yoldan daha koyu ve yoğun olur. Oyun alanı açık ve aydınlık, dışarısı kapalı.
- Kamera açıklığı: Yola ilk 6 m içinde yüksek obje yok (TrackGen 9.2'deki kural).

**Fizik:**
- Yamaç ve setler arazinin kendi collider'ı. Kenarı yumuşak, araba takılmaz, kayar.
- Yamacın dibi 5 m içinde dikleşir (`SlopeEdge.Foot`) ve kenarlar çizildikten sonra bir kez yumuşatılır (`EdgeSmoother`). Arazi noktaları
  1,3–2 m aralıklıdır: bir çizgide dikleşen yamaç yol boyunca 80 cm'lik dişlere dönüşüyor, araba onlardan havaya fırlıyordu.
- Ağaç ve kayalarda basit kapsül / küre collider. Keskin köşe yok, araba sekip yola döner.
- Set profili yumuşak bir eğri (`smoothstep`). Tepe noktası yuvarlak, araba setin üstünden takla atmaz.

**Kestirme açığı kontrolü (validator):**
Doğal sınır sıkı bir duvar olmadığı için oyuncu kenar bölgesinden köşe kesebilir. Generator bunu üretimde ölçer:
- Distance field ızgarası üstünde bölge başına geçiş maliyeti tanımlanır: yol hızlı, omuz biraz yavaş, kenar
  bölgesi yavaş, doğal sınır geçilmez.
- Her iki kapı arasında en kısa süreli yol bulunur (Dijkstra, ızgarada).
- Bu süre, yolu takip etmekten **%3'ten fazla** kısaysa orada bir açık var. Generator o bölgeye set ya da kaya
  kümesi ekler, sonra tekrar ölçer.
- Bilerek yapılan kestirmeler (bölüm 7) bu kontrolden muaf, çünkü onlar yol.

Veri: Tüm bu katmanlar `TrackDistanceField.Cell`'in zaten tuttuğu bilgilerden çıkıyor: yola uzaklık (`pastRoad`),
taraf (`lateral`), segment. Yeni bir ızgara gerekmiyor. Her örnek için hesaplanan bir `EdgeProfile`
(omuz, kenar genişliği, sınır türü, set yüksekliği, ağaç sıklığı) shaper'a ve scatter'a veriliyor.

---

## 5. İskelet: ana döngü

Seed'den bir kapalı döngü:
1. Merkez çevresinde 8–14 açı (eşit aralık + jitter).
2. Her açıya taban yarıçap × (1 ± gürültü). Düşük frekanslı gürültü uzun kavisler verir, yüksek frekans S'ler.
3. Ret kuralları: Kendini kesmesin. Tur uzunluğu hedefin (varsayılan 4,8 km, Dino haritası) ±%10 içinde olsun. Alan
   yaklaşık 1,2 × 0,9 km. En keskin viraj yarıçapı ≥ 18 m olsun. Bu uzunlukta iskelet 16–24 açı noktası kullanır.
   Arazi yaklaşık 1,4 × 1,1 km olur. TrackGen'in 513'lük heightmap'i burada yaklaşık 2,7 m/hücreye düşer; set ve
   kanyon duvarları için yetmezse 1025 kullanılır (bellek ve üretim süresi C1'de ölçülür).
4. Kabul edilmeyen döngüde seed + 1 ile tekrar denenir (en fazla 50 deneme, sonra hata).

İstersen iskelet yerine **elle çizilmiş kontrol noktaları** kullanılabilir (TrackGen editörüyle aynı araç). Set
parçaları her iki durumda da çalışıyor, çünkü parçalar mesafe aralıklarına bağlı, noktalara değil.

Yükseklik: İskelete arazinin genel tepe gürültüsü uygulanır (`TrackTerrainBuilder.Hills` ile aynı aile). Eğim
en fazla %10. Parçalar bunun üstüne kendi yüksekliklerini ekler.

---

## 6. Tarif ve set parçaları

### 6.1 Tarif (`CombatRecipe`, ScriptableObject)
Sıralı bir **istek listesi**. Her satır: parça tipi, uzunluk aralığı, parametreler, zorunlu mu.

Örnek, "Dağ Geçidi" tarifi:
```
1. Start         düzlük 180–220 m, geniş (grid için)
2. CombatZone    120–160 m, yol boş, yanında siper 3–5
3. Canyon        180–260 m, kıvrımlı
4. CrestJump     1 adet, kalkış hızı ≥ 25 m/s
5. Fork          kısa: GapJump + Chokepoint / uzun: Valley (kutulu)
6. Downhill      200–300 m
7. Bridge        80–140 m, korkuluksuz
8. CombatZone    100–140 m
```

Yerleştirme algoritması:
1. İskelet analiz edilir: düzlük aralıkları, viraj aralıkları, yükseklik değişimi.
2. Parçalar sırayla, döngü boyunca **istedikleri geometriye uyan** ilk aralığa yerleşir. Örneğin `CrestJump` düzlük
   ister, `Canyon` kıvrım ister.
3. Uyan aralık yoksa parça kendi geometrisini kurar: aralığın kontrol noktalarını `TrackSketch` ile yeniden çizer ve
   uçlarını komşu noktalara yumuşakça bağlar.
4. Parçalar arasında en az 60 m "nefes" bırakılır.
5. Zorunlu bir parça yerleşemezse seed + 1.

Sonuç `PieceSpan` listesi: `{ tip, başlangıç s, bitiş s, parametreler, taraf }`. Editörde bu aralıklar
sürüklenebilir. Elle yapılan düzeltme definition'a override olarak kaydedilir ve aynı seed'de korunur.

### 6.2 Parça kataloğu

Her parça aynı arayüzü uygular:
- `Fits(aralık, analiz)`: Bu aralığa uyar mı?
- `ShapeLine(noktalar)`: Kontrol noktalarını, genişliği ve yüksekliği düzenler.
- `ShapeTerrain(shaper)`: Arazi isteklerini ekler.
- `Props(sonuç)`: Objeleri ve meshleri üretir.
- `CombatData(veri)`: Kutu, boost ve siper noktalarını verir.
- `Validate(...)`: Kendi kurallarını kontrol eder.

Yeni bir parça eklemek bir dosya demek.

#### Start (başlangıç düzlüğü)
- 180–220 m düz, yarı genişlik 9 m. Grid 2'li sıralar.
- İlk kutu sırası en erken 90 m sonra (bugünkü `pickupClearance` ile aynı).
- Rol: herkes eşit başlasın, ilk çatışma ilk viraja kadar başlamasın.

#### CombatZone (çatışma alanı)
- 100–160 m, yarı genişlik 12–18 m, hafif kavisli ya da düz.
- **Siperler:** 3–5 adet kaya sütunu ya da kütük yığını, 2–4 m genişliğinde.
  - **Yolda değil** (kullanıcı kararı, Aralık 2026): kenar şeridinin en az 6 m dışında, araziye oturur. Yolun hiçbir yerinde
    engel yoktur; `cover-off-line` kuralı bunu denetler.
  - Görünüşü skin'den (nötr skin: kaya sütunu, kütük yığını, konteyner) ama kontrastlı: yolda kaybolmamalı.
- Rol: Geniş alanda füze ve silah isabet eder. Yanda duran siper yoldan çıkana saklanacak yer verir. Kutu sırası burada
  3–5 kutu geniş.

#### Canyon (dağ geçidi)
- 180–260 m, yarı genişlik 5–6 m, 2–3 hafif kıvrım (yarıçap 40–80 m). Kör virajlar füzeyi kırar.
- Arazi: Yolun iki yanında 8–20 m yüksekliğinde dik duvar. Shaper, yolun 2 m dışından itibaren hedef yüksekliği
  kaldırır. Duvar dibinde kaya scatter'ı var (TrackGen'in şev kayaları, yüksek yoğunlukta).
- Duvar collider'ı arazinin kendisi: arabalar duvara sürtünür, takılmaz (duvar dibinde 1 m yumuşak eğim).
- Rol: Kaçacak yer yok. Mayın, yağ ve şok dalgası çok etkili. Girişten 40–60 m önce **tek kutu** konur (kalkan /
  ayna şansı yüksek).
- Kamera: Tavan yok, sorun yok. Duvar yüksekliği kamerayı kapatmayacak şekilde kıvrımlarda düşürülür.

#### Chokepoint (boğaz)
- Kanyondan daha kısa (40–80 m), yarı genişlik 4–5 m. Bir kaya kapısı, iki ağaç arası ya da dar bir köprü.
- Rol: Arkaya bırakılan silahların noktası. Bir turda en fazla 2 boğaz.

#### CrestJump (tepe atlaması)
- Yolda obje yok, sadece yükseklik profilinde bir tepe.
- Fizik: Araba, düşey kavisin yarıçapı **R < v² / g** olduğunda havalanır. 30 m/s'de bu yaklaşık 92 m.
  Parça, hız profilinden kalkış hızını alır ve tepe yarıçapını hedef uçuşa göre seçer.
- Hedef: 0,6–1,2 sn havada, 1–3 m yükseklik.
- İniş: Tepeden sonraki 40 m düz, viraj yok, iniş eğimi uçuş yayına yakın (sert iniş yok).
- Rol: Küçük ve sık bir heyecan. Hız kaybettirmez. Tepenin üstüne opsiyonel olarak **havada kutu** konur
  (uçuş yayının tepe noktasında).

#### Ramp (rampa)
Üç tip var. Hepsi generator'ın ürettiği kama meshleri (malzeme yol ya da ahşap/beton), prefab değil.
- **Yarım şerit rampa:** Yolun bir yarısında, 10–14° kama, 6–8 m uzun. Diğer yarı düz. Atlamak isteğe bağlı.
  Uçuş yolunda kutu var: risk-ödül.
- **Boşluk atlaması (GapJump):** Yol bir yarığı, dereyi ya da kırık köprüyü atlıyor.
  - Fizik: düz inişte mesafe **d = v² · sin 2θ / g**. 30 m/s ve 12°'de d ≈ 37 m, uçuş ≈ 1,3 sn, tepe ≈ 2 m.
  - Boşluk, **en düşük beklenen kalkış hızında** (hız profili × 0,8) bile güvenle geçilebilecek kadar dar
    seçilir: d_min'in %70'i. Hızlı gelen ileri düşer; bu yüzden iniş alanı 2× uzun.
  - Boşluğa düşen respawn olur, ama bu sadece itilince ya da durmuşken olmalı.
  - Kullanım yeri: genellikle kısa yolun bedeli.
- **Yan kicker:** Yolun kenarında bir rampa, bir üst seviyeye (sırt yolu, bkz. 7) çıkarır.

Ölçüm notu: Formüller `Physics.gravity` ve gerçek araba hızıyla doğrulanacak. Arabanın havadaki sürüklenmesi ve
süspansiyonu mesafeyi değiştirir. Kullanıcı testinden sonra tek bir `jumpTuning` katsayısı ayarlanır.

#### Downhill (uzun iniş)
- 200–300 m, %6–10 eğim, hafif kavisli.
- Rol: Hız artar, arkadaki öndekini görür (yükseklik farkı görüş hattını açar), arkaya bırakılan silahlar öne
  çıkar. Dibinde bir CombatZone ya da viraj iyi gider.

#### Bridge (köprü)
- 110–150 m, yarı genişlik 5,4–6,2 m, korkuluksuz (köprü aynı zamanda bir boğaz). Altındaki alçak arazi iki türden biri
  (`CombatTrackDefinition.bridgeLook`: Auto / Valley / Lake):
  - **Vadi:** Yolu dik kesen, haritanın kenarına kadar uzanan, hafif kıvrımlı ve hafif eğimli bir dere yatağı. Düz taban,
    ~24° çimenli yamaçlar (`Basin`, `BasinShaper`). Başka yol parçaları vadiyi kendi zemininde (set üstünde) geçer.
  - **Göl:** Köprünün etrafında kapalı bir çanak ve içinde su (`CarParty/Map Water`, gündüz renkleri:
    `M_CombatGen_LakeWater`). Çanak sadece su kenarındaki seddi yükseltir, gerisinde sadece kazar; su yüzeyi çanağın
    içinde kalan bir elips. Başka bir yol suyun 35 m yakınındaysa göl yerine vadi seçilir (su başka yolu basmasın).
- Köprü üstü temiz: parça bir "temiz yol" bölgesi ister (`PieceTools.CleanRoad`): yüzey asfalt, omuz yok, shader yola
  toprak çizmez (yol meshinin UV3.x'i). Vadi tabanında ağaç olmaz (dere yatağı açık kalır).
- **Beton kenar kirişi:** köprünün iki yanında yol kenarından 0,9 m dışarı, yoldan 0,25 m yüksek, güverte yüzünün altına
  inen beton kiriş (yerden yükselen kısım boyunca, uçları yamaca girer). Korkuluklar bunun üstünde durur.
- **Yıkılabilir korkuluk:** yerden yüksek kısım boyunca iki yanda 3 m'lik parçalar (direk + bariyer, TrackGen armco
  malzemesi, tek kutu collider). Araba ~7 m/s'den sert dik çarparsa (ya da 18 m/s üstü her açıyla) parça kopar, hafif
  obje (`LightProp`) olarak uçar; raund geri sayımında yerine döner (`Runtime/Impact/BreakableRailing`, `CombatRoundReset`). Her makine
  kendi simüle ettiği arabalar için kırar (koniler gibi).
- `BridgeBuilder` yolun yerden yükseldiği kısma güverte ve ayak yapar. Vadi/göl tabanını kaplayan düşme kutusu: düşen
  son kapıya döner. Köprünün üstüne kutu konmaz.

#### Tunnel (tünel), opsiyonel, son aşamada
- Heightmap arazi tavan yapamaz. Tünel = tüp meshi + iki ağızda `TerrainData.SetHoles` + üstte tepe.
- Ağızlar için projede hazır bir prefab var: `CityGenTunnelPortal` (hafızadaki kural: önce mevcut prefablar).
- 60–120 m, düz ya da çok hafif kavisli (kamera). İçeride boost pad.
- Risk: kamera ve ışık. Bu yüzden en son ve opsiyonel.

#### BoostPad
- Bağımsız parça değil, diğer parçaların yerleştirdiği bir obje: viraj çıkışları, rampa önleri, tünel içi.
- Davranış: Üstünden geçen arabaya kısa bir ileri itme ve biraz boost tankı. Oyunda boost tankı zaten var. Yeni
  küçük bir oyun component'i olacak: `BoostPad` (host'ta tetiklenir, efekt herkeste).
- Turda 3–6 adet.

---

## 7. Alternatif yollar (Fork) — iptal edildi

> 2026-12-08: Yan yollardan vazgeçildi; bu bölüm sadece kayıt için duruyor. Kod yazılıp geri alındı, oyunda hiçbir iz yok.

### 7.1 Geometri
- Yan yol, ana yolun s_a noktasında ayrılıp s_b noktasında tekrar bağlanan ayrı bir spline.
- Ayrılma açısı 15–25°. İlk 30 m'de iki yol yan yana açılır (Y şekli), birleşmede de aynısı. Kafa kafaya birleşme yok.
- Yan yolun kontrol noktaları ana yoldan 25–70 m yana kaydırılır. İki yol birbirini görmeyecek kadar ayrılır (arada
  tepe, kaya ya da orman).
- Yan yolun kendi parçaları olabilir: kanyon, GapJump, kicker, köprü.

### 7.2 Tipler
| Tip | Kısa / riskli | Uzun / güvenli |
|---|---|---|
| **Risk-ödül** | Dar, GapJump ya da kanyon, 1 değerli kutu | Geniş, 2 kutu sırası |
| **Üst / alt yol** | Kicker'la çıkılan sırt yolu: düz, açık, füzeye açık | Vadi tabanı: kıvrımlı, siperli |
| **Yan yana iki kanyon** | Biri dar ve kısa | Diğeri geniş ve uzun |

### 7.3 Denge kuralları
- İki yolun hız profiliyle hesaplanan süre farkı ≤ %8. Kısa yol daha hızlı olmalı ama zor.
- Bir turda en fazla 2 ayrım. Ayrım, start düzlüğünün içinde ya da ilk 300 m'de olmaz.
- Ayrım noktası en az 80 m önceden görülür: işaret direği ya da yol kenarında tabela (skin'den).

### 7.4 Oyuna etkisi (`RaceMode` değişiklikleri)
Bugün ilerleme tek bir `path` ve kapılarla hesaplanıyor (`ClosestOnLeg`, `FollowPath`). Yapılacaklar:

1. **Veri:** `RaceTrackSet.Track`'e opsiyonel `branches[]` eklenir: `{ forkIndex, mergeIndex, Vector3[] points,
   int[] mainIndex }`. Yan yolun her noktası, ana path'teki karşılık gelen indekse orantılı olarak eşlenir.
   Branch yoksa her şey bugünkü gibi çalışır.
2. **Kapı kuralı:** Ayrım ile birleşme arasında **ana yolda kapı olmaz**. Bir sonraki kapı birleşmeden en az 30 m
   sonra konur. Böylece iki yolu seçen de aynı kapıları geçer.
3. **İlerleme:** `ClosestOnLeg` ana path'e ek olarak bu bacaktaki yan yol noktalarına da bakar. Yan yoldaki en
   yakın nokta daha yakınsa onun `mainIndex`'ini döndürür. Sıralama ve "geride X m" doğru kalır.
4. **Ters yön uyarısı:** Yan yoldayken yan yolun yönüne göre hesaplanır.
5. **Botlar:** `FollowPath` ayrıma yaklaşırken bir kez seçim yapar: beceriye ve yolun riskine göre ağırlıklı zar
   (`BotGoal` değişmeden). Seçilen yolun noktalarını birleşmeye kadar takip eder. Seçim tur başına yenilenir.
6. **Reset:** Son kapıya dönüş bugünkü gibi. Kapı ayrımdan önce olduğu için sorun yok.

---

## 8. Kutu yerleşimi

Bugün `CombatRaceMode.PlacePickups` 170 m'de bir yolun ortasına 3'lü sıra diziyor. Yeni sistemde:

- Generator `CombatTrackData` component'ini doldurur (oyun assembly'sinde, `CarParty.Modes` içinde):
  `spots[] = { position, kind }`, `kind`: **Row** (sıra kutusu), **Reward** (ödül kutusu), **Lure** (yem).
- `CombatRaceMode` sahnede `CombatTrackData` varsa ondan okur, yoksa bugünkü `PlacePickups` ile devam eder. Elle
  yapılmış eski haritalar (Dino, Future, Poligon, Travertine) etkilenmez.
- Kutu tipi yine `Weapons.Pick` ile rastgele. `Reward` noktaları sadece gizemli kutu olasılığını ve nadir silah
  ağırlığını artırır (küçük bir parametre). Silah dengesine dokunulmaz.

Kurallar:
| Nerede | Ne |
|---|---|
| CombatZone | 1 sıra, 3–5 kutu, yol genişliğine yayılmış |
| Kanyon / boğaz girişinden 40–60 m önce | 1 Reward |
| Rampa uçuş yolu / tepe üstü | 1 Reward, havada |
| Yan yol, kısa | 1 Reward |
| Yan yol, uzun | 2 sıra |
| Genel | İki kutu noktası arası ≤ 250 m. Start'tan sonraki ilk 90 m ve finişten önceki son 90 m boş |
| Yasak | Boşluk atlamasının iniş alanı, keskin virajın tepe noktası, boğazın içi |

Botlar bugünkü `BoxValue` ile kutuları değerlendiriyor. Reward noktalarına biraz daha değer verilir.

---

## 9. Görüş hattı (line of sight)

Önden atılan silahların (roket, silah, güdümlü) eğlencesi görüş hattına bağlı. Generator her örnekte "40 m ve 80 m
ilerisi görünüyor mu?" sorusunu hesaplar: araziye ve siperlere karşı ışın testi, sahne yerine distance field ve
yükseklik haritası üstünde, yani saf veri.

- **Açık oran:** Turun yaklaşık %40–60'ında 80 m ilerisi görünmeli.
- **En uzun açık bölüm:** 7 sn'den uzun olmamalı. Daha uzunsa önden atılan her şey isabet eder; generator araya bir
  siper ya da tepe ekler.
- **Kapalı bölüm:** En az 2 yerde (kanyon kıvrımı, tepe arkası, siperli alan) görüş kırılmalı.
- Editörde ısı haritası olarak gösterilir: yeşil açık, kırmızı kapalı.

---

## 10. Temalar

> **Durum (2026-12-08): iki tema yapıldı (çöl tatbikat alanı, dinozor ormanı).** Beyaz traverten ve neon şehir beğenilmedi, kaldırıldı; yerlerine başka temalar düşünülecek. Aşağıdaki 10.0 yapılanı anlatır. 10.1 ve sonrası ilk tasarım:
> `CombatTheme` asset'i ve imza tehlikeleri henüz yok, tema şimdilik tanımın Look alanlarıyla kuruluyor.

### 10.0 Yapılan: tema haritaları

Menü: `Car Party/Combat Generator/Theme Maps/Build All` (ya da tek tek). Kod: `Editor/CombatThemes.cs`.
Komut asset'leri yeniler, sahneleri yeniden kurmaz. Her tema bir tanım (`Definitions/Combat_<Key>.asset`), bir sahne
(`Map_Combat_Gen_<Key>`) ve `Themes/<Key>/` altında asset'lerden oluşur: biyom, skin, yol profili, tarif ve malzemeler.

| Anahtar | Ad | Zemin | Yol | Su | Kit (eski haritadan) |
|---|---|---|---|---|---|
| Military | Tatbikat Alanı / Training Ground | Kanyon kum, toprak, kızıl kaya; saman rengi çimen, kaktüs, sarı kuru çalı, ölü ağaç | kumlu toprak | yok | tanklar, sığınak, hangar, radar, helikopter, hedef, bayrak |
| Jungle | Dinozor Ormanı / Dino Jungle | Çay yeşili çimen, toprak, yosunlu taş | çamurlu toprak | yeşil göl | brachiosaurus, raptor heykeli, fosil, kütük |

- **Işık:** `CombatAtmosphere`, tanımın Look kısmında. Değerler eski haritanın `DriftAtmosphere` ayarlarından
  alındı. `Game/CombatAtmosphereSetup` (build step) bunları sahneye uygular.
- **Simge objeler (landmark):** `Race/Landmarks.cs`. Skin'in `landmark` rolü yoldan 60–200 m uzağa, birbirinden en az
  140 m aralıkla, yola dönük yerleşir ve çarpışması yoktur. Ağaçlar bunlardan sonra dağıtılır, simgelerin çevresi
  boş kalır.
- **Olduğu gibi roller:** Skin rolündeki `asIs`, prefabın kendi ölçüsünde konmasını sağlar (tank, sığınak, bariyer).
- **Kit çıkarma:** `Editor/ThemeKit.cs`. Eski haritaların FBX'leri malzemesiz içe aktarılıyor, malzemeler eski
  sahnelerden obje adına göre okunuyor. Bazı objeler haritadaki bütün kopyaları tek mesh'te tutuyor (bir sıra
  ağaç, bir silüet). `KeepOne` bu mesh'i bağlantılı parçalara ayırıp en büyük grubu bırakır.
- **Renkli kopyalar:** `CombatThemes.Recoloured` bir prefabı başka renkte kopyalar (çölün sarı kuru çalıları, kaktüsler).
- **Göl:** Ağaçlar göl kontrolünde kendi yüksekliğiyle değil, altındaki zeminle ölçülür. Pivotu tabanının üstünde
  olan bir model (palmiye) suyun üstünde sayılıp göl dibine dikiliyordu.
- **Parti modelleri:** `Art/Resources/Party/*.fbx` de malzemesiz geliyor (oyun `CityPalette`'i çalışma anında veriyor).
  `ThemeKit.Paletted` bunların paletli kopyasını `Themes/Shared/` altına prefab olarak kaydeder.
- **Seed:** Her tema kendi seed aralığından arar (20, 40…). Hatasız ve tarifin tamamını yerleştiren ilk seed
  seçilir.

Savaş haritasının görünüşü ve kimliği **temadan** gelir. Temalar mevcut el yapımı savaş haritalarından çıkıyor:
o haritaların modelleri, malzemeleri ve hareketli düzenekleri zaten projede. Hafızadaki kural geçerli:
**yeni model yok, mevcut prefablar ve model parçaları.**

### 10.1 Tema neyi belirler, neyi belirlemez
| Tema belirler | Tema belirlemez |
|---|---|
| Arazi katmanları, ağaç / kaya / çim scatter'ı, gökyüzü, ışık, sis | Parçaların geometri kuralları (atlama fiziği, genişlik, görüş hattı) |
| Yol malzemesi ve yüzeyi (asfalt / toprak / beton) | Validator sınırları |
| Kenar tipi: set, alçak duvar, korkuluk | Kutu yerleşim kuralları |
| Her parça rolünün **kaplaması**: siper, boğaz kapısı, köprü, tünel ağzı, rampa, boost pad, ayrım tabelası, kapı direkleri | Yan yol mantığı |
| Uzak manzara objeleri (landmark) | |
| Parça tercihleri (tarifte hangi parçalar daha sık) | |
| Opsiyonel tek bir imza tehlikesi (10.4) | |

Böylece bir parçanın kodu bir kez yazılıyor. Örneğin "siper" parçası askeri temada tank enkazı, ormanda devrilmiş
kütük, şehirde neon sütun oluyor, ama yerleşim kuralı aynı.

### 10.2 Veri yapısı
```
CombatTheme (ScriptableObject)
  biome         → TrackBiome asset'i (arazi, scatter, gökyüzü; TrackGen'in tipi, sadece yeni asset)
  road          → malzeme + DriveSurface (Asphalt / Dirt / Concrete / Sand)
  edge          → Berm | LowWall | Rail   (+ malzeme / prefab)
  skins         → rol başına prefab listesi: Cover, ChokeGate, BridgeDeck/Rail/Pier, TunnelPortal,
                  Ramp, BoostPad, ForkSign, GatePillar, TrackDressing (yol kenarı küçük objeler)
  landmarks     → oyun alanı dışında, uzaktan görünen büyük objeler + yerleşim kuralı
  pieceWeights  → tarif boşluklarında hangi parçalar tercih edilir
  hazard        → opsiyonel imza tehlikesi (prefab + parametreler)
  atmosphere    → ışık, sis, gece mi, müzik havuzu
```
Klasör: `Assets/_Game/CombatGen/Themes/<Tema>/` → `Theme_<Tema>.asset`, `Biome_<Tema>.asset`, `Kit/` (prefablar).

### 10.3 Kit çıkarma (model parçalarından prefab)
Mevcut savaş haritaları tek bir FBX olarak yapılmış (`Art/Arenas/CombatDino.fbx`, `CombatPoligon.fbx`,
`CombatFuture.fbx`, `CombatTravertine.fbx`). İçlerindeki ayrı objeler (tank, sığınak, kütük, fosil, kule, kapsül...)
kit parçası olabilir.

- Editör aracı `ThemeKitExtractor`: FBX'in seçili alt objelerinden prefab üretir. Malzeme `CityPalette` ve haritanın
  kendi malzemeleri olarak kalır. Pivot tabana alınır, basit collider eklenir (kutu / kapsül).
- Birleştirilmiş objeler (`DECO_CombatPoligon_props` gibi tek mesh hâline gelmiş gruplar) kullanılamaz. Sadece ayrı
  duran objeler alınır. Her tema için hangi objelerin ayrı olduğu çıkarma sırasında kontrol edilir.
- Ek kaynaklar: `Art/Resources/Party/` (patlayıcı variller, konteynerler, jersey bariyer, köprü parçaları, rampa,
  tünel ağzı, şehir binaları), `Art/Drift/` (liman, geçit, çay bahçesi setleri), TrackGen biyomlarının kayaları.

### 10.4 İmza tehlikesi
Her temanın en fazla bir tane hareketli, temaya özel unsuru olur. Mevcut haritalarda bunların çoğu zaten yazılmış.
Generator bu düzeneklerin işaretlerini (`MK_*`) uygun parçaya yerleştirir. Düzenek kodu mevcut rig'lerden
**taşınır**, yeniden yazılmaz.

- Zaman tabanlı olmalı (sunucu saatinden konum), ağ senkronu gerektirmemeli. Mevcut rig'ler zaten böyle.
- Uyarı vermeli: gölge, lamba ya da ses. Sürpriz ölüm değil, okunabilir tehlike.
- Validator kontrol eder: tehlike boğazda değil, atlama inişinde değil, kutu noktasında değil.

### 10.5 Tema kataloğu

#### Askeri Bölge (kaynak: Poligon)
- **His:** Kurak, sarı-toprak bir atış alanı. Kum torbaları, tank enkazları, hangarlar, radar direği, bayraklar.
- **Yol:** Toprak, düzlüklerde beton pist. Kenar: **set** (kum torbası ve toprak; Poligon'daki `berm`).
- **Kaplamalar:**
  - Siper: tank enkazları, beton bloklar, konteynerler, jersey bariyer
  - Boğaz: tank tuzağı (kirpi) sıraları arasında dar geçit, iki sığınak arası
  - Tünel: sığınak / hangar içinden geçiş
  - Rampa: beton rampa (`BombRamp`), devrilmiş konteyner
  - Köprü: askerî seyyar köprü (`BombBridge*`)
  - Ayrım tabelası: askerî yön levhası
- **Landmark:** radar direği, helikopter, hangarlar, ışık direkleri.
- **Parça tercihi:** CombatZone ↑ (açık arazi, uzun beton pist bölümü), Chokepoint ↑, CrestJump ↑, Canyon ↓.
- **İmza tehlikesi:** **Hareketli hedef rayları.** Poligon'daki `MK_TARGET_RAIL` düzeneği yol boyunca kayan hedef
  tahtaları; siper gibi davranır ama yer değiştirir. Alternatif: patlayıcı varil grupları (`BombBarrelRed`,
  mevcut `Blasts` ile).

#### Dinozor Vadisi (kaynak: Dino)
- **His:** Sık orman, eğrelti otları, nehir, şelale, fosiller, pterodaktiller, uzun boyunlu dev bir dinozor.
- **Yol:** Toprak. Kenar: **set + yoğun bitki**.
- **Kaplamalar:**
  - Siper: devrilmiş kütükler, fosil kemikleri, dev kayalar
  - Boğaz: şelalenin arkası, iki kaya arası
  - Köprü: kütük köprü (`LogBridge`), nehir üstünde
  - Tünel: kaya tüneli / tapınak ağzı
  - Rampa: devrilmiş kütük rampası, doğal kaya rampası
  - Ayrım tabelası: meşaleli ahşap levha
- **Landmark:** raptor heykeli, fosil, uzak tepeler, uçan pterodaktiller.
- **Parça tercihi:** Canyon ↑, Bridge ↑ (nehir), Fork ↑ (orman içi yan yollar), CombatZone ↓ (dar, boğucu).
- **İmza tehlikesi:** **Yürüyen dev dinozor.** `CombatDinoRig`'teki uzun boyunlu, sabit bir döngüde yolun
  üstünden geçiyor; gölge ve yanıp sönen lambalarla uyarıyor. Generator bir CombatZone ya da düzlük üstüne
  "geçit" işaretlerini koyar.

#### Gelecek Şehri (kaynak: Future)
- **His:** Cam kuleler, neon çizgiler, maglev trenleri, cam tüpler, havada taksiler, park ve göl.
- **Yol:** Beton / asfalt, parlayan kenar çizgileri. Kenar: **korkuluk** (cam ve ışık şeridi). Arazi büyük ölçüde
  düz, yükseklik yükseltilmiş yollardan gelir.
- **Kaplamalar:**
  - Siper: neon sütunlar, kapsüller, cam paneller
  - Boğaz: cam tüp girişi
  - Köprü: **yükseltilmiş otoyol** (uzun köprüler, korkuluklu ama aralıklı; boşluktan düşmek mümkün)
  - Tünel: cam tüp (`ROAD_CombatFutureTube`)
  - Rampa: ışıklı rampa
  - Boost pad: ışıklı halka (`GlowHoop`)
- **Landmark:** kuleler, kule tepesindeki halka, şehir silueti, maglev hattı.
- **Parça tercihi:** Bridge ↑↑ (iki seviyeli yollar), Tunnel ↑, Fork ↑ (üst yol / alt yol), Canyon ✗.
- **İmza tehlikesi:** **Manyetik tüp.** `CombatFutureRig`'te tüpten geçen arabayı çeken kuvvet zaten var. Tüp
  içinde hızlandırıcı gibi çalışır; arkadan atılan mayın ve yağ için tehlikeli bir koridor. Maglev trenleri sadece
  görsel (arabaya temas etmiyor).

#### Traverten Terasları (kaynak: Travertine)
- **His:** Bembeyaz teraslar, turkuaz havuzlar, buhar, yamaç paraşütçüleri, antik kemerler.
- **Yol:** Açık renkli taş / toprak. Kenar: **alçak traverten duvarı**.
- **Kaplamalar:**
  - Siper: antik sütunlar, kaya blokları
  - Boğaz: antik kemer (`Arch`)
  - Köprü: taş geçit (`Causeway`), göl üstünde
  - Rampa: **teraslar.** Basamak basamak inen düşüşler doğal rampa görevi görüyor
- **Landmark:** kasaba, uçurum yüzü, paraşütçüler.
- **Parça tercihi:** **StepDrop** ↑↑ (temaya özgü, aşağıda), Downhill ↑, Bridge ↑.
- **İmza tehlikesi:** **Havuzlar.** Yolun dışında kalan havuzlar; içine düşen araba sıfırlanıyor
  (`CombatTravertineShow`). Bu da itip düşürme fırsatı.

### 10.6 Temaların getirdiği genel parçalar
Bazı temalar yeni bir parça ihtiyacı doğuruyor. Bunlar temaya özel değil, **genel** parçalar olarak yazılır; başka
temalar da kullanabilir:
- **StepDrop:** 3–6 basamakla inen yol. Her basamakta 0,5–1,2 m düşüş, hızlı gelende kısa uçuşlar. Teraslar,
  yamaç tarlaları, şehir merdivenli plazaları.
- **Elevated:** Yerden 6–15 m yüksekte uzun yol bölümü (köprünün uzun hâli), aralarında rampalarla iniş-çıkış.
  Şehir ve askeri temada çalışır.
- **WaterSplash:** Sığ su geçidi. Hafif yavaşlatır ve sıçrama efekti verir. Yeni bir `DriveSurface` (Water) gerekir.
  Ormanda nehir, travertende havuz kenarı.

### 10.7 Sonraki temalar (aynı yöntemle)
Projedeki diğer setlerden çıkabilecekler: **Liman** (`Art/Drift/PortGenerated`, konteyner kümeleri, vinçler),
**Dağ Geçidi** (`PassGenerated`), **Çay Bahçesi** (`TeaGenerated`, teraslı yamaç; StepDrop'a uygun), **Şehir**
(`CityGen*` binaları, tünel ağzı), **Gece Körfezi** (TrackGen'in Gulf Night biyomu).

---

## 11. Doğrulama (`CombatValidator`)

TrackGen'in `TrackValidator`'ı (eğim, katlanma) önce çalışır. Ardından savaş ölçüleri:

| Kontrol | Sınır | Şiddet |
|---|---|---|
| Tur uzunluğu | hedef ±%10 (varsayılan 4,8 km) | Hata |
| Tur süresi (hız profili) | Dino haritasının aynı hız profiliyle ölçülen süresi ±%15 | Uyarı |
| En dar yarı genişlik | ≥ 4 m | Hata |
| Boğaz sayısı | 1–3 | Uyarı |
| Atlama iniş alanı | Düz, yolda, ≥ 40 m düz | Hata |
| Boşluk atlaması | d ≤ 0,7 × d(min kalkış hızı) | Hata |
| Yan yol süre farkı | ≤ %8 | Uyarı (> %15 hata) |
| Ayrım–birleşme arasında kapı | yok | Hata |
| Yan yol ana yolu kesmiyor | ayrım / birleşme hariç | Hata |
| Kutu aralığı | ≤ 250 m | Uyarı |
| Görüş hattı açık oranı | %40–60 | Uyarı |
| En uzun açık bölüm | ≤ 7 sn | Uyarı |
| Parça arası nefes | ≥ 60 m | Uyarı |
| Siper yolun üstünde | yok | Hata |

Hata varsa üretim durur (seed'le üretimde otomatik seed + 1, elle düzenlemede editörde kırmızı).

---

## 11b. C6'da yazılanlar

- **Plan kuralları** (`Rules/PlanRules.cs`): `lap-time` (80–150 sn, uyarı), `choke-count` (1–3, uyarı),
  `jump-landing` (inişte yarıçap ≥ 250 m, hata; tepe atlaması ve rampa artık böyle bir yeri hiç seçmez), `piece-gap`
  (≥ tarifin nefes mesafesi, uyarı), `box-gap` (açık yolda ≤ 270 m, uyarı). Önceden: `lap-length`, `min-width`.
- **Kurulum kuralları** (`ICombatBuildRule`, `Rules/BuildRules.cs`): `sight-line` (her noktadan göz hizasında 80 m
  ilerisi araziye, ağaç/kayaya ve siperlere karşı; açık oran %40–60, en uzun açık ≤ 7 sn, en az 2 kapalı bölüm;
  uyarı), `cover-off-line` (siper yolun üstünde değil, kenarından en az 1 m dışarıda, hata).
- **Köşe kesme** (`Rules/CornerCuts.cs`): lap üstünde 40–320 m aralı iki nokta arasındaki düz çizgi koridorda, ≤ 24°,
  yol yüksekliğine ±2,5 m yakın ve ağaç/kaya yoksa ve yolun ~%62 hızıyla bile %3 kazandırıyorsa açık sayılır; ortasına
  kaya öbekleri konur (rapor edilir).
- **Oyunda hata**: plan hata verse de oyunda harita kurulur (hata konsola yazılır); editörde kurulmaz, kırmızı gösterilir.
- **Bulgu:** iki haritada da 80 m ilerisi turun %92–96'sında görünüyor (virajlar geniş, yol 12–14 m). Oyunda
  güdümlü/silah/EMP hedefi sadece menzil ve açıyla seçiyor, görüş hattına bakmıyor; siper şu an sadece mermiyi
  fiziksel olarak keser. **Karar (2026-12-08): eşik gevşetildi** — açık oran %30–98, en uzun açık bölüm ≤ 75 sn, en az
  2 kapalı bölüm; kural sadece uç durumları işaretler.

## 12. Editör

- **Debug görünümleri** (generator inspector'ında, kullanıcı başına kaydedilir): kenar türleri, set parçaları (adı ve
  aralığıyla), kutular (altın: ödül, mavi: havada) ve boost pad'leri, düşme kutuları, görüş hattı (yeşil/kırmızı),
  atlama yayları (en yavaş ve hızlı kalkış), köşe kesmeleri.
- **Parçaları elle düzenleme:** "Edit by hand" yerleşen parçaları tanıma kopyalar; liste inspector'da (tip, başlangıç,
  bitiş, sil), "Drag piece ends" açıkken uçlar sahnede sürüklenir, bırakınca yeniden üretilir; "Back to the recipe".


- `CombatTrackGeneratorEditor`: Seed alanı, "Yeni seed", "Üret", tarif seçimi, biyom seçimi.
- Sahne görünümünde parça aralıkları renkli şeritler hâlinde. Uçları sürüklenebilir; parça tipi değiştirilebilir.
- Debug görünümleri:
  - Atlama yayları (beklenen min/maks kalkış hızıyla)
  - Görüş hattı ısı haritası
  - Kutu noktaları ve tipleri
  - Yan yolların süre karşılaştırması
- Menü: `CarParty/CombatGen/Yeni Harita`. Sahneyi `Map_Combat_Gen_<isim>` olarak kurar, `CombatRaceMode`'a bağlar.
  TrackGen'deki `RaceModeTracks`'in karşılığı.

---

## 13. Test stratejisi

EditMode unit testleri (saf veri, hafif):
- İskelet: kapalı, kendini kesmiyor, uzunluk hedefte, aynı seed aynı sonuç.
- Tarif yerleşimi: zorunlu parçalar var, nefes mesafeleri, uygunluk kuralları.
- Atlama matematiği: tepe yarıçapı, boşluk mesafesi, iniş alanı.
- Yan yollar: mainIndex eşlemesi monoton, süre farkı hesabı, kesişme yok.
- Kutu kuralları ve görüş hattı oranı küçük bir test haritasında.
- `RaceMode` yan yol ilerlemesi: sentetik path üstünde `ClosestOnLeg`.

PlayMode testi yok. Her aşamanın sonunda kullanıcı oyunda sürer ve geri bildirim verir.

---

## 14. Aşamalar

| Aşama | İçerik | Çıkış kapısı |
|---|---|---|
| **C1: İskelet ve doğal yol** | Modül ve asmdef'ler, `CombatTrackDefinition`, koordinatör, seed iskeleti, doğal kesit, değişken genişlik, setler, arazi; sınır katmanları (omuz, kenar bölgesi, yamaç ve set), `ICombatPiece` / `IEdgeKind` / `ICombatSkin` iskeleti ve nötr skin | ✅ Yazıldı. Seed'den yol Meadow'da kuruluyor (4,8 km, ~4 sn), sınırlar duvar gibi durmuyor, 17 EditMode testi geçiyor. Oyunda sürüş C3'te (moda bağlama) |
| **C2: Parça altyapısı ve yükseklik parçaları** | `PieceSpan`, tarif, yerleştirme; Start, CombatZone (siperle), Downhill, CrestJump, Canyon, Chokepoint; TrackGen shaper kancası; tüm sınır türleri (ağaç kümesi, düşüş, açık alan) ve çeşitlilik kuralları | ✅ Yazıldı. Varsayılan tarif (`Recipe_Default`) 8 seed'in hepsinde turu kuruyor, parçalar tura dağılıyor. Sınır türleri: yamaç, set, ağaç kuşağı, kuru dere yatağı, açık alan. Gerçek düşüş (uçurum) köprüyle birlikte C4'te. 38 EditMode testi |
| **C3: Oyuna bağlama** | `RaceTrackSet.Track` doldurma, `CombatTrackData`, `CombatRaceMode`'un noktaları okuması, `BoostPad`, koridor dışı uyarısı + 10 sn sonra ışınlama (HUD dahil), sahne kurulumu | ✅ Yazıldı. 30 kapı, 8'lik grid, bot yolu, 75 kutu noktası (ödül ve havada kutular), 6 boost pad, koridor dışı uyarısı + 10 sn sonra yola ışınlama. Menü: `Car Party/Combat Generator/Combat Map: Meadow`. 47 EditMode testi. Oyunda sürüş testi kullanıcıda |
| **C4: Rampalar ve köprü** | Yarım şerit rampa (oklu kama, iniş üstünde havada 3'lü kutu sırası), vadi üstünde köprü (yolun iki yanında 38 m tabanlı dere yatağı kazılır, `BridgeBuilder` güverte ve ayak yapar), köprü altında düşme kutusu (düşen son kapıya döner) | ✅ Yazıldı. 56 EditMode testi. Boşluk atlaması, kırık köprü ve kicker C5'e taşındı (ana yolda zorunlu boşluk yavaşlamış arabayı kilitler; yan yolda riskli seçenek olarak anlamlı). Patlayan variller opsiyonel aşamaya (ağ senkronu gerekir) |
| ~~**C5: Alternatif yollar**~~ | **İptal (2026-12-08, kullanıcı kararı).** Yan yollarla birlikte ona bağlı boşluk atlaması, kırık köprü ve kicker rampası da yapılmayacak | — |
| **C6: Doğrulama ve editör** | Plan kuralları (tur süresi, boğaz sayısı, atlama inişi, parça arası, kutu aralığı), kurulum kuralları (`ICombatBuildRule`: görüş hattı, siper yarış çizgisinde mi), köşe kesme bulma ve kayayla kapatma, debug görünümleri, parçaları elle düzenleme / sahnede sürükleme | ✅ Yazıldı. 67 EditMode testi. İki harita hatasız kuruluyor. Görüş hattı eşiği gevşetildi (kilitlenme görüş hattına bakmıyor) |
| **Sonrası (kapsam dışı)** | Temalar (bölüm 10), tünel, yıkılan duvarlar, patlayan variller | — |

---

## 15. Kararlar (2026-12-07)

1. **Yol yüzeyi:** Tek tip (asfalt ya da toprak) ve karışık haritalar ikisi de olacak (4.3).
2. **Düşme:** Köprüden ve uçurumdan düşüp respawn olmak kabul.
3. **Uzunluk:** Tur sayısı lobide seçiliyor. Tur uzunluğu Dinozor Vadisi kadar, yaklaşık 4,8 km.
4. **Eski haritalar:** Dino, Future, Poligon ve Travertine ilerleyen aşamalarda kaldırılacak. Bu işin kapsamında değil.
5. **Push:** TrackGen'deki gibi, sistem tamamen bitince tek seferde.
6. **Koridor dışı:** Uyarı ve 10 sn geri sayım, sonra ana yola ışınlanma (4.4).

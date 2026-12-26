# Prosedürel Pist Üretici (Race Track Generator): Tasarım Belgesi

Durum: **M1–M9 yazıldı, sistem tamam.** Portfolyo dökümü: [TrackGenBreakdown.md](TrackGenBreakdown.md). Sistem bütünüyle bitince commit/push edilecek. Kod: `Assets/_Game/TrackGen/`.

Sistem **yeni ve bağımsız**: bugünkü `PrototypeBuilder` hazır bir Blender modelinden sahne kuruyor, pist üretmiyor. Üretici
kendi assembly'lerinde (`CarParty.TrackGen`, `CarParty.TrackGen.Editor`, `CarParty.TrackGen.Tests`) yaşıyor ve oyunun geri
kalanına bağımlı değil. Bölüm 2'deki bağlantılar oyuna bağlanma aşamasında (M3–M4) tek yönlü eklenecek: üretici oyunun
tiplerini kullanacak, oyun üreticiyi bilmeyecek.
Kardeş belge: `procedural_touge_generator_project.md` (touge / dağ yolu üretici). Bu belge onun yarış pisti için
uyarlanmış hâli. Yol omurgası (spline → örnekleme → mesh) iki araçta ortak, üstüne yarışa özgü sistemler ekleniyor.

---

## 1. Vizyon

Bir merkez hattı (spline) çiziyorsun. Araç bundan **YARIŞ ve SAVAŞ YARIŞI modlarında doğrudan oynanabilir** bir harita
üretiyor:

- asfalt, beyaz çizgi, kerb, çim şeridi, çakıl havuzu, asfalt run-off,
- pist sınırları ve bunların oyun içi karşılığı (tutuş kaybı, geri koyma),
- lastik duvarı, armco ve beton duvar gibi bariyerler,
- çevre: ağaç, çim, tribün, tabela, fren levhaları, marshal kulübeleri,
- debris: lastik izleri, yolun dışına dökülmüş lastik kırıntısı (marbles), çakıl taşması, devrilebilen koniler ve lastikler,
- ve oyunun kullandığı veri: kapılar (gates), grid, `fallY`, botların takip ettiği hat.

İki hedef birlikte geçerli:
1. **Oyun:** Üretilen sahne, mevcut `RaceMode` / `CombatRaceMode` ile hiç elle düzeltme gerekmeden çalışmalı.
2. **Portfolyo:** Touge belgesindeki gibi her alt sistem açıklanabilir ve debug görünümleriyle gösterilebilir olmalı.

---

## 2. Mevcut sistemlerle bağlantı (sıfırdan yazılmayacak şeyler)

Proje bugün zaten şunlara sahip. Üretici bunları **besliyor**, kopyalamıyor:

| Var olan | Ne yapıyor | Üretici ne verecek |
|---|---|---|
| `RaceTrackSet.Track` (`Runtime/Modes/RaceTrackSet.cs`) | gates, gateHalfWidths, spawns, fallY, path, gatePathIndex | Hepsini doğrudan üretip dolduracak |
| `RaceMode` botları (`FollowPath`, `ClosestOnLeg`) | `path` üzerinde ilerliyor, virajda yavaşlıyor | Merkez hattı yerine **yarış çizgisi + hız profili** |
| `DriveSurface` asset'leri (`Resources/DriveSurfaces`: Asphalt, Kerb, Gravel, Grass, Sand, Dirt, Concrete) | Her tekerlek için tutuş, toz, debris, ses, titreşim | Her şeridin hangi yüzey olduğu |
| `DriveSurfaceTag` / `IDriveSurfaceProvider` | Collider'ın yüzeyini söylüyor | Pist için bir **provider**: noktanın şerit bandına bakıp yüzeyi döndürüyor (bkz. 6.3) |
| `ImpactSurfaceTag` | Çarpma sesi ve efekti | Bariyerlere: lastik, metal, beton |
| `PrototypeBuilder` stamp sistemi (`RaceTrackScenes.cs`, `RaceHighland.cs`) | Kaynak değişince sahneyi yeniden kuruyor | Aynı desen: `TrackDefinition` asset'inin hash'i değişince sahne yeniden üretilir |
| `ArtSource/Tracks/<model>.path.json` | Blender pistlerinin merkez hattı | **Göç yolu:** mevcut 4 pist bu dosyadan spline'a çevrilip yeniden giydirilebilir |

**Sonuç:** Üretici, Blender'da elle modellenen pistlerin yerini alabilecek ya da onları zenginleştirebilecek bir
"editor-time" araç. Oyun çalışırken hiçbir şey üretilmiyor, her şey sahneye pişiriliyor (baked). Bu yüzden ağ
senkronizasyonu derdi yok: herkes aynı sahneyi yüklüyor.

---

## 3. Genel mimari

```
TrackDefinition (ScriptableObject, kaynak veri)
   │  kontrol noktaları, profil anahtarları, seed, biome, override'lar
   ▼
TrackGenerator (koordinatör, sırayı yürütür; her adım ayrı yeniden üretilebilir)
   1. Spline           → TrackSpline (centripetal Catmull-Rom, kapalı döngü)
   2. Sampling         → TrackSample[] (pozisyon, frame, mesafe, eğrilik, genişlik, bank)
   3. Analysis         → CornerInfo[], speed profile, racing line
   4. Cross-section    → her örnek için şerit bantları (asfalt / kerb / çim / çakıl / bariyer)
   5. Validation       → hata ve uyarı listesi (üretim bunlarla durabilir)
   6. Road meshes      → bant başına submesh, 100 m'lik chunk'lar
   7. Terrain          → arazi + yol çevresinde kesme/dolgu
   8. Barriers         → lastik duvarı, armco, beton; sadeleştirilmiş collider'lar
   9. Race data        → gates, grid, fallY, path → RaceTrackSet.Track
  10. Dressing         → kerb, çizgi, fren levhası, tabela, tribün
  11. Scatter          → ağaç, çim, kaya; kurallara göre
  12. Debris           → statik decal'lar + sınırlı sayıda dinamik obje
```

Her adım bir öncekinin **saf veri** çıktısını alıyor (`TrackSample[]`, `CornerInfo[]`, `CrossSection[]`). Böylece:
- matematik kısımları (1–5) Unity sahnesi olmadan EditMode unit test ile test edilebilir,
- tek bir sistem (örneğin sadece ağaçlar) diğerlerine dokunmadan yeniden üretilebilir.

---

## 4. Spline ve örnekleme (touge belgesindeki eksiklerin çözümü)

### 4.1 Centripetal Catmull-Rom (alpha = 0.5)
Uniform Catmull-Rom, kontrol noktaları sıkışık olduğunda **kıvrılma (cusp) ve kendi üstüne düğümlenme** üretir.
Centripetal parametreleme (alpha 0.5) bunu matematiksel olarak engeller. Kendi implementasyonumuzu yazıyoruz
(Unity Splines paketini değil), çünkü portfolyonun asıl konusu bu matematik. Daha sonra Splines paketinin
`SplineContainer`'ını sadece **editörde düzenleme arayüzü** olarak kullanmak opsiyonel.

### 4.2 Yay uzunluğuna göre (arc-length) örnekleme
Spline parametresi `t` ile örneklemek, eğrinin hızlı kısımlarında seyrek, yavaş kısımlarında sık nokta verir.
Çözüm: bir arc-length tablosu (t ↔ mesafe) kurup **sabit metre aralıklarıyla** örneklemek. Virajlarda sıklığı
eğriliğe göre artıran uyarlamalı mod da olacak (`maxAngleStep`, örneğin 2°).

### 4.3 Frame: eğim (bank) ve yükseklik profili
İki frame modu var (`FrameMode`):
- **Level (varsayılan, yarış pistleri):** `right = cross(worldUp, tangent)`, yani yan eksen her zaman yatay. Bank sıfırken
  yol tepe ve çukurlarda da yan yönde düz kalır. Sadece yolun dikey gittiği yerde tanımsız, bir yarış pistinde bu hiç olmaz.
- **RotationMinimizing (stunt pistleri):** double reflection (Wang ve ark. 2008) ile yan eksen en az dönmeyle taşınır.
  Loop ve dikey kısımlarda da çalışır. Kapalı döngüde dikişteki dönme farkı tura eşit dağıtılır.

Not: İlk planda RMF varsayılandı. Ama RMF eğimli bir virajda yolu kendiliğinden yana yatırır, oysa bir yarış pistinde
"bank yok" yatay demek. Bu yüzden yarış için Level doğru seçim, RMF stunt modları için ayrıldı.

İki modda da üstüne kontrol noktası başına **bank açısı (roll)** uygulanıyor (pozitif değer sağ kenarı alçaltır, yani sağ
viraj için yatış). Bank kontrol noktaları arasında yumuşak geçiyor.

Yükseklik kontrol noktasının Y'sinden geliyor. Ayrıca bir **eğim limiti** var: validator %12'yi geçen eğimi uyarı
olarak gösterir, çünkü araç fiziği daha dik yerlerde zorlanıyor.

### 4.4 Değişken ve asimetrik genişlik
Genişlik tek bir sayı değil, mesafeye bağlı iki ayrı eğri: `widthLeft(d)` ve `widthRight(d)`. Start düzlüğü geniş
olabilir, bir şikan dar. Viraj çıkışında dış taraf açılabilir.

### 4.5 İç kenarın katlanması
Bir noktanın merkezden yana ofseti `o`, o noktadaki eğrilik yarıçapı `R`'den büyükse (`o > R`), virajın iç kenarı
kendi üstüne katlanır. Çözüm üç katmanlı:
1. **Validator:** her örnekte `R_min > maxOffset_iç × 1.2` koşulunu kontrol et, ihlal eden yerleri sahnede kırmızı göster.
2. **Ofset eğrisini düzleştirme:** iç taraftaki bant kenarları ayrı bir 2B ofset poliçizgisi olarak hesaplanır,
   katlanan döngüler (self-intersection) kesilip atılır ve kalan kısım yumuşatılır.
3. Bu tek tek kerb, çim ve çakıl bantları için de geçerli: dış bantlar (bariyer 20 m dışarıda olabilir) en çok
   katlanma riski taşıyanlar, bu yüzden aynı temizleme her bant kenarına uygulanır.

### 4.6 Kesişmeler (figure-8, köprü)
İskoç Yaylaları gibi kendi üstünden geçen pistler için:
- spline örneklerinin 2B izdüşümü taranır, kesişme noktaları bulunur,
- iki geçiş arasındaki yükseklik farkı en az `bridgeClearance` (örneğin 6 m) olmalı, yoksa validator hata verir,
- üstteki geçiş bir köprü (parapetli), alttaki bir tünel veya kemer olarak işaretlenir,
- terrain deformasyonu sadece alttaki geçişe uygulanır,
- mesafe sorguları (6.3) aynı noktanın iki geçişini karıştırmamak için yüksekliği de hesaba katar. Kapı yerleşimi
  RaceMode'un mevcut kuralına uyar: kesişme bir kapı ayağının (leg) içinde kalır, kapılar kesişmeden en az 100 m uzakta durur.

### 4.7 Kapalı döngü
Yarış pistleri kapalıdır. Son kontrol noktası ilkine bağlanır, frame/UV'nin dikiş yeri (seam) start çizgisine
konur, böylece görünmez bir yerde kalır.

---

## 5. Pist analizi: viraj, hız ve yarış çizgisi

Diğer sistemlerin çoğu "burası viraj mı, ne kadar sert, araç buraya ne hızla geliyor?" sorusuna bağlı. Bu yüzden
analiz, mesh üretiminden **önce** geliyor.

### 5.0 Catmull-Rom'un eğrilik sınırı (M1'de ölçüldü)
Catmull-Rom sadece C1 süreklidir: teğet sürekli ama eğrilik kontrol noktalarında sıçrar. Bir çemberin 16 noktasından
geçen spline'ın yarıçapı %0.1'den az sapıyor, ama eğriliği 1/R etrafında ±%10 salınıyor. Hız profili eğriliğe bağlı
olduğu için M2'de eğrilik birkaç metrelik bir pencerede yumuşatılacak. Yetmezse C2 bir eğriye (kübik B-spline ya da natural
cubic) geçiş opsiyonel.

### 5.1 Eğrilik ve viraj tespiti
- Her örnekte işaretli eğrilik `κ = dθ/ds` (sağ/sol işaretli).
- Eşiği geçen ardışık örnekler bir `CornerInfo` oluşturur: başlangıç, apex (en yüksek κ), çıkış, yön, en küçük
  yarıçap, toplam dönüş açısı.
- Birbirine çok yakın ve zıt yönlü iki viraj **şikan**, aynı yönlü ikisi **çift apex** olarak etiketlenir.

### 5.2 Hız profili
Fizik tabanlı yaklaşık bir tahmin. Gerçek araç fiziğinin yerini tutmaz ama yerleşim kararları için yeterli:
1. Her örnekte viraj limiti: `v_max = sqrt(μ · g · R)`, bank açısı ile düzeltilmiş.
2. İleri geçiş: `v[i+1] ≤ sqrt(v[i]² + 2·a_hızlanma·ds)`.
3. Geri geçiş: `v[i] ≤ sqrt(v[i+1]² + 2·a_fren·ds)`.
4. Kapalı döngüde iki kere dönülür ki başlangıç noktası da doğru hesaplansın.

`μ`, `a_hızlanma` ve `a_fren` değerleri oyunun araç ayarlarından kalibre edilir: bir lab sahnesinde tipik bir aracın
gerçek değerlerine bakılır.

Bu profilin kullanıldığı yerler:
- **Fren noktaları** → fren levhaları (300/200/100), lastik izi decal'ları,
- **Run-off boyutu** → viraja giriş hızı ne kadar yüksekse dışarıdaki çakıl havuzu o kadar derin,
- **Botlar** → her örnek için hedef hız (bugün botlar sadece "önümüzdeki dönüş açısına" bakıyor),
- **Tur süresi tahmini** → `clockLapLength` yerine gerçek tahmini süre.

### 5.3 Yarış çizgisi
Pistin kullanılabilir genişliği içinde (kenarlardan `racingLineEdgeMargin` içeride), eğriliği en aza indiren yanal ofset `l(d)`:
- her nokta, ikinci farkların karesini en aza indiren yere çekilir: `(-P[k-2] + 4P[k-1] + 4P[k+1] - P[k+2]) / 6`, sonra
  kendi kesit çizgisine izdüşürülüp yol sınırları içinde kırpılır (kutu kısıtlı konveks bir problemde Gauss-Seidel),
- bu dördüncü dereceden yumuşatma tek başına çok yavaş yayılır: 3 m'lik istasyonlarda birkaç yüz geçiş sadece birkaç
  düzine metreyi düzeltir, oysa bir virajın çizgisi 100 m'den uzun bir mesafede şekillenir. Bu yüzden **kabadan inceye**
  çalışıyor: önce 48 m aralıklı istasyonlar (bütün virajı şekillendirir), sonra her seviye iki kat incesini besliyor,
  3 m'ye kadar. Ucuz bir multigrid,
- sonuç: dışarıdan gir, apex'e değ, dışarı çık. Testte ölçüldü: 90° virajda çizginin en yüksek eğriliği merkez hattınınkinin
  %85'inden az, tur süresi merkez hatta göre en az %2 kısa.

Kullanıldığı yerler:
- `RaceTrackSet.Track.path` olarak **merkez hattı yerine** bu çizgi kullanılabilir (botlar daha hızlı ve doğal sürer).
  Bot kalabalığı için çizgiye seed'e bağlı küçük bir yanal sapma eklenir ki hepsi tek sıra gitmesin,
- asfalt shader'ında **rubbered-in line**: çizgi boyunca hafif koyu ve parlak bir iz,
- marbles (lastik kırıntısı) çizginin dışında birikir (bkz. 11).

---

## 6. Kesit (cross-section) sistemi: yol, kerb, çim, çakıl, sınırlar

### 6.1 Bantlar
Pistin her örneği, merkezden dışarı doğru sıralanmış bantlarla tanımlanır (sol ve sağ ayrı):

```
 ← dış                                merkez                                dış →
 [bariyer][çakıl ][çim][kerb][çizgi][   asfalt   |   asfalt   ][çizgi][kerb][çim][run-off asfalt][bariyer]
```

Her bandın alanları: tip, genişlik, `DriveSurface`, materyal, yükseklik ofseti (kerb birkaç cm yüksek, çakıl birkaç
cm alçak olabilir), kenar yumuşatma.

Bant tipleri:
- `Asphalt`: ana yol.
- `EdgeLine`: beyaz pist sınırı çizgisi (asfaltın parçası, genişliği yaklaşık 0.3 m).
- `Kerb`: alt tipleri flat (düz boyalı), raised (yükseltilmiş, tırtıllı) ve sausage (şikanlarda kesmeyi caydıran
  yüksek kerb). Sausage kerb fiziksel bir çıkıntıdır ve arabayı zıplatır.
- `Grass`: düşük tutuş, çim izi bırakır.
- `Gravel`: çok düşük tutuş, yüksek sürtünme (`rollingDrag`), toz, taş debris'i. Arabayı yavaşlatıp durdurur.
- `AsphaltRunoff`: farklı tonda asfalt, tam tutuş. Modern pist hissi verir.
- `Sand`, `Dirt`: biome'a göre (Ege sahil, dağ pisti).
- `Barrier`: bandın sonu. Burada bariyer sistemi devreye girer (bkz. 7).

### 6.2 Profil anahtarları ve otomatik kurallar
Kesit tüm turda sabit değil:
- **Profil şablonları** (`CrossSectionProfile` asset): "Düzlük", "Yavaş viraj dışı", "Hızlı viraj dışı", "Şikan",
  "Start/finish", "Pit duvarı".
- **Otomatik atama** viraj analizinden gelir:
  - viraj içinde, apex'in iki yanında → kerb (iç),
  - viraj çıkışında dış tarafta → kerb (dış), uzunluğu çıkış hızına göre,
  - viraj dışında → çakıl veya asfalt run-off, derinliği giriş hızına göre (`depth ≈ v² / (2·a_çakıl)`, bir tavan ile sınırlı),
  - düzlüklerde → dar çim ve hemen arkasında bariyer.
- **Override:** sanatçı belirli bir mesafe aralığına elle profil atayabilir. Elle atama otomatik kuralı ezer.
- Profiller arası geçiş, bant genişliklerinin birkaç metre boyunca yumuşak interpolasyonuyla yapılır. Yoksa kerb
  aniden başlar ve biter, mesh'te basamak oluşur.

### 6.3 Yüzey sorgusu: `TrackSurfaceProvider`
Her bant için ayrı collider yapmak yerine, **tek bir yol collider'ı** ve bir `IDriveSurfaceProvider` kullanılır:
- dünya noktası → en yakın örnek (spatial hash + son bilinen indeks ile çok hızlı) → işaretli yanal ofset `l`
  → o mesafedeki kesitte `l` hangi bantta → o bandın `DriveSurface`'i.
- Kerb'in kenarına basan tekerlek bile doğru yüzeyi alır (texture renginden tahmin yok).
- Araziye (çim/çakıl ötesi) düşen tekerlek için terrain collider'ı ayrıca `DriveSurfaceTag` taşır.

Bu sorgu aynı zamanda şunlara da hizmet eder: pist sınırı kontrolü (6.4), yerleşim kuralları (9), botlar.

### 6.4 Pist sınırları: oyun içi karşılığı
Bir party game için F1 tarzı ceza sistemi aşırı olur. Önerilen kademeler, hepsi ayarlanabilir:
1. **Fiziksel** (varsayılan): çim ve çakıl zaten yavaşlatır. Pist sınırını yüzeyler zorlar.
2. **Kesme tespiti:** bir viraj ayağında 4 tekerlek birden beyaz çizginin dışındayken, normal yola göre belirgin
   şekilde mesafe kazanılırsa, o kapı geçilmemiş sayılır ya da kısa bir yavaşlatma uygulanır. Şikanlarda açık,
   başka yerlerde kapalı.
3. **Geri koyma:** bariyer bandının ötesi (`|l| > barrierOffset + tampon`) veya `fallY` altı → mevcut
   `OnRespawnRequested` akışı.
4. **Ters yön:** tangent ile hız vektörünün nokta çarpımı. Mevcut uyarı sistemi bu veriyi kullanabilir.

---

## 7. Bariyerler

Her bariyer tipi bant sonundaki ofset eğrisi boyunca üretilir:

| Tip | Görsel | Collider | ImpactSurface |
|---|---|---|---|
| Lastik duvarı | 2–3 sıra yığılmış lastik (instanced), önünde konveyör bant kaplaması | Ofset eğrisi boyunca birleşik kutu segmentleri | Lastik (yumuşak, sekme az) |
| Armco | Eğri boyunca çekilmiş (extruded) W-profil + direk | İnce extruded mesh collider | Metal |
| Beton duvar | Extruded profil, sponsor boyası | Extruded mesh collider | Beton |
| Catch fence | Tribün önü, alfa test eden tel örgü | Görünmez yüksek duvar | Metal |
| Görünmez ray | Yok | Bariyer üstünde 3–4 m (mevcut Highland deseni) | Yok |

Kurallar:
- Lastik duvarı **viraj dışında, yüksek hızlı darbe noktalarında** (giriş hızı ve açıya göre hesaplanan darbe
  bölgesi), armco düzlüklerde, beton pit ve start/finish bölgesinde.
- Collider **asla tek tek lastik değil.** Segment başına bir collider var. Görsel lastikler GPU instancing ile çiziliyor.
- Collider'ın ön yüzü pürüzsüz ve sürekli, böylece araba sürtünerek kayıyor, takılmıyor. Segment birleşimlerinde
  açıyı paylaşan uç kapakları var.
- Arabanın gerçekten çarpabileceği her yer bariyerle kapalı. Validator "bariyersiz açık kenar" bulursa uyarı verir.

---

## 8. Arazi

Yarış pistleri touge'dan daha düz ama tamamen düz değil:
- Unity Terrain + noise (biome'a göre genlik). Pist çevresinde bir **pist platformu** var: yolun yüksekliği
  bantların sonuna kadar uzatılır,
- bariyerden sonra **kesme/dolgu şevi** (`cutSlope`, `fillSlope`) ve yumuşak falloff,
- mesafe alanı (distance field): her terrain grid noktası için en yakın pist örneği ve yanal ofset. Brute force
  yerine örnek segmentlerinden kurulan **uniform grid / spatial hash** kullanılır. Kesişmelerde (4.6) yalnızca alttaki geçiş,
- çakıl ve çim bantları terrain'in değil **yol mesh'inin** parçası (kesin sınırlar ve doğru yüzey sorgusu için).
  Terrain bantların altından geçip bariyerin arkasında görünür olur. Böylece z-fighting yok: bant mesh'i terrain'in
  birkaç cm üstünde, terrain bant altında birkaç cm aşağı bastırılmış,
- terrain splat haritası mesafe alanından boyanır (pist yakını toprak/çim, uzak biome dokusu).

---

## 9. Çevre yerleşimi (scatter)

Touge belgesindeki kurallar geçerli, üstüne yarışa özgü kurallar:

### 9.1 Bölgeler (yanal ofsete göre)
1. **Pist + bantlar:** hiçbir şey yok.
2. **Bariyer arkası tampon (2–5 m):** sadece düşük çim, servis yolu.
3. **Yakın bölge:** tribünler, marshal kulübeleri, tabela, kamera kuleleri, reklam panoları.
4. **Orta bölge:** çalılar, tek tük ağaçlar.
5. **Uzak bölge:** orman, kaya, biome dokusu. Yoğunluk maskeleriyle.

### 9.2 Yarışa özgü kurallar
- **Görüş hattı (sightline):** virajın iç tarafında, viraja girişten apex'e kadarki görüş üçgeninde yüksek obje
  yok. Oyuncu virajın çıkışını görebilmeli. Bu, kamera yüksekliğinde 2B bir görüş üçgeni testi.
- **Kamera açıklığı:** takip kamerası duvarın üstünden baktığı için bariyer arkasında ilk birkaç metrede yüksek ağaç yok.
- **Tribünler** yavaş virajlara, start/finish'e ve şikanlara (aksiyonun olduğu yerler). Yüzleri apex'e döner.
- **Fren levhaları** hız profilinin fren noktalarından, viraj dışına.
- **Marshal kulübeleri** her 300–400 m'de bir ve büyük virajlarda.
- **Deterministik:** tek seed + sistem başına alt seed (ağaç seed'i değişince tribünler yerinden oynamaz).
- **Aralık:** Poisson disk örnekleme ile doğal dağılım. Obje tipleri arası minimum mesafe tablosu.
- **Çim:** terrain detail veya GPU-instanced kısa çim. Yol mesh'indeki çim bandı için shader tabanlı (geometri yok).

### 9.3 Biome presetleri
Mevcut pistlerle eşleşen presetler: **Anadolu GP** (kuru çim, çam, beton tribün), **Ege Sahil** (zeytin,
taş duvar, kum run-off), **Kartal Geçidi** (dağ, kaya, armco ağırlıklı), **İskoç Yaylaları** (taş duvar, fundalık, göl).
Preset bir ScriptableObject: obje listeleri, yoğunluk ve renk tonları, bant materyalleri, bariyer tercihleri.

### 9.4 Biyom sekmeleri ve venue (Gulf Night)
Generator inspector'ında **Biome** başlığı altında her biyom bir sekme (`Editor/BiomeTabs.cs`): Pine Hills, Meadow,
Gulf Night. Sekmedeki "Use … On This Track" biyomu atar ve o biyomun istediği arazi/bant/tribün ayarlarını tanıma yazar.
Yeni biyom = `BiomeTabs.Kinds`'a yeni giriş.

Bir biyom isteğe bağlı bir **venue** taşır (`TrackBiome.venue`, `Runtime/Environment/TrackVenue.cs`); kapalıyken pist
eskisi gibi üretilir. Açıkken:
- **Pit lane** (`TrackDefinition.pit`, biyomdan bağımsız): turun istenen yerine konur (`at`, sahnede sarı "Pit"
  tutamacı sürüklenerek), virajı `minRadius`'a kadar takip eder. Giriş/çıkışta şerit yolun kenarından kübik (Hermite)
  spline ile ayrılıp duvarın arkasına geçer; orada bariyer açılır, o taraftaki kerb'ler silinir, sınır beyaz çizgiyle
  boyanır. Şerit `Road/PitLane`, oyunda asfalt. Zemin parça parça düzlenir (dönük `TerrainFlatZone.yaw`).
- **Pit binaları** (venue): garaj modülleri (takım renkleri `GV_Team` slotuna), uç binalar, pit kutusu boyaları,
  giriş/çıkış köprüleri, pit duvarı mühendis standları.
- **Projektörler**: tur boyunca kademeli direkler (suda olanlar atlanır); `realLights` kadarı gölgesiz spot ışık.
- **Tribünler** (`CurvedStands.cs`): yavaş virajların dış tarafında ve start düzlüğünde bariyerin kavisini takip eden
  prosedürel tribünler; sıralar, koridorlar, seyirci, ışıklı ön bant, tepeli tente çatı. ~40 m parçalar, uzakta seyircisiz LOD.
- **Bantlar**: `TrackBandSettings.pavedApron` ile her yerde asfalt run-off, venue'nun materyaliyle (turkuaz boya).
- **Çitler**: beton ve armco bariyerlerin üstünde tel çit.
- **Şehir** (`VenuePlanner.PlanCity`): sokak ızgarasında, piste yakın alçak (villa, çarşı), ötede blok/otel, en uzakta kuleler.
- **Çevre**: arazi bir yöne doğru denize iner (`TrackTerrainSettings.coastDrop/Heading`), marina ve yatlar o tarafta;
  kum/parke zemin, palmiye ve çalılar.
- **Hava**: oyunda `DriftAtmosphere` olarak (gün batımı güneşi, sis, ambient, gök).

Gulf Night modelleri Blender'da: `ArtSource/TrackGen/_build/gulf_venue.py` (çalıştır: `Blender -b -P …`), FBX'ler
`Biomes/GulfNight/Models`'e yazılır; `GulfNightKit` (menü: Car Party/Track Generator/Biomes/Rebuild Gulf Night Kit)
materyalleri, dokuları ve `Biome_GulfNight.asset`'i kurar. Model ekseni: ön yüz +Z (Blender -Y), X Blender'a göre aynalı.

---

## 10. Pist üstü işaretler ve yol materyalleri

- **UV düzeni:** `UV0 = (yanal metre, boyuna metre)`, böylece doku hiç esnemez. `UV1 = (normalize yanal 0–1,
  tur oranı 0–1)` maske ve geçiş efektleri için.
- **Kerb çizgileri shader'da** boyuna mesafeye göre çiziliyor (kırmızı/beyaz). Mesh'te dokuya gerek yok, uzunluk
  ne olursa olsun şerit tam sayı tekrar eder.
- **Asfalt shader'ı:** world-space noise varyasyonu, yarış çizgisinde koyu ve parlak iz, fren bölgelerinde lastik izi
  maskesi, kenarlara doğru açık ve tozlu ton.
- **Çizgiler:** start/finish dama tahtası, grid kutuları, pit çıkış çizgisi. Ayrı ince mesh veya decal, asfaltın
  birkaç mm üstünde (z-fighting'e karşı polygon offset).
- **Çakıl kenarı:** çakıl ile çim/asfalt sınırı noise ile kırılmış. Asla cetvelle çizilmiş gibi değil.
- Projedeki mevcut stilize grade ile uyumlu olmalı. Tüm materyaller URP Lit veya projenin kendi shader'ları.

---

## 11. Debris ve detay

İki sınıf var, bütçeleri ayrı:

### 11.1 Statik (pişirilmiş, maliyeti neredeyse sıfır)
- **Lastik izleri:** fren bölgeleri ve viraj çıkışları. Hız profilinden yerleşir, decal veya asfalt maskesi.
- **Marbles:** yarış çizgisinin dışında, viraj ortasında koyu kırıntı dokusu.
- **Çakıl taşması:** çakıl havuzundan piste dönüş noktalarında asfalt üstüne serpilmiş taş decal'ı.
- **Çim izleri:** pist dışına çıkılan yerlerde (viraj çıkışı dışı) toprak izi.
- **Kırık parça yığınları, eski lastikler:** servis yollarında ve bariyer arkasında, görsel hikâye için.

### 11.2 Dinamik (fizikli, sınırlı)
- **Koniler, gevşek lastikler, plastik bariyer blokları:** şikan girişleri ve run-off'larda az sayıda.
- Hepsi bir havuzdan (pool) gelir, başlangıçta uyur (sleeping rigidbody). Sadece çarpılınca uyanır.
- **Sahne başına tavan** (örneğin 40 obje). Belli bir süre hareketsiz kalınca tekrar uyurlar, her raundun başında yerlerine dönerler.
- **Ağ:** kozmetik, her makinede yerel (host-authoritative değil). Oyun sonucunu etkilemeyecek kadar hafifler.
  Etkileyecek bir şey (büyük blok) gerekirse ayrı ele alınır.
- Çarpınca `DriveSurface`'in debris sistemi (taş, toz) zaten çalışıyor, ek bir şey gerekmez.

---

## 12. Yarış verisi: `RaceTrackSet.Track`'i doldurmak

| Alan | Nasıl üretilir |
|---|---|
| `gates` | Start/finish + her virajın çıkışı + uzun düzlüklerde en fazla `maxGateSpacing` (örneğin 250 m) aralıkla. Kesişmelere 100 m'den yakın değil. |
| `gateHalfWidths` | O örnekte pistin kullanılabilir genişliği (kerb dahil, çakıl hariç). `FitGates` zaten bunu doğruluyor. |
| `banners` | Kapı başına bir banner, direkler bariyer bandının dışında. |
| `spawns` | Start çizgisinin arkasında 2'li şaşırtmalı (staggered) grid, 8 m aralık. Grid'in tamamı bir düzlükte olmalı (validator). |
| `fallY` | En alçak pist örneğinin 10 m altı (Highland ile aynı kural). |
| `path` | Yarış çizgisi (5.3), seyreltilmiş (yaklaşık 4 m aralık). |
| `gatePathIndex` | Her kapı için path'te en yakın indeks. |

Ek olarak (yeni alanlar, opsiyonel): `targetSpeed[]` (botlar için), `lapLength`, `cornerCount`. `RaceMode` bunları
varsa kullanır, yoksa eskisi gibi çalışır. Böylece eski pistler bozulmaz.

---

## 13. Doğrulama (validator)

Üretimden sonra her seferinde çalışır. Hatalar üretimi "kırmızı" işaretler, uyarılar sarı:

**Hata**
- İç kenar katlanması giderilemedi (4.5)
- Kesişmede yükseklik farkı yetersiz (4.6)
- Grid bir viraja taşıyor veya 8 araca yer yok
- Bariyersiz açık kenar, arabanın düşebileceği boşluk
- Kapı bir kesişmeye çok yakın

**Uyarı**
- Eğim %12'nin üstünde, bank açısı 12°'nin üstünde
- Tur uzunluğu hedef aralığın dışında (örneğin 2–5 km)
- Çok uzun düzlük (sıkıcı) veya çok sık viraj (bot sıkışması)
- Run-off derinliği tavanına dayandı (o viraj tehlikeli)
- Kapılar arası mesafe çok büyük (respawn çok geri atar)

Validator sonuçları editörde liste olarak ve sahnede ilgili noktaya işaret eden gizmo olarak gösterilir.

---

## 14. Editör aracı

- **`TrackDefinition` inspector'ı:** kontrol noktaları listesi (konum, bank, sol/sağ genişlik), seed, biome preset,
  profil override'ları.
- **Sahne handle'ları:** kontrol noktası taşıma, ekleme ve silme. Bank için döner handle, genişlik için kenar handle'ı.
- **Debug görünümleri** (portfolyo için kritik):
  - eğrilik ısı haritası, hız profili renkleri,
  - kesit bantları renk kodlu,
  - yarış çizgisi, fren noktaları, viraj etiketleri (T1, T2…),
  - mesafe alanı, scatter bölgeleri, görüş üçgenleri,
  - validator işaretleri.
- **Kesit önizleme:** seçilen mesafedeki kesiti 2B çizim olarak gösteren panel.
- **Kısmi yeniden üretim:** "Sadece scatter", "sadece bariyerler", "sadece yarış verisi" butonları.
- **Hızlı/tam mod:** düzenlerken sadece yol ve bantlar (hızlı), "Bake" ile her şey.
- **Pişirme:** `PrototypeBuilder` desenine uygun olarak `Map_Race_<isim>.unity` sahnesine stamp ile yazılır.
  Tanım değişince sahne kendini güncel değil olarak işaretler.
- **Göç:** "path.json'dan içe aktar" butonu, mevcut Blender pistlerinin merkez hattını kontrol noktalarına çevirir
  (Douglas-Peucker ile seyreltip spline'a oturtarak).

---

## 15. Optimizasyon

- **Chunk'lar:** yol ve bant mesh'leri yaklaşık 100 m'lik parçalara bölünür, frustum culling çalışır.
- **Submesh/materyal sayısı:** chunk başına en fazla 4–5 (asfalt, kerb, çim, çakıl, çizgi). Gerekirse bantlar tek
  materyalde vertex color / UV1 maskesiyle birleştirilir.
- **Instancing:** lastikler, ağaçlar, koniler, direkler, levhalar, tribün koltukları.
- **LOD:** ağaçlar ve tribünler için LOD grubu. Uzak ağaçlar için billboard / impostor.
- **Collider'lar:** yol tek mesh collider (chunk başına), bariyerler sade extruded şerit. Dekorların çoğunda collider yok.
- **Static batching ve occlusion:** dağlık pistlerde occlusion culling bake edilir.
- **Bütçe hedefleri** (ilk tahmin, profiling ile güncellenecek): sahne başına 1–1.5M üçgen görünür, 8 araçla
  60 fps hedefi, draw call 1500'ün altında.
- Profiling, mevcut `ProfilerCaptures/` akışıyla kullanıcı tarafından yapılır (bkz. aşağıdaki test notu).

---

## 16. Test stratejisi

Bilgisayarın RAM'i sınırlı, PlayMode testleri ve uzun play oturumları çalıştırılmayacak:
- **EditMode unit testleri**, sadece saf matematik için: Catmull-Rom (kontrol noktasından geçiyor mu, uçlarda
  türev doğru mu), arc-length örnekleme (aralıklar eşit mi), frame (kapalı döngüde dikiş farkı sıfır mı), ofset
  temizleme (katlanan döngü kesildi mi), hız profili (bilinen bir daire için analitik sonuç), kesişme tespiti, determinism
  (aynı seed iki kere → aynı çıktı).
- Oyun içi sürüş testleri ve görsel kontrol **kullanıcı tarafından** yapılır. Her milestone sonunda neye bakılacağı
  listesi verilir.

---

## 17. Klasör yapısı

Üretici kendi klasöründe ve kendi assembly'lerinde: `Assets/_Game/TrackGen/` (`Runtime`, `Editor`, `Tests/EditMode`).
M1'de yazılanlar: `Core/TrackDefinition.cs`, `Core/TrackGenerator.cs`, `Spline/` (CentripetalCatmullRom, TrackSpline,
ArcLengthTable, TrackSample, TrackSampler), `Road/RoadMeshBuilder.cs`, `Validation/TrackValidator.cs`, editör
(`TrackGeneratorEditor.cs`, `TrackGenMenu.cs`) ve `TrackGenMathTests.cs`. Aşağıdaki tam liste hedef yapı (sonraki
milestone'lar):

```text
Assets/_Game/TrackGen/Runtime/
├── Core/         TrackDefinition.cs, TrackGenerator.cs, GenerationContext.cs, TrackSeed.cs
├── Spline/       CentripetalCatmullRom.cs, ArcLengthTable.cs, TrackSampler.cs, TrackSample.cs, FrameBuilder.cs
├── Analysis/     CornerDetector.cs, SpeedProfile.cs, RacingLine.cs, CrossingFinder.cs
├── CrossSection/ BandType.cs, CrossSectionProfile.cs, ProfileAssigner.cs, OffsetCurve.cs
├── Road/         RoadMeshBuilder.cs, RoadChunk.cs, TrackSurfaceProvider.cs
├── Terrain/      TrackTerrainBuilder.cs, TrackDistanceField.cs
├── Barriers/     BarrierBuilder.cs, TyreWall.cs, ArmcoBuilder.cs
├── Dressing/     KerbBuilder.cs, MarkingBuilder.cs, BrakeBoards.cs, Grandstands.cs
├── Scatter/      ScatterRules.cs, PoissonDisk.cs, SightlineMask.cs, BiomePreset.cs
├── Debris/       DebrisDecals.cs, LooseDebrisPool.cs
├── RaceData/     RaceDataBaker.cs   (RaceTrackSet.Track'i doldurur)
└── Validation/   TrackValidator.cs, ValidationIssue.cs
Assets/_Game/TrackGen/Editor/
├── TrackGeneratorEditor.cs, TrackGenMenu.cs, CrossSectionPreview.cs, TrackBaker.cs, PathJsonImporter.cs
Assets/_Game/TrackGen/Tests/EditMode/   (sadece matematik testleri)
Assets/_Game/TrackGen/Tracks/           (TrackDefinition asset'leri)
Assets/_Game/TrackGen/Materials/        (materyaller, shader'lar; sonra lastik/kerb/levha prefabları, biome presetleri)
```

---

## 18. Milestone'lar

Her milestone sonunda: kullanıcı kontrol listesi, ekran görüntüsü + debug görünümü (portfolyo için), commit.

### M1: Spline omurgası ✅ yazıldı
Centripetal Catmull-Rom (analitik türev), arc-length örnekleme (virajda sıklaşan), Level / RotationMinimizing frame +
bank, sol/sağ genişlik eğrileri, kapalı döngü dikişi, eğrilik ve eğim. Chunk'lı asfalt mesh'i (UV0 metre, UV1 normalize,
banked normaller), mesh collider. Validator: iç kenar katlanması, eğim, bank. Editör: sahnede nokta taşıma, kenar
handle'ıyla genişlik, araya ekleme/silme, otomatik yeniden üretim, debug görünümleri (eğrilik/eğim/bank renkleri,
frame'ler, örnekler, sorunlu bölgeler). 22 EditMode testi geçiyor. Varsayılan pist: 937 m, 344 örnek, 9 chunk, 7 ms.
**Teslim:** Düzenlenebilir bir spline, eğimli ve değişken genişlikli kapalı bir asfalt döngüsü.

### M2: Analiz ✅ yazıldı
- Eğrilik mesafeye göre Gauss ile yumuşatılıyor (örnek başına yol payıyla ağırlıklı, bu yüzden virajdaki sık örnekler
  düzlüklere baskın çıkmıyor). Turun toplam dönüşü korunuyor.
- Viraj tespiti: eşik, çift apex birleştirme, kink eleme. Saç tokası (≥150°), şikan (ikisi de ≤100° dönen, 40 m'den yakın
  zıt viraj çifti). T1, T2… numaralandırma.
- Yarış çizgisi (kabadan inceye, 5.3).
- Hız profili: yatışlı grip limiti `v² = gR(μ + tanθ)/(1 − μ tanθ)`, ileri (ivmelenme, tepe hıza doğru sönüyor) ve geri
  (fren) geçiş. Kapalı turda en yavaş noktadan başlıyor, tek turda kesin sonuç veriyor. Tur süresi tahmini. Fren bölgeleri
  ait oldukları virajla birlikte.
- Kesişme / üst üste binme: yatay grid hash. Yeterli yükseklik farkı varsa köprü, yoksa hata. Kapalı turun dikişine denk
  gelen kesişme tek sayılıyor.
- `TrackSketch`: "330 m düz, 30 m yarıçaplı 90° sağ…" gibi düz ve yay komutlarından kontrol noktası üretiyor. Varsayılan pist
  bununla tarif edildi: 1676 m, 9 viraj (saç tokası, şikan, yatışlı hızlı sağ), tahmini tur 56.6 s.
- Editör: Speed debug görünümü, hıza göre renkli yarış çizgisi, viraj etiketleri (yön, açı, yarıçap, apex hızı), fren
  bölgeleri, köprü işaretleri, viraj tablosu ("Show" ile kamerayı oraya götürüyor), tur, hız ve viraj istatistikleri.
- Performans: sürüklerken sadece şekil (3.7 ms), fare bırakılınca tam analiz (34 ms), mesh dahil 44 ms.
- 17 yeni EditMode testi (toplam 39).

Hız parametreleri (`grip`, `acceleration`, `braking`, `topSpeed`) şimdilik tahmini değerler. M4'te oyunun arabalarına
göre kalibre edilecek.
**Teslim:** Viraj etiketleri, hız renkleri ve yarış çizgisi sahnede görünüyor.

### M3: Kesit bantları ve yüzey fiziği ✅ yazıldı
- **Bantlar** (`BandType`): asfalt, kenar çizgisi, kerb, çim, çakıl, asfalt kaçış alanı. Her taraf için yol kenarından dışa
  doğru: çizgi (yolun içinde), kerb, çim, dış bant, sonra bariyer boşluğu (`SideBands`, `CrossSection`).
- **Otomatik atama** (`BandAssigner`), viraj analizinden:
  - İç kerb apex'in iki yanında, dış kerb apex'ten çıkışın biraz ötesine kadar.
  - Dış tarafta kaçış alanı: derinlik **viraja giriş hızının karesiyle** ölçekleniyor, araba pistten bu hızla çıkar.
    Yavaş virajlara çakıl, apex'i hızlı olanlara asfalt kaçış alanı.
  - Tip karışmıyor: iki farklı virajın bölgesi birleşince, o noktada en derin alanı veren virajın tipi kazanıyor.
  - Genişlikler mesafe boyunca harmanlanıyor, basamak oluşmuyor.
- **Ofset temizleme**, plandaki poliçizgi kesme yerine iki kuralla:
  1. Virajın iç tarafındaki her şey yarıçapın %85'i içinde kalıyor (önce dış bant, sonra çim, sonra kerb kısalıyor).
  2. Bir bant pistin başka bir bölümüne ulaşacaksa ikisi de kısalıyor ve bariyer iki yol arasındaki boşluğun ortasına
     geliyor. Aralarında 10 m'den fazla yükseklik farkı olan köprüler bunun dışında.
- **Çok bantlı mesh:** Bant başına ayrı submesh ve malzeme. Sütun sayısı tur boyunca sabit (sıfır genişlikli bant
  sıfır alanlı üçgene dönüşüyor), kerb dudağı ve çakıl çukuru yükseklik olarak var.
- **`TrackSurfaceMap`:** Sahneye kaydedilen bant haritası. Bir dünya noktası için en yakın örneği buluyor (grid ile
  daraltılmış, yükseklik köprüde doğru katmanı seçiyor), yanal ofseti ölçüp bandı döndürüyor. Play mode'da ve build'de çalışıyor.
- **Build hook'ları** (`ITrackBuildStep`): Üretici, kendi objesindeki adımları build'den sonra çağırıyor.
- **Oyun köprüsü** (`CarParty.TrackGen.Game` assembly'si, üreticinin oyuna dokunduğu tek yer): `TrackDriveSurfaces`, her
  chunk'a bir `IDriveSurfaceProvider` koyuyor ve her lastik altındaki bandın `DriveSurface`'ini alıyor (registry'deki
  Asphalt, Kerb, Grass, Gravel). Pist dışında `null` döndürüyor, oyun o zaman kendi tahminine düşüyor.
- **Editör:** Malzeme slotları, "Fill Missing" (yer tutucu malzemeler: grid asfalt, kırmızı-beyaz kerb, gürültülü çim ve
  çakıl, mavi-gri kaçış alanı) ve "Hook Up" (oyun köprüsü) butonları, bariyer çizgisi debug görünümü.
- 6 yeni test (toplam 45). Varsayılan pist: 17 chunk, yaklaşık 8 bin vertex, üretim yaklaşık 90 ms.

Bilinen sınır: kaçış alanı turun yaklaşık %75'inde var (herhangi bir genişlikte), çünkü varsayılan pist virajla dolu. Görsel
olarak virajların dışında toplanıyor ve düzlükler temiz.
**Teslim:** Kerb, çim, çakıl ve run-off'u olan bir pist. Tekerlekler doğru `DriveSurface`'i hissediyor.

### M4: Oynanabilir pist (oyuna bağlanma) ✅ yazıldı
- **Bariyer planı** (`BarrierPlanner`): Her tarafta tek bir bariyer çizgisi, her bandın ötesinde bariyer boşluğu kadar.
  Derin kaçış alanının arkasına lastik duvarı, başlangıç çizgisinin ±120 m'sine beton, geri kalan her yere armco. Kısa
  parçalar komşularına katılıyor, koşular arasında boşluk yok (testle doğrulandı).
- **Bariyer mesh'leri** (`BarrierMeshBuilder`): Beton trapez profil, direkli armco kirişi, iki sıra kaydırılmış lastik
  yığını (yığın başına tek bantlı kolon, UV v lastik sayıyor, iki renkli doku lastikleri sırayla boyuyor). Görselden
  **ayrı collider**: yol tarafında kesintisiz tek yüzey (araba direğe ya da lastiğe takılmadan sürtünüyor), görünenin
  üstüne 3 m'ye kadar çıkan görünmez ray. Yaklaşık 100 m'lik parçalar.
- Pistin iki bölümü birbirine yakınsa bariyerler sırt sırta duruyor, çakışmıyor (orta çizgiden bariyer kalınlığı kadar geride).
- **Yarış düzeni** (`RaceLayoutPlanner`, saf veri):
  - Başlangıç kapısı başlangıç çizgisinde, her viraj çıkışından sonra bir kapı. Uzun düzlüklerde kapılar arası en fazla
    220 m'yi aşmayacak kadar ek kapı. Kesişmelere 100 m'den yakın kapı yok.
  - Kapı genişliği bariyerden bariyere: çakıldaki araba da kapıdan geçmiş sayılıyor.
  - Başlangıç çizgisinin arkasında iki sütunlu, kaydırılmış 8 kişilik grid. Grid virajdaysa uyarı veriyor.
  - Düşme yüksekliği en alçak noktanın 10 m altı. Botların yolu 4 m aralıkla yeniden örneklenmiş yarış çizgisi.
- **Oyun köprüsü** (`TrackRaceSetup`): RaceTrackSet'in şekil verdiği kapı kemerlerini (Pillar ve Banner) ve grid
  işaretlerini kuruyor, bir `RaceTrackSet` dolduruyor, oyunun kendi pist sahneleri gibi seti `RaceMode`'a bağlayan bir
  `MapLinks` ekliyor. Bariyerlere çarpma yüzeyi veriyor: lastik Rubber, armco MetalBarrier, beton Concrete.
- **"Register for Race Mode"** (`TrackRaceSetupEditor`): Onay soruyor, sonra sahneyi Build Settings'e ve
  Playground'daki RaceMode'un (savaş yarışınınki değil) harita listesine ekliyor. Durum satırları: sahne kayıtlı mı,
  build'de mi, listede mi.
- **Oyun kodunda tek değişiklik:** `RaceTrackSet.SetTracks(...)`, tek satırlık public setter.
- **Editör:** Bariyer malzeme slotları ve yer tutucuları. "Show Race Layout" görünümü: kapılar (camgöbeği, START etiketi)
  ve grid kutuları. "Hook Up" artık iki köprüyü de ekliyor.
- Varsayılan pistte başlangıç çizgisi ana düzlüğün ortasına taşındı, grid düzlükte kalıyor.
- 7 yeni test (toplam 52). Varsayılan pist: 12 kapı, yaklaşık 148 bin üçgen (çoğu lastik yığını, instancing ve LOD
  M9'da), üretim yaklaşık 230 ms.

Henüz yapılmadı: oyun içinde botlarla sürüş testi (kullanıcı yapacak) ve hız profilinin oyunun arabalarına göre
kalibrasyonu. Kapıların malzemesi varsayılan, M6'daki giydirmede elden geçecek.
**Teslim:** Üretilen pist YARIŞ modunda botlarla oynanıyor. Bu, en önemli kilometre taşı.

### M5: Arazi ✅ yazıldı
- **Mesafe alanı** (`TrackDistanceField`): Heightmap'in her noktası için en yakın pist parçası, yanal ofset, bariyerin ne
  kadar ötesinde olduğu ve oradaki yüzey yüksekliği (bank dahil). Örnek örnek aramak yerine her segment kendi erişimindeki
  hücreleri işliyor. Satır başına, segmentin yanındaki x aralığı bir bölmeyle bulunuyor, yalnızca o şerit geziliyor:
  391 → 182 ms, sonuç aynı. İki seviye aynı hücreyi istiyorsa alttaki yol kazanıyor, üstteki köprü oluyor.
- **Yükseklik** (`TrackTerrainBuilder`):
  - Yolun ve bantların altında yüzeyin 0.3 m altı: zemin yolu hiç delmiyor (varsayılan pistte 611 örnekte sıfır temas).
  - Bariyerden sonra 4 m düz platform, sonra 60 m boyunca fraktal tepelere yumuşak geçiş.
  - Eğim sınırıyla kesme ve dolgu şevi (en fazla 0.7).
  - Uzakta yalnızca tepeler. Seed ile deterministik.
- **Boyama:** Dik yerlere kaya, bariyerlerin arkasında toprak şeridi, geri kalana çim. Ağırlıkların toplamı her yerde 1.
- **TerrainData** editörde tanımın yanında bir asset (`<Track>_Terrain.asset`), çünkü sahne arazi verisini kendisi tutamıyor.
  Her build'de yeniden dolduruluyor, referanslar bozulmuyor. Bellekte oluşturulan veri temizleniyor.
- **Köprüler** (`BridgeBuilder`): Yolun zeminden 2.5 m'den yüksek kaldığı yerlerde bariyerden bariyere tabliye, yan
  yüzler ve bariyerlerin hemen dışında ayaklar. Alttaki yolun üstüne denk gelen ayak konmuyor (testle doğrulandı).
  Alttaki yol bir yarmadan geçiyor, dik yamaçlar kaya boyanıyor.
- **Oyun köprüsü:** Araziye Grass `DriveSurfaceTag`, köprülere Concrete çarpma yüzeyi.
- **Editör:** "…Terrain Too" seçeneği (kapalıyken arazi yalnızca Generate'te yeniden kuruluyor). Pist değişince "arazi eski
  şekle göre" uyarısı çıkıyor. "Fill Missing" yer tutucu arazi katmanları (çim, toprak, kaya) da oluşturuyor.
- Başlangıç çizgisi bir kesişmeye yakınsa uyarı veriyor (başlangıç kapısı kesişme mesafesinden muaf).
- 6 yeni test (toplam 58). Varsayılan pist: arazi dahil üretim yaklaşık 420 ms, arazisiz yaklaşık 140 ms.

Not: Generator objesi döndürülmemeli ve ölçeklenmemeli, çünkü Unity Terrain parent'ın dönüşünü ve ölçeğini yok sayıyor.
**Teslim:** Pist araziye oturuyor, havada veya gömülü değil.

### M6: Giydirme ve çevre ✅ yazıldı
- **Biome** (`TrackBiome` asset'i): Saçılacak kurallar listesi, arazi katmanları ve çim. Biome'u değiştirip yeniden üretince
  aynı pist başka bir manzaraya dönüşüyor. Varsayılan `Biome_PineHills`, projenin kendi Drift haritası bitkilerinden
  (çamlar, ladinler, kayalar) yapılıyor.
- **Saçma** (`ScatterPlanner`): Kural başına, kuralın aralığıyla jitter'lı grid (Poisson diskine benzer dağılım, maliyeti
  yok). Önce en geniş aralıklı kural, böylece ağaçlar yer kaptıktan sonra kayalar aralara doluyor. Filtreler:
  - bariyerden en az ve en fazla mesafe,
  - eğim sınırı,
  - gürültü yamaları (orman ve açıklıklar),
  - **görüş üçgenleri** (yüksek nesneler virajın içinde, girişten 40 m önce çıkıştan 20 m sonraya kadar olan çokgende değil),
  - ortak doluluk grid'i (`Occupancy`).

  Seed ile deterministik.
- **Ağaçlar Unity Terrain'in ağaç sisteminde:** Instanced çizim, prefab'ın LOD'ları ve uzakta billboard. Binlerce
  GameObject yok. Varsayılan pistte yaklaşık 5.400 ağaç ve kaya.
- **Çim:** Terrain detail (grass billboard, prosedürel çim dokusu), çim boyalı yerlerde, toprak şeridinin ve dik yamaçların
  dışında, yamalar hâlinde, tribün ve kulübelerin altında değil. Veri **InstanceCount** modunda, çünkü varsayılan Coverage
  modu küçük sayıları birkaç yüzde çime çeviriyordu (görsel kontrolde yakalandı).
- **Pist kenarı** (`TracksidePlanner`, `TracksideMeshBuilder`):
  - Başlangıç düzlüğünün iki yanında ve yavaş virajların dışında tribünler (basamaklı koltuklar, arka duvar, çatı).
    Virajın dışı düz tribünden uzaklaşacak şekilde kıvrıldığı için tribün bariyeri hiç kesmiyor.
  - Gerçek fren bölgelerinden önce virajın dış tarafında 3-2-1 fren levhaları, gelen arabalara dönük.
  - Her 300 m'de bir marshal kulübesi.
  - Hiçbiri pistin başka bir bölümüne konmuyor, hepsi doluluğa kaydediliyor ki ağaçlar uzak dursun.
- **Editör:** Tribün koltuğu, levha, şerit ve marshal malzeme slotları. İstatistikler (ağaç sayısı, tribünler, levhalar,
  kulübeler). "Fill Missing" varsayılan biome'u da atıyor.
- Görsel kontrolde bulunan iki şey: Props'taki `Tree_A/B` malzemesiz (Unity'nin gri varsayılanı) olduğu için biome'dan
  çıkarıldı. Görüş üçgenleri komşu virajlarda üst üste binebiliyor (saç tokasından sonraki virajın dışı saç tokasının
  içinde), bu doğru davranış.
- 5 yeni test (toplam 63). Varsayılan pist arazi ve çevre dahil yaklaşık 600 ms.

Henüz yapılmadı: seyirciler, reklam panoları, kerb/asfalt için özel shader (şimdilik dokular). Bunlar M8'deki cilaya kaldı.
**Teslim:** Canlı görünen bir pist ortamı.

### M7: Debris ve detay ✅ yazıldı
- **İzler** (`DebrisPlanner.PlanMarks`), analizden:
  - Fren bölgesinin üçte birinden viraj girişine kadar yarış çizgisi üzerinde iki teker izi (2–4 üst üste set).
  - Yavaş viraj çıkışında patinaj izi.
  - Apex'ten çıkışın ötesine kadar yarış çizgisi ile dış kenar arasında lastik kırıntısı (marbles).
  - Çakıl havuzlu virajların çıkışında dış kenar boyunca asfalta taşmış çakıl.
  - Çıkışta dışarı açılanların çimde bıraktığı toprak izi.

  Seed ile deterministik.
- **İz mesh'i** (`DebrisMeshBuilder.Marks`): Yol boyunca kendi yanal ofsetinde kıvrılan şeritler. Yüzeyin 2 cm üstünde,
  bank ve kerb dudağı dahil. Tek bir dört bantlı atlas: u yol boyunca metre (tekrar eden doku), v bant içinde kalıyor.
  Vertex alpha ile uçlarda yumuşak giriş ve çıkış. Malzeme URP Particles/Unlit, transparan (vertex rengiyle çarpıyor).
  Atlas prosedürel. Kırıntı ve çakıl tek piksellik noktalardan cm'lik öbeklere çevrildi, yoksa sürüş yüksekliğinden
  okunmuyorlardı (görsel kontrolde yakalandı). "Redraw Marks Atlas" menüsü dosyayı yerinde yeniden çiziyor, GUID korunuyor.
- **Gevşek objeler** (`DebrisPlanner.PlanLoose`):
  - Şikan apex'lerinin içinde, kerb'in arkasında çimde 5'li koni dizisi.
  - Saç tokalarının dış kaçış alanında bariyere yakın 3 gevşek lastik.

  Toplam sayı sınırlı (varsayılan 40). Her biri convex collider'lı bir rigidbody (koni 3 kg, lastik 9 kg). Başta uyuyorlar.
  `TrackLooseProp` yerini hatırlıyor.
- **Oyun köprüsü:** Koniye Plastic, lastiğe Rubber çarpma yüzeyi. `TrackRoundReset`, `GameManager.StateChanged`'deki
  Countdown'da her makinede gevşek objeleri yerine döndürüyor. Aynı pist sahne yeniden yüklenmeden üst üste raund
  oynanabildiği için gerekli. Fizik her makinede yerel, yani kozmetik. Bridge assembly'si bu yüzden Netcode'u da referans ediyor.
- **Editör:** İz (decal atlası) ve koni malzeme slotları, iz ve gevşek obje sayıları istatistiklerde.
- 6 yeni test (toplam 69). Varsayılan pist: 63 iz, 13 gevşek obje (10 koni, 3 lastik).

Not: Editörde yeni üretilmiş bir sahnede uzaktaki objeler bir an camgöbeği görünebiliyor. Bu Unity'nin async shader derlemesi
(varyant derlenene kadar yer tutucu), birkaç saniye sonra düzeliyor. Hata değil.
**Teslim:** Yaşanmış, kullanılmış görünen bir pist.

### M8: Editör cilası ve göç ✅ yazıldı
- **Göç kaynağı:** Plandaki `path.json` yerine oyunun kendi pist sahnelerindeki `RaceTrackSet` merkez hattı kullanıldı.
  O hat zaten Unity dünya koordinatlarında ve sürüş sırasında, Blender eksen dönüşümü tahmini gerekmiyor. Sahne dosyası
  metin olarak okunuyor, açılmıyor, böylece editörde açık hiçbir şeye dokunulmuyor.
- **`CentreLineFitter`:** Yoğun bir merkez hattından toleransa uyan az sayıda kontrol noktası çıkarıyor:
  1. Douglas-Peucker (kapalı hat başlangıçta ve ondan en uzak noktada bölünüyor),
  2. en fazla aralık sınırı,
  3. spline'ın kendisine karşı arıtma: kontrol noktalarından spline kuruluyor, her orijinal noktanın ona uzaklığı
     ölçülüyor, toleransı aşan her aralığa en çok sapan orijinal nokta ekleniyor, uyana kadar tekrarlanıyor.
- **"Import Race Track..."** (`Car Party/Track Generator` menüsü, `RaceTrackImporter`): Bir pist sahnesi seçiliyor; hat
  başlangıç kapısından başlatılıyor, yerleştiriliyor, tanım ve generator oluşturuluyor (oyun bağlantılarıyla), dünya
  merkezinde, yani pist orijinalinin olduğu yerde. Yol yarı genişliği kapılardan (ortanca, eksi pay).
- **Dört pistin hepsi aktarılıyor, hatasız** (tolerans 1 m):

  | Pist | Orijinal nokta | Kontrol noktası | Sapma | Viraj |
  |---|---|---|---|---|
  | Anadolu GP | 532 | 142 | 0.84 m | 17 |
  | Ege Sahil Yolu | 411 | 107 | 0.86 m | 15 |
  | Kartal Geçidi | 547 | 154 | 0.68 m | 20 |
  | İskoç Yaylaları | 561 | 163 | 0.90 m | 20 (köprü dahil) |

  Uzunluklar orijinalle 1 m içinde aynı.
- **Kanıt:** Anadolu GP yeniden giydirildi: 4.257 m, 29 kapı, tribünler, yaklaşık 17.900 ağaç, uyarısız, 967 ms.
- **Editör:**
  - **Kesit önizlemesi:** Bir mesafe sürgüsü. Bantlar ölçekli çiziliyor (asfalt, çizgi, kerb, çim, çakıl veya kaçış,
    bariyerler), üstünde yarış çizgisi, bank, eğim ve tahmini hız. Aynı kesit sahnede eflatun çizgiyle işaretli.
  - **Shift+tık** merkez hattına tıklanan yere kontrol noktası ekliyor (iki komşusunun arasına).
  - **Bank halkası:** Seçili noktada sürüş yönü etrafında çevrilen halka, açı etiketiyle.
  - **Seed** alanı ve "New" butonu (tepeler, orman ve izler yeniden).
  - **"Road Only"** butonu: arazi, ağaçlar ve köprüler hariç her şeyi hızlıca yeniden kuruyor.
- 4 yeni test (toplam 73). Sahne dosyası okuyucu dört gerçek sahnede doğrulandı (test assembly'si oyun köprüsünü
  referans etmiyor).
**Teslim:** Sanatçı dostu araç ve mevcut bir pistin yeni sürümü.

### Ara düzeltme: tek parça kenar çimi (kullanıcı geri bildirimi)
Kullanıcı kerb'in yanındaki çimin "sonradan birleşmiş gibi" durduğunu ve ağaçlarla otların pistten çok uzak kaldığını
gördü. Sebep: yol mesh'inin çim bandı (kendi malzemesi, otsuz), bariyer arkasındaki 5 m'lik toprak şeridi ve arazinin çimi
üç ayrı yüzeydi. Çözüm:
- **Kenar çimi artık arazi** (`terrainVerges`, varsayılan açık): Yol mesh'inden çim şeridi çıkarıldı (collider dahil;
  lastikler orada arazinin Grass zeminini hissediyor). Arazi kenarda ve bariyer boşluğunda yüzeyin 2 cm altında.
  Kerb'den yamaca tek doku, tek ışık.
- **Çukur kalmasın diye** arazi yolun ortasında 0.3 m, kenarlara doğru (son 2 m) ve kerb altında 6 cm aşağıda. Arazi
  hücresi yaklaşık 1.6 m olduğu için derin bir çukur kerb'in yanında görünürdü. Testle doğrulandı: yolun kenarlarında da
  zemin yüzeyin altında.
- **Toprak:** 5 m şerit yerine bariyer çizgisinin iki yanında ~1.2 m yumuşak bir aşınma izi (`dirtAroundBarrier`).
- **Çim iki katman:** Pistin 6 m'sine kadar biçilmiş kısa ot (yamasız), 3 m'den ötesi yamalı uzun ot. Ot ancak detail
  hücresinin dört köşesi de çıplak zeminse konuyor, yoksa Unity hücrenin içine dağıttığı otları kerb'e taşırıyordu
  (görsel kontrolde yakalandı).
- **Ağaçlar daha yakın:** Çamlar bariyerden 5 m, ladinler 6 m, kayalar 2 m (eskiden 12, 14, 6). Mevcut `Biome_PineHills`
  asset'i de güncellendi. Virajların iç tarafındaki görüş üçgenleri yine boş.

### Ara düzeltme: bombeli kerb (kullanıcı isteği)
- Kerb artık enine 4 parçalı ve yuvarlak bir tepeye sahip: `h(t) = H·(1 − cos 2πt)/2`. Yol kenarında ve dış kenarda
  yükseklik ve eğim sıfır (ne asfaltta ne çimde kırışık), ortada en yüksek. Varsayılan `kerbCrown` 6 cm. Eski
  `kerbHeight` (3 cm, düz rampa) yeni adla değiştirildi, böylece kayıtlı pistler de yeni varsayılanı alıyor.
- Normaller profilin eğiminden hesaplanıyor, ışık tepeyi gösteriyor. Collider aynı mesh, yani tümsek sürüşte de hissediliyor.
- Kerb'in uçlarında genişlik azalınca tepe de orantılı alçalıyor (0.6 m altında). Kerb olmayan yerde sütunlar tepesiz
  çöküyor, yol kenarında ince bir "duvar" oluşmuyor (testle doğrulandı).
- İzler (decal) kerb'in üstünden geçerken aynı profili izliyor.

### Ara düzeltme: kaya dağılımı (kullanıcı geri bildirimi)
- **Havada duran kayalar:** Kaya prefab'larının mesh'i pivot'un 10–17 cm üstünden başlıyor (2 kat ölçekte ~35 cm).
  Terrain ağaçları da yalnızca dikey eksende döndüğü için eğimde yatamıyorlar. Artık her prefab'ın ayak izi
  (`Footprint`: taban, yükseklik, yarıçap) renderer bounds'tan okunuyor. Pivot farkı kapatılıyor; kayalar `bury`
  oranında ya da eğimde aşağı kenarları değecek kadar gömülüyor (ikisinin büyüğü, en fazla yüksekliğin %60'ı).
  Ölçüm: 609 kayanın hiçbirinin pivot'u zeminin üstünde değil.
- **Piste çok yakın ve dağınık:** Kayalar bariyerden en az 10 m uzakta (eskiden 2 m). Küçük gürültü öbekleri hâlinde
  (`patchScale` 55 m) ve yamaçları tercih ediyorlar (`slopeAffinity` 0.75: düzlükte seyrek, yamaçta sık), yani kaya
  çıkıntısı gibi. Mevcut `Biome_PineHills` asset'i de güncellendi.

### M9: Optimizasyon ve sunum ✅ yazıldı
- **Ölçüm:** Her build aşama sürelerini ve parça başına çizim maliyetini (renderer, malzeme slotu, gölge, üçgen,
  collider, LOD) tutuyor. Inspector'da "Performance" bölümünde görünüyor.
- **Optimizasyonlar (varsayılan pist):**
  - Yol chunk'larında boş submesh'ler atıldı: 102 → 69 malzeme slotu.
  - Yol gölge yapmıyor: 17 → 0.
  - Lastik duvarlarında LOD: yakında tüm yığınlar (~130 bin üçgen), uzakta bantlı tek şerit (tüm duvarlar ~3 bin
    üçgen), çok küçükken cull.
  - Hareket etmeyen her şey BatchingStatic ve OccludeeStatic.
  - Ağaçlar zaten terrain instancing'de.
- **Üretim süresi:** Toplam ~590 ms (arazi ve çevre 458 ms).
- **Sunum:** `docs/TrackGenBreakdown.md`. Pipeline, her aşamanın algoritması ve tasarım kararları, göç tablosu,
  performans tabloları, test listesi ve 7 ekran görüntüsü (`docs/trackgen/`, 1400 px JPEG, toplam 1.9 MB).
- **Ölçülmedi:** play mode'da 8 arabayla frame time (RAM sınırı nedeniyle burada çalıştırılmadı). Kullanıcı
  `ProfilerCaptures` ile yapabilir.
- Test koşucusu bu oturumda başlamadı ("did not start within timeout"). 74 test reflection ile doğrudan çalıştırıldı, hepsi geçti.
**Teslim:** Portfolyo sunumu ve ölçülmüş performans.

---

### Kalite turu: çim, yol kenarı, yüzey (Aralık 2026, savaş yarışıyla ortak)

- **Çim:** `GrassKit` her arazi için üç öbek (biçilmiş, uzun, çiçekli ya da başaklı) kurar; `CarParty/Race Grass` rengi arazinin
  malzemesinden alır.
- **Yol kenarı:** `TrackDressing` (ağaçlardan önce yerleşir): çadır, karavan, ahır, kule gibi şeyler. Modeller
  `ArtSource/Maps/_build/TracksideKit.py`, prefab ve kurallar `TracksideKit`.
- **Yüzey:** arazi, kaya, asfalt ve kerb ayrıntısı `RaceGround.hlsl`, `RaceRock`, `RaceAsphalt`, `RaceKerb` içindedir.
- **Kare almak için:** `RoadStills.Capture` hep aynı yerlerden çeker; `-load 1` yükü yazar, `-hour Sunset|Evening` öteki saatleri gösterir.

## 19. Touge üretici ile ortak noktalar

İki araç aynı omurgayı paylaşmalı ki tek kod tabanından iki portfolyo parçası çıksın:
- **Ortak:** spline, örnekleme, frame, ofset eğrisi, mesafe alanı, scatter çekirdeği (Poisson, kurallar), validator altyapısı.
- **Touge'a özgü:** dağ arazisi ağırlıklı, açık uçlu yol (kapalı döngü değil), tek şerit + guardrail.
- **Pist'e özgü:** kesit bantları, yarış analizi, yarış verisi, bariyer tipleri, tribünler, debris.

Touge yolu bu sistemde bir "kesit profili" olarak tanımlanabilir: asfalt + dar toprak omuz + guardrail. Böylece
touge haritaları da (örneğin Drift modu için) aynı araçla üretilebilir.

---

## 20. Açık sorular

1. Pit lane şimdilik kapsam dışı mı? (Party game'de pit stop yok. Sadece görsel bir pit binası yeterli olabilir.)
2. Kesme cezası (6.4, kademe 2) varsayılan açık mı kapalı mı?
3. SAVAŞ YARIŞI kendi pistlerini kullanıyor. Üretici onlar için silah/pickup noktası da yerleştirmeli mi?
4. İlk hedef: yeni bir pist mi, yoksa mevcut bir pistin (örneğin Anadolu GP) yeniden üretimi mi?

# Fender Bender: görsel kural seti

Harita ortamı ya da tanıtım görseli yapan herkes (insan ya da yapay zekâ ajanı) önce bunu okur.

## 0. Kapsam: önce bunu oku

**Kurallar neyi kapsar:** yeni yapılan ya da o an üzerinde çalışılan haritanın **ortamını**, yani zemin, yol, bina, dekor, bitki ve
harita ışığını. 4. bölüm yalnızca marka, menü ve tanıtım görselleri içindir.

**Neyi kapsamaz:**
- Araba: kirlenme (`CarDirt`), çizik, hasar ve cam çatlağı, lastik ve fren izi, farlar, stop lambaları, polis çakarı.
- Oynanış ve efektler: yağ, mayın, EMP, patlama, kıvılcım, toz, duman, lastik izi, hız çizgileri, konfeti.
- Oyun içi HUD (`HUD_CONTRACT.md`).
- Üzerinde çalışılmayan eski haritalar. İstenmedikçe kurallara uydurulmaz, topluca taranmaz.

**Nasıl uygulanır:**
1. Kullanıcının isteği kuraldan önce gelir. Çelişiyorsa çelişkiyi bir cümleyle söyle, isteği yap.
2. Bu dosya, çalışan bir özelliği silme ya da kapatma gerekçesi değildir. Kurala aykırı görünen bir şey bulursan dokunma, sor.
3. Kuralın nedenine bak: neden o duruma uymuyorsa kural da uymaz. Emin değilsen sor.
4. Kalıcı bir karar değişirse bu dosya da güncellenir.

**Tek cümle:** kalın formlu, okunur yüzeyli, doygun renkli bir arcade yarış dünyası. Oyun içindeki ölçüt, TrackGen ile
üretilen pistlerdir (`Map_Race_Plains`, `Map_Race_Forest`, `Map_Race_Summit`): yeni bir harita o pistlerden birinin
yanına konduğunda aynı oyundan çıkmış gibi durmalı.

Ortak olan **biçim dilidir** (kalın form, okunur yüzey, net renk), tema değil. Mars, korsan, volkan, uzay ya da neon haritası kendi
renklerini, zeminini, gökyüzünü ve ışığını korur; çam, kerb ve yeşil çim yalnızca temaya uyuyorsa konur.

![Referans: TrackGen pistleri](art/01_referans_pist.jpg)

## 1. Öncelik sırası

1. TrackGen pistlerindeki öğe: kerb, ağaç, kaya, çim, asfalt, bariyer, tribün. Temaya uyan bir tanesi varsa yenisi yapılmaz.
2. Projede hazır prefab: `Art/Drift/Prefabs/Individual`, `Prefabs/Props`, `Prefabs/Party`.
3. Yeni model: yalnızca ilk ikisinde yoksa, aşağıdaki biçim kurallarıyla.

## 2. Dünya dili (oyun içi)

### Zemin
| Yüzey | Görünüş | Kaynak |
|---|---|---|
| Asfalt | Mavimsi koyu gri (slate). Geniş ve sakin ton geçişi, az sayıda net kenarlı yama | `Map Track Palette` (haritalar), `Race Asphalt` (pistler) |
| Çim | Canlı, doygun yeşil; geniş ton adaları | `Map Track Palette`, `Race Ground Strip`, `Race Terrain` |
| Toprak yol | Sakin toprak tonu, iki şerit sıkışmış teker izi, az sayıda gevşek taş, araziye düzensiz karışan kenar | `Combat Dirt` |
| Kaçış alanı, meydan | Krem ya da açık gri, düz | pistlerin run-off'u, palet |
| Çizgi | Beyaz `#EBEBE6`, uyarıda sarı. Kalın ve net | palet |

Tablo, haritada o yüzey varsa geçerlidir; temalı zemin (kum, buz, lav, metal) kendi rengini kullanır.

Asfalt ile çim, kaldırım ve duvar arasında ton farkı uzaktan seçilmeli. Zeminler arası sınır kerb ya da çizgiyle kapanır.

### Kerb
Kırmızı-beyaz, 1,5 m bloklu, ortası 6 cm bombeli. Oyunun imzasıdır: virajda, adanın çevresinde, duvarın dibinde kullanılır.
Yalnızca görseldir, çarpışması yoktur. Açık geçişten ve kapıdan geçmez. Materyal: pistte `M_Race_*_Kerb`, haritada `Park_Kerb`.

### Yarış kapısı ve start
- Kapı, start damalısı ve grid kutuları `RaceGateKit` ile kurulur; yeni yarış haritası bunları kullanır, kendi kapısını yapmaz.
- Kapı tek parça kalın bir portaldır: köşeleri yuvarlak lacivert gövde, beyaz dış kenar, çelik bilezikler, beton ayaklar. Işık gövdedeki
  oluktadır, ortadaki armada iki ışıklı çavuş vardır. Yazı ve numara eklenmez. Startta oluk damalıdır.
- Kapı yalnızca bacaklarının arasından ve kirişinin altından geçilince sayılır (`GateOpening`); yanından ya da üstünden geçmek sayılmaz.
  Savaş yarışı bunun dışındadır: orada kapının yakınından ya da üstünden geçmek de sayılır (`CameByGate`).
- Işıklı yüzün rengi anlam taşır: sarı sıradaki kapı, yeşil az önce geçilen, gri diğerleri. Bu, yarış kapısına özeldir;
  "Renk ve anlam" bölümündeki ışık kuralı buna uygulanmaz.
- Toprakta boya olmaz: damalı yerine tek kireç çizgi, grid kutuları da silinmiş kireçtir (`RaceStartLime`). `StartPaint` bunu `onEarth` ile yapar.
- Yol boyaları (damalı, grid, ok) ince mesh'tir, decal projector değil: yarış shader'ları decal almaz.

### Ağaç ve kaya
- Pist kenarı tek settendir (`Art/TrackKit`, `TrackKitBuilder`, `Car Party/Maps/Apply Track Kit`): çelik bariyer, beton duvar, tel çit, gözetmen
  kulübesi, fren levhası, tribün. Elle kurulan haritada `Art/TrackKit/Prefabs` kullanılır. Tribünün dört yapısı vardır (`StandStyle`): beton ve
  çadır, ahşap ve tente, çöl taşı ve gölge yelkeni, iskele ve branda; harita temasına uyanı seçer. Tahta, sac, taş ve kumaş `CarParty/Kit Surface`
  ile, metre cinsinden UV'den çizilir. Seyirci kişi başı tek karttır ve kameraya döner; çizimleri `ArtSource/TrackKit/make_crowd.py` üretir.
- Ağaç, çalı, palmiye, eğrelti, çit ve çim öbeği tek settendir (`Art/Flora`, `FloraKit`): stilize ama **yaprağı, iğnesi tek tek seçilen**
  bitkiler. Çam: `Art/Drift/PassGenerated/Vegetation/Pine0-2`, `Art/Drift/TeaGenerated/Vegetation/Spruce0-1`; geniş yapraklı: aynı yerdeki
  `Kit*`, şehirde `Art/Flora/StreetTree_*`; temanınkiler `Art/Flora/Plants`. Düz yüzlü koni ya da çokgen top ağaç yapılmaz.
- Malzeme `CarParty/Flora`: yaprak dokusu renk taşımaz (ton, parlaklık, kesim), yeşiller malzemededir. Renk `FloraKit.Looks` tablosunda değişir,
  sonra **Car Party → Maps → Apply Flora** çalıştırılır. Doku ve model `ArtSource/Flora` betiklerinden çıkar (önce doku, sonra Blender); elle düzeltilmez.
- Taç normali yuvarlaktır, yapraklar onu yalnızca kıpırdatır; tacın içinde koyu bir öbek durur ki arkası görünmesin.
- Kaya: `TrackGen/Biomes/Rocks`.
- Boyları karışık ve dönüşleri rastgele konur; asker gibi dizilmez. Karlı haritada karlı çam olabilir (Kayak Merkezi).

### Biçim
- Önce siluet: uzaktan ne olduğu anlaşılmalı. Her haritada bir iki büyük simge yapı olur.
- Arabanın ulaştığı harita parçası incecik olmaz: uzaktan seçilmez, çarpınca haksız gelir. Direk en az 14 cm, aydınlatma direği 35-40 cm (arabanın
  devirdiği şehir lambası ve trafik ışığı dışında: onlar yerden tepeye 14 cm'dir, ince oluşu devrileceğini anlatır), kaldırım en az 12 cm yüksek.
- Keskin yüzler korunur (flat shading). Küçük detay yerine büyük ve az parça.
- "Oyuncak" iyi anlamda: kalın, net, canlı. İnce, gelişigüzel lekeli ve boş bir maket değil.

### Yüzey ve materyal
- Yeni haritanın paletli ortam mesh'leri `CarParty/Map Track Palette` kullanır (`Art/Arenas/Palette_Track.mat`).
  Parlayan, camlı ya da temaya özel parçalar kendi materyalinde (`Palette_*_Glow`, `_Gloss`, `_Ice`) kalır. Renk `Art/City/city_palette.png`
  hücresinden gelir. Shader asfalt ve çim hücrelerini pist gibi çizer, kalanı temiz boya olarak bırakır.
  - `Palette_Track_Painted`: yeşil ama çim olmayan zemin (feribot güvertesi).
  - `Palette_Track_Meadow`: harita çevresindeki arazi, baştan başa çim.
  - `Palette_Track_Calm`: asfaltı desenli modellenmiş zemini düzler.
- Yeni haritada `CityPalette` (Surface Triplanar) kullanılmaz: üstüne gerçekçi doku, toz ve akıntı basar, renkleri soldurur.
  Eski haritalar ona bağlıdır: materyalin kendisi değiştirilmez, eski haritalar da istenmeden `Palette_Track`'e çevrilmez.
- Boyada metallic 0, smoothness yaklaşık 0,3. Cam 0,7-0,85.
- Düz renkli yüzey çıplak kalmaz (sahibinin kararı, 2026-12-15). Dokusuz, opak, parlamayan harita materyalleri
  `CarParty/Map Painted`'e geçer: renk materyalin kalır, `Art/MapPaint` altındaki stilize detay haritası (beton, tuğla, ahşap,
  metal, oluklu sac, kumaş, kiremit, taş, fayans, sıva, kaldırım taşı, boya) ton ve derz ekler. Haritanın G kanalı bir
  yüksekliktir: derzler, perçinler ve taş kubbeleri ışıkta hafif kabartma olarak görünür (`_DetailBump`, metre), yalnız
  derin yerler koyulaşır. Tür materyalin adından seçilir (`MapPaint.TryKind`); dönüşümü `MapPaintUpkeep` kendisi yapar.
- Asfalt ve çim de tek renk kalmaz (sahibinin kararı, 2026-12-16). Yarış pistlerinin çizimi örnek alınır: `RaceShared.hlsl`
  içindeki `RaceAsphaltWorld` (agrega, açık taşlar, eski/yeni asfalt lekeleri, mühürlü çatlak, dikişli yama, taş kabartması)
  `Map Track Palette` asfaltını ve adı asfalt/yol olan düz materyalleri çizer; adı çim olanları `RaceGrassTinted` çizer.
  Renk materyalin kalır. Yarış asfaltının yarış çizgisi ve lastik izi pist UV'si istediği için burada yoktur.
  Yerde etkisi azdır, uzakta söner, grafik ayarında Detay düşükken kapanır.
  `Map Track Palette`'in beton, tuğla, ahşap, metal ve taş hücreleri de aynı haritaları alır (`_CellDetail`).
  Dokular `ArtSource/MapPaint/make_textures.py` ile üretilir; gerçekçi fotoğraf dokusu kullanılmaz.
- Düz renkli yaprak, iğne ve palmiye yaprağı materyalleri (`leaf`, `needle`, `frond`, `shrub`, `scrub`, `spruce`, `pine`...)
  `CarParty/Map Foliage`'a geçer: renk aynı kalır, açık gökyüzü altında rüzgârla hafifçe salınır (ağacın tepesinde birkaç
  on santim). Gövde ve dal materyalleri yerinde durur. Dönüşümü yine `MapPaintUpkeep` yapar.
- Yarış ve savaş yarışı yollarındaki lastik izi, yama, çatlak ve yıpranmış kerb boyası bilerek vardır; temizlenmez. Yarış olmayan
  haritaya taşınmaz. Liman drift sahasının asfaltında da yarış çizgisi yerine süpürülmüş kayma izleri ve lastikle cilalanmış
  taşlar vardır (`Race Asphalt` `_Drift`, sahibinin isteği, 2026-12-21). Zemini Blender'da pişirilmiş gerçek asfalt
  dokusudur (`_AsphaltMix`, `ArtSource/Textures/_build/asphalt_bake.py`, sahibinin isteği, 2026-12-21); başka haritaya kendiliğinden taşınmaz.
- Üretilen haritaların yolu (yarış, savaş yarışı, drift, Hırsız Polis, akrobasi) `Art/Roads` altındaki doku setlerini okur (sahibinin isteği,
  2026-12-26): albedo, normal, pürüzlülük ve uzakta da okunan 24 m'lik aşınma haritası. Set haritanın tarzına göredir: `Circuit` (bakımlı pist),
  `Mountain` (iri taşlı dağ ve köy yolu), `Desert` (kum dolmuş), `Street` (şehir), `Earth` ve `Sand` (toprak yol). Renk materyalde kalır, set
  yalnızca deseni verir. Shader'da hesaplanan gürültü yatık açıda birkaç metrede ortalamasına inip yolu düz gri bırakıyordu; yolun uzaktaki
  dokusu bu yüzden gerçek dokudan gelir (aniso 16, `RoadTexture.hlsl`). Üretimi `ArtSource/RoadTextures/make_road_textures.py`, bağlaması
  `Car Party/Roads/Apply Road Textures` (`RoadLook.cs`). Yeni yol materyali oradaki tabloya eklenir. Ters dönen yolda `_OnRoad` açılır.
- Aynı haritaların arazisi de doku seti okur (sahibinin isteği, 2026-12-26): `Art/Ground` altında `Turf` (çim), `Dune` (rüzgâr izli kum, kar),
  `Cliff` (kırık kaya), `Beds` (katmanlı kumtaşı), `Gravel` (çakıl havuzu), `Paving` (taş döşeme); çıplak toprak `Art/Roads`'un `Earth` ve
  `Sand` setidir, yol kenarıyla birleşsin diye. Renk, kuru alan ve koyu öbek yine materyalden ve `RaceGround.hlsl`'den gelir. `Race Terrain`,
  `Race Ground Strip` ve `Map Track Palette` çimi `_GroundMix` ile açar (0 iken eski çizim). Üretimi
  `ArtSource/RoadTextures/make_ground_textures.py`, bağlaması `Car Party/Roads/Apply Ground Textures` (`LandLook.cs`). Arazi materyali yeniden
  kurulursa menü bir daha çalıştırılır.
- İki zemin cetvelle çizilmiş gibi bitişmez (sahibinin isteği, 2026-12-26): çim çakılın üstüne düzensiz girer, arada ince bir toprak
  kalır; asfalt kaçışın çim kenarında toprak birikir. Yol mesh'i sınıra uzaklığı UV2'de taşır (`RoadMeshBuilder.Seam`), kenarı `Race Ground
  Strip` ve `Race Asphalt` çizer (`RaceRagged`). 1,2 m'den dar kaçış şeridi çime döner, iğne gibi uç kalmaz (`BandAssigner.MinOuter`).
- Unity arazisi gökyüzü yansıması almaz. Araziyle birleşen mat zemin shader'ı da almamalı (`_ENVIRONMENTREFLECTIONS_OFF`), yoksa yatık
  açıda sınır düz bir çizgi olarak görünür.

- Aynı doku setleri bütün modların haritalarında okunur (sahibinin isteği, 2026-12-28; ölçüt `Map_Combat_Gen_Jungle`). On set tek dizide durur
  (`Art/Surfaces/Resources/GroundSets.asset`), her haritaya birden bağlanır (`GroundSets.cs`) ve `MapSets.hlsl` ile okunur: `Map Track Palette`,
  `Map Painted`, `Surface Triplanar`, `Map Ground`, `Mine Sand`, `Map Street`, park zeminleri. Renk materyalin kalır, set
  yalnızca taneyi, çatlağı ve kabartmayı verir. `Art/Ground` ya da `Art/Roads` dokusu değişince **Car Party → Roads → Pack Ground Sets** çalışır.
- Palet hücresinin adı zeminin ne olduğunu her zaman söylemez (derbinin toprağı "tahta" hücresindedir). Haritaya özel karşılığı
  `GroundTones.cs` tablosuna yazılır: renk → zemin, istenirse gösterilecek renk (güneşte bembeyaz yanan zemin için); `Keep` eskisi gibi bırakır.
  Kesme taş duvar kaya setini almaz; taşı kaya olan harita bunu tabloda söyler. Buz, lav ve neon zeminler kendi shader'ında kalır.

### Yüzey detayı: nasıl eklenir
Oyun stilizedir ama yüzeyleri çıplak değildir (sahibinin kararı, 2026-12-21). Asfaltta agrega, yama, lastik izi ve bilye; betonda derz;
ahşapta damar; yolun kenarında toz bulunur ve bulunmalıdır. Sorun lekenin kendisi değil, malzemeye ve oyunun bütününe uymayan
lekedir. Bir detay eklerken ya da var olanı değerlendirirken şunlara bakılır:

1. **Malzemeden gelir.** Detay o malzemenin gerçek bir özelliğini stilize anlatır: asfaltın taşı, betonun derzi, sacın oluğu. Malzemeye
   ait olmayan, "doku olsun" diye serpilen kir ve leke eklenmez.
2. **Nedeni olduğu yerde durur.** Lastik izi yarış çizgisinde ve virajda, bilye çizginin hemen dışında, toz yolun kenarında ve duvar dibinde,
   akıntı pencerenin altında. Yüzeyin her yerine eşit serpilmez; boş ve sakin alanlar da kalır.
3. **Oyunun biçim dilinde çizilir.** Az, iri ve net şekil; fotoğraf dokusu değil, shader ya da `ArtSource/MapPaint/make_textures.py`
   ile üretilmiş stilize desen. Gerçek boyutuna yakın ölçekte durur: santimlik taş kamuflaj desenine, metrelik yama küçük beneğe dönmez.
4. **Malzemenin tonunda kalır.** Detay rengin içinde hafif bir oynamadır (yaklaşık ±%20 parlaklık); yüzeyin ana rengini değiştirmez.
   Yol, çizgi, kerb ve hedef ilk bakışta seçilir. Bir detay bunları karıştırıyorsa kontrastı düşürülür, kaldırılmaz.
5. **Her mesafede aynı malzeme gibi görünür.** Yakında açılan detay, uzakta kendi ortalamasına iner ve geçiş fark edilmez. Kenarlar
   piksele göre yumuşatılır (`fwidth`, `RaceKeep` / `RaceFootprint`): sert `step` kenarı yakında kesik leke, uzakta karıncalanma yapar.
   Oyuncu kamerası (8 m), yakın kamera (2-4 m) ve uzak kare aynı yolu göstermeli.
6. **Işıkla da uyar.** Kabartma ve parlaklık da detaydır: parlak ya da ıslak yüzeyde kabartma ışığın yansımasını kare kare kırmaz,
   gece lambanın altında tek tek parlayan benek çıkarmaz.
7. **Ortak yerde yapılır.** Detay ortak shader'a eklenir (`RaceShared.hlsl`, `Race Asphalt`, `Map Painted`, `Map Track Palette`) ve
   materyalde bir ayarla açılıp kısılır. Tek haritaya özel kopya shader yazılmaz.

Bakarken: aynı noktadan yakın, oyuncu kamerası ve uzak kare; gündüz ve gece (`MapStill`). Detay yakında rahatsız ediyorsa önce kontrastı,
ölçeği ve kenar yumuşaklığı düzeltilir; tamamen kaldırmak son çaredir ve sahibine sorulur.

### Işık
| Zaman | Güneş | Kural |
|---|---|---|
| Gündüz | 45-50° yükseklik, sıcak beyaz, 1,6 | Varsayılan. Gölge net, gökyüzü mavi |
| Akşam | 18-20°, şeftali, 1,3 | Ortam ışığı mavimsi kalır; her şeyi pembeye boyamaz |
| Gece | 42°, soluk mavi, 0,55-0,6 | Zemin ve arabalar seçilir; simsiyah bölge kalmaz |
| Projektörlü gece (Marina, Drift Port) | 42°, mavi, ~0,32 | Işığı projektör verir: ay ve ortam düşük ve mavi, lamba sıcak; havuzlar birbirine değer, yol seçilir. `DriftAtmosphere.Glow(1)` |

**Saat tek yerden gelir.** Harita saatini `DriftAtmosphere.Sky(SkyStyle...)` ile söyler (yarış pistinde `VenueAtmosphere.sky`); renk tonu, parlama, pus, kenar
ışığı, küçük lambalar, arabaların farları ve botların ışığı `Fx.MapMood` tablosundan o saate göre ayarlanır. Yeni bir şey saate göre değişecekse
tabloya alan eklenir, kendi `SkyStyle` listesini tutmaz. Saati söylemeyen haritada ışığın renginden tahmin edilir; aydınlık bir geceyi gündüz
sanabileceği için gece ve akşam haritası saatini mutlaka söyler. Haritaya özel ek parlama: `DriftAtmosphere.Glow`.

**Yarış, savaş yarışı ve drift haritaları üç saatte oynanır** (sahibinin kararı, 2026-12-18): güneşli, gün batımı, akşam. Host haritayla birlikte
rastgele seçer (`GameMode.TossesHour`), ışığı `Fx.MapHours` verir; harita zaten o saat için ışıklandırılmışsa kendi ışığını korur. Akşam hafif sis ve yere
yakın ince pus gelir. Bu modlara yeni harita eklerken üç saatine de `MapStill.Set(..., hour:)` ile bak.

Bunlar başlangıç değerleridir. Karanlığı oynanışın parçası olan modlar (gece avı) ve temalı haritalar kendi ışığını kullanır.

Her haritanın üstüne `Fx.MapLook` ortak bir katman kurar (sahibinin kararı, 2026-12-15); haritaya ayrıca eklenmez:
alçakta duran sis ve ufuk pusu (`Map Haze`), yalnızca lobide çevrede yakın, orta ve uzak üç halka köşeli dağ (eteği orman, üstü kaya, en yüksek tepeleri hafif karlı), haritanın tamamını
kapsayan tek yansıma probu, duvar ve kaya dibinde toz bandı, dik yüzeylerde ve arabada kenar ışığı, gece küçük lambaların altında
gölgesiz nokta ışığı (koni yok) ve düz boyalı suya `Map Water` (kalın kıyı köpüğü ve kıyıya yürüyen ince köpük çizgileri,
`_ShoreLines`; gökyüzü yansıması saatle değişir). Çim zemine kameranın çevresinde kısa çim öbekleri `Fx.MapGrass`
ile çizilir; TrackGen arazisi kendi çimini kullanır. Havada kameranın çevresinde temaya göre seyrek parçacık durur (`Fx.MapAir`): gündüz polen ve ışık zerresi, gün batımında sıcak zerre, gece ateş böceği, karlı haritada kar, kurak haritada yerden kayan ince kum, lavlı haritada kor, kapalı mekânda toz. Kendi havasını kuran harita (futbol buz ve volkan gibi) ikinci bir katman almaz. Gündüz ve altın saatte güneş biraz güçlenir, gölgesi koyulaşır ve kamera güneşe bakınca hafif bir lens flare çıkar (`Fx.MapSun`); alacakaranlık, gece, kapalı hava ve kapalı mekânda ikisi de yoktur. Saatin rengi `ModeGrading`'in split toning'indedir. Kapalı mekân, uzay ve su
altı haritaları sis ve puslu ufuk almaz.

Yeni haritada gökyüzü oyunun kendi gökyüzüdür (`DriftAtmosphere` + `SkyStyle`), modelden kubbe yapılmaz. Temaya özel gökyüzü
(uzay, gece şehri) olan haritalar olduğu gibi kalır. Açık gökyüzünde bulutlar dünyanın biçim diline uyar: net kenarlı, iki tonlu
(`SkyLook.cloudEdge`). Haritanın adı temasını söyler (`MapSky.Themed`): çöl açık ve ufku sıcak, kar soluk ve yumuşak, deniz kenarı
iri bulutlu. Kendi güneşini çizen haritalar eski yumuşak bulutta kalır.

### Çizim hattı (sahibinin isteği, 2026-12-23)
Bütün haritalarda ortaktır, haritaya ayrıca kurulmaz:
- **Ortam ışığı gökyüzünden gelir** (`Fx.SkyAmbient`): oyunun kendi HDR gökyüzünden hesaplanır, parlaklığı haritanın üç ortam rengine
  eşitlenir. Harita yine yalnız `RenderSettings.ambient*` renklerini söyler.
- **Gerçek gökyüzü (deneme, sahibinin isteği, 2026-12-31):** ayarlardaki Gökyüzü "Gerçek fotoğraf" iken açık havada `Fx.PhotoSky` CC0 bir HDRI gösterir
  (`Resources/Sky`, polyhaven.com). Parlaklığı ve ufuk rengi haritanındır, güneşi haritanın güneşine döner; ortam ışığı yine haritanın üç renginden gelir.
- **Hacimli ışık (deneme, aynı istek):** `Fx.AirLight` havadaki güneş huzmesini ve lamba ışığını çizer; saate göre miktarı `MapMood.shafts` ve `beams`.
  Lambaya koni modeli yine konmaz. Düşük ve orta ayarda kapalıdır.
- **Ton eşleme ACES'tir.** Orta tonların ezilmemesi için telafisi `PartyAtmosphere` (`Base*`) ve `MapMood` içindedir; kendi renk
  profilini kuran harita da ACES kullanır (örnek: `ParkSki_Grade`), yoksa rengi ötekilerden ayrılır.
- **Normal haritası:** her `MapPaint_<Tür>` detay haritasının `_N` eşi vardır, `make_textures.py` ikisini birlikte üretir,
  `MapPaintUpkeep` malzemeye takar.
- **Temas gölgesi ve yansıma** (`Fx.ContactShadows`, `Fx.ScreenReflections`): ayarlardaki Gölgeler ve Yansımalar'a bağlıdır. Yansıma yalnız
  smoothness 0,5 üstünde çıkar; ıslak, buzlu ya da camsı yeni shader `DepthNormals` alfasına smoothness yazar (örnek: `ParkFerryWet`).
- **Islak yol (sahibinin isteği, 2027-01-01):** kapalı ve akşam saatinde yarış ve drift asfaltında koyu, yansıtan su durur (`RaceWetness`; miktarı
  `MapLook.Wetness`). Yalnız görüntüdür, tutuşu değiştirmez; çöl, marina ve zirvede yoktur. Ayarı "Islak yollar", düşük ve ortada kapalı.
  Tekerin suya girdiği yeri `Fx.RoadPuddles` aynı formülle bulur: `RaceWetness` değişirse o da değişir (`RoadPuddlesTests`).
- **Bulut gölgesi (2027-01-01):** gündüz ve altın saatte büyük açık haritalarda `Fx.CloudShade` güneşe kayan bir desen takar. Güneşi kendi okuyan yeni
  shader `_LIGHT_COOKIES` ve üç değişkenli `GetMainLight` ister, yoksa gölgenin içinde parlak kalır (örnek: `RaceGrass`). Detay düşükken kapalıdır.
- **Yağmur izi:** açık havadaki beton, tuğla, saç ve sıva duvarda `_Runs` 0,4 (`RaceRuns`). Kapalı mekânda ve oyuncak yüzeyde 0 kalır.
- **Blender setlerinin yüzeyi:** `PieceKit.Surface` detayı boyanın adından seçer (ahşap, pas, kumaş, granit, saman, kabuk, aşınmış boya); cam, lamba,
  yaprak ve takım rengi düz kalır. Parça boyunca giden doku UV0'ı okur (`shape_kit.py` `along`). Ad değişince `Car Party/Maps/Build All Kits`.
- **Keskin zemin sınırı:** asfalt çimin ya da toprağın üstüne düz konmuşsa sınırına `EdgeSeams` ile toprak serilir (örnek: `Map_Ground`, Fişekhane).
- **Yeni opak shader hareket geçişi taşır**, yoksa TAA altında iz bırakır:
  `UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"`. Malzemede bu geçiş kapalı işaretli durur
  (`MapPaintUpkeep` yapar): Unity onu yalnız nesne hareket ederken çizer, açık kalırsa duran harita da her kare yeniden çizilir.
  **Terrain shader'ı bu geçişi taşımaz** (`RaceTerrain`): çizilen örneklerin matrisi yoktur, geçiş bütün zemine rastgele hız yazar.
- Önce/sonra karesi ve maliyet: `RenderShots.Capture`; hareket, TAA ve blur: `RenderShots.Motion`. Harekette kareyi editörün kendi
  döngüsü çizmelidir; `camera.Render()` ile alınan hareketli kare yanlış hız verir.

### Renk ve anlam
- Oyuncuya yer gösteren **harita lambalarında** (park yeri, hedef, geçiş) yeşil "buraya git", kırmızı "dolu ya da tehlike" demektir.
  Boş park yerinin lambası kırmızı yanmaz, oyuncu orayı dolu sanır.
- Harita boyasında sarı uyarı, turuncu küçük vurgudur.
- Arabanın lambaları, yarış kapıları, Kırmızı Işık modu, lav ve dekor ışıkları bu kurala girmez.

## 3. Harita ortamında kaçınılanlar

Yalnızca harita ortamı içindir (0. bölüm). Arabaya, efekte ve oynanışa uygulanmaz.

| Kaçın | Neden | Buna girmez |
|---|---|---|
| Fotoğraf doku seti; malzemeye ait olmayan, gelişigüzel serpilmiş kir, pas, yağ, akıntı lekesi, dekor su birikintisi | Yol karışık görünür, oyuncu yolu ve hedefi seçemez | "Yüzey detayı" kurallarına uyan stilize detay (agrega, yama, derz, kenar tozu), araba kiri ve hasarı, yağ silahı, yarış yollarının yıpranması, kapalı ve akşam saatindeki ıslak yarış yolu, açık hava duvarındaki yağmur izi (`_Runs`), toprak yolun teker izi, temanın kendi öğesi (lav çatlağı, tapınak taşı) |
| Sokak lambasına ve projektöre modellenmiş ışık konisi ya da hale | Havada duran katı bir cisim gibi görünür | Gerçek ışıklar, araba farı, polis çakarı, gece avının feneri, oynanışa ait ışın ve işaretler |
| Çok sayıda ince ve birbirinin aynısı parça | Uzaktan titreşir, kalabalık yapar | Çit ve tel gibi ince olması gereken az sayıda parça |
| Sıradan zemin (asfalt, çim, toprak) için haritaya özel shader | Haritalar birbirinden kopar; ortak shader'a özellik eklenir | Ortak shader'ın çizemeyeceği temalı zemin (lav, neon, buz) ve var olan shader'lar |
| Soluk pastel ve çamurlu ton, büyük yüzeyde saf siyah | Araba ve zemin ayrılmaz | Gece, uzay ve neon haritalarının koyu zemini; efekt ve shader içindeki siyah değerler |

## 4. Marka renkleri ve tanıtım

Bu bölüm ikon, kapak, banner, mağaza görseli ve menü içindir; oyun içi efekt ve HUD için yasak değildir.

| Ad | Kod | Rol |
|---|---|---|
| Arcade Sarısı | `#F6B926` | Profil ikonu, kapak, menü ve bannerda düz zemin |
| Yarış Kırmızısı | `#E63946` | `FENDER` satırı, ana buton, kahraman araç |
| Saf Beyaz | `#FFFFFF` | `BENDER` satırı, arayüz metni |
| Gece Laciverti | `#161E2E` | Kontur, panel, gölge; siyah yerine |
| Sıcak Turuncu | `#F97316` | Küçük vurgu, konturun alt-sağ çizgisi |

- **Logo:** üstte kırmızı FENDER, altta beyaz BENDER; kalın, sağa eğik, tek lacivert kontur bloğu içinde. Araç logonun alt
  kenarını hafifçe keser.
- **Tanıtım karesi ve ikon:** 3/4 üst-çapraz kamera, üst-soldan yumuşak ışık, tek temas gölgesi, düz sarı zemin.
- **İkon (1:1):** tek araç ve logo, ortadaki %65-70'lik alanda; 32×32 pikselde okunmalı.
- **Banner (16:9):** yazı bir yanda, araç öbür yanda, arada boşluk.
- **Menü:** çıkartma dili; düz dolgu, kalın lacivert kontur, hafif sağa eğik form. İnce font, el yazısı ve karmaşık geçiş yok.
- **İkon, kapak ve bannerda yok:** güneş ışını deseni, ızgara, çerçeve, kıvılcım, toz, patlama, neon parlama, hız çizgisi. Oyundan alınan ekran görüntüsü ve
  fragman oyunu olduğu gibi gösterir.
- **Araç renkleri:** doygun tonlar (turkuaz, canlı yeşil, kobalt, mor, pembe).

## 5. Yeni harita kontrol listesi

Kareler editörde, oyunu başlatmadan alınır. Yalnızca yapılan harita için geçilir.

1. TrackGen pistinden bir kareyle yan yana koy: aynı oyun mu?
2. Oyuncu kamerasından bak (arabanın 8 m arkası, 3,4 m yukarısı). Zemin, yol ve hedef ilk bakışta ayrılıyor mu?
3. Temaya uyan ağaç, kerb, kaya ve bariyer pistlerden mi geliyor?
4. Bu haritanın paletli ortam mesh'lerinde `Palette_Track*` var mı, `CityPalette` kalmış mı?
5. Ortamda ince direk, kırmızı yanan boş park lambası, modellenmiş ışık konisi, yolu karıştıran leke kalmış mı?
6. Zemine 2-4 m'den de bak: yüzey detayı yakında kamuflaj desenine, kesik lekeye ya da kare kare yansımaya dönüşüyor mu?
7. Gece ve akşam haritasında araba ve zemin seçiliyor mu?
8. Zeminler `SURFACES.md`'ye göre tanımlı mı? Sürüş hissini kullanıcı dener.

## 6. Uygulandığı yerler

### Savaş yarışı
`CombatGen/Editor/CombatLook.cs` altı haritanın toprak yolunu, asfaltını ve arazisini tek renk tablosundan kurar
(menü: **Car Party → Combat Track Generator → Apply Ground Look**). Renk değişikliği materyalde değil bu tabloda yapılır. Yolun kenarı,
banketi ve arazinin toprağı aynı rengi (`land`) kullanır; ayrılırsa yolun kenarında çizgi görünür. Yeni tema tabloya bir satır ekler.

### Park Ustası

`Assets/_Game/Scripts/Editor/PrototypeBuilder.ParkLook.cs` kuralları yedi park haritasına uygular
(menü: **Car Party → Maps → Parking → Apply Track Look To All**). Kurucusu yeniden çalışan sahneye katman kendiliğinden
tekrar gelir. Görsel değişiklik kurucuda değil `ParkLooks` tablosunda yapılır; değişince `ParkLookVersion` artırılır. Yalnızca
görüntüye dokunur, çarpışmalar aynı kalır.

![Havalimanı, önce ve sonra](art/02_havalimani_once_sonra.jpg)
![Dinlenme Tesisi, önce ve sonra](art/03_dinlenme_once_sonra.jpg)

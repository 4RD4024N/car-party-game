# Harita performans raporu — 18 Aralık 2026

Kapsam: lobi, yarış (Meadow, Valley, Summit, Marina), savaş yarışı (Meadow, Summit, Military, Jungle), drift (Desert, Rize, Port, Airport).
Konular: çizim çağrısı, üçgen, gölge, LOD, occlusion.

**Nasıl ölçüldü.** Oyun başlatılmadı. Her harita editörde, yüklenirken kurulduğu gibi kuruldu (`Car Party/Perf/Audit Open Map Scene`,
`Assets/_Game/Scripts/Editor/MapPerfAudit.cs`). Yolun üstünde altı noktadan oyuncu kamerasıyla bakıldı: arabanın 8 m arkası, 3,4 m yukarısı,
60° görüş açısı, LOD bias 2. Her bakışta şunlar sayıldı:

- görüş alanındaki mesh'lerin alt-mesh sayısı (çizim),
- üçgen,
- 145 m içindeki gölge düşürenler (bunlar 4 cascade'in her birinde yeniden çizilebilir),
- terrain ağaç ve kayaları, her biri boyuna ve uzaklığına göre gerçekte seçilecek LOD seviyesiyle.

Sayılar tahmin modelidir; Unity'nin profiler'ı değildir. Oyunda gerçek değerleri dev build'deki PerfLog verecek. Oyunda çalışırken yapılan
static batching ve SRP Batcher, mesh çizimlerinin CPU maliyetini düşürür ama GPU'daki üçgen ve gölge yükünü değiştirmez.
Lobide oyun sırasında ağdan kurulan pit odaları, canlı ekranlar ve arabalar bu ölçümde yok.

## Özet: en kötü bakış, harita başına

| harita | mesh çizim | mesh üçgen | mesh gölge | görüşteki ağaç/kaya | ağaç çizimi | ağaç üçgeni | ağaç gölgesi | **toplam çizim** | **toplam üçgen** |
|---|---|---|---|---|---|---|---|---|---|
| Lobi | 428 | 284K | 223 | 999 | 1.836 | 33K | 204 | 2.264 | 0,3M |
| Yarış Meadow | 407 | 108K | 122 | 1.599 | 2.721 | 45K | 301 | 3.128 | 0,2M |
| Yarış Valley | 469 | 143K | 58 | 4.729 | 7.604 | 117K | 755 | 8.073 | 0,3M |
| Yarış Summit | 233 | 79K | 64 | 8.956 | 12.333 | 172K | 1.092 | **12.566** | 0,3M |
| Yarış Marina | 811 | 196K | 187 | 2.492 | 2.492 | 498K | 303 | 3.303 | 0,7M |
| Savaş Meadow | 89 | 18K | 2 | 4.561 | 8.814 | 123K | 716 | 8.903 | 0,1M |
| Savaş Summit | 49 | 5K | 1 | 7.444 | 14.242 | 202K | 840 | **14.291** | 0,2M |
| Savaş Military | 116 | 29K | 4 | 11.115 | 11.115 | 1.598K | 444 | **11.231** | **1,6M** |
| Savaş Jungle | 263 | 20K | 161 | 17.176 | 17.176 | 5.480K | 724 | **17.439** | **5,5M** |
| Drift Desert | 431 | 191K | 154 | 3.737 | 3.737 | 563K | 436 | 4.168 | 0,8M |
| Drift Rize | 889 | 314K | 176 | 2.180 | 2.180 | 284K | 561 | 3.069 | 0,6M |
| Drift Port (birleştirmeden sonra) | 1.604 | 775K | 448 | 226 | 226 | 1K | 0 | 1.830 | 0,8M |
| Drift Airport | 445 | 150K | 428 | 1.238 | 2.476 | 32K | 20 | 2.921 | 0,2M |

**Ana sonuç: Port dışında her haritada yükün çoğu terrain bitkilerinden geliyor.** Pistin, binaların ve dekorun çizimi 50 ile 900 arasında.
Görüşteki ağaç ve kayalar ise 1.000 ile 17.000 arasında. Savaş yarışı haritalarında pistin kendisi neredeyse bedava (5–29K üçgen);
Jungle'da tek bir bakışta bitkiler 5,5 milyon üçgen. "Bazı haritalarda direkt kasıyor" gözlemiyle en çok uyuşan bulgu bu.

## 1. Terrain bitkileri (en büyük kalem)

### 1a. Savaş Jungle ve Military: tek seviyeli LOD, çok uzakta kayboluyor

Bu iki haritanın bitkileri, başka haritaların dekor prefab'larından alınmış. Hepsinin **tek bir LOD seviyesi var, uzak kopyası yok**.
Ancak ekranın %0,2–0,7'sine inince kayboluyorlar.

| harita | tür | adet | üçgen | kaybolma sınırı | gölge |
|---|---|---|---|---|---|
| Jungle | SpleefGreenhouseFern | **23.720** | 320 | <0,004 (2,8 m'lik eğrelti ~650 m'de) | açık |
| Jungle | SpleefGreenhousePalm | 5.478 | 514 | <0,004 | açık |
| Jungle | StuntAquaPalm | 5.376 | 116 | <0,004 | açık |
| Jungle | HauntTallGrass | 5.373 | 510 | <0,007 | kapalı |
| Jungle | NumberPondReeds | 1.245 | 792 | <0,004 | açık |
| Military | DryScrub | 12.602 | 116 | <0,004 | açık |
| Military | DryBush | 1.784 | **1.260** | <0,005 | kapalı |
| Military | KingDesertWadiRock | 5.246 | 56 | <0,004 | açık |

Drift Desert aynı çöl setini kullanıyor (DryScrub 2.769, DryBush 393, …). Görüşte 3.700 bitki ve 560K üçgen var.

**Öneri:**
- Her türe ikinci ve üçüncü seviye verilmeli:
  - 25–40 m'den sonra **çapraz iki düzlemli, önceden çekilmiş görüntülü bir kopya** (impostor). Senin "uzak propları PNG gibi" fikrin tam olarak bu: 4 üçgen, 1 malzeme.
  - Küçük bitki (eğrelti, çalı, saz) ekranın %1,5–2'sinde tamamen kaybolmalı.
- Eğrelti, saz ve çalı gölgesi kapatılmalı (ArtDirection'a göre zaten okunmuyorlar).
- Eğrelti yoğunluğu (23.720) yarıya indirilmeli.

Beklenen etki: Jungle'da 5,5M üçgenden 0,5M'nin altına; Military'de 1,6M'den 0,3M civarına.

### 1b. Çam/ladin seti ve kayalar (yarış, savaş Meadow/Summit, Airport, lobi)

Bu sette iki seviye var (111–133 üçgen, sonra 24 üçgen gölgesiz kopya) ve ekranın %1,2'sinde kayboluyor. Üçgen makul ama **adet çok fazla**:

- Yarış Summit'te 33.856 ağaç/kaya var; bir bakışta 9.000'i görüşte (12.300 çizim, 1.100 gölge çizimi).
- Bunun **25.000'i kaya**: 1,5 m'lik, 128 üçgenli, gölgeli. Kayalar ekranın %0,6'sına inene kadar (~250 m) çiziliyor.
- Savaş Summit'te 26.500 ağaç/kaya, görüşte 7.400.

**Öneri:**
- 1,5 m'lik kayalar %2'de kaybolsun ve gölgeleri kapansın; sayıları yarıya insin.
- Ağaçların 24 üçgenlik uzak kopyası tek malzemeli impostor'a dönsün.
- Terrain `treeDistance` 1.500 m yerine sisin bittiği mesafeye çekilsin (`TrackGenerator.cs:620`).
- `treeBillboardDistance = 180` bu ağaçlarda hiçbir şey yapmıyor: terrain billboard'u yalnızca SpeedTree/Tree Creator ağaçlarında çalışır. Billboard'u impostor seviyesi yapacak.

### 1c. Yarış Marina: palmiyelerde LODGroup hiç yok

GV_Palm0/1/2 ve GV_Shrub toplam 4.598 adet. LODGroup yok, yani 1.500 m'ye kadar tam çiziliyorlar. Bir bakışta 2.500 palmiye ve 500K üçgen.
**Öneri:** 1b'deki iki seviye ve kaybolma kuralı.

## 2. Çok malzemeli yapılar: çizim sayısı

| yer | renderer | çizim | not |
|---|---|---|---|
| Yarış Marina / Venue | 324 | **2.203** | GV_Block0 ×36, GV_Floodlight ×62 (hiç kaybolmuyor), tribünler 15K üçgen |
| Drift Airport / Venue + Dressing/Airport | 160 | 1.041 | uzak kopyalı ama kaybolmuyor |
| Drift Port / Venue + Works + Harbour | 253 | 928 | |
| Lobi / LobbyInfield + Venue | 238 | 1.007 | PitBays_Mesh 48K üçgen, tribün 17,7K ×2 |
| Yarış haritaları / Venue | 41–51 | 371–394 | GV_PitGarage ×8, her biri ~9 malzeme |

**Öneri:**
- Yakın seviyede de malzemeleri paletle birleştirmek. `FarLook.Merge` bunu yalnızca uzak kopyada yapıyor. Pit garajı 9 alt-mesh yerine
  2–3 olur; bina pencereleri (`Building Facade`) kendi malzemesinde kalır.
- Marina'nın 62 projektörü ve küçük bina parçaları uzakta kaybolsun.
- Port'ta yapılan konteyner bloğu ve tek parça yöntemi (aşağıda) Marina'daki aynı bina ve projektör kopyalarına uygulanabilir.

## 3. Ağır tek eşyalar: üçgen

| mesh | üçgen | kopya | nerede |
|---|---|---|---|
| TireBarrier | **12.936** | 20–25 | her drift haritası, lobi (lobide 25 × 12,9K = 323K) |
| ServiceTent | 9.400 | 4–6 | drift, lobi |
| TireRack | 9.504 | 3 | drift |
| SpareWheel | 7.372 | 18–40 | drift |
| FloorJack | 6.884 | 6 | drift |
| PitBays_Mesh | 48.048 | 1 | lobi |
| Grandstand | 14–17K | 2–8 | lobi, Marina |

Drift haritalarında bunlar Mesh LOD ile uzakta inceliyor (tabloda yakın sayı yazılı). Yine de paddock tek başına 290–340 çizim ve 330–350K üçgen.
İş akışında anılan "12.900 üçgenlik lastik yığını" sorunu hâlâ duruyor.

**Öneri:** Lastik yığını, stepne ve kriko için 1–2K üçgenlik sade yakın modeller. Lastik silindiri 13K üçgen gerektirmiyor.

## 4. Gölgeler

- Ayar: 4 cascade, 2048, 145 m. Bir gölge düşüren her cascade'de yeniden çizilebilir.
- Bakış başına mesh gölgesi 60–450, ağaç/kaya gölgesi 200–1.100 (Summit en yüksek).
- Küçük şeylerin gölgesi açık:
  - savaş haritalarında 156–184 adet 12 üçgenlik "Cube" parçası,
  - lobi ve yarış haritalarında Debris/Trackside'da kayboluşu olmayan 10–40 küçük eşya,
  - Port'taki 63 martı (gölgesi kapalı ama hiç kaybolmuyor).

**Öneri:**
- Küçük eşya ve kaya gölgeleri kapansın.
- İkinci seviyede gölge kapalı kuralı (ağaçlarda zaten böyle) bütün dekora uygulansın.
- Sonra cascade sayısı 4'ten 3'e indirilip görüntü karşılaştırılsın.

## 5. Occlusion

- **Önceden hesaplanan (Umbra) occlusion bu haritalarda kullanılamaz.** Yarış, savaş yarışı ve lobi yolları yüklenirken kuruluyor; sahnede bake edilecek bir şey yok.
- Drift haritalarının dekoru sahnede kayıtlı olduğu için bake edilebilir, ama kazanç yalnızca görüşü kapatan büyük yapıların olduğu Port ve Airport'ta olur.
- **GPU occlusion culling (GPU Resident Drawer)** URP'de var ve oyunda kurulan objelerle de çalışır. Ama:
  - projenin `CarParty/*` shader'larının hiçbiri DOTS instancing desteklemiyor (`Map Painted`, `Map Foliage`, `Race Rock` GPU instancing'i destekliyor, DOTS'u değil),
  - terrain ağaçlarını kapsamıyor.

  Önce shader'lara DOTS desteği eklemek gerekir. Büyük iş, kazancı belirsiz.
- **Sonuç:** Occlusion şu an öncelik değil. Mesafe ve LOD ile kaybolma (1–4. maddeler) çok daha ucuz ve kazancı ölçülü.

## 6. Port'ta bu oturumda yapılanlar (ölçülmüş)

| bakış (oyuncu yüksekliği) | çizim önce → sonra | gölge çizimi önce → sonra | üçgen önce → sonra |
|---|---|---|---|
| güneyden | 1.849 → **999** | 1.023 → 527 | 640K → 596K |
| batıdan | 2.206 → **1.226** | 1.099 → 629 | 706K → 647K |
| istif arasından | 1.382 → **769** | 1.725 → 718 | 470K → 477K |
| kuşbakışı | 2.398 → **1.385** | – | 773K → 687K |

- 494 konteyner, 40 m'lik hücrelerde 33 blok mesh oldu (`DriftTracks.Blocks`). Oyunda ~19 MB bellek tutar.
- Çok parçalı sade eşyalar tek parça oldu ve LOD aldı (`DriftTracks.OnePieces`): 16 beton bariyer, 12 koni, 4 tabela, 19 projektör.
  Toplam 292 parça, 51 eşya, aynı yapıdakiler tek mesh'i paylaşıyor. Bu adım şunlara dokunmaz:
  - collider, script, animasyon veya LOD taşıyan eşyalar,
  - bir script'in referans verdiği eşyalar,
  - üstünde script bulunan eşyalar (martı ve forkliftler hareket ediyor),
  - 20 m'den büyük yapılar (vinç ve gemiler kafes yapılı; uzak kopya onları bozuyordu).
- Önce/sonra kareleri aynı noktalardan karşılaştırıldı; konteyner, tabela, koni ve vinçler aynı görünüyor.

## 7. Bitkilerde yapılanlar (ölçülmüş)

| harita | görüşteki bitki/kaya | bitki çizimi | bitki üçgeni | bitki gölgesi |
|---|---|---|---|---|
| Savaş Jungle | 17.176 → **3.246** | 17.176 → 3.265 | 5.480K → **15K** | 724 → 275 |
| Savaş Military | 11.115 → **233** | 11.115 → 233 | 1.598K → **9K** | 444 → 27 |
| Drift Desert | 3.737 → **207** | 3.737 → 207 | 563K → **9K** | 436 → 19 |

(Her harita için en kötü bakış; mesh tarafı değişmedi.)

- **`ScatterLods` hatası düzeltildi.** Kaybolma eşiğini LOD bias'a böldüğü için tek seviyeli bitkiler hedefin 4 katı uzakta kayboluyordu
  (350 m denen çalı ~1.400 m'de). Etkilenenler yalnızca savaş yarışı temalarının 16 bitki prefab'ı; Drift Desert de aynı kiti kullanıyor.
- **Jungle ve Military bitkileri** üç seviyeli terrain ağacı oldu (`CombatGen/Editor/TreeLook.cs`, `Themes/<tema>/Trees`): yakında model,
  sonra iki çapraz kart üzerinde önceden çekilmiş görüntü (4 üçgen, 1 malzeme), sonra hiç. Mesafeler boya göre:
  ağaç 70 m / 900 m, saguaro 40 m / 250 m, ot ve çalı 15 m / 90–100 m, kaya 45 m / 180–210 m. 3 m altındaki bitkiler gölge düşürmüyor.
  Ortak modellere dokunulmadı (Spleef'in eğreltisi olduğu gibi).
- **Jungle eğreltisinin yoğunluğu yarıya indi** (0,7 → 0,35).
- Önce/sonra kareleri: Jungle'ın ağaç bandı aynı (ortalama renk farkı %3'ten az). Military ve Desert'te yalnızca 100 m ötesindeki
  birkaç piksellik çalılar gitti.

## 8. Çam ve kaya setinde yapılanlar (ölçülmüş)

Ortak çam, ladin, Rize ağaçları ve kaya prefab'larının iki seviyesi vardı ama mesafeleri hiç ayarlanmamıştı. 12 m'lik çam ~260 m'ye kadar tam
model ve gölgeliydi, hiç kaybolmuyordu. Aynı kaya prefab'ı çakıl olarak da kullanıldığı için 1–2 m'lik kayalar ~600 m'ye kadar çiziliyordu.
`ScatterLods` artık iki seviyeli scatter prefab'larına da mesafe veriyor; her prefab, biome'ların ona verdiği en büyük boya göre ayarlanıyor:

- ağaç: tam model ve gölge 110 m'ye kadar, hafif kopya (gölgesiz) 750 m'ye kadar, sonra hiç,
- kaya: tam model 10–50 m, hafif kopya 40–200 m (boya göre), 1 m'den küçük taşlarda gölge yok,
- savaş yarışının resimli bitkilerine (`Trees` klasörleri) dokunulmaz.

| harita | görüşteki çam/kaya | ağaç çizimi | ağaç üçgeni | ağaç gölgesi | toplam çizim |
|---|---|---|---|---|---|
| Lobi | 999 → 714 | 1.836 → 1.424 | 33K → 17K | 204 → 60 | 2.264 → 1.852 |
| Yarış Meadow | 1.599 → 838 | 2.721 → 1.670 | 45K → 21K | 301 → 84 | 3.128 → 2.020 |
| Yarış Valley | 4.729 → 1.717 | 7.604 → 3.419 | 117K → 45K | 755 → 241 | 8.073 → 3.888 |
| Yarış Summit | 8.956 → 1.559 | 12.333 → 2.943 | 172K → 35K | 1.092 → 50 | **12.566 → 3.176** |
| Savaş Meadow | 4.561 → 1.087 | 8.814 → 2.160 | 123K → 27K | 716 → 258 | 8.903 → 2.230 |
| Savaş Summit | 7.444 → 1.941 | 14.242 → 3.873 | 202K → 49K | 840 → 286 | **14.291 → 3.915** |
| Drift Airport | 1.238 → 850 | 2.476 → 1.700 | 32K → 20K | 20 → 28 | 2.921 → 2.016 |
| Drift Rize | 2.180 → 2.021 | 2.180 → 2.021 | 284K → 247K | 561 → 420 | 3.069 → 2.910 |

Önce/sonra kareleri (Summit, Valley, lobi) aynı görünüyor; uzaktaki çamlar hafif kopyada biraz daha düz.

**Sıradaki küçük kazanç:** çamın hafif kopyası hâlâ iki malzemeli (gövde + yaprak), yani ağaç başına iki çizim. Tek palet malzemesine
inerse uzak ağaç çizimleri yarıya iner.

## 9. Lastikler ve tribünler (ölçülmüş)

| harita | ortalama üçgen (6 bakış, mesh) | en kötü bakış | gölge çizimi | çizim |
|---|---|---|---|---|
| Lobi | 161K → **94K** | 284K → 176K | 243 → 207 | 277 → 277 |
| Yarış Marina | 205K → **109K** | 316K → 176K | 224 → 182 | 567 → 534 |
| Yarış Meadow | 65K → **42K** | 108K → 92K | 102 → 84 | 185 → 180 |
| Drift Airport | 188K → **128K** | 258K → 176K | 231 → 204 | 408 → 406 |
| Drift Port | 475K → **408K** | 775K → 689K | 648 → 609 | 860 → 862 |

- **Lastik** (`CarParty/Race Tyre`, `TyreStacks`): diş, boğum, yanak, delik, toz ve aşınan boya shader'dan; mesh yalnızca dış hattı verir.
  Pist duvarı ~35 m'lik dilimlerde LOD alır (yakın ucu 40 m'ye gelene kadar şekilli, sonra tek şerit; istifler aynı yerde çizilir). Çarpışma
  şeridi değişmedi. Hazır `TireBarrier`: 12.936 → 876 üçgen, 4 → 3 malzeme. Elle yerleştirilen haritalar (Bomb Fişekhane) eski modelde.
- **Tribün** (`CarParty/Race Crowd`): şekilli seyirci yakın ucu ~55 m'ye gelene kadar (önce ~560-610 m), sonra seyirci başına bir kart, aynı
  koltukta, aynı renkte; kart kameraya döner, çünkü viraja yaklaşırken tribün yandan görülür. Koltuklar da aynı çizimde, hiç kaybolmaz. Seyirci gölge düşürmez (çatı zaten gölgeliyor).
- **Bellek:** duvarın yakın mesh'i büyüdü (Airport'ta köşe verisi 12 MB). Karşılığında oyunda static batching'den sonra tribün ve duvarın asıl
  mesh'leri bırakılıyor. Net etki ölçülmedi; PerfLog'un mesh satırı gösterecek.
- **Uzak binalar impostor yapılmadı:** gökdelen 372-544 üçgen, pencere ışığı shader'da güneşe göre yanıyor. Kazanç çizimde: yakın duran binalar
  konteyner gibi blok blok birleştirilebilir (Marina'da şehrin uzak hâli ~800 çizim).

## 10. Marina palmiyeleri ve uzak şehir (ölçülmüş)

| Yarış Marina, ortalama bakış | önce | sonra |
|---|---|---|
| mesh çizimi | 534 | **370** (en kötü bakış 933 → 658) |
| görüşteki palmiye/çalı | 1.183 | 669 |
| palmiye/çalı çizimi | 2.541 | **~680** |
| palmiye/çalı üçgeni | 459K | **~5K** |
| palmiye/çalı gölgesi | 466 | 176 |

- 1c'deki palmiye sayıları eksikti: araç LOD'suz ağacı 200 üçgen, tek çizim sayıyordu (gerçeği 588 üçgen, 3 malzeme). Araç düzeltildi.
- **Palmiye** (`TreeLook`, `CarParty/Map Tree Card`): 70 m'ye kadar model, sonra gövdenin dibinden kameraya dönen tek kart, 900 m'de yok. Çapraz kart
  eğik gövdeyi ikiye katlıyordu. Çalı çapraz kart, 90 m'de yok. `TreeLook` artık `TrackGen/Editor`'da; `GulfNightKit` kurarken kendisi uygular.
- **Şehir** (`TownBlocks`): binalar pistin merkezinden dilimlere ayrılıp blok başına tek mesh; görünüm ve pencere ışıkları aynı. Marina'da 170 bina ve
  ufuk kuleleri 15 blok (186 çizim), lobi, Airport ve Port'ta 5'er blok. Port 862 → 805, Airport 406 → 378, lobi 277 → 247 çizim.
  Bedeli: bloklar bina mesh'ini paylaşmaz (köşe verisi Marina'da 12 MB, diğerlerinde ~4 MB).

## 11. Projektörler, pit garajı, ağır eşyalar (ölçülmüş)

| harita | yakın seviye çizim | en kötü bakış çizim | gölge çizimi (aynı bakış) | malzeme |
|---|---|---|---|---|
| Yarış Marina | 1230 → **1072** | 595 → **437** | 55 → 55 | 63 → 59 |
| Lobi | 825 → **556** | 371 → **285** | 168 → 125 | 127 → 63 |
| Drift Airport | 1872 → **1262** | 499 → **404** | 165 → 99 | 125 → 71 |
| Drift Port | 2563 → **1669** | 1435 → **1140** | 400 → 329 | 171 → 113 |
| Drift Rize | 1668 → **946** | 916 → **636** | 169 → 91 | 81 → 35 |
| Drift Desert | 1191 → **589** | 443 → **284** | 114 → 62 | 98 → 53 |

- **Tek boya** (`CarParty/Map Coat`, `CoatBaker`): düz renkli malzemeler köşe rengine yazılıp tek çizim olur. Cam, ekran, tabela, takım rengi ayrı
  kalır. Pit garajı 23 → 10 malzeme (`GulfNight/Coated`), çadır 11 → 1.
- **Üçgen:** stepne 7.372 → 3.840, varil 4.904 → 2.496, küçük projektör 2.136 → 576. Lastik rafı ve çadır sadeleşince bozulduğu için
  özgün ayrıntısında kaldı. Yol bakışındaki üçgen az değişti (uzak kopyalar zaten hafifti); asıl kazanç çizimde.
- **Projektör prefab'ları** (`TrackGen/Prefabs/Floodlights`): `FloodlightMast` 27 m, `FloodlightStand` 7 m. `TrackFloodlight` lambayı haritanın güneşi
  zayıflayınca yakar, kameradan uzaklaşınca (340 m / 170 m) söndürür; lamba yüzü shader'da aynı ölçüyle parlar.
- **Marina:** 62 direkten 18'inin ışığı vardı ve şiddeti 60'tı, yola ulaşmıyordu. Şimdi 31 ışık, 1500. Bir bakışta 13-20'si açık; bunun GPU bedeli
  editörde ölçülmedi.
- Işıksız küçük projektörler Airport, Port, Rize, Desert, lobi ve Bomb Fişekhane'de prefab'a geçti. Rize, Desert ve lobi gündüz olduğundan sönük durur.

## 12. Gece ışığı ve projektör gölgesi

- Marina ve Drift Port gecesi: ay 0,58 → 0,32, ortam ışığı yarıya yakın, projektörler 1500 → 2800 / 3600, gece parlaması 0,4 → 0,8. Airport akşamı: 900 → 1500.
- Projektör gölgesi en yakın 1 / 2 / 4 lambadan (gölge ayarı orta / yüksek / ultra; düşük ve kapalıda yok). Üç gölgeli denemede ek gölge çizimi üst
  sınırı bakış başına Port 185-270, Marina 106-290, Airport 45-131'di (LOD ve çizim birleştirme sayılmadan); yüksek ayar ikiye indirildi. GPU süresi ölçülmedi.

## 13. Araba ışıkları

Önceden farı açık her arabanın iki farı da gölge düşürüyordu (8 araba: 16 gölge haritası). Gerçek ışıkları artık `CarLightBudget` paylaştırır; önce
takip edilen araba, sonra kameranın gördüğü en yakınlar:

| ayar | düşük | orta | yüksek | ultra |
|---|---|---|---|---|
| Detay: yolu aydınlatan araba | 2 | 3 | 5 | 8 |
| Gölge: farı gölge düşüren araba | 0 | 1 | 2 | 3 |

- Yolu aydınlatan her arabanın çalışan farı kadar ışığı olur (sıra değişince iki far bire inmez); takip edilen arabanın yeri farı kapalıyken de ayrılıdır. Gölgeyi onun iki farı, ötekilerin yalnızca sol farı düşürür. Gece avının fenerinde ötekiler tek ışıktır. Bütçe dışındaki arabanın camı, parlaması ve huzmesi yine görünür.
- Gündüz far gölgesi çizilmez. Işığın biçimi `HeadlightCookie`'den (kısa far maskesi). 55 shader'a `_LIGHT_COOKIES` eklendi: varyant sayısı arttığı için
  ilk build uzar. Oyunda süre ölçülmedi.

## 14. Projektör ışığı sınırı

Yeri aydınlatan projektör sayısı Detay ayarına bağlandı (4 / 7 / 10 / 16, `FloodlightBudget`); görünen yeri en çok aydınlatanlar seçilir, geçişler 0,7 sn'de
yumuşar. Yüksek ayarda, pist boyunca 16 noktada yanan gerçek ışık (ortalama / en çok):

| harita | önce | sonra |
|---|---|---|
| Drift Port | 34 / 45 | 10 / 10 |
| Yarış Marina | 14 / 20 | 10 / 10 |
| Drift Airport | 17 / 23 | 10 / 10 |

Karşılaştırılan karelerde belirgin fark yok. GPU süresi ölçülmedi.

## Önerilen sıra

1. ~~Savaş Jungle ve Military bitkileri (1a)~~: yapıldı (7. bölüm).
2. ~~Kaya ve çam seti (1b)~~: yapıldı (8. bölüm).
3. ~~Marina palmiyeleri (1c)~~ ve şehir: yapıldı (10. bölüm). Projektör ve pit garajı da yapıldı (11. bölüm).
4. ~~Lastik yığını~~ (9. bölüm), ~~stepne ve kriko~~ (11. bölüm): yapıldı.
5. ~~Yakın seviyede malzeme birleştirme~~: pit garajı ve eşyalar yapıldı (11. bölüm); binalar (2) kaldı.
6. Gölge ayarı (4).
7. Occlusion: yalnızca yukarıdakilerden sonra hâlâ gerekirse (5).

Her adım `MapPerfAudit` ile önce/sonra ölçülmeli ve oyunda PerfLog ile doğrulanmalı.

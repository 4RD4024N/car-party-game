# Harita yapma ve yenileme yolu

Bir haritayı baştan kuran ya da elden geçiren herkes (insan ya da ajan) bu sırayı izler. Çöl, Rize, Liman ve Havalimanı drift
haritaları, bina pencereleri ve lobi bu yolla yapıldı; buradaki sayılar o işlerin ölçümüdür.

| Soru | Dosya |
|---|---|
| Nasıl görünecek? | [ART_DIRECTION.md](ART_DIRECTION.md) |
| Zemin nasıl sürülecek? | [SURFACES.md](SURFACES.md) |
| Üretici nasıl çalışır? | [RaceTrackGenerator.md](RaceTrackGenerator.md), [CombatTrackGenerator.md](CombatTrackGenerator.md), [CityGenerator.md](CityGenerator.md) |
| **İş hangi sırayla, neye dikkat ederek yapılır?** | **bu dosya** |

**Kapsam:** yalnızca istenen harita. Yol üstünde başka haritada bir sorun görülürse söylenir, topluca düzeltmeye girişilmez.
Kullanıcının isteği bu kurallardan önce gelir; çelişki varsa bir cümleyle söylenir ve istek yapılır.

**Tek cümle:** önce ölç ve bak, ortak parçadan kur, oyuncunun gözünden kontrol et, yükünü ölç, sonra bitti de.

## 1. Önce anla

1. Haritayı kuran kodu, ayar dosyasını ve sahneyi oku. Elle mi yapılmış, üreticiyle mi?
2. Hiçbir şeye dokunmadan **önce** kareleri al: kuşbakışı ve oyuncu kamerası. Sonra aynı açılardan karşılaştırılacak.
3. Yükü ölç: üçgen, çizim çağrısı, kurulum süresi. Sorunun nerede olduğunu tahmin etme. (Binalar ağır sanılıyordu; asıl yük 12.900
   üçgenlik lastik yığınlarıydı.)
4. Oynanışın haritadan ne beklediğini bul: puan çizgisi, doğma yerleri, tetikler. Bunlar kaymamalı.

## 2. Kurma ilkeleri

**Ortak yerden al.** Yol, bariyer, kerb, arazi, tribün ve ağaç TrackGen'den gelir. Binalar tek settendir (`GulfNightKit`, `GV_*`):
pencere tek shader'dan çizilir, orada yapılan düzeltme bütün haritalara yansır. Önce var olan prefab'a bakılır; yeni model yalnızca
ihtiyaç duyulan şey projede hiç yoksa yapılır (uçak, terminal gibi) ve haritaya değil ortak sete eklenir.

**Harita bir tariftir.** Sahneye elle dizmek yerine kodda kurulur (`DriftTracks.<Harita>.cs`, `LobbyTrackBuilder`), böylece yeniden
kurulabilir. Pistin ve arazinin mesh'leri sahneye yazılmaz, yüklenirken kurulur; dekorun mesh'leri kendi asset'inde durur. Yeniden kurmadan önce sahnede elle yapılmış değişiklik var mı bakılır.

**Aynı veri, tek kaynak.** Görünen ile sayılan aynı veriden gelir. Drift'te yol, puan bölgesi, yer boyası ve botlar aynı `DriftCourse`'u
okur; boyanan yer ile puan veren yer ayrı hesaplanmaz.

**Eğri olan eğri kalır.** Yol boyası, bordür ve şerit yolun eğrisinden üretilir. Düz kutuları yan yana dizip viraj yapılmaz.

**Her haritanın bir fikri olur.** Tema bir cümleyle söylenebilmeli ve sürerken hissedilmeli: havalimanında hangarın içinden geçiş, limanda
yarımada. Dekor yalnızca kenara serpilmez, yolun bakış yönüne yerleştirilir.

**Atmosfer bütün olarak kurulur:** güneş açısı, ortam ışığı, sis ve gökyüzü (`DriftAtmosphere` + `SkyStyle`) birlikte ayarlanır. Gecede pencere
ve lambalar düzensiz yanar, bant gibi sıralı değil.

**Hareket eden bir şeyler olur:** inen uçak, dönen radar, dolaşan araç. Hareket `PortClock` saatinden hesaplanır; böylece bütün oyuncular aynı
anı görür ve ağdan veri gitmez.

**Uzak, uzakta kalır.** Ufuktaki şehir gevşek kümeler halindedir, aralarında gökyüzü görünür. Haritayı çepeçevre saran kule duvarı mekân hissini boğar.

## 3. Sürülen yer

Oyuncu en çok yere bakar; en çok emek oraya gider.

- Yüzey okunur ve sakin: geniş ton geçişi, net derz, malzemeye ait ve yerinde duran detay (`ART_DIRECTION.md`, "Yüzey detayı"). Parlaklık ölçülü.
- Zeminler arasındaki sınır kerb, bordür ya da çizgiyle kapanır; beton çimene bıçak gibi kesilmez.
- Boya bir şey anlatır: ok gidiş yönünü, numara yeri, damalı girişi gösterir. Lastik izi gerçekten kayılan yerdedir.
- Lobi ve meydan gibi döşeli alanlar `CarParty/Lobby Ground`, bunların boyası `FloorPaint` ile yapılır. Yeni harita için yeni zemin
  shader'ı yazılmaz, bunlara özellik eklenir.
- Üst üste gelen düz yüzeyler aynı yükseklikte durmaz (titreşir): zemin, alan boyası, çizgi ve yazı ayrı katmanlardadır.
- Sürülen her zemin türünü söyler (`SURFACES.md`).

## 4. Performans

Güzelleştirme yükü artırmamalı. Önce ve sonra aynı noktalardan ölçülür.

| Ölçü | Elde edilen |
|---|---|
| En ağır bakışta üçgen | 0,6 milyon (Havalimanı) ile 1,6 milyon (Liman) arası |
| Harita kurulumu (editörde) | Lobi 0,8 sn, Havalimanı 2,4 sn |
| Lobi iç alanı, çizim | 2.115 → 600 |

- **Çok parçalı eşya tek mesh'e toplanır** (`DriftTracks.OnePiece`, haritada `Bake`). Çarpışma kutuları olduğu gibi kalır. Yüzlerce küp yerine tek boya mesh'i.
- **Yüzlerce aynı kutu blok blok tek mesh olur** (`DriftTracks.Blocks`, `BlockGroups`): limanın 494 konteyneri 40 m'lik hücrelerde 33 blok;
  oyuncu bakışında konteyner çizimi 1.104 → 376, gölge çizimi 595 → 214. Bloğun uzak kopyası yoktur (boyaları ayrı kaldığı için
  çizim düşürmüyordu). Mesh'i yalnızca şekil, normal ve yarım UV taşır; CPU kopyası tutulmaz (oyunda ~19 MB).
- **Sahnede kalmış çok parçalı sade eşya da tek parça olur** (`DriftTracks.OnePieces`, LOD adımından önce): aynı yapıdakiler tek mesh paylaşır.
  Collider, script, animasyon, LOD taşıyan, bir script'in tuttuğu ya da üstünde script olan (martı, forklift) ve 20 m'den büyük (vinç, gemi:
  kafes yapı uzak kopyada bozulur) eşyaya dokunulmaz. Liman: 292 parça → 51 eşya. Harita yükü `Car Party/Perf/Audit Open Map Scene` ile ölçülür.
- **Terrain'e serpilen bitki de üç kademelidir** (`TrackGen/Editor/TreeLook.cs`, tema kurulurken kendiliğinden): yakında model, sonra iki çapraz
  kartta çekilmiş görüntüsü, sonra hiç; mesafe boya göre. Terrain'in billboard ayarı yalnızca SpeedTree ağacında işler, bizimkilerde değil.
  Jungle'da bakış başına bitki üçgeni 5,5 milyon → 15 bin.
  Kendi iki seviyesi olan ortak çam ve kayalara mesafeyi `ScatterLods` verir (ağaç 55 m / 750 m, kaya boyuna göre 10–50 m / 40–200 m);
  eşik prefab'a elle yazılmaz, editör açılınca biome'lardaki en büyük boya göre yeniden hesaplanır.
- **Lastik `CarParty/Race Tyre` ile çizilir** (`TyreStacks`): ayrıntı shader'da, mesh'te yalnızca dış hat. Lastik yığını yeniden modellenmez;
  boya mesh'in UV1'indedir. Uzun parçanın LOD'u ortasına göre ölçülür: duvar ve tribün `NearWithin` ile yakın ucuna göre ayarlanır.
- **Terrain ağacı `Fx.LodFade`'in dışındadır**: yumuşak geçiş prefab'ın LODGroup'unda açılır (`ScatterLods`, `TreeLook` yapar).
- **Uzak şehir blok blok tek mesh'tir** (`TownBlocks`): yalnızca bakılan, çarpışması ve script'i olmayan binalar. Binaya impostor yapılmaz; pencere
  ışığı shader'dadır. İnce ya da eğik gövdeli ağaç `TreeLook`'ta kameraya dönen karta (`turning`) alınır, çapraz kartta gövdesi ikiye katlanır.
- **Uzak çam ve ladin tek çizimdir** (`FarTrees`): gövde ile iğne aynı malzemededir. Ağaçlar yeniden üretilirse `Car Party/Maps/Far Trees In One Draw`.
- **Görünmeyen çizilmez** (`Fx.MapCulling`): binanın arkasında kalan, birkaç pikselden küçük kalan ve gölgesi görüşe düşmeyen şey kapanır. Kodla
  kurulan arenada kendiliğinden çalışır; kendi kendini kuran harita parçalarını `MapCulling.Add` / `Remove` ile bildirir. Yeni bina modeli eklenince
  `MapOccluderBaker` build'den önce kutusunu bulur. Denetimi: `MapLoadCount.Scenes -scenes <ad> -cullcheck 1` (açık ve kapalı kareyi piksel piksel karşılaştırır).
- **Zeminin gölgelendiricisi karenin en pahalı parçasıdır** (4K'da yarısı). Sonucu sıfır olacak hesap `[branch]` ile atlanır: boyada olmayan
  zemin, uzakta kaybolan ince detay, kar çizgisinin altı. Ölçümü: `MapGpuCost.Batch -scenes <ad> -label once -only 2`; her parçanın ms'si ile
  aynı yerden kareler `output/perf`'e yazılır, öncesi ve sonrası karşılaştırılır.
- **Yüklerken kurulan harita önceden hazırlanır** (`MapAhead`, `Resources/MapRecipes`): oradaki iş başka iş parçacığındadır, Unity nesnesine dokunmaz.
- Harita ya da araba verisi tutan `static` alan harita değişince bırakılır (`GameManager.ShowMapHere`), yoksa bellek her haritada büyür.
  Ölçümü: `MapLeftovers.Batch -maps <adlar>`.
- **Park etmiş ya da trafikteki araba `CarLodTable.Spawn` ile konur**, model prefab'ı doğrudan konmaz: yakında 5 mesh, uzakta 2 çizim.
- **LOD üç kademelidir:** yakında Unity Mesh LOD, uzakta 1-3 materyalli hafif kopya, çok uzakta küçük eşya hiç çizilmez. Binada `FarLook.Add`.
- **LOD, tanıtan şeyi yok etmez.** Viraj okunun turuncusu, bacanın kırmızısı, kulenin ışığı uzakta da kalır. Düz yüzlü basit model (konteyner) fazla
  sadeleştirilince eğrilir; onda yalnızca materyaller birleştirilir.
- Mesh LOD'lu nesne static batching'e girmez, kademelerini kaybeder.
- **Sahne haritalarında önce/sonra:** `SceneStills.Take(harita, klasör, etiket)` başlangıç yerlerine araba koyar, hep aynı beş noktadan kare alır ve yükü ölçer;
  oyunu başlatmaz.
- **Kare `Fx.MapStill` ile alınır** (`Set` + `Shoot`; `DriftTracks.Capture` ve `ArenaStills` bunu kullanır): oyunun ışığı, post'u ve pusuyla çizer. Düz
  editör kamerası oyunda görüneni göstermez.
- **Projektör elle kurulmaz:** `TrackGen/Prefabs/Floodlights` içindeki `FloodlightMast` (pist direği) ya da `FloodlightStand` (7 m) konur. Işığı kendinde;
  güneş zayıflayınca yanar, uzakta söner. Biome'da `floodlights.intensity` 26 m'den yola ulaşacak kadar olmalı (akşam 1500, koyu gecede 2800-3600).
  Aynı anda en çok 4 / 7 / 10 / 16 projektör yeri aydınlatır (Detay ayarı), bunların 0 / 1 / 2 / 4'ü gölge düşürür (Gölge ayarı); ötekilerin yalnızca
  lamba yüzü parlar (`FloodlightBudget`). Işığa elle gölge açılmaz.
- **Düz renkli çok malzemeli eşya** `CoatBaker` ile tek malzeme (`CarParty/Map Coat`) olur; drift ve lobi eşyası bunu kendisi alır
  (`DriftTracks.Props`). Üçgen azaltınca yakından bak: ince jant, raftaki lastik ve yazı bozulur.
- Pahalı shader yakında çalışır, uzakta ortalamasına iner. Cam pikselinde arkadaki duvarın ışığı hesaplanmaz.
- Bitki terrain üzerinden instancing ile çizilir. Gerçek ışık az ve gölgesizdir; lambaların çoğu yalnızca parlayan yüzeydir.
- **Harita kurulurken oyun donar, süresi ölçülür**: `Car Party/Perf/Measure Map Building` her haritanın adım adım süresini ve parmak izini
  (yükseklik, boya, bitki, mesh, çarpışma) `output/perf/` altına yazar; hızlandırma parmak izini değiştirmemeli. Bütün araziyi gezen döngü
  `Rows.Each` ile çekirdeklere bölünür (satır yalnızca kendi hücresine yazar, içinde Unity nesnesi olmaz), yeni adım `BuildClock.Step` ile
  adlandırılır: PerfLog donmanın hangi adımda olduğunu böyle gösterir.
- Süre ve sayı birkaç kez ölçülür: derlemeden hemen sonraki ilk ölçüm 3-4 kat yüksek çıkar. `UnityStats` yalnızca oyun görünümü yenilenince güncellenir.

## 5. Bitti demeden önce

**Gözle** (kareler editörde, oyun başlatılmadan):

- [ ] Kareyi gerçekten açıp baktın mı? Dosyanın saati yeni mi? Derleme sürerken alınan kare eski kodu gösterir.
- [ ] Oyuncu kamerasından (arabanın 8 m arkası, 3,4 m yukarısı) yol, hedef ve viraj okunuyor mu?
- [ ] Önceki kareyle yan yana: kaybolan, havada duran, yola taşan, üst üste binen bir şey var mı?
- [ ] Yakınlaştırıp uzaktaki nesnelere de baktın mı? LOD hataları orada görünür.
- [ ] Gündüz ve gece, varsa ikisi de.

**Ölçerek:**

- [ ] Yolun yüksekliği ile modun çizgisi aynı mı? (Çizgi aynı adımla örneklenmeli: `Line3(3f)`.)
- [ ] Yol boyunca iki yana ışın: bariyerde boşluk var mı? Doğma yerlerinde çakışma var mı?
- [ ] Sahnelerde eksik script, materyal ya da mesh var mı?
- [ ] Çarpması gereken eşyanın çarpışma kutusu var mı? (Lobinin konilerinde hiç yoktu, araba içlerinden geçiyordu.)
- [ ] EditMode testleri geçiyor mu? Yeni bir kural geldiyse (puan bölgesi, hareket döngüsü) testi de eklendi mi?
- [ ] Yük önceki ölçümden kötü değil mi?

**Oyun başlatılmaz, PlayMode testi çalıştırılmaz** (bilgisayarın belleği yetmiyor). Yalnızca sürerek anlaşılacaklar (his, FPS, titreşim, botlar)
kullanıcıya madde madde yazılır ve denenmediği açıkça söylenir.

## 6. Silme ve değiştirme

- Eski harita, yenisi kurulup doğrulandıktan ve kullanıcı istedikten sonra silinir.
- Yeni harita eskisinden parça alıyorsa önce o parçalar ayrı prefab'a çıkarılır (`TrackGen/Tracks/Parts`), yeni harita onlardan yeniden kurulup
  karşılaştırılır, sonra eski silinir.
- Silinecek dosyanın kullanılmadığı bağımlılık listesiyle **ve** koddaki adlarla kontrol edilir. Genel amaçlı prefab ve doku kütüphanesi "şu an
  kullanılmıyor" diye silinmez.
- Riskli toplu işlemden önce yedek alınır ve yedeğin birebir aynı olduğu doğrulanır.
- Ortak mesh dosyasını baştan yazan kurucu, ona bağlı sahneleri koparır. Var olan mesh yerinde güncellenir, kimliği korunur.

## 7. Commit

- Kullanıcı istemeden commit ve push yapılmaz. "Pushla" `main` demektir.
- Yalnızca bu işin dosyaları, adıyla eklenir. Unity'nin kendi yeniden kaydettiği sahne, materyal ve `.meta` dosyaları ile kullanıcının dosyaları dışarıda
  kalır. `Playground.unity` gibi karışık dosyaya yalnızca ilgili satırlar girer.
- Push'tan önce: `main` ilerlemiş mi, commit'teki bütün kimlikler (guid) commit'in içinde ya da `main`'de var mı, silinene bağlı kalan var mı? Yalnızca bu
  bilgisayarda üretilmiş bir kimliğe bağlanan materyal başkasında dokusuz kalır.

## 8. Kullanıcıya rapor

Önce sonuç, sonra ne değişti, sonra oyunda bakılacaklar. Önce/sonra karesi gönderilir. Denenmeyen şey denenmiş gibi yazılmaz; yolda bulunan hata ve verilen
karar (açılan viraj, değişen puan alanı) gizlenmez.

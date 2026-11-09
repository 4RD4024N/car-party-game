# Car Party — kalan modların eksik parçaları için Blender modelleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununda modeli hâlâ olmayan parçaları Blender'da yap ve FBX olarak dışa aktar. Bu
modların haritaları kodla kuruluyor; modeller düz renkli kutuların yerine geçecek. Oyunun geri kalanı (şehir, sumo
adaları, pistler, stadyum, lobi, silahlar ve diğer modlar) zaten modelli; onlara dokunma.

| Mod | Ne oluyor | Harita |
|---|---|---|
| **KIRMIZI IŞIK, YEŞİL IŞIK** | Yeşilde sürersin, kırmızıda durursun; kırmızıda kıpırdayan başa döner. Bitişte dev bir gözcü bebek arkasını dönüp sayıyor, kırmızıda arabalara bakıyor. | 42 m genişlikte, 430 m uzunlukta duvarlı asfalt şerit. Yol boyunca saman balyaları, bitişte bir ışık köprüsü ve üç lambalı trafik ışığı, bitişin ötesinde kaide üstünde dev bir bebek. |
| **BOYA SAVAŞI** | Arabalar geçtikleri zemini kendi rengine boyuyor; en çok alanı boyayan kazanır. | 96–144 m kare, açık gri zemin. Çevresinde alçak bir kenar duvarı, köşelerde dev boya kutuları var. |
| **DRİFT KRALI** | Virajlı bir pistte drift yaparak puan toplanıyor. | 304 × 236 m asfalt park. Çevresinde lastik duvar, pist kenarında dubalar, köşelerdeki drift bölgelerinde direkler var. |
| **TRON** | Arabalar arkalarında ışık duvarı bırakıyor; duvara çarpan elenir. | 180 m kare, karanlık neon arena. Kenarda parlayan ışık duvarı (oyun çiziyor) ve hemen dışında koyu bir sınır duvarı var. |
| **AKROBASİ YARIŞI** | Rampalardan atlanan, boşluklu bir yarış pisti. | Havada uçan bir pist. Atlama ve iniş noktalarında işaret direkleri, başlangıçta bir kapı, ara kontrol noktalarında direkler var. |
| **MAYIN TARLASI** | Gizli mayınlı bir şeritte bitişe ilk varan kazanır. | Kemerlerin iki ayağı ve şeridin iki ucundaki duvarlar (kemer kirişleri ve yan duvarlar zaten modelli). |

Yerdeki çizgileri, şeritleri, ızgarayı, boyayı, damalı çizgileri ve yazıları **oyun kodla çiziyor; bunları yapma.**
Trafik ışığının lambalarını, gözcü bebeğin parlayan gözlerini, Tron'un ışık duvarını ve drift bölgelerinin ışıklarını da
oyun kendisi çiziyor (renkleri değişiyor). Araba da yapma.

## Genel kurallar (hepsine)

- **Proje kökü:** `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- **Birim ve eksen:** Birim metre, Blender Z yukarı. Her parça **tek mesh nesnesi** olsun (gerekirse Join). Modifier'lar
  uygulanmış, ölçek ve rotasyon apply edilmiş olsun.
- **Ölçüler kesin olsun.** Oyun her modeli, sınır kutusunu (bounding box) aşağıdaki boyuta sığdırmak için eksen eksen
  geriyor; model listede yazan boyutta değilse bozulur.
  - Boyutlar `X genişlik × Y derinlik × Z yükseklik` (Blender) olarak verildi.
  - Unity'de Blender Y = Unity Z (ileri), Blender Z = Unity Y (yukarı).
- **Ön yüz Blender +Y'ye baksın** (önü olan parçalarda; aşağıda belirtildi). Tek istisna gözcü bebeğin kafası, onun yüzü
  **−Y**'ye bakıyor.
- **Gerilen parçalar:**
  - **"Boyuna gerilir"** diye işaretli parçalar oyunda farklı uzunluklara (Y ekseninde) gerilecek. O eksende tekrar eden
    detay koyma (direk, lastik sırası, panel derzi, şerit tekrarı yok). Detayı yükseklik ve kalınlık yönünde ver; uçlar düz
    kesik olsun.
- **Silindir parçalar** (saman balyası, boya kutusu, duba, direkler, bebeğin gövdesi): oyun bunları dik bir silindirin
  yerine koyuyor. Modeli **ekseni Blender Z'de, dik** yap. Saman balyasını oyun sonra yan yatırıyor.
- **Zemine oturma:** Her parçanın alt yüzü sınır kutusunun tabanı olsun, pivot sınır kutusunun merkezi. Normaller dışarı
  baksın, mesh kapalı olsun, çift yüz olmasın.
- **Stil:** Oyunun şehri ve arenalarıyla aynı keskin, köşeli, low-poly, düz renk dili kullan (flat shaded, gradient veya
  texture boyama yok). Canlı ama doygunluğu orta renkler kullan. Tron neon karanlık; diğerleri gündüz.
  - Parça başına 20–3000 üçgen; büyük zeminler 300 altı.
- **Renk/malzeme:** Tek malzeme ve tek doku kullan: şehir paleti `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si
  paletin tek bir renk hücresine otursun.
  - Mevcut yardımcıyı kullan: `ArtSource/Arenas/_build/arena_lib.py` (`cell_of('#RRGGBB')`, `get_material()`,
    `MeshBuilder.face/box/loft`, `finish()`).
  - **Paletin mevcut hücrelerini değiştirme**, yalnızca boş hücrelere ekle. Boş hücre yoksa en yakın mevcut hücreye otur
    ve raporla.
  - Kod ile kur, yeniden üretilebilir olsun. `ArtSource/Party/_build/build_remaining_modes.py` yaz, kaynak dosyayı
    `ArtSource/Party/RemainingModes.blend` olarak kaydet.
- **Dışa aktarım:** Her parça ayrı FBX olsun: `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx`. Dosya adı aşağıdaki anahtarla
  birebir aynı olmalı (büyük/küçük harf dahil).
  - Ayarlar `ArtSource/Arenas/_build/export_fbx.py` ile aynı: `axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', object_types={'MESH'},
    add_leaf_bones=False, bake_anim=False`.
- **Bitince:**
  - Her parçadan küçük bir önizleme render'ı al: `ArtSource/Renders/remaining_<Anahtar>.png`. Açık gri zemin, öğle güneşi
    gibi tek sert ışık kullan; önü olanları önden çek.
  - Boyutları raporla: `ArtSource/Party/_build/remaining_modes_report.json` (ölçülen bbox ile istenen, üçgen sayısı, UV
    hücrede mi, malzeme).

## 1) KIRMIZI IŞIK, YEŞİL IŞIK (anahtar öneki `RedLight`)

- **RedLightFloor** — `42 × 430 × 1.0`. Uzun asfalt şeridin zemini.
  - Üst yüz düz kalsın; yer yer çok sığ yama olabilir.
  - Çizgi ve şerit yapma (oyun çiziyor). Detayı az tut.
- **RedLightWall** — `1.2 × 10 (boyuna gerilir, oyunda 42 m ve 430 m) × 2.4`. Şeridin iki yanındaki ve iki ucundaki alçak
  duvar.
  - Pembe ve beyaz boyalı, yuvarlatılmış köşeli beton duvar olsun; oyun alanı havası versin.
  - Üstünde oyunun yeşil-kırmızı yanan ışık şeridi duruyor; o yüzden üst yüz düz ve boş kalsın.
- **RedLightHayBale** — `2.2 × 2.2 × 2.6`. Yuvarlak saman balyası.
  - Silindir, ekseni Z'de dik olsun (oyun yan yatırıyor). En az 14 kenar olsun.
  - Uç yüzlerde spiral sarım izi, gövdede iki ip bağı olsun. Saman sarısı ve koyu sarı kullan.
- **RedLightGantryPost** — `1.2 × 1.2 × 12`. Bitiş köprüsünün ayağı: çelik kafes ya da kutu profil, taban plakası, alt
  kısmında ikaz bandı.
- **RedLightGantry** — `1.2 × 10 (boyuna gerilir, oyunda 45 m) × 1.2`. İki ayağı birleştiren yatay kafes kiriş, koyu gri
  çelik. Uzunluk yönünde tekrar eden kafes çaprazı yapma; kirişi kutu profil ve boyuna ince bantlarla yap.
- **RedLightHousing** — `5 × 2 × 13`. Bitişin üstündeki dev trafik ışığının gövdesi, siyah ve koyu gri.
  - **Ön yüz (+Y)** üst üste **üç yuvarlak lamba yuvası** olsun. Merkezleri gövde merkezine göre Z'de **+4, 0 ve −4 m**,
    çapları 3.2 m.
  - Her yuvanın üstünde siperlik olsun.
  - Yuvaların içi koyu kalsın; oyun yanan lambaları ön yüzün 0.1 m önüne koyuyor.
- **RedLightStand** — `16 × 16 × 2`. Gözcü bebeğin durduğu yuvarlak köşeli kaide: iki kademeli, kenarında kırmızı-beyaz
  bant.
- **RedLightWatcherBody** — `7 × 7 × 16`. Dev gözcü bebeğin gövdesi (bacaklar, elbise, kollar ve yaka). Kafa yok; oyun
  kafayı ayrı koyup döndürüyor.
  - Silindire sığan, ekseni dik bir figür olsun. Kollar gövdeye yapışık, bbox içinde kalsın.
  - Turuncu, kolsuz, kloş bir elbise; altında sarı tişört ve beyaz çoraplı bacaklar olsun.
  - Üstte, kafanın oturacağı sarı yuvarlak bir yaka olsun; yakanın üst yüzü düz kalsın.
  - Bebeğin önü **+Y**.
- **RedLightWatcherHead** — `8 × 8 × 8`. Gözcü bebeğin kafası. Oyun bunu yeşilde arkaya, kırmızıda arabalara çeviriyor.
  - **Yüzü −Y'ye baksın.**
  - Ten rengi yuvarlak bir kafa olsun, üstünde siyah küt kesim saç ve kahkül; ensenin tarafı tamamen saç olsun.
  - **Göz yuvaları** yüzde, merkeze göre **X ±1.6 m, Z +0.3 m** noktalarında, yüzeyde hafif çukur ve koyu olsun. Oyun
    oraya kırmızı ve yeşil parlayan gözler koyuyor.
  - Küçük bir burun ve basit bir ağız olsun. Ürkütücü değil, oyuncak gibi tatlı ve tuhaf dursun.

## 2) BOYA SAVAŞI (anahtar öneki `Paint`)

- **PaintRim** — `1.2 × 10 (boyuna gerilir, oyunda 98–146 m) × 1.4`. Boya arenasını çevreleyen alçak kenar duvarı.
  - Beyaz, pahlı plastik bariyer olsun.
  - Üstte boydan boya tek bir renkli şerit (pembe ya da mor), yanlarda boya damlası izleri olsun. Damlalar yükseklik
    yönünde, düzensiz ve seyrek olsun.
- **PaintPot** — `4 × 4 × 4`. Arenanın köşesindeki dev boya kutusu.
  - Silindir, ekseni dik, en az 16 kenar olsun.
  - Gümüş teneke gövde ve beyaz bir etiket bandı olsun.
  - Ağzından dışarı taşan, kenardan aşağı akan **birkaç renkte** (kırmızı, mavi, sarı, yeşil) kalın boya damlaları olsun.
  - Üstte açık bir kapak kenarı ve tutma kolu olsun (bbox içinde).

## 3) DRİFT KRALI (anahtar öneki `Drift`)

- **DriftFloor** — `304 × 236 × 1.0`. Drift parkının koyu asfalt zemini.
  - Üst yüz düz kalsın; birkaç sığ yama ve lastik izi lekesi olabilir.
  - Pist çizgisi yapma (oyun çiziyor). Detayı az tut (300 üçgen altı).
- **DriftTyreWall** — `1.6 × 10 (boyuna gerilir, oyunda 236–307 m) × 1.4`. Parkı çevreleyen lastik duvar.
  - Üst üste bantlanmış lastik sırası görüntüsünü **yatay bantlarla** ver: koyu lastik ve aralarında beyaz-kırmızı bant
    şeritleri. Uzunluk yönünde tek tek lastik yapma.
- **DriftCone** — `0.5 × 0.5 × 0.8`. Trafik dubası: turuncu koni, iki beyaz reflektör bandı, kare siyah taban.
- **DriftZonePost** — `0.7 × 0.7 × 6`. Drift bölgesinin direği: koyu çelik direk, taban plakası, üstte halka.
  - Oyun direğin tepesine parlayan bir ışık koyuyor; tepe düz kalsın.

## 4) TRON (anahtar öneki `Tron`)

- **TronEdgeWall** — `1 × 10 (boyuna gerilir, oyunda 186 m) × 3`. Neon arenanın parlayan sınırının hemen dışındaki koyu
  duvar.
  - Siyah-lacivert, sci-fi bir panel duvar olsun.
  - Boydan boya iki ince camgöbeği ışık şeridi olsun (yatay, uzunluk boyunca tek parça). İnce bir üst başlık olsun.

## 5) AKROBASİ YARIŞI (anahtar öneki `Stunt`)

- **StuntTakeoffBeacon** — `0.55 × 0.55 × 4.4`. Rampanın kalkış ucunun iki yanındaki işaret direği: turuncu, üstte ok
  biçiminde bir uç, yükseklik boyunca siyah-turuncu bantlar.
- **StuntLandingBeacon** — `0.55 × 0.55 × 5.2`. İniş rampasının iki yanındaki işaret direği: yeşil, üstte bayrak ya da
  halka uç, beyaz bantlar.
- **StuntStartPost** — `0.7 × 0.7 × 6`. Başlangıç kapısının ayağı: camgöbeği ve beyaz, sporcu görünümlü direk, taban
  plakası.
- **StuntStartBanner** — `15.1 × 0.4 × 1.0`. Başlangıç kapısının üst pankartı: sarı ve camgöbeği. Ortada boş bir levha
  olsun (yazı yok). İki uzun yüzü de bitmiş olsun.
- **StuntCheckpointPost** — `0.45 × 0.45 × 4.8`. Ara kontrol noktasının direği: camgöbeği gövde, tepede sarı bir başlık
  (bbox içinde).

## 6) MAYIN TARLASI (anahtar öneki `Mine`)

- **MineArchPost** — `1.5 × 1.5 × 8`. Başlangıç ve bitiş kemerlerinin ayağı.
  - Kum torbalarıyla desteklenmiş beton kolon olsun: altta kum torbası yığını, üstte kemerin oturacağı düz bir başlık,
    ortada sarı-siyah ikaz bandı.
  - Haki, kum rengi ve beton grisi kullan (mevcut MineWall ve MineSign ile uyumlu).

Şeridin iki ucundaki duvarlar mevcut **MineWall** modelini kullanıyor; onun için yeni model gerekmiyor.

## Kontrol listesi (bitirmeden doğrula)

1. **22 FBX var**, hepsi `Assets/_Game/Art/Resources/Party/` içinde:
   - **RedLight (9):** RedLightFloor, RedLightWall, RedLightHayBale, RedLightGantryPost, RedLightGantry, RedLightHousing,
     RedLightStand, RedLightWatcherBody, RedLightWatcherHead
   - **Paint (2):** PaintRim, PaintPot
   - **Drift (4):** DriftFloor, DriftTyreWall, DriftCone, DriftZonePost
   - **Tron (1):** TronEdgeWall
   - **Stunt (5):** StuntTakeoffBeacon, StuntLandingBeacon, StuntStartPost, StuntStartBanner, StuntCheckpointPost
   - **Mine (1):** MineArchPost
2. Her birinin bbox'u istenen boyutun ±%1'i içinde. Pivot bbox merkezinde, alt yüz bbox tabanında.
3. Önü olanların önü +Y'de: trafik ışığı, bebeğin gövdesi, pankart. **Bebeğin kafasının yüzü −Y'de**, göz yuvaları
   X ±1.6, Z +0.3'te.
4. Silindir parçaların ekseni Z'de dik.
5. Tek malzeme (palet) kullanılmış, tüm UV'ler palet hücrelerinin içinde, paletin eski hücreleri değişmemiş. Collider,
   kamera, ışık ve armature yok.
6. `ArtSource/Party/RemainingModes.blend` ve `ArtSource/Party/_build/build_remaining_modes.py` kaydedildi; script baştan
   çalıştırınca aynı sonucu üretiyor.

## Unity tarafında (modeller gelince)

Bu parçaların kodu hazır; her biri kendi anahtarıyla modeli bekliyor. Proje açılınca otomatik bakım
(`PrototypeBuilder.Auto`) `Art/Resources/Party` içindeki yeni FBX'leri bulup takıyor (dosya adı = anahtar). Elle bir şey yapmaya
gerek yok.

Model gelmeyen parça, yerinde düz renkli kutu olarak kalıyor. Model gelen parçada oyunun düz kutularla yaptığı süsler
(boya kenarı şeritleri, kutu kapağı, bebeğin yakası ve saçı, kontrol direğinin başlığı) kendiliğinden çıkıyor.

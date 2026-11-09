# Car Party — dört yeni mod için Blender modelleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununun dört yeni modu için harita parçalarının hepsini Blender'da yap ve FBX olarak
dışa aktar. Her modun haritası kodla kuruluyor; bu modeller düz kutuların yerine geçecek.

| Mod | Ne oluyor | Harita |
|---|---|---|
| **PARK USTASI** | Yeşil yanan park yerine ilk ve en düzgün park eden puan alır. | 132 × 132 m kapalı açık otopark: sıra sıra park yerleri, beton kolonlar, park etmiş arabalar, köşelerde gişe |
| **DEMOLITION DERBY** | Herkes birbirine çarpar, canı biten patlar, son kalan kazanır. | 100 × 70 m oval toprak arena: beton bariyer ve lastik duvar, ortada lastik yığınları ve iki hurda, dışarıda tribün ve projektör kuleleri |
| **KRAL ARABASI** | İki takım (kırmızı, mavi); karşı takımın taçlı kral arabasına dokunan kazanır. | 120 × 170 m çimenli kale avlusu: iki uçta birer kale (duvar, kule, kapı, taht), ortada çit sıraları, alçak duvarlar, heykel |
| **MAYIN TARLASI** | 500 m'lik bir toprak şeritte gizli mayınlar; bitişe ilk varan kazanır. Geçilen kareler teker iziyle, patlayanlar kraterle belli olur. | 40 m genişlikte, 570 m uzunlukta duvarlı şerit: başlangıç ve bitiş kemerleri, uyarı tabelaları, dikenli tel |

Yerdeki çizgiler (park çizgileri, mayın tarlasının kare ızgarası, bitiş damalı çizgisi) **oyunda kodla çiziliyor;
bunları yapma.** Arabalar oyunun mevcut araba modelleri; **araba yapma.**

## Genel kurallar (hepsine)

- **Proje kökü:** `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- **Birim ve eksen:** Birim metre, Blender Z yukarı. Her parça **tek mesh nesnesi** olsun (gerekirse Join). Modifier'lar
  uygulanmış, ölçek ve rotasyon apply edilmiş olsun.
- **Ölçüler kesin olsun.** Oyun her modeli, sınır kutusunu (bounding box) aşağıdaki boyuta sığdırmak için eksen eksen
  geriyor; model listede yazan boyutta değilse bozulur.
  - Boyutlar `X genişlik × Y derinlik × Z yükseklik` (Blender) olarak verildi.
  - Unity'de Blender Y = Unity Z (ileri), Blender Z = Unity Y (yukarı).
- **Ön yüz Blender +Y'ye baksın** (önü olan parçalarda; aşağıda belirtildi). Oyun bu yüzü arenaya / oyunculara
  çeviriyor.
- **Gerilen parçalar:**
  - **"Boyuna gerilir"** diye işaretli parçalar oyunda farklı uzunluklara (Y ekseninde) gerilecek. O eksende tekrar eden
    detay koyma (mazgal, direk, korkuluk aralığı, tuğla sırası yok). Detayı yükseklik ve kalınlık yönünde ver; uçlar düz
    kesik olsun.
  - **"Z'de gerilir"** diye işaretlilerde aynısı yükseklik için geçerli.
- **Zemine oturma:** Her parçanın alt yüzü sınır kutusunun tabanı olsun, pivot sınır kutusunun merkezi. Normaller dışarı
  baksın, mesh kapalı olsun, çift yüz olmasın.
- **Stil:** Oyunun şehri ve arenalarıyla aynı keskin, köşeli, low-poly, düz renk dili kullan (flat shaded, gradient veya
  texture boyama yok). Gündüz modları; canlı ama doygunluğu orta renkler kullan.
  - Parça başına 20–3000 üçgen; büyük zeminler 300 altı.
- **Renk/malzeme:** Tek malzeme ve tek doku kullan: şehir paleti `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si
  paletin tek bir renk hücresine otursun.
  - Mevcut yardımcıyı kullan: `ArtSource/Arenas/_build/arena_lib.py` (`cell_of('#RRGGBB')`, `get_material()`,
    `MeshBuilder.face/box/loft`, `finish()`).
  - **Paletin mevcut hücrelerini değiştirme**, yalnızca boş hücrelere ekle.
  - Kod ile kur, yeniden üretilebilir olsun. `ArtSource/Party/_build/build_four_modes.py` yaz, kaynak dosyayı
    `ArtSource/Party/FourModes.blend` olarak kaydet.
- **Dışa aktarım:** Her parça ayrı FBX olsun: `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx`. Dosya adı aşağıdaki anahtarla
  birebir aynı olmalı (büyük/küçük harf dahil).
  - Ayarlar `ArtSource/Arenas/_build/export_fbx.py` ile aynı: `axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', object_types={'MESH'},
    add_leaf_bones=False, bake_anim=False`.
- **Bitince:**
  - Her parçadan küçük bir önizleme render'ı al: `ArtSource/Renders/modes_<Anahtar>.png`. Açık gri zemin, öğle güneşi
    gibi tek sert ışık kullan; önü olanları önden çek.
  - Boyutları raporla: `ArtSource/Party/_build/four_modes_report.json` (ölçülen bbox ile istenen, üçgen sayısı).

## 1) PARK USTASI (anahtar öneki `Park`)

- **ParkFloor** — `132 × 132 × 1.0`. Otoparkın zemini: açık gri asfalt/beton.
  - Üst yüz düz kalsın; yer yer çok sığ (0.02 m) yama ve yağ lekesi olabilir.
  - Çizgi çekme (oyun çiziyor). Detayı az tut.
- **ParkPillar** — `0.8 × 0.8 × 4.0`. Otoparkın beton kolonu. Köşeleri pahlı, altta sarı-siyah ikaz bandı, üstte kolon
  başlığı.
- **ParkBarrier** — `1.0 × 10 (boyuna gerilir, oyunda 130 m) × 1.2`. Otoparkı çevreleyen beton New Jersey bariyeri. Kesiti
  kademeli; üstte ince sarı reflektör bandı (uzunluk boyunca tek bant).
- **ParkBooth** — `3 × 3 × 3`. Otopark gişesi.
  - Ön yüzü (+Y) camlı, gişe penceresi ve küçük bir tezgah olsun; düz çatı, çatıda boş tabela bandı.
  - Yanında, bbox içinde kalan kalkık bir bariyer kolu olabilir.
- **ParkLamp** — `0.3 × 0.3 × 7.0`. İnce otopark aydınlatma direği. Tepesinde direkle aynı genişlikte, yassı bir LED başlık
  var (dışarı taşan kol yok, çünkü oyun bu kutuya sıkıştırıyor).
- **ParkWheelStop** — `1.8 × 0.25 × 0.15`. Park yerinin arkasındaki beton teker takozu: pahlı kenarlar, iki sarı şerit.
- **ParkTargetSign** — `1.6 × 1.6 × 2.4`. Yanan park yerinin üstünde süzülen işaret (oyun boyutuna dokunmuyor, olduğu gibi
  koyuyor).
  - Dört yüzünde de büyük kabartma bir "P" olan bir kutu ve altında aşağıyı gösteren kalın bir ok olsun.
  - Parlak yeşil (#3CFF6E civarı) ve beyaz kullan. Her yandan okunur olsun.

## 2) DEMOLITION DERBY (anahtar öneki `Derby`)

- **DerbyFloor** — `130 × 98 × 1.0`. Sıkışmış toprak arena zemini. Üst yüz düz; çok sığ teker izleri ve çukur lekeleri
  (0.03 m'yi geçmesin) olabilir.
- **DerbyBarrier** — `1.2 × 10 (boyuna gerilir, oyunda 5–8 m) × 2.2`. Arenanın duvarı: kalın beton blok.
  - Arena tarafında (+X) çarpılmaktan çentiklenmiş, boyası kalkmış olsun.
  - Kırmızı-beyaz boya bandı yükseklik yönünde.
- **DerbyTires** — `2.0 × 2.0 × 1.5`. Üst üste üç eski lastik: yuvarlak (en az 12 kenar), ortası boş görünen, hafif kaymış
  yığın. Oyun bunu hem duvar önündeki lastiklere hem ortadaki yığınlara geriyor, o yüzden basit tut.
- **DerbySmoke** — `2 × 2 × 5`. Hurdadan yükselen stilize duman sütunu: üst üste binmiş, yukarı doğru büyüyüp açılan köşeli
  gri puflar. Koyu griden açık griye renk kullan.
- **DerbyStand** — `28 × 10 × 8`. Tribün.
  - Arenaya bakan yüzü (+Y) basamaklı oturma sıraları olsun.
  - Arkası düz duvar ve destek kirişleri, üstte bir saçak olsun.
  - Seyirci yapma; sıralar renkli (kırmızı, sarı, mavi bloklar) olabilir.
- **DerbyLight** — `3 × 3 × 18`. Projektör kulesi: kafes direk, tepede 2 × 3'lük projektör paneli. Paneller +Y'ye baksın;
  lamba yüzleri açık sarı.
- **DerbyFlag** — `0.8 × 0.2 × 5.0`. İnce direk ve tepesinde dalgalı damalı (siyah-beyaz) yarış bayrağı.

## 3) KRAL ARABASI (anahtar öneki `King`)

- **KingFloor** — `124 × 174 × 1.0`. Kale avlusunun çimen zemini. Ortadan geçen geniş toprak bir yol ve iki kalenin önünde
  taş döşeme olsun (sığ, ayrı yüz).
- **KingWall** — `1.5 × 10 (boyuna gerilir, oyunda 13–173 m) × 6 (Z'de gerilir, oyunda 2.4–6 m)`. Taş kale duvarı.
  - Altta kalın taban, ortada yatay bantlar, üstte düz bir başlık taşı olsun.
  - Uzunluk yönünde mazgal dişleri ve tekrarlı taş sırası yapma (gerilince bozulur). Gri-bej taş kullan.
- **KingTower** — `6 × 6 × 12`. Kalenin köşe kulesi: kare ya da sekizgen gövde, tepede mazgallı taç (bu parça gerilmiyor,
  mazgal yapabilirsin), dar ok pencereleri.
- **KingGate** — `14 × 2 × 2`. Kale kapısının üstündeki kemer kirişi (kapının üstünde, 6–8 m yükseklikte duruyor; altından
  araba geçiyor).
  - Ortasında bir arma kalkanı olsun, alt kenarından yarıya kadar inmiş demir parmaklık dişleri sarksın (bbox içinde).
  - Önü +Y.
- **KingBannerRed** — `2 × 0.2 × 4`. Duvardan sarkan **kırmızı** sancak: üstte çubuk, alt ucu kırlangıç kuyruğu, ortada
  altın sarısı taç işareti (geometri). Önü +Y.
- **KingBannerBlue** — `2 × 0.2 × 4`. Aynısı **mavi**.
- **KingThrone** — `3 × 2 × 2.5`. Altın ve kırmızı kadife taht: yüksek arkalık, kol dayakları, iki basamaklı kaide. Önü +Y.
- **KingStatue** — `3 × 3 × 6`. Avlunun ortasındaki heykel: taş kaide üstünde taç takmış bir araba ya da tacını kaldıran bir
  kral figürü (köşeli, stilize).
- **KingPillar** — `1.4 × 1.4 × 4`. Taş sütun, tepesinde demir meşale çanağı ve köşeli turuncu alev.
- **KingHedge** — `1.5 × 10 (boyuna gerilir, oyunda 16–26 m) × 2`. Budanmış koyu yeşil çit: köşeli, üst yüzü hafif dalgalı.
  Uzunluk yönünde tekrar eden belirgin detay koyma.
- **KingCrown** — `1.2 × 1.2 × 0.8`. Kral arabasının üstünde dönen taç (oyun boyutuna dokunmuyor, olduğu gibi koyuyor).
  - Altın sarısı bant, 5 sivri uç, uçlarda ve bantta kırmızı ve mavi taşlar olsun.
  - Her yandan aynı görünsün.

## 4) MAYIN TARLASI (anahtar öneki `Mine`)

- **MineFloor** — `52 × 570 × 1.0`. Uzun, kuru, çatlak toprak şerit. Üst yüz düz kalsın (oyun üstüne ızgara çiziyor).
  Detayı az tut.
- **MineWall** — `1.2 × 10 (boyuna gerilir, oyunda 570 m) × 2.0`. Şeridin iki yanındaki kum torbası istinat duvarı: üst üste
  dizilmiş torba sıraları (yükseklik yönünde), haki ve kum rengi. Uzunluk yönünde torba aralığı yapma.
- **MineSign** — `1.4 × 0.2 × 3.0`. Tahta direğe çakılmış kırmızı üçgen ya da kare uyarı tabelası.
  - Üstünde kafatası ve çapraz kemik (kabartma geometri), yazı yok.
  - Ön yüz +Y (oyun tabelayı şeride çeviriyor).
- **MineWire** — `0.6 × 10 (boyuna gerilir, oyunda 20 m) × 1.5`. Yerde uzanan jiletli tel bobini (helezon). Gri metal
  olsun; direk yapma.
- **MineStartArch** — `45 × 1.5 × 1.5`. Başlangıç kemerinin üst kirişi.
  - Yeşil ve beyaz şeritli kalın bir pankart kirişi olsun; ortasında büyük, boş bir levha (yazı yok).
  - İki uzun yüzü de bitmiş olsun (arabalar −Y'den görüyor).
- **MineFinishArch** — `45 × 1.5 × 1.5`. Bitiş kemerinin üst kirişi: siyah-beyaz damalı kalın kiriş, iki ucunda küçük
  bayraklar. İki uzun yüzü de bitmiş olsun.
- **MineTracks** — `4.4 × 4.4 × 0.02`. Bir karenin üstünden geçen teker izleri.
  - Y boyunca uzanan, hafif kıvrılan iki koyu toprak şeridi ve aralarında ezilmiş toprak lekeleri.
  - Çok ince, düz bir yüzey; alt yüz gerekmez ama mesh kapalı olsun.
- **MineCrater** — `4 × 4 × 0.4`. Patlamış mayının bıraktığı krater.
  - Yanık siyah bir merkez çukur (düz yüz, zeminin altına inmesin) ve etrafında kabarmış toprak halkası olsun.
  - Dağınık birkaç taş ve kömürleşmiş parça olsun. Her yandan iyi görünsün.

## Kontrol listesi (bitirmeden doğrula)

1. **33 FBX var**, hepsi `Assets/_Game/Art/Resources/Party/` içinde:
   - **Park (7):** ParkFloor, ParkPillar, ParkBarrier, ParkBooth, ParkLamp, ParkWheelStop, ParkTargetSign
   - **Derby (7):** DerbyFloor, DerbyBarrier, DerbyTires, DerbySmoke, DerbyStand, DerbyLight, DerbyFlag
   - **King (11):** KingFloor, KingWall, KingTower, KingGate, KingBannerRed, KingBannerBlue, KingThrone, KingStatue,
     KingPillar, KingHedge, KingCrown
   - **Mine (8):** MineFloor, MineWall, MineSign, MineWire, MineStartArch, MineFinishArch, MineTracks, MineCrater
2. Her birinin bbox'u istenen boyutun ±%1'i içinde. Pivot bbox merkezinde, alt yüz bbox tabanında.
3. Önü olan parçaların (gişe, tribün, projektör, kapı kemeri, sancaklar, taht, uyarı tabelası) önü +Y'de.
4. Tek malzeme (palet) kullanılmış, tüm UV'ler palet hücrelerinin içinde, paletin eski hücreleri değişmemiş. Collider,
   kamera, ışık ve armature yok.
5. `ArtSource/Party/FourModes.blend` ve `ArtSource/Party/_build/build_four_modes.py` kaydedildi; script baştan
   çalıştırınca aynı sonucu üretiyor.

## Unity tarafında (modeller gelince)

Dört modun kodu ve yerleşimi hazır. Proje açılınca otomatik bakım (`PrototypeBuilder.Auto`) modları oyuna ekliyor ve
`Art/Resources/Party` içindeki yeni FBX'leri bulup takıyor (dosya adı = anahtar). Elle bir şey yapmaya gerek yok. Model gelmeyen
parça, yerinde düz renkli kutu olarak kalıyor.

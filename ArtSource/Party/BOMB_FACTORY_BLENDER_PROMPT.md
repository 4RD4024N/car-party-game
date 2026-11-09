# Car Party — Bomba Fabrikası ve arena tehlikeleri için Blender modelleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununun **BOMBA** modu için yeni haritanın (Bomba Fabrikası) parçalarını, bombacının
üstündeki bombayı ve arena tehlikelerinin modellerini Blender'da yap ve FBX olarak dışa aktar. Harita kodla kuruluyor;
bu modeller düz renkli kutuların yerine geçecek.

| Ne | Oyunda ne oluyor | Nerede |
|---|---|---|
| **BOMBA modu** | Bir arabada fünyesi yanan bomba var; başka arabaya çarparak geçiriliyor, süre bitince kimdeyse patlıyor. | **Bomba Fabrikası:** 140 × 140 m, duvarlı bir sanayi avlusu. Ortada rampalı yükseltilmiş bir meydan ve üstünde dev bir bomba heykeli var. Dört cadde var: kuzeyde yakıt tankeri ve variller, güneyde beton bariyer slalomu ve kule vinç, doğuda altından ve üstünden geçilen köprü, batıda iki atlama rampası. Köşelerde iki konteyner sahası, bir depo ve bir fabrika hangarı var. Dışta duvar boyunca bir şerit dolaşıyor. |
| **Vinç düşürmesi** (tehlike) | Vinç her 20–30 sn'de bir konteyneri yeni bir yere bırakıyor; konteyner orada engel olarak kalıyor. | Bomba Fabrikası |
| **Yuvarlanan kaya** (tehlike) | Sumo platformunun bir kenarından düşen kaya öbür kenara yuvarlanıyor, önündeki arabaları itiyor. | Sumo adaları |

Yerdeki çizgileri, şeritleri, ikaz bantlarını, uyarı halkalarını ve yazıları ("BOMBA", "DEPO", "FABRİKA", "YANICI")
**oyun kodla çiziyor; bunları yapma.** Fünyeyi ve kıvılcımı da oyun kendisi çiziyor (fünye kısalıyor). Araba da yapma;
oyunun mevcut araba modelleri kullanılıyor.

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
    detay koyma (direk, oluk, korkuluk aralığı, panel sırası yok). Detayı yükseklik ve kalınlık yönünde ver; uçlar düz
    kesik olsun. Gerilme oranı çok küçükse (aşağıda yazıyor) tekrar eden detay serbest.
- **Kendi boyunda konan parçalar:** **BombTanker** ve **BombCrane** gerilmiyor; oyun onları olduğu boyutta koyuyor.
  Ölçülere ve pivota özellikle uy.
- **Zemine oturma:** Her parçanın alt yüzü sınır kutusunun tabanı olsun, pivot sınır kutusunun merkezi. Normaller dışarı
  baksın, mesh kapalı olsun, çift yüz olmasın.
- **Stil:** Oyunun şehri ve arenalarıyla aynı keskin, köşeli, low-poly, düz renk dili kullan (flat shaded, gradient veya
  texture boyama yok).
  - Tema: gündüz, güneşli bir sanayi sahası. Beton grisi, paslı turuncu, çelik grisi, ikaz sarısı-siyahı ve canlı
    konteyner renkleri kullan. Doygunluk orta olsun, eğlenceli ve okunur.
  - Parça başına 20–3000 üçgen; büyük zeminler 300 altı; BombCarried 800 altı.
- **Renk/malzeme:** Tek malzeme ve tek doku kullan: şehir paleti `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si
  paletin tek bir renk hücresine otursun.
  - Mevcut yardımcıyı kullan: `ArtSource/Arenas/_build/arena_lib.py` (`cell_of('#RRGGBB')`, `get_material()`,
    `MeshBuilder.face/box/loft`, `finish()`).
  - **Paletin mevcut hücrelerini değiştirme**, yalnızca boş hücrelere ekle.
  - Kod ile kur, yeniden üretilebilir olsun. `ArtSource/Party/_build/build_bomb_factory.py` yaz, kaynak dosyayı
    `ArtSource/Party/BombFactory.blend` olarak kaydet.
- **Dışa aktarım:** Her parça ayrı FBX olsun: `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx`. Dosya adı aşağıdaki anahtarla
  birebir aynı olmalı (büyük/küçük harf dahil).
  - Ayarlar `ArtSource/Arenas/_build/export_fbx.py` ile aynı: `axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', object_types={'MESH'},
    add_leaf_bones=False, bake_anim=False`.
- **Bitince:**
  - Her parçadan küçük bir önizleme render'ı al: `ArtSource/Renders/bomb_<Anahtar>.png`. Açık gri zemin, öğle güneşi gibi
    tek sert ışık kullan; önü olanları önden çek.
  - Boyutları raporla: `ArtSource/Party/_build/bomb_factory_report.json` (ölçülen bbox ile istenen, üçgen sayısı).

## 1) Zemin, duvar, meydan (anahtar öneki `Bomb`)

- **BombFloor** — `144 × 144 × 1.0`. Avlunun koyu asfalt zemini (#2B2B30 civarı).
  - Üst yüz düz kalsın; yer yer çok sığ (0.02 m) yama, rögar kapağı ve yağ lekesi olabilir.
  - Çizgi çekme (oyun çiziyor). Detayı az tut.
- **BombWall** — `1.5 × 10 (boyuna gerilir, oyunda 143 m) × 3.2`. Avluyu çevreleyen prekast beton duvar, koyu beton grisi.
  - Arena tarafı +X; iki uzun yüz de bitmiş olsun.
  - Altta kalın bir taban, ortada yatay bir derz, üstte boydan boya tek parça sarı başlık bandı (0.2 m) olsun.
  - Uzunluk yönünde panel derzi veya direk yapma.
- **BombPlaza** — `24 × 24 × 1.2`. Ortadaki yükseltilmiş beton meydan.
  - Üst kenarları pahlı, üst yüzü düz olsun.
  - Dört yan yüzde sarı-siyah çapraz ikaz şeritleri olsun (parça gerilmiyor, şerit tekrarı serbest).
  - Üst yüzde sığ beton plaka derzleri olabilir.
- **BombRamp** — `8 × 10 (boyuna gerilir, oyunda 9.6–17.6 m) × 0.5`. Beton rampa plakası.
  - Meydanın dört yanında ve köprünün iki ucunda kullanılıyor; X'te de 8–9 m'ye geriliyor.
  - Uzunluk boyunca iki yanda sarı kenar bandı olsun; üst yüz düz kalsın.
  - Enine kaymaz oluk yapma (gerilince bozulur).
- **BombKicker** — `6 × 10 (oyunda ~10.2 m, gerilme çok az) × 0.5`. Batıdaki çelik atlama rampası.
  - Sarı ve siyah ok/chevron desenli çelik plaka olsun (gerilme çok az, desen tekrarı serbest).
  - Yanlarda kalın çelik kenar profili olsun.
- **BombPedestal** — `6 × 6 × 1.5`. Dev bombanın kaidesi: koyu beton blok.
  - Üst kenara yakın, bbox içinde sarı-siyah ikaz bandı olsun.
  - Dört yüzün ortasında boş birer levha olsun (yazıyı oyun koyuyor).
- **BombGiant** — `6 × 6 × 6`. Meydandaki dev bomba heykelinin gövdesi: çizgi film tarzı yuvarlak bomba.
  - Köşeli bir küre (en az 24 dilim) olsun, siyah ve antrasit.
  - Ekvatorunda perçinli çelik bir kuşak, bir yanında açık gri parlama lekesi olsun.
  - **Fünye ve tepe kapağı yapma**; oyun tepeye kapak, fünye ve yanan kıvılcım ekliyor. Tepe yüzü düzgün kalsın.

## 2) Konteyner sahaları ve hangarlar

- **BombContainerRed / BombContainerBlue / BombContainerGreen / BombContainerOrange / BombContainerGrey /
  BombContainerYellow** — her biri `2.45 × 12.2 × 2.6`. 40'lık bir nakliye konteyneri.
  - Altı dosyada **aynı mesh, yalnızca gövde rengi farklı** olsun: kırmızı #9E2E24, mavi #24579A, yeşil #337342, turuncu
    #D9731A, gri #80858C, sarı #BFB333.
  - Yan duvarlar dikey oluklu (sac) olsun (gerilmiyor, oluk tekrarı serbest), köşelerde dikmeler ve köşe bağlantıları
    olsun.
  - **+Y ucunda çift kapı** olsun: kilit çubukları, menteşeler. Öbür uç düz panel olsun.
  - Alt yüzü de bitmiş olsun (enine kirişler), çünkü bu konteyner vinçten düşüyor ve havada asılı görünüyor. Üst yüzde
    hafif oluk olsun.
- **BombPallet** — `2.2 × 2.2 × 1.2`. Ahşap palet ve üstünde gerdirme kayışla bağlanmış koli ve sandık yığını.
- **BombRack** — `1.6 × 12 × 3.5`. Depo raf sistemi.
  - Turuncu-kırmızı dikmeler, mavi kirişler ve 3 raf katı olsun; raflarda kartonlar ve kasalar olsun.
  - Oyunda katı bir blok gibi çarpılıyor, yoğun olabilir (gerilmiyor, dikme tekrarı serbest).
- **BombConveyor** — `1.8 × 8 (boyuna gerilir, oyunda 6–8 m) × 1.0`. Fabrika konveyörü.
  - Çelik şase, üstte koyu bant ve iki yanda korkuluk olsun.
  - Bacakları yalnızca uçlara koy; uzunluk yönünde makara sırası yapma.
- **BombBoiler** — `4 × 4 × 6`. Sanayi kazanı: paslı turuncu ve çelik silindir (en az 16 kenar).
  - Yatay kuşaklar, bir manometre ve vana, yanında dikey bir boru ve merdiven olsun (hepsi bbox içinde).
- **BombChimney** — `1 × 1 × 6`. Kazanın üstündeki çelik baca: kuşaklar, tepede halka, ağzı is karası.
- **BombShedRoof** — `27 × 25 × 0.4`. Hangarın düz, oluklu sac çatısı.
  - Hem alttan hem üstten görünüyor, iki yüz de bitmiş olsun.
  - Kenar profili ve birkaç saydam ışıklık paneli (açık mavi-gri) olsun.
- **BombShedPillar** — `0.8 × 0.8 × 7`. Hangarın çelik I-profil kolonu: taban plakası, alt 1 m'de sarı-siyah ikaz bandı.
- **BombShedWall** — `0.6 × 10 (boyuna gerilir, oyunda 8–9 m) × 7`. Hangarın oluklu sac dış duvarı, koyu beton grisi
  ve çelik.
  - Gerilme küçük (0.8–0.9 kat), dikey oluklar olabilir.
  - Altta 1 m beton etek, üstte kenar profili olsun. İki yüz de bitmiş olsun.

## 3) Caddeler

- **BombBarrelRed** ve **BombBarrelYellow** — her biri `1.1 × 1.1 × 1.6`. 200 litrelik çelik varil.
  - En az 16 kenar, iki gövde kaburgası ve kapakta tıpa olsun.
  - Kırmızı olanda beyaz bir eşkenar dörtgen ikaz levhası olsun (geometri, yazı yok); sarı olanda siyah ikaz bandı olsun.
- **BombTanker** — `14 × 3.1 × 4.4`. **Gerilmiyor, olduğu boyutta konuyor.** Yakıt tankeri (dorse ve önünde kısa çekici).
  - Uzun ekseni **Blender X** olsun (diğer parçalardan farklı).
  - Pivot bbox merkezinde olsun. Oyunda çarpılan şekiller şunlar; modeli bunlara göre yerleştir:
    - zemin yüksekliği 0.5–1.3 m arasında 14 × 2.6'lık bir şase;
    - X boyunca uzanan, 13 m boyunda, çapı 3 m, merkezi yerden 2.9 m yüksekte bir silindir tank.
  - Tank parlak gri-gümüş olsun. Boyunca kırmızı bir şerit, üstte yürüme yolu ve korkuluk, yanda merdiven, uçlarda
    ikaz levhaları olsun.
  - Tekerlekler şasenin altında, bbox içinde olsun.
  - **Tankın −Y yüzünde boş bir levha bırak**; oyun oraya "YANICI" yazıyor.
- **BombJersey** — `0.8 × 6 × 1.0`. Beton New Jersey bariyeri.
  - Kademeli profil olsun; boyunca tek bir kırmızı-beyaz reflektör bandı olsun.
  - Alt uçlarda forklift yuvaları olsun.
- **BombCrane** — `34 × 4 × 23.2`. **Gerilmiyor, olduğu boyutta konuyor.** Sarı kule vinç.
  - Pivot bbox merkezinde olsun. **Kule ekseni pivotun 8 m −X tarafında** olsun (bbox X: kuleden −9 m ile +25 m arası).
    Oyunda yalnızca şu iki şekil çarpılıyor; model bunlarla örtüşsün:
    - 4 × 4 × 1'lik beton taban;
    - kule ekseninde 1.8 × 1.8 × 22'lik bir kule.
  - Kafes kule: kesişen çaprazlar olsun (gerilmiyor, tekrar serbest).
  - Tepede, 22–23.2 m arasında kafes bir **bom (jib)** olsun: kuleden **+X yönünde 25 m** uzanıyor, **−X yönünde 9 m**
    karşı kola gidiyor.
  - Karşı kolun altında beton karşı ağırlık blokları, kule tepesinde camlı operatör kabini olsun.
  - Bomun üstünde, kuleden +20 m'de bir araba (trolley) olsun; oyun oradan aşağı halat ve asılı bir konteyner sarkıtıyor.
    Halat ve kanca yapma.
- **BombBridgeDeck** — `9 × 20 × 0.5`. Köprünün beton tablası.
  - Üst yüz düz olsun; yanlarda damlalık çizgisi olsun.
  - **İki kısa uç yüzünde (±Y) sarı-siyah çapraz ikaz şeritleri** olsun (alttan geçenler için yükseklik uyarısı).
- **BombBridgePillar** — `0.9 × 0.9 × 3.7`. Köprü ayağı: çelik kolon, taban ve başlık plakası.
- **BombBridgeRail** — `0.25 × 20 × 0.9`. Köprünün sarı çelik bariyeri: dikmeler ve iki yatay boru (gerilmiyor, dikme
  tekrarı serbest).
- **BombTyre** — `2.2 × 2.2 × 0.6`. Yere yatırılmış büyük kamyon lastiği: en az 16 kenar, radyal diş blokları, ortası koyu
  boş jant deliği. Oyun dördünü üst üste koyuyor.
- **BombLightMast** — `0.7 × 0.7 × 16`. Projektör direği: kafes direk, bir yüzünde tırmanma merdiveni, taban plakası.
- **BombLightHead** — `4 × 0.6 × 1.6`. Direğin tepesindeki projektör çerçevesi: 2 × 4 projektör paneli. Lamba yüzleri
  açık sarı (#FFF2BF civarı) ve **+Y'ye** baksın.

## 4) Bombacının bombası ve tehlikeler

- **BombCarried** — `1.1 × 1.1 × 1.1`. Bomba taşıyan arabanın üstünde dönen küçük bomba gövdesi: BombGiant'ın küçük ve sade
  hali.
  - Siyah köşeli küre, perçinli kuşak ve parlama lekesi olsun.
  - Her yandan aynı görünsün.
  - **Fünye ve kapak yapma** (oyun ekliyor). Oyun son saniyelerde bombayı kırmızıya boyuyor; bu yüzden açık renk yüz az
    olsun, gövde koyu kalsın.
- **HazardBoulder** — `3.4 × 3.4 × 3.4`. Sumo platformunda yuvarlanan kaya.
  - Kabaca küre biçiminde, köşeli, çatlaklı gri-kahve bir kaya olsun; birkaç yosun lekesi olsun.
  - Oyun onu döndürerek yuvarlıyor; her yönden ve dönerken iyi görünsün. 300–800 üçgen.

Vincin düşürdüğü ve havada asılı duran konteyner, **BombContainerRed** ve **BombContainerBlue** modellerini kullanıyor;
onlar için ayrı model gerekmiyor.

## Kontrol listesi (bitirmeden doğrula)

1. **34 FBX var**, hepsi `Assets/_Game/Art/Resources/Party/` içinde:
   - **Zemin ve meydan (7):** BombFloor, BombWall, BombPlaza, BombRamp, BombKicker, BombPedestal, BombGiant
   - **Konteyner (6):** BombContainerRed, BombContainerBlue, BombContainerGreen, BombContainerOrange, BombContainerGrey,
     BombContainerYellow
   - **Sahalar ve hangarlar (8):** BombPallet, BombRack, BombConveyor, BombBoiler, BombChimney, BombShedRoof,
     BombShedPillar, BombShedWall
   - **Caddeler (11):** BombBarrelRed, BombBarrelYellow, BombTanker, BombJersey, BombCrane, BombBridgeDeck,
     BombBridgePillar, BombBridgeRail, BombTyre, BombLightMast, BombLightHead
   - **Bomba ve tehlike (2):** BombCarried, HazardBoulder
2. Her birinin bbox'u istenen boyutun ±%1'i içinde. Pivot bbox merkezinde, alt yüz bbox tabanında.
   - BombCrane'in kule ekseni pivotun 8 m −X tarafında.
   - BombTanker'ın uzun ekseni X'te.
3. Önü olan parçaların (konteyner kapıları, projektör lambaları) önü +Y'de.
4. Tek malzeme (palet) kullanılmış, tüm UV'ler palet hücrelerinin içinde, paletin eski hücreleri değişmemiş. Collider,
   kamera, ışık ve armature yok.
5. `ArtSource/Party/BombFactory.blend` ve `ArtSource/Party/_build/build_bomb_factory.py` kaydedildi; script baştan
   çalıştırınca aynı sonucu üretiyor.

## Unity tarafında (modeller gelince)

Bomba Fabrikası'nın, bombanın ve tehlikelerin kodu ve yerleşimi hazır. Proje açılınca otomatik bakım
(`PrototypeBuilder.Auto`) `Art/Resources/Party` içindeki yeni FBX'leri bulup takıyor (dosya adı = anahtar). Elle bir şey yapmaya
gerek yok.

Model gelmeyen parça, yerinde düz renkli kutu olarak kalıyor. Model gelen parçada oyunun düz kutularla yaptığı süsler
(konteyner kaburgaları, duvar başlığı, bariyer şeridi vb.) kendiliğinden çıkıyor.

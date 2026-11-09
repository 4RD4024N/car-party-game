# Car Party — "TRAFİKTE SAKLAMBAÇ" modu için Blender modelleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununun yeni modu "TRAFİKTE SAKLAMBAÇ" için şehir parçalarının hepsini Blender'da yap
ve FBX olarak dışa aktar. Modun haritası bu parçalardan kuruluyor.

**Mod:** Arabalı bir saklambaç (prop hunt). Kaçan oyuncular büyük bir şehrin trafiğinde, bilgisayarın sürdüğü
onlarca arabanın arasında saklanıyor. Polis oyuncular, trafiği izleyip tuhaf süren arabayı bulmaya çalışıyor. Gündüz,
güneşli, canlı bir şehir.

**Harita** (yaklaşık 460 × 460 m, kenarı duvarla kapalı):

| Yer | İçinde |
|---|---|
| Sokaklar | 6 × 6 bloklu ızgara. Sokaklar dik açıyla kesişiyor, 13 m genişliğinde, her yöne tek şerit. Kenarda 3.5 m kaldırım var. |
| Blokların çoğu | Gökdelenler, ofisler, apartmanlar, dükkanlar |
| 6 blok | Açık otopark: alçak çit, park yerleri, park etmiş arabalar |
| 4 blok | Küçük park: çim, ağaçlar, çit, ortada havuz, banklar |
| 1 blok | Polis karakolu ve önünde avlu |
| Köşeler | Sokak lambaları ve trafik ışıkları |
| Şehrin kenarı | Duvar ve arkasında silüet binaları |

Yollar, şerit çizgileri, yaya geçitleri, kaldırımlar ve otopark çizgileri **oyunda kodla çiziliyor; bunları yapma.**
Arabalar da oyunun mevcut araba modelleri; **araba yapma.**

**Hava:** Canlı, temiz, renkli, hafif stilize bir şehir. Oyunun keskin low-poly dilinde, gerçekçi değil.

Oyun harita parçalarını düz kutuların yerine otomatik takıyor; çarpışma kutuları kodda kalıyor. Harita parçalarında
**sadece görsel mesh** yap (collider yok).

## Genel kurallar (hepsine)

- **Proje kökü:** `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- **Birim ve eksen:** Birim metre, Blender Z yukarı. Her parça **tek mesh nesnesi** olsun (gerekirse Join). Modifier'lar
  uygulanmış, ölçek ve rotasyon apply edilmiş olsun.
- **Ölçüler kesin olsun.** Oyun her modeli, sınır kutusunu (bounding box) aşağıdaki boyuta sığdırmak için eksen eksen
  geriyor; model listede yazan boyutta değilse bozulur.
  - Boyutlar `X genişlik × Y derinlik × Z yükseklik` (Blender) olarak verildi.
  - Unity'de Blender Y = Unity Z (ileri), Blender Z = Unity Y (yukarı).
- **Ön yüz Blender +Y'ye baksın.** Binaların cadde cephesi, karakolun girişi ve tabelanın yazılı yüzü +Y'de olsun. Oyun
  bu yüzü caddeye çeviriyor.
- **Gerilen parçalar:**
  - **"Boyuna gerilir"** diye işaretli parçalar oyunda farklı uzunluklara (Y ekseninde) gerilecek. O eksende tekrar eden
    detay koyma (pencere sırası, direk, parmaklık aralığı yok). Detayı yükseklik ve kalınlık yönünde ver; uçlar düz
    kesik olsun.
  - **"Z'de gerilir"** diye işaretlilerde aynısı yükseklik için geçerli.
  - Binalar gerilmiyor, birebir bu ölçülerde kullanılıyor. Pencere sıraları yapabilirsin.
- **Stil:** Oyunun şehri ve arenalarıyla aynı keskin, köşeli, low-poly, düz renk dili kullan (flat shaded, gradient veya
  texture boyama yok).
  - Cepheleri biçimle zenginleştir: girintili pencere bantları, balkonlar, saçaklar, çatı korkulukları, zemin katta
    vitrin ve tente, giriş saçağı (geometri olarak).
  - Renkler sıcak ve canlı ama doygunluğu orta: krem, kum beji, tuğla kırmızısı, açık gri, gök mavisi cam, adaçayı
    yeşili, terakota. Camlar koyu mavi-gri, çerçeveler açık.
  - Parça başına 50–3000 üçgen; küçük parçalar (bank, tabela) 500 altı.
- **Renk/malzeme:** Tek malzeme ve tek doku kullan: şehir paleti `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si
  paletin tek bir renk hücresine otursun.
  - Bunun için mevcut yardımcıyı kullan: `ArtSource/Arenas/_build/arena_lib.py`.
    - `cell_of('#RRGGBB')` hücre verir, yoksa paletin boş hücresine ekler.
    - `get_material()` palet malzemesini verir.
    - `MeshBuilder.face/box/loft` ve `finish()` paleti kaydeder.
  - Kod ile kur, yeniden üretilebilir olsun. `ArtSource/Party/_build/build_traffic.py` yaz, kaynak dosyayı
    `ArtSource/Party/Traffic.blend` olarak kaydet. Paleti değiştirirsen yedeğini `arena_lib` zaten alıyor.
- **Dışa aktarım:** Her parça ayrı FBX olsun: `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx`. Dosya adı aşağıdaki anahtarla
  birebir aynı olmalı (büyük/küçük harf dahil).
  - Ayarlar `ArtSource/Arenas/_build/export_fbx.py` ile aynı: `axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', object_types={'MESH'},
    add_leaf_bones=False, bake_anim=False`.
- **Pivot ve mesh:** Pivot sınır kutusunun merkezinde olsun (oyun zaten kutuya sığdırıyor). Normaller dışarı baksın,
  mesh kapalı olsun, çift yüz olmasın.
- **Zemine oturma:** Her parçanın alt yüzü sınır kutusunun tabanı olsun (yerin altına sarkan bir şey olmasın).
- **Bitince:**
  - Her parçadan küçük bir önizleme render'ı al: `ArtSource/Renders/traffic_<Anahtar>.png`. Açık gri zemin, öğle güneşi
    gibi tek bir sert ışık kullan.
  - Boyutları bir tabloda raporla (ölçülen bbox ile istenen).

## 1) Binalar (birebir ölçüde, gerilmiyor)

Oyun bir bloğu dört parsele bölüyor. Her parselde ya bir kule/ofis, ya da caddeye bakan yan yana iki dar bina oluyor.
Binalar yan yana ve arka arkaya geldiği için **yan ve arka cepheler de bitmiş görünsün** (sağır duvar olabilir ama düz
bir kutu olmasın: bantlar, birkaç pencere, yangın merdiveni gibi). Zemin katın ön cephesi caddeye bakıyor (+Y).

- **TrafficTowerA** — `22 × 22 × 42`. Yüksek, modern gökdelen.
  - Cam cephe bantları ve dikey nervürler var, üst kısımda bir iki kademe geri çekilme.
  - Tepede taç, anten ya da helikopter pisti.
  - Zemin katta camlı lobi ve saçak.
- **TrafficTowerB** — `22 × 22 × 30`. Orta yükseklikte iş kulesi. Taş ya da beton çerçeveli pencere ızgarası var, köşeleri
  pahlı, çatıda korkuluk.
- **TrafficOffice** — `22 × 22 × 20`. Alçak ofis binası. Yatay şerit pencereler, girişte kolonlu saçak, çatıda korkuluk.
  Tuğla ya da açık renkli sıva olabilir.
- **TrafficApartment** — `10 × 22 × 16`. Dar, derin bir apartman (4–5 kat).
  - Dar (10 m) ön cephesi +Y'de, caddeye bakıyor; pencereler ve balkonlar orada.
  - Zemin katta bina girişi var, çatıda saçak.
- **TrafficShop** — `10 × 10 × 7`. İki katlı dükkan binası.
  - Zemin katta geniş vitrin, üstünde renkli tente ve boş bir tabela bandı (yazı yok) var.
  - Üst katta iki pencere var. Ön yüz +Y.
- **TrafficPoliceStation** — `44 × 18 × 12`. Polis karakolu.
  - Mavi-beyaz, ciddi bir kamu binası. Ortada çıkıntılı giriş ve merdiven var.
  - Girişin üstünde boş bir tabela bandı ve mavi bir tepe lambası var. Bayrak direği bina gövdesine yapışık
    olabilir (bbox dışına taşmasın).
  - Cephenin ön yüzü +Y; önünde polis arabaları bekliyor.
- **TrafficRoofUnit** — `3 × 3 × 2`. Çatı makinesi: havalandırma kutusu, fan ızgarası, borular. Oyun 2–4 m genişliğe ve
  1.2–3 m yüksekliğe geriyor, o yüzden basit tut.

## 2) Sokak donanımı

- **TrafficStreetLamp** — `1.6 × 0.4 × 7.0`. Modern sokak lambası.
  - Direk sınır kutusunun **tam ortasında** ve 0.3 m kalınlığı geçmesin (çarpışma 0.3 m'lik bir direk).
  - Tepede **iki yana simetrik** kısa kollar ve iki armatür olsun (X yönünde), çünkü direk ortada kalmalı.
  - Armatürün alt yüzü açık sarı (#FFE9A8 civarı) olsun.
- **TrafficSignal** — `0.6 × 0.6 × 4.4`. Trafik ışığı direği: ince direk, tepede kırmızı-sarı-yeşil üç lambalı kutu.
  - Kutu bbox içinde kalsın, lamba yüzleri +Y'ye baksın.
  - Direk sınır kutusunun ortasında olsun, 0.25 m kalınlıkta.
- **TrafficFence** — `0.3 × 10 (boyuna gerilir, oyunda 8.5–52 m) × 1.0`. Otoparkın alçak metal çiti / bariyeri.
  - Uzunluk yönünde tekrar eden dikme yapma. Altta beton bordür, üstünde tek bir yatay metal lama olsun.
  - Gri ve sarı-siyah ikaz bandı kullan (yükseklik yönünde).
- **TrafficParkingSign** — `3 × 0.2 × 1.6`. Otopark girişindeki tabela: mavi zemin üzerinde büyük beyaz "P" harfi
  (geometri olarak, kabartma), ince çerçeve. Yazılı yüz +Y.
- **TrafficWall** — `1.0 × 10 (boyuna gerilir, oyunda 40–460 m) × 3 (Z'de gerilir, oyunda 2–4 m)`. Şehrin kenarındaki
  ve karakol avlusundaki beton istinat duvarı.
  - Altta koyu bordür, üstte açık renk başlık bandı olsun. Uzunluk yönünde tekrar eden detay koyma.

## 3) Park

- **TrafficTree** — `5 × 5 × 8 (Z'de gerilir, oyunda 6–9 m)`. Şehir ağacı.
  - Gövde sınır kutusunun tam ortasında, 0.5–0.6 m çapında olsun (çarpışma 0.6 m'lik bir kutu); gövde bunun dışına
    taşmasın.
  - Üstte yuvarlak, katmanlı low-poly yaprak kümesi olsun (yeşilin iki üç tonu).
  - Oyun her ağacı Z ekseninde farklı açıyla döndürüyor; her yandan iyi görünsün.
- **TrafficHedge** — `1.0 × 21 × 1.0`. Budanmış çit: köşeli, hafif dalgalı üst yüz. Uzunluk yönünde tekrar eden belirgin
  detay koyma.
- **TrafficFountain** — `7 × 7 × 1.0`. Yuvarlak (en az 16 kenar) taş havuz.
  - Kalın bordürlü olsun, içinde açık mavi su yüzeyi bulunsun.
  - Ortada alçak bir kaide olsun; sınır kutusunun yüksekliğini 1 m'de tut, fıskiyeyi yapma.
- **TrafficBench** — `2.0 × 0.7 × 0.9`. Park bankı: metal ayaklar, tahta oturak ve arkalık. Oturak önü +Y.

## Kontrol listesi (bitirmeden doğrula)

1. **16 FBX var**, hepsi `Assets/_Game/Art/Resources/Party/` içinde: TrafficTowerA, TrafficTowerB, TrafficOffice,
   TrafficApartment, TrafficShop, TrafficPoliceStation, TrafficRoofUnit, TrafficStreetLamp, TrafficSignal,
   TrafficFence, TrafficParkingSign, TrafficWall, TrafficTree, TrafficHedge, TrafficFountain, TrafficBench.
2. Her birinin bbox'u istenen boyutun ±%1'i içinde. Pivot bbox merkezinde, alt yüz bbox tabanında.
3. Tek malzeme (palet) kullanılmış, tüm UV'ler palet hücrelerinin içinde. Collider, kamera, ışık ve armature yok.
4. Ön yüzü olan parçaların (binalar, karakol, tabela, trafik ışığı, bank) önü +Y'de.
5. `ArtSource/Party/Traffic.blend` ve `ArtSource/Party/_build/build_traffic.py` kaydedildi; script baştan çalıştırınca
   aynı sonucu üretiyor.

## Unity tarafında (modeller gelince)

Proje açılınca otomatik bakım (`PrototypeBuilder.Auto`) `Art/Resources/Party` içindeki yeni FBX'leri bulup takıyor (dosya adı =
anahtar). Elle bir şey yapmaya gerek yok. Model gelmeyen parça, yerinde düz renkli kutu olarak kalıyor.

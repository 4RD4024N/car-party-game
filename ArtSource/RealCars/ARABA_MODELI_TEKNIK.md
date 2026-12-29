# Araba modeli teknik şartnamesi

Bu belge, oyuna girecek gerçekçi araba modellerinin (`Assets/_Game/Art/RealCars`) **teknik** olarak nasıl
hazırlanması gerektiğini anlatır: dosya yeri, eksenler ve birim, node hiyerarşisi ve adları, malzeme adları, lamba
düzeni, oyunun modelden neyi ölçtüğü ve modelin oyuna nasıl eklendiği.

Tasarım dili, stil, oran, detay düzeyi ve renk seçimi bu belgenin konusu değildir; bunlar tasarımcıya kalır.

Kuralların kaynağı koddur. Bir kural değişirse önce ilgili kod değişir; belgedeki her bölüm, kuralın nerede
uygulandığını belirtir.

| Kod | Ne yapar |
|---|---|
| `Assets/_Game/Scripts/Editor/PrototypeBuilder.CarModels.cs` | Modeli içe aktarır, ölçer, kütüphaneye ekler |
| `Assets/_Game/Scripts/Editor/RealCarPostprocessor.cs` | İçe aktarırken hiyerarşiyi düzeltir |
| `Assets/_Game/Scripts/Runtime/Cars/CarVisuals.cs` | Gövdeyi arabaya kurar, boyar |
| `Assets/_Game/Scripts/Runtime/Cars/CarLights.cs` | Lambaları yakar/söndürür |
| `Assets/_Game/Scripts/Runtime/Cars/CarDamage.cs` | Gövdeyi göçertir |
| `Assets/_Game/Scripts/Runtime/Cars/CarController.cs` | Tekerleri döndürür, fiziği kurar |
| `Assets/_Game/Scripts/Runtime/Cars/WheelFixedPart.cs` | Teker altındaki kaliperi dönmekten alıkoyar |
| `ArtSource/RealCars/export_realcar.py` | Blender'dan FBX dışa aktarır |
| `ArtSource/RealCars/gen_<araba>.py`, `carparts.py`, `carwheels.py`, `build_all.sh` | Arabaları üretir (bkz. §13) |

---

## 1. Dosya yeri ve adlandırma

```
Assets/_Game/Art/RealCars/<ad>/<ad>.fbx
Assets/_Game/Art/RealCars/<ad>/<doku>.png   (varsa, FBX'in yanında)
```

- `<ad>`: küçük harf, kelimeler arasında tire (`sedan-sports`, `fiat-126p-mavi`). Klasör adı, FBX adı ve modelin kök
  node'u **aynı** olmalıdır.
- Dokular FBX ile aynı klasörde durur. İçe aktarıcı dokuları yalnızca model klasöründe arar
  (`ModelImporterMaterialSearch.Local`), dışa aktarma da dosya yollarını siler (`path_mode='STRIP'`).
- Bir Kenney modeliyle aynı ada sahip bir gerçekçi model, o modelin yerini alır (aynı sıra, aynı sürüş ayarı):
  `sedan`, `sedan-sports`, `hatchback-sports`, `race`, `race-future`, `suv`, `truck`, `van`.
  Başka bir ad yeni bir model olur (bkz. §10).

## 2. Eksenler, birim, ölçek

**Unity'de** (oyunun gördüğü):

| | |
|---|---|
| Yukarı | +Y |
| Ön | +Z |
| Arabanın solu | −X |
| Birim | metre |
| Zemin | Y = 0 (tekerlerin altı; bkz. §4) |

**Blender'da** (`export_realcar.py`'nin beklediği):

| | |
|---|---|
| Yukarı | +Z |
| Ön | −Y |
| Zemin | Z = 0 |
| Birim | metre (sahne ölçeği 1) |

- Dışa aktarma birimi santimetre olarak yazar (FBX `UnitScaleFactor` 100). İçe aktarıcı bunu dosyanın kendi
  biriminden tanır ve 100 ile ölçekler (`fileScale < 0.05` ise `globalScale = 100`). Doğru birim ayarıyla dışa
  aktarılan model oyunda gerçek boyunda görünür.
- **Model kendi gerçek boyunda kullanılır.** 6 m'den uzunsa 6 m'ye küçültülür (`MaxRealCarLength`), daha kısaysa
  olduğu gibi kalır. Fizik de bu boydan ölçülür (bkz. §8).
- Arabanın hangi yöne baktığını oyun ön ve arka teker çiftinin konumundan anlar. Ön tekerler arka tekerlerden daha
  büyük Z'de değilse model 180° çevrilir. Yine de modeli +Z'ye bakar teslim edin.
- Kök node ve altındaki node'larda **dönüş ve ölçek olmasın**: dönüş 0, ölçek 1. Dönüşler ve ölçekler mesh'e
  uygulanmış (applied) olarak gelsin.

## 3. Node hiyerarşisi

```
<ad>                    boş (empty) — kök, dosya adıyla aynı
├── body                gövde (mesh). Altında istediğiniz kadar parça olabilir:
│   ├── body_hood ...   iç mekân, detaylar, camlar...
│   └── body_panel_...  çarpınca kopan paneller (isteğe bağlı, aşağıdaki liste)
├── wheel-front-left    sol ön teker (mesh node'un kendisinde)
│   └── caliper-...     fren kaliperi (isteğe bağlı; tekerle dönmez, bkz. §4)
├── wheel-front-right   sağ ön teker
├── wheel-back-left     sol arka teker
├── wheel-back-right    sağ arka teker
├── LampRig             lambalar (bkz. §6)
│   ├── Headlight_L     Headlight_R
│   ├── Brake_L         Brake_R
│   ├── TurnFront_L     TurnFront_R
│   ├── TurnRear_L      TurnRear_R     (isteğe bağlı)
│   └── Reverse_L       Reverse_R      (isteğe bağlı)
└── HoodCamera          boş — kaput kamerasının yeri (isteğe bağlı, bkz. §8)
```

- **Tekerler ve LampRig dışındaki her şey gövdedir.** Oyun gövdeyi "tekerlerin altında olmayan bütün mesh'ler"
  diye tanır. Yani `body` adı yalnızca bir düzen kuralıdır: gövde parçaları başka adlarla da kökün altında
  durabilir. Teker node'larının altına gövde parçası koymayın; teker gibi döner.
- Node adları **birebir** yazılmalıdır (büyük/küçük harf ve tire dahil). Teker ve lamba adlarını oyun adıyla arar.
- Sol ve sağ, arabanın kendi soluna ve sağına göredir (sürücü koltuğundan bakınca).
- Modelde collider bırakmayın; oyun hepsini siler, arabanın kendi fizik kutusu vardır (§8).
- **Kopan paneller.** `body` altında şu adlarla ayrı mesh nesneleri olabilir (hepsi ya da bir kısmı):
  `body_panel_bumper_front`, `body_panel_bumper_rear`, `body_panel_bonnet` (ön kapak; motoru arkada olan arabada da),
  `body_panel_boot` (arka kapak: bagaj, bagaj kapısı ya da motor kapağı), `body_panel_door_L`, `body_panel_door_R` (ön kapılar), `body_panel_rdoor_L`, `body_panel_rdoor_R` (arka kapılar; `door_L2` olmaz, ön kapının adıyla başlar),
  `body_panel_mirror_L`, `body_panel_mirror_R`, `body_panel_grille`, `body_panel_headlamp_L`, `body_panel_headlamp_R`
  (far camı ve gövdesi). Adı panelin adıyla başlayan her şey o panelindir: kapının camı kapının çocuğu ya da
  `body_panel_door_L_glass` gibi bir kardeş olabilir. Blender'ın `.001` eki de sorun değildir. Her panel kendi
  malzemeleriyle kapalıya yakın bir parçadır; arkasında gövdede koyu, içe çökük bir boşluk yüzeyi modellenir ki panel
  gidince delik görünmesin. Formula, fütüristik ya da yaratık modellerinde yalnız uyanlar olur (ör. ön kanat
  `body_panel_bumper_front`).
- **Egzoz ağızları.** `body` altında her ağız için `ExhaustMouth<n>` (ağzın ortası) ve `ExhaustMouth<n>_aim` (gazın yönünde, borunun yarıçapı kadar
  ötede) adlı boş nesneler. Alev, duman ve egzoz patlaması buradan çıkar; `carparts.exhaust_mouth` ikisini birden koyar. İşaretsiz eski
  arabalarda yer `CarFx.ExhaustLocations` tablosundan gelir; yeni arabada tabloya satır eklenmez.
- **İç kısım.** `body` altındaki `body_inner_front` (motor, radyatör, tampon demiri) ve `body_inner_rear` (bagaj, arka sac) önlerindeki
  bir panel kopana kadar çizilmez, onarınca yine gizlenir. Yalnız adlı panelleri olan modellerde geçerlidir. İsteğe bağlıdır.
- Kamera, ışık ve animasyon dışa aktarılmaz, içe aktarıcı da almaz.

## 4. Tekerler

- Her teker node'unun **pivotu tekerin tam ortasında** olmalıdır. Oyun tekeri node'un kendi noktası etrafında
  döndürür. Pivot başka bir yerdeyse teker döndükçe bir çember çizer.
- **Aks X ekseni boyuncadır.** Teker kendi X'i etrafında döner (yuvarlanma), Y'si etrafında döner (direksiyon,
  yalnız ön tekerler). Teker node'u dönüşsüz (0, 0, 0) olsun ki ekseni arabanınkiyle aynı olsun.
- Jant, lastik, fren diski vb. tekerle dönmesi gereken parçalar tekerin **kendi mesh'inde** olsun (tek mesh, birden
  çok malzeme). Oyun tekerin yerini ve yarıçapını teker node'unun **ilk** renderer'ından ölçer; lastik ayrı bir alt
  node'da durursa ölçü yanlış parçadan alınabilir.
- **Kaliper** tekerle süspansiyonda oynar ve direksiyonla döner ama tekerle birlikte **dönmez**. Bunun için kaliper,
  teker node'unun altında, adı `caliper` ile başlayan ayrı bir mesh node'u olur (`caliper-front-left` gibi; konumu
  0, 0, 0). İçe aktarıcı bu node'a `WheelFixedPart` ekler; o da kaliperi her karede tekerin aksına ve gövdenin
  yukarısına göre dik tutar. Fren diski simetrik olduğu için tekerin mesh'inde kalır.
- Tekerin yarıçapı teker mesh'inin sınır kutusundan ölçülür (dikey yarı yüksekliği). Lastik dışına taşan bir parça
  (çamurluk, gövde) teker node'unun altında olmasın; yarıçap yanlış ölçülür.
- Dört teker aynı yarıçapta olmalıdır; oyun dördünün ortalamasını kullanır.
- Model **araba yerde dururken** göründüğü hâliyle teslim edilir: tekerlerle gövde arasındaki mesafe, duran arabanınki
  olsun. Süspansiyon tekerleri oradan aşağı yukarı oynatır. Oyun modeli sol ön tekerin altına göre yere oturtur;
  yine de tekerlerin altını Y = 0'a koymak, modeli başka araçlarda da doğru gösterir.

## 5. Malzemeler ve dokular

- Gerçekçi modeller **kendi malzemeleriyle** gelir. İçe aktarıcı malzemeleri FBX'in malzeme tanımlarından kurar ve
  modelin içinde tutar.
- **Boya:** adı `CarPaint` ile başlayan her malzeme oyuncunun seçtiği renge boyanır. Oyun malzemenin temel rengini
  (`_BaseColor`) değiştirir. Boya malzemesinin temel renk dokusu varsa, oyuncu rengiyle çarpılarak görünür; doğru renk
  için dokuyu nötr (beyaz/gri) tutun ya da hiç koymayın.
- Birden çok parça aynı boya malzemesini paylaşabilir (gövde, kapılar, kaput). Boyanmaması gereken her şeyin (krom,
  plastik, cam, lastik, lens) kendi malzemesi olmalıdır.
- Malzeme ve doku adlarında Türkçe karakter ve boşluk kullanmayın. Doku dosyalarının adı FBX'teki adlarıyla aynı
  kalmalıdır.
- **Cam:** adında `Glass`, `Window`, `Windshield` ya da `Windscreen` geçen her malzeme camdır; yakınındaki göçük
  büyüyünce çatlar (`CarDamage`). Her cam ayrı bir mesh nesnesi olursa (ön cam, arka cam, yan camlar) her biri kendi
  başına çatlar. Cam malzemesinin alfası 1'den küçükse (Blender'da Principled BSDF → Alpha) içe aktarıcı onu saydam
  yapar; saydam camda çatlak deseni UV ile çizildiği için cam mesh'lerinin **UV'si olmalıdır** (opak camda gerekmez).
  Saydam camın arkası görünür: gövdenin iç yüzü (tavan, direkler) ve bir iç mekân modellenmiş olmalıdır.
- **Saydam cam oyunda** `CarParty/Car Pane` ile çizilir (adı `Glass` ile başlayan her saydam malzeme: pencere, far ve stop kapağı): modeldeki
  renk koyulaştırılır, üstüne gökyüzü ve ufuk çizgisi yansır (`CarMirror.hlsl`; boya da aynı yansımayı kullanır). Renkli mercekler (`LensRed`,
  `LensAmber`, `TailLens`, `TurnLens`) `Car Trim`'de prizmalı ve parlak çizilir; `LensWhite` düz kalır (iç mekânda da kullanılıyor).
- Boya dışındaki malzemelerde oyun parlamayı ve yansımayı kapatır (`RealCarPostprocessor`): krom, jant, lens ve cam
  mat görünür. Üç istisna vardır: adı `GlassTail` ile başlayan stop camı güneşi ve gökyüzünü yansıtır; **krom** ve **plastikler** aşağıdaki gibi çizilir. Kalan
  her yerde ayrıntı malzeme parlaklığıyla değil, **geometri ve renk tonu farkıyla** verilir.
- **Krom:** `CarParty/Car Trim` parlak metale çizilmiş bir yansıma verir (gökyüzü, koyu ufuk, yol), haritanın ortam ışığıyla açılır kapanır;
  kir onu örter. Ayrı malzemeli arabada malzemenin adı söyler: `Chrome` 1, `ChromeDark` 0,6, `Exhaust` 0,4 (`CarVisuals.SetSurface`). Tek dokulu
  arabada (`Trim_Atlas`) dokunun alfası söyler (1 - krom): `caratlas.py` içindeki `CHROME` tablosundaki renk adlarını kullan (`Chrome`, `Bright`,
  `Silver`...). Yeni bir parlak metal adı gerekiyorsa o tabloya ekle.
- **Ayrı malzemeli eski arabalar** Unity'ye alınırken tek malzemede birleşir (`CarTrimPalette`, oyunda `Trim_Palette`): düz renkli parçalar bir
  çizimde gider, krom ve plastik ayrımı korunur. FBX'te teğet (tangent) tutulmaz, araba gölgelendiricisi normal haritası okumaz.
- **Plastik ve lastik:** aynı gölgelendirici üç yüzey daha tanır. Pütürlü plastik (`Trim`, `TrimGrey`, `Cladding`, `Bumper`, `Dash`): mat, yakında
  pütürlü, uzakta düz. Parlak siyah (`Gloss`, `Blade`): bakış yatıkken çevreyi yansıtır. Lastik (`Rubber`, `Hose`, `BedMat`): parlamaz. Tek dokulu
  arabada `caratlas.py` içindeki `KIND` tablosu, ayrı malzemelide `SetSurface` söyler; iki liste aynı kalmalı. Pütür kodla çizilir, dokuya pütür boyama.

## 6. Lambalar (LampRig)

Lambalar, gövdedeki camların/lenslerin **ayrı birer kopyasıdır**. Oyun bu kopyalara parlama malzemesi verir ve
lamba yanınca onları gösterir, sönünce gizler. Gövdedeki asıl lens hep yerinde kalır. Lamba node'larını gövdenin
lens parçası olarak kullanmayın, yoksa lamba sönünce lens de kaybolur.

| Node | Görev | Renk (oyun verir) |
|---|---|---|
| `Headlight_L`, `Headlight_R` | Farlar; far ışığı da bunların ortasından öne doğru çıkar | beyaz |
| `Brake_L`, `Brake_R` | Stop/arka lambalar; fren yapınca parlak, farlar açıkken sönük | kırmızı |
| `TurnFront_L`, `TurnFront_R` | Ön sinyaller | amber |
| `TurnSide_L`, `TurnSide_R` | Çamurluktaki yan sinyaller; ön sinyalle birlikte yanıp söner. **Modelde yan sinyal camı varsa zorunlu**, yoksa konmaz | amber |
| `TurnRear_L`, `TurnRear_R` | Arka sinyaller. **İsteğe bağlı:** yoksa arka sinyal stop lambasında amber yanıp söner | amber |
| `Reverse_L`, `Reverse_R` | Geri vites lambaları. **İsteğe bağlı:** yoksa geri vites lambası yanmaz | beyaz |

- Her lamba node'u kendi mesh'ine sahip olmalıdır (MeshFilter ve MeshRenderer). Oyun lambanın yerini mesh'in sınır
  kutusunun ortasından bulur.
- Lamba mesh'i, altındaki lensin birkaç milimetre dışında (lensin normali yönünde) durmalıdır; tam üstünde olursa
  titreşir (z-fighting).
- **Modeldeki her lamba camının bir yanan kabuğu olmalıdır**, çamurluktaki küçük yan sinyal de dahil. Yan sinyal ön sinyalin
  mesh'ine eklenmez, kendi node'udur: oyun yeri mesh'in ortasından bulduğu için ikisi birleşirse ışık çamurluğa kayar.
- Kabuk, camın **aynı ağından** üretilir (aynı bölünme, 3 mm dışarıda). Farklı bölünürse kavisli camda camın üçgenleri kabuğu deler.
- Lamba mesh'lerinde UV gerekmez; malzemeyi oyun verir, modelin verdiği malzeme kullanılmaz.
- Sol ve sağ lamba, oyunda arabanın üstündeki gerçek konumlarından ayrılır. Ad ters verilse bile lamba doğru tarafta
  yanar, ama adları doğru vermek esastır.
- Lambalar gövdenin içinde durur: gövde virajda yattığında onunla yatar, çarpışmada gövdeyle birlikte göçer, göçen
  lamba titreyip söner.
- Oyunun açılış tanıtımında LampRig gizlenir.

`Car Party → Cars → Check Models` lambaların yerini denetler. Sınırlar arabanın kendi koordinatlarındadır, metre:

| Eksen | Sınır |
|---|---|
| X | \|X\| ≤ 1,1 |
| Y | −0,12 ile 1,7 arasında |
| Z (ön lambalar) | ≥ 1,2 |
| Z (arka lambalar) | ≤ −1,2 |

Bu sınırların dışındaki lamba hata olarak yazılır. Kısa bir araba (lambaları ortadan 1,2 m'den yakın) burada uyarı
alabilir; oyun yine de çalışır.

## 7. Göçme (hasar) ile ilgili şartlar

- Gövdenin bütün mesh'leri oyunda göçertilir: çarpılan yerin çevresindeki köşe noktaları (vertex) arabanın ortasına
  doğru itilir. İçe aktarıcı bunun için mesh'leri okunabilir yapar; ayrıca bir şey gerekmez.
- Göçme vertex'leri iter. Yani düz, tek parça büyük bir yüzeyde vertex yoksa o yüzey eğilmez, yalnız kenarları oynar.
  Çarpılacak paneller birkaç kenar halkasıyla bölünmüş olursa göçük görünür olur.
- Tekerler göçmez.
- **Kopan paneller (§3).** Modelde en az bir `body_panel_*` varsa oyun yalnız onları koparır; her panelin çarpılma
  bölgesi kendi mesh'inin kutusudur. Yeterince göçük alan panelin o anki hâli (göçük, çizik, kırık cam dahil) yola düşer,
  arabadaki asıl node gizlenir; gövde içe itilmez, karartılmaz (arkadaki boşluk yüzeyi görünür). Ayna ve far en kolay,
  ızgara orta, tampon, kapı ve kapaklar daha geç kopar. Far gidince o yanın `Headlight_X` ve `TurnFront_X` lambaları
  söner. Sol/sağ, panelin durduğu yandan anlaşılır. Tur başında ya da lobide araba onarılınca paneller yerine döner.
  Paneller küçük kopan parçalara (CarBreakaway) bölünmez, hep bütün olarak gider.
- Hiç `body_panel_*` olmayan tek parça gövdede eski yol sürer: tampon, kaput ve kapı bölgeleri gövdeden kesilip
  düşer, altındaki gövde içe itilip karartılır.

## 8. Oyunun modelden ölçtükleri (fizik)

Gerçekçi bir model kendi şasisini getirir. Oyun, model yerine yerleştirildikten sonra şunları ölçer
(`FitModel`):

| Ölçülen | Nasıl |
|---|---|
| Çarpışma kutusu (hull) | Gövdenin (tekerler hariç) sınır kutusunun genişliği ve uzunluğu, her yandan 0,1 m içeride; yüksekliği her arabada sabit: yerden 0,30 m ile 1,00 m arası |
| Teker bağlantı noktaları | Her tekerin ortasının tam üstünde, yerden 0,45 m yükseklikte |
| Teker yarıçapı | Dört tekerin ortalaması |
| Duruş yüksekliği | Model, tekerlerinin altı yere değecek şekilde yerleştirilir |
| Kaput kamerasının yeri | Modelde `HoodCamera` adlı bir node varsa onun yeri; yoksa orta eksende ön cam / kaput profilinden ölçülür (kaputu olmayan arabada burnun ucuna, yükseğe düşer) |

Bundan çıkan teknik sonuçlar:

- Çarpışma kutusu dikdörtgen ve alçaktır. Tavan, spoyler, ayna gibi bu kutunun dışında kalan kısımlar başka arabalara
  ve duvarlara çarpmaz. Gövdenin geniş kısmı yerden 0,3–1,0 m arasında kalırsa çarpışma görünüşle uyuşur.
- Gövdenin sınır kutusu çarpışma kutusunun boyutunu belirler. Gövdeden çok dışarı taşan ince bir parça (uzun anten,
  çeki demiri) kutuyu da büyütür; böyle bir parça tekerlerin ya da LampRig'in altında olmasa bile kutuyu şişirir.
- Tekerler arası mesafe (aks açıklığı ve iz genişliği) doğrudan sürüşü belirler: dar iz daha kolay devrilir.

## 9. Blender'dan dışa aktarma

```
blender -b <araba>.blend --python ArtSource/RealCars/export_realcar.py -- <kök node adı> Assets/_Game/Art/RealCars/<ad>/<ad>.fbx
```

Betik:

- LampRig boşunu (empty), tek sıfır alanlı üçgeni olan bir mesh nesnesine çevirir. Blender, boş altında boş altında
  duran mesh'lerin eksenlerini dışa aktarırken çevirmiyor; lambalar bu sayede doğru yönde gelir. Unity'de içe
  aktarıcı o yer tutucu üçgeni siler.
- Yalnızca kök node'u ve altındakileri, boş ve mesh türünden nesneleri dışa aktarır. Eksen ayarları ve birim
  dönüşümü betikte sabittir, elle değiştirilmez.

`RealCarPostprocessor` içe aktarırken bir düzeltme yapar: kökün çocuklarının altındaki node'larda, konumu (0, 0, 0)
ve dönüşü tam X 270° olanlardan bu dönüşü siler. Bu dönüş, betiğin dışa aktarırken bıraktığı fazladan çeyrek
dönüştür. Bu yüzden iç içe bir node'a kasıtlı olarak tam bu dönüşü vermeyin. Teker node'unun altındaki node'larda
(kaliper) dışa aktarma bu dönüşle birlikte tekerin konumundan türeyen bir kayma da bırakır; içe aktarıcı orada
konumu da sıfırlar. Yani teker altındaki bir parça tekerin ortasına göre modellenir ve node'u tekerin ortasında durur.

Betik kullanılmadan, başka bir araçla hazırlanan bir modelin de bu belgedeki kurallara uyması yeterlidir.

## 10. Modeli oyuna eklemek

Son adımı editör kendisi yapar: `Art/RealCars` altında bir FBX eklenince ya da değişince, editör boştayken (oyun
çalışmıyor, kaydedilmemiş sahne yok) kütüphaneyi yeniden kurar, sürüş ayarlarını uygular, lambaları bağlar ve araba
prefabındaki gövdeyi yeniler (`PrototypeBuilder.Auto.cs`). Elle yapmak için **`Car Party → Cars → Rebuild Cars`**;
**`Car Party → Cars → Check Models`** modelleri ve lambaları denetler, hatalar Console'da `[CarParty]` ile başlar.
Editör kapalıyken komut satırından aynısı (kütüphane + lamba denetimi):

```
Unity -batchmode -nographics -quit -projectPath . -executeMethod CarParty.EditorTools.PrototypeBuilder.RunCarUpkeepOnce -logFile <log>
```

Arabaların oyundaki malzemeleriyle tek bir resmi (her araba bir satır, ön ve arka üç çeyrek görünüş)
`Library/CarPreviews/library.png` içine şu komutla çıkar (`-nographics` olmadan):

```
Unity -batchmode -quit -projectPath . -executeMethod CarParty.EditorTools.PrototypeBuilder.RenderCarLibrarySheet -logFile <log>
```

**a) Kenney modelinin yerine:** FBX'i §1'deki adla koyun, `Rebuild Cars` çalıştırın. Sıra ve sürüş ayarı değişmez.

**b) Yeni bir model:** `PrototypeBuilder.CarModels.cs` içinde:

1. `CarModels` listesinin **sonuna** `("<ad>", "<oyunda görünen ad>")` ekleyin. Sona ekleyin: araya eklenen model,
   oyuncuların kaydedilmiş araba seçimini kaydırır.
2. `TuningFor` içine `"<ad>" => new CarTuning { ... }` ile sürüş ve ses ayarını ekleyin. Eklenmezse model temel
   arabanın ayarlarıyla sürülür.

**Modifiye parçaları:** `Art/RealCars/<ad>/parts/<yuva>-<varyant>.fbx` dosyaları arabanın listesine kendiliğinden girer ve
garajda seçilir. Düzen `.claude/skills/car-workshop/references/modifiye.md` içindedir.

**c) Bu belgedeki adlara uymayan bir model:** (b)'ye ek olarak `ForeignCars` içine bir kayıt ekleyin. Modeli yeniden
hazırlamaya gerek kalmaz.

- `wheels`: dört teker node'unun adı. Sıra önemsizdir; oyun ön/arka ve sol/sağı konumdan bulur.
- `paint`: boyanacak malzemenin adı (veya adın başı).
- `lamps`: her lamba için ya bir node adı (`Far_Sol`) ya da bir malzeme adı (`Headlight_Lens`). Oyun bunlardan
  `<ad>-lamps.prefab` adında bir LampRig üretir. Malzemeyle verilen lambalar sol/sağ yarıya, ortak bir malzeme
  (örneğin sinyal) ön/arka yarıya konumdan bölünür.

Şu an böyle bir model yok; `ForeignCars`'ın başındaki yorum bir kaydın nasıl yazılacağını gösterir.

Yine de yeni modelleri doğrudan bu belgedeki adlarla teslim etmek en sağlamıdır: `ForeignCars` eşlemesi yalnız
ayrı node veya ayrı malzeme olarak ayırt edilebilen lensleri bulabilir.

## 11. Teslim öncesi kontrol listesi

- [ ] Klasör, FBX ve kök node aynı adda; dokular FBX'in yanında
- [ ] Unity'de: +Y yukarı, +Z ön, birim metre, tekerlerin altı Y = 0'da
- [ ] Kök ve node'larda dönüş 0, ölçek 1 (uygulanmış)
- [ ] `wheel-front-left`, `wheel-front-right`, `wheel-back-left`, `wheel-back-right` var, adlar birebir
- [ ] Her teker pivotu tekerin ortasında, aks X boyunca; lastik, jant ve disk tekerin kendi mesh'inde, kaliper (varsa)
      `caliper...` adlı alt node'da
- [ ] Dört teker aynı yarıçapta
- [ ] Cam malzemesinin adında `Glass` geçiyor; saydamsa cam mesh'lerinde UV var ve gövdenin içi modellenmiş
- [ ] Boyanacak malzemenin adı `CarPaint` ile başlıyor; boyanmayacak parçaların kendi malzemesi var
- [ ] `LampRig` altında `Headlight_L/R`, `Brake_L/R`, `TurnFront_L/R` (ve varsa `TurnRear_L/R`); her biri ayrı bir
      kabuk mesh'i, lensin birkaç mm dışında
- [ ] Modelde yanmayan lamba camı kalmadı: yan sinyal varsa `TurnSide_L/R` var; hepsi yanarken oyun malzemesiyle bakıldı
- [ ] Collider, kamera, ışık yok
- [ ] Uzunluk 6 m'den kısa; gövdenin ana kısmı yerden 0,3–1,0 m arasında
- [ ] `Rebuild Cars` ve `Check Models` Console'da `[CarParty]` hatası vermeden geçiyor

## 12. Sık karşılaşılan hatalar

| Belirti | Neden |
|---|---|
| Teker dönerken çember çiziyor | Teker pivotu tekerin ortasında değil |
| Tekerler yanlış tarafta direksiyon kırıyor | Ön/arka teker adları ters, ya da model −Z'ye bakıyor |
| Sol/sağ teker adları ters | Model aynalanmış bir eksenle dışa aktarılmış (örneğin `Wheel_FL` adlı teker arabanın sağında). Doğru adlandırmada oyun ayrıca bir şey yapmaz; `ForeignCars` ile eklenen modelde tekerler konumdan sıralanır |
| Araba oyuncu rengine boyanmıyor | Boya malzemesinin adı `CarPaint` ile başlamıyor (ya da `ForeignCars`'taki `paint` yanlış) |
| Lamba sönünce lens de kayboluyor | Lamba node'u, gövdenin asıl lens parçası; ayrı bir kabuk değil |
| Lamba titriyor | Lamba kabuğu lensin tam üstünde; birkaç mm dışarı alın |
| Lamba bulunamadı hatası (`Missing Headlight_L`) | LampRig altında o adda bir mesh node'u yok |
| Model 100 kat küçük ya da büyük | Blender sahne birimi metre değil, ya da dışa aktarma birim ayarı değiştirilmiş |
| Lambalar dik duruyor | Model betik kullanılmadan, iç içe boş node'larla dışa aktarılmış |
| Gövdenin alt parçaları ve lambalar yukarı doğru dikilmiş, arabanın üstünde havada duruyor | İçe aktarma ayarında *Bake Axis Conversion* kapalı; `RealCarPostprocessor`'ın düzeltmesi onu açık bekler. Artık her RealCars modelinde içe aktarmadan önce kendiliğinden açılıyor; eski bir model hâlâ bozuksa Unity'de modele sağ tıklayıp **Reimport** |
| Araba duvara girip çıkıyor ya da havada çarpıyor | Gövdenin sınır kutusu taşan bir parça yüzünden büyümüş ya da küçülmüş (§8) |

## 13. Üretici betikler (bu klasördeki arabalar)

Buradaki on araba ve Gece Avı'nın Yaratığı (`creature`) elle değil, Blender içinde çalışan Python betikleriyle üretilir. Bir arabayı değiştirmek için
betiğindeki sayıları değiştirip yeniden üretin; `.blend` ve `.fbx` çıktıdır, kaynak betiktir.

```
ArtSource/RealCars/build_all.sh [ad ...]      # ad verilmezse hepsi
```

Her araba için `gen_<araba>.py` → `ArtSource/RealCars/<ad>.blend` → `export_realcar.py` →
`Assets/_Game/Art/RealCars/<ad>/<ad>.fbx`. Günlükler `reports/<ad>.log` içinde kalır; üretici §11'deki listenin
makinece denetlenebilen maddelerini kendisi denetler (`CHECK OK` / `CHECK ERROR ...`) ve denetimden geçmeyen araba
dışa aktarılmaz.

| Dosya | İçinde ne var |
|---|---|
| `carparts.py` | Ortak parçalar: kabuk (kesitlerden loft + yumuşatma), teker yuvası ve dudakları, panel aralıkları (gerçek oluk), cam çerçeveleri ve ayrı cam nesneleri, kabinin iç yüzü, far/stop üniteleri ve LampRig kabukları, tampon, ızgara, ayna, kapı kolu, silecek, yazı, koltuk, direksiyon, gösterge paneli; rapor ve şartname denetimi |
| `carskin.py` | Gövde kurucu (on araba ve Yaratık kullanır): gövde, tasarım eğrilerinden **hesaplanan** yüzeylerdir (üstten görünüş hattı boyunca süpürülen kesit = yanlar, burun ve kuyruk; yükseklik alanı = kaput, camlar, tavan, bagaj; ikisinin arasında yuvarlatılmış kenar). Çamurluk kabartması, far camı, cam, ızgara ağzı, panel aralığı gibi her parça yüzeyin **içine çizilen bir bölgedir** (kendi malzemesi, seviyesi ve pahı); boolean kesim ve üste yapıştırılmış kutu yoktur. `Shell` bu adımları tek yerde toplar (yan ve üst yama, kenar, aynalama, camların ayrılması, iç yüz, teker yuvaları ve taban) |
| `carheadlamps.py` | Derinliği olan far üniteleri (`hatchback-sports`, `sedan`, `suv`, `truck`, `van`): kabukta gerçek bir açıklık, onun kenarına oturan saydam dış cam, arkasında kapalı bir yuva ve içinde ışık kaynakları (mercekli far, reflektör çanağı, ışık kılavuzu, sinyal bloğu); LampRig'in `Headlight` / `TurnFront` kabukları (aşağıda "Far üniteleri") |
| `carwheels.py` | Teker: kesitli ve oluklu lastik, jant (flanş, fıçı, arka plaka), delikli disk / kollu jant yüzü, bijon, kapak, fren diski, kaliper |
| `gen_<araba>.py` | O arabanın ölçü tabloları ve kendine özgü parçaları |
| `cargrid.py`, `carfit.py`, `caratlas.py` | Yeni arabalar için önerilen kurucu: parça çizgileri üzerinden geçen tek dörtgen ızgara, yuvasına oturan cam ve lamba birimleri, tek doku. Anlatımı `.claude/skills/car-workshop/` içinde |
| `new_car.py` | O kurucuyla yeni bir arabayı çalışan iskeletle başlatır |
| `cartuning.py`, `gen_parts_template.py` | Modifiye parçaları: ortak takım ve her arabada çalışan şablon |
| `s13_shell.py`, `gen_s13_parts.py` | S13 kupenin ölçüleri ve modifiye parçaları |
| `gen_creature.py` | Yaratık: aynı gövde kurucu ve teker adımları. Derisi yüzülmüş yüz, ağız, gözler, lambalar, açık yan yaralar, pençe izleri, panel aralıkları ve pas kabuğun içine çizilir; dişler, kemikler (kaş, omurga, kaburgalar, camı kavrayan parmaklar), boynuzlar, dikenler, damarlar ve zincirler üstüne gelir |
| `creature_atlas.py` | Yaratık'ın tek dokusu: et, kemik, diş, boynuz ve pas karoları. Et ve pas yüzün durduğu yere göre (`box_uv`), kemik ve dişler süpürme yönüne göre (`GRAIN`) eşlenir; çıkan `creature.png` FBX'in yanına konur |
| `realcar_zfix.py` | Aynı düzlemde üst üste binen yüzeyleri ayırır (z-fighting) |
| `compare_fbx.py` | Bir arabanın eski ve yeni FBX'inde oyunun ölçtüklerini yan yana yazar (sınır kutusu, çarpışma dış hattı, teker yerleri, lambalar) |
| `preview_sheet.py` | FBX / .blend dosyalarından tek sayfalık önizleme çıkarır; oyundaki gibi arka yüzleri çizmez, ters dönmüş bir yüz delik olarak görünür |

**Lamba türü:** yeni araba eklerken farı LED ise dosya adını `PrototypeBuilder.LedModels`'e yaz (`CarModelLibrary.ledLamps`). LED anında yanar ve
söner; listede olmayan araba halojendir, filamanı ısınır ve soğur (far, stop, sinyal, geri vites). Işığın rengi ikisinde aynıdır (`CarLights.White`).

On arabanın gövdesi `carskin.py` ile kurulur; kuruluş sırası her betikte aynıdır:

1. **Tasarım eğrileri**: üstten görünüş hattı (`Guide`), bu hat boyunca süpürülen kesit tabloları (`Side`: marşpiyel,
   yan yüz, omuz, cam; burun ve kuyruk aynı satırlarla), alt güverte (kaput, bagaj / motor kapağı) ve kabin (ön cam,
   tavan, arka cam) yükseklik yüzeyleri.
2. **Kabuk (`body`)**: `Shell` yan ve üst yamayı, aralarındaki yuvarlatılmış kenarla birlikte kurar. İçlerine çizilen
   bölgeler (teker ağzı, çamurluk kabartması, far ve stop camları, ızgara ağzı, camlar, panel aralıkları) yamalarla
   birlikte üçgenlenir ve yüzeye kaldırılır; iki yarı aynalanıp kaynatılır.
3. **Camlar** ayrı nesnelere (`body_glass_*`) ayrılır, kabinin iç yüzü kabuğun kopyasından çıkar. Lamba kabukları
   (LampRig) adı verilmiş lens bölgelerinden, 5 mm dışarıda üretilir.
4. **Ayrıntılar (`body_details`)**, **iç mekân (`body_interior`)** ve **alt takım (`body_under`)**: tamponlar, ızgara
   çubukları, aynalar, kollar, silecekler, egzoz uçları; koltuklar, gösterge paneli, direksiyon; şaft, diferansiyel,
   depo (`carparts.py`).
5. **Tekerler** (`carwheels.py`), z-fighting düzeltmesi, rapor ve denetim.

Panel aralıkları (`groove`) geçtikleri kabartmanın ya da lamba bandının üstüne serilir; yan yamadan üst yamaya geçen
bir aralık (bagaj kapağı, kaput, motor kapağı) yuvarlatılmış kenarı `cuts=...` ile verilen iki istasyonun arasından
aşar. Kesit tablolarında iki kural tutulur: (a) burun, yan ve kuyruk **aynı özelliği aynı satırda** taşır (tampon
rafı, çamurluk basamağı, kemer çizgisi); yoksa köşede özellikler çapraz birleşir ve lambaların içinden eğik bir
basamak geçer; (b) içe doğru kesit ötelemesi, üstten görünüş hattının köşe yarıçapından küçük kalır; yoksa yüzey
köşede kendi üstüne katlanır. Üst yüzeyler için de bir kural vardır: teker yuvaları gövdenin içine doğru `x_in`'e
kadar, teker ağzının tepesi yüksekliğinde uzanır; üst yüzey (kaput, omuz) bu bölgenin üstünde en az 2 cm kalmalıdır,
yoksa yuvanın tavanı kaputtan dışarı çıkar (çukur bir kaputun çukuru tekerlerin arasında kalmalıdır).

**Far üniteleri (`carheadlamps.py`).** Beş arabanın (`hatchback-sports`, `sedan`, `suv`, `truck`, `van`) farları kabuğa
çizilmiş bölgeler değil, derinliği olan ünitelerdir. Ünite yan yamanın kendi `(u, z)` düzleminde, arabanın sol yarısı
için tasarlanır (`hl.Unit(side, dış hat, depth=...)`); sağdaki onun aynadaki görüntüsüdür:

- **Açıklık:** `HL.regions()` kabuğa bir delik ve çevresine içe dönük siyah bir conta (istenirse parlak bir çerçeve)
  çizer. Açıklığın kenarını başka hiçbir bölge ya da çizgi kesmemelidir: dış cam o kenarın köşe noktalarının tam
  üstüne oturur.
- **Dış cam:** `GlassLamp` malzemesi (adında `Glass` geçer, alfası 1'den küçüktür: §5'e göre saydamdır ve çatlar),
  4 mm kalınlığında kapalı bir kabuk, UV'li, her yanda ayrı bir nesne (`body_glass_lamp_L` / `_R`). Kenarı kabuğun
  3 mm altında oturur, ortası kabuğun 1,5 mm dışına bombelidir.
- **Yuva ve kaynaklar** (`body_lamps`): açıklığın kenarından tabana inen duvar ve taban tek, kapalı bir çanaktır;
  camdan arabanın içi görünmez. Kaynaklar tabanda durur ve kabuğun normaline değil öne bakar: `projector` (mercek +
  parlak halka + gövde), `reflector` (yuvarlak ya da köşeli çanak + ampul), `guide` (bir yol boyunca ışık kılavuzu:
  gündüz farı imzası, ya da parlak bir çıta), `pad` (çizilmiş dış hatlı blok: amber sinyal, parlak plaka). Mercek ve
  çanak, camın en az 13 mm gerisine kendiliğinden yerleşir.
- **LampRig:** `HL.build(rig)` `Headlight_L/R` ve `TurnFront_L/R` kabuklarını üretir. Bunlar yanan yüzlerin (mercek,
  çanak ve ampul, ışık kılavuzu, amber blok) 4 mm önündeki kopyalarıdır ve dış camın **arkasında** kalır (§6'daki
  "lensin birkaç mm dışında" kuralı burada kaynağın önü demektir). Arka lambalar eskisi gibi `cp.lamp_rig` ile kurulur.
- Parlak parçalar metal değil, açık tonlu düz malzemelerdir (`LampSilver`, `LampGuide`): oyunda yansıması kapatılan
  bir metal kararır (§5).

Üreticinin günlüğündeki `HEADLAMP` satırları ünitenin ölçüsünü, kaynakların camın ne kadar gerisinde durduğunu ve
camın önüne taşan köşe noktası sayısını (0 olmalı) verir.

Yaratık (`gen_creature.py`) da aynı yolla kurulur (eski loft / boolean yolu artık hiçbir üreticide kullanılmaz).
Ona özgü olanlar:

- **Ezik sac:** yan yüzeyin kesitine içe doğru bir göçük (`dent`), kaput ve tavana bir kabarma (`heave`) eklenir;
  göçük yalnız içe doğrudur, böylece gövde çizilenden geniş olmaz.
- **İki yanı ayrı:** kabuğun kendisi simetriktir ama bölgeler her yarı için ayrı verilir (`side_regions(left)`; üst
  yama o sırada hangi yarının kurulduğunu `CUR` üzerinden öğrenir). Et şişlikleri, yarıklar, pas lekeleri ve sol
  yandaki küçük gözler bu yüzden iki yanda farklıdır. Orta ekseni kesen bölgeler (ağız, ön cam, kaput dikişi) iki
  yarıda aynı olmak zorundadır.
- **Ağız** burunda bir deliktir (`hole=True`, dudağı et); arkasındaki diş etleri ve boğaz `body_details`
  içindedir. Teker ağızları da yırtık kenarlı deliklerdir, dudakları ettir.
- **Et dolmuş aralıklar:** kapı, kaput ve bagaj kapağı çizgileri oluk değil, kabarık bir et dikişidir (`groove`,
  eksi derinlikle).

Charger'ın farları ızgaranın arkasında gizlidir: gövdede far camı yoktur, LampRig'deki `Headlight_L/R` kabukları
ızgaranın önünde duran ikişer yuvarlak disktir ve yalnız farlar yanınca görünür.

Fütüristik (`race-future`, `gen_race_future.py`) Kenney modelinin yerini alan özgün bir tasarımdır; gerçek bir
arabanın kopyası değildir. Ona özgü olanlar:

- **Koyu kanopi:** ön camdan kuyruğa uzanan cam, direkleri ve tavan kenarıyla tek parça koyu görünür. Bunun için yan
  camın çerçevesi ve tavandaki koyu bant, yamanın sınırına **istasyon istasyon** oturan bölgelerdir: yalnız malzeme
  değiştirirler (`level=None`) ve `step` büyük verilir ki sınır kenarına yeni nokta eklenmesin (eklenirse kenar
  şeridiyle arada çatlak açılır). Aradaki yuvarlatılmış kenar şeridi aynı malzemeyi `sh.seam.mat` ile alır.
- **Kabinin arkası:** kanopi kapıların arkasında iki düz omuz arasında bir sırta daralır. Sırtın yanağı yan camdan
  daha yatık tutulur; böylece yan yama ile üst yama arasındaki kenar tavan hizasından omuza sıçramadan, yavaşça iner.
- **Kendiliğinden ışıyan malzemeler:** `Accent` (marşpiyel çizgisi, jant halkası, nozulların içi) ve `Screen`
  (gösterge ekranı). Camı diğer arabalardan koyudur (alfa 0,80).
- **Boost alevleri** difüzördeki iki nozuldan çıkar; yerleri `CarFx.ExhaustLocations` içindeki `race-future`
  satırıyla eşleşir (nozullar taşınırsa o satır da değişir).

Formula (`race`, `gen_race.py`) da Kenney modelinin yerini alan özgün bir tasarımdır: günümüz tipi, açık tekerli,
tek kişilik bir yarış arabası. Ona özgü olanlar:

- **Açık tekerler:** teker yuvası yoktur. `Shell` yalnız üst gövdeyi kurar (burun, kokpit teknesi, yan podlar, hava
  kutusu ve motor kapağı, kuyruk). Kanatlar, halo, salıncaklar, aynalar `body_details` içindedir; taban, difüzör ve
  podların altındaki omurga `body_under` içindedir.
- **Tek üst yüzey:** üst yüzeyler tek bir yükseklik fonksiyonudur (`t_top`); alt güverte / kabin ayrımı ve kıvrım
  çizgisi yoktur (`Shell`'e alt güverte olarak sabit −1 verilir). Yan kesit, üstten görünüş hattının her noktasında
  bu yüzeyden hesaplanır (`section(u)`), bu yüzden burun, pod ve kuyruk aynı satırları kendiliğinden taşır.
- **Kokpit** üst yamada bir deliktir (`hole=True`); içi `body_interior`'dadır (tekne, omuzlar, kask, direksiyon).
  Camı yoktur.
- **Çarpışma kutusu** kanatlardan ölçülür: ön kanat arabanın tam genişliğindedir, böylece kutu tekerleri de örter
  (§8). Kanat daraltılırsa tekerler kutunun dışında kalır.
- **Lambalar:** gerçek bir formula arabasında far olmaz; oyun istediği için ön kanat uç plakalarının ön kenarında
  ince beyaz ve amber üniteler, kuyrukta yağmur lambası ve arka kanat uç plakalarında üst ucu amber (arka sinyal)
  kırmızı şeritler vardır. Ön
  lambalar arabanın ortasından 1,2 m'den ileride durmalıdır (§6); bu yüzden pod ağızlarına değil kanada konmuştur.
- **Kamera:** kaputu olmadığı için modelde `HoodCamera` adlı boş bir node vardır (hava kutusunun üstü, bu arabaların
  kamerasını taşıdığı yer).
- **Boost alevi** kuyruktaki egzoz borusundan çıkar (`CarFx.ExhaustLocations` içindeki `race` satırı).
- **Tekerler:** dördü aynı yarıçaptadır, arkalar yalnız daha geniştir (§4). Lastikler oluksuzdur; yanaklarındaki
  sarı çizgi yazı değil, düz bir halkadır.

Hatchback (`hatchback-sports`, `gen_hatchback_sports.py`) da Kenney modelinin yerini alan özgün bir tasarımdır:
günümüz tipi, beş kapılı, iki hacimli sportif bir kompakt (4,06 m; aks açıklığı 2,60 m): kısa ve alçak kaput, ön
tekerlerin üstünden başlayan ön cam, erken biten tavan, yatık bagaj kapağı, kısa kuyruk. Ona özgü olanlar:

- **Bagaj kapağı** üst yamadadır: arka cam kanopinin eğik arka yüzüdür, kuyruğun kesiti camın altındaki panelde ondan
  daha dik durur ve ikisi bir kenarda buluşur (`TAN`: kapağın eğimi; `QTAN`: yan camın öne yatık arka kenarı).
- **Işık çizgileri:** burundaki koyu bandın üst kenarındaki beyaz çizgi iki far ünitesinin arasında gider ve ünitelerin
  ışık kılavuzlarında sürer (bant üstündeki parça, `HL.build(rig, extra=...)` ile iki `Headlight` kabuğuna girer);
  stopların arasındaki kırmızı bant da `Brake` kabuklarına girer.
- **Egzoz:** difüzörün iki yanında birer boru vardır (`X_PIPE`, `Z_PIPE`); yerleri `CarFx.ExhaustLocations` içindeki
  `hatchback-sports` satırıyla eşleşir (borular taşınırsa o satır da değişir).

Delta (`lancia-delta-integrale`, `gen_lancia_delta_integrale.py`) geniş gövdeli son seridir (3,92 m; aks açıklığı
2,48 m; burun uzun, kuyruk kısa). Ona özgü olanlar:

- **Kabartmalar kesittedir:** üstten görünüş hattı (`Guide`) çıplak gövdedir (kapılar, far bandı, kuyruk paneli).
  Çamurluk kabartmaları ve iki tampon, kesit satırlarında **dışa doğru** (eksi) ötelemedir; kabartma bu ötelemenin
  rampasıyla başlar ve biter (`section(y, cabin, f, e)`: `f` kabartmanın payı). Üst kenarı (`Z_FL`) düzdür, önde
  kaput kenarının altından iner.
- **Kuyruk kesiti dik kalır:** bagaj kapağı üst yamadadır ve diktir (`TAN`). Kuyruğun kesiti, kenarının üstünde de
  kapaktan çok daha dik sürmelidir; kapak kadar yatarsa köşelerde kapakla kesişmez ve kenar tavana sıçrar.
- **Egzoz:** tek boru arabanın sağındadır (`X_PIPE`, `Z_PIPE`); yeri `CarFx.ExhaustLocations` içindeki
  `lancia-delta-integrale` satırıyla eşleşir. O satır yüksekliği modelin tepesine (tavan kanadının ucu) göre verir:
  kanat ya da boru taşınırsa satır da değişir.

Bir arabayı yeniden üretirken **oyunun ölçtüğü değerler değişmesin** (§8): aks yerleri, iz genişliği, teker
yarıçapı ve gövdenin sınır kutusu (genişlik ve uzunluk; aynalar ve tampon uçları dahil). Bunlar değişirse arabanın
çarpışma kutusu ve sürüşü de değişir. Üreticinin raporundaki `BODY BBOX` ve `WHEEL` satırları bu değerleri verir.

**Plaka modele konmaz, oyun takar:** her arabanın ön ve arka plakasını `Cars/CarPlate.cs` takar, yazısını oyuncu garajda yazar.
Modelde plakaya düz bir yer bırakılır (52 x 11,5 cm; lamba, ızgara ve hava girişinden uzak) ve yeni arabanın ön/arka plaka
yüksekliği `CarPlate.Heights` tablosuna eklenir. Öne ne kadar çıkacağını ve eğimini oyun gövdeden kendisi ölçer. Modele üstü
boş plaka çizilecekse aynı yere ve aynı boya gelsin; oyunun plakası onu örter.

**Yazı ve amblem yok:** gövdeye model adı, donanım rozeti ya da marka amblemi konmaz (ne kabartma yazı ne çıkartma).

Yaratık'ın farkları: camları kördür (opak `Glass`, iç mekân yok); göz, stop ve sinyal mercekleri kendiliğinden ışır
(`EyeLens`, `TailLens`, `TurnLens`: `cp.materials` içinde beşinci değer `(r, g, b, güç)` ışımadır); gözbebeği farın yanan
kabuğuna katılmaz, bu yüzden göz yanarken de görünür; gövdesinin
sınır kutusunu en dıştaki dikenler, azı dişleri ve kuyruk kemikleri belirler (`X_MAX`, `Y_MIN`, `Y_MAX`); kaput
kamerasının yeri modeldeki `HoodCamera` node'undan gelir (oyunun eski modelde ölçtüğü yer).

Ayrıntı düzeyi: araba başına yaklaşık 45–60 bin üçgen (gövde 25–40 bin, teker başına ~5 bin); Formula ~26 bin,
Yaratık 60 binin altında (8 malzeme, tek doku). Hasar, gövdenin her
köşe noktasını gezdiği için gövdeyi gereğinden yoğun yapmayın; tekerler hasar almaz.

### Kopabilen parçalar (panel)

Çarpışmada kopan parçalar gövdenin altında ayrı mesh nesneleridir; oyun onları addan tanır: `body_panel_bumper_front`,
`body_panel_bumper_rear`, `body_panel_bonnet`, `body_panel_boot` (bagaj kapağı, bagaj kapısı ya da motor kapağı),
`body_panel_door_L` / `_R`, `body_panel_rdoor_L` / `_R` (arka kapı), `body_panel_mirror_L` / `_R`, `body_panel_grille`, `body_panel_headlamp_L` / `_R`. Adı bir
panelin adıyla başlayan her nesne o panelle birlikte kopar (`body_panel_door_L_glass`, `body_panel_boot_lamps`). Paneller
`body`'nin altında, yeri (0, 0, 0) ve dönüşsüz durur. Bir modelde tek bir panel bile varsa oyun yalnız adlı panelleri
koparır; bu yüzden bir arabada ya hepsi ya da arabada gerçekten olmayanlar dışında hepsi bulunmalıdır.

Betikte nasıl işaretlenir:

- **Kabuktan kesilenler** (tampon, kaput, bagaj, kapı, ızgara): `sk.Panel(ad, side=..., top=..., seam=..., tags=...,
  per_side=..., sides=..., cavity=..., limit=..., cavity_mat=...)` listesi `sh.build(side_regions, top_regions, PANELS)`'e
  verilir; `sh.finish` onları ayrı nesne yapar (`sh.panel_objs`). `side` / `top` yamanın kendi düzlemindeki (yan: `(u, z)`,
  üst: `(x, y)`) bir dış hattır; ortası bu hattın içinde kalan üçgenler panele geçer. Hat **panel aralığının (`groove`) tam
  ortasından** çizilir: kesim oluğun dibinden geçer, araba bütünken hiçbir şey değişmez. Aralığı olmayan yere önce
  `sk.groove` ile aralık eklenir. `seam=(u0, u1)`: yuvarlatılmış kenarın o aralıktaki şeritleri (yanı ve üstü saran bagaj
  kapağı). `tags`: adı verilmiş bölgeler (ızgara). `per_side=True`: iki yarıdan `_L` ve `_R` (kapı); `sides="R"`: yalnız
  sağ yarıdan (tek taraftaki sürgülü kapı).
- **Kabuğunu kendisi kuran betik** (`sk.Shell` kullanmayan): yamalar için `sk.claim(patch, "side" / "top", PANELS)`,
  yuvarlatılmış kenar için `sk.claim_seam(tags, seam, PANELS)`, sonunda `PO = sk.cut_panels(skin, T, PANELS)`.
- **Kalınlık:** panel kendi yüzleri, 12 mm içeride koyu bir arka yüz (`PanelCavity`) ve aradaki boyalı kenardan oluşur.
  Kenar her sınırda vardır (camın deliği de), yüzü panelden dışarı bakar.
- **Kapının arkası açıktır:** `cavity=sk.Doorway()`. Kapı kopunca siyah levha değil kabin görünür: açıklığın eşiği, uçları ve iki
  kapı arasındaki direk kurulur; kapının üst kenarıyla kendi camı (`body_panel_<kapı>_glass`) arasındaki şerit de kapıya katılır,
  yoksa boşlukta asılı kalır. `rise=`: tabanı eşikten yüksek araçta (kamyonet) basamak; `toe=`: ön uç gösterge tablosunun arkasına
  yetişmiyorsa; `rim=`: "lying on each other" hatasında. `it.to_object("body_interior", ...)`'ten hemen önce `sk.open_sides(it)`
  kabinin yan duvarını kapı boyunca kaldırır (duvarın işini kapının arka yüzü görür).
- **Arkası (gövdede kalan), öteki parçalar:** `cavity=0.04` panelin 4 cm içerideki koyu kopyası, kenarı açıklığa birleşik (rengi
  `cavity_mat`, öntanım `PanelCavity`); `cavity=sk.Tub(floor, x, y0, y1, wall=...)` açıklıktan bir tabana inen duvarlar
  (motor bölmesi `EngineBay`, bagaj `BootLiner`); tabanın dış hattı `|x| ≤ x`, `y0 ≤ y ≤ y1` içinde tutulur ki teker
  yuvalarına ve kabine girmesin. `ledge="y"` (ya da `"xy"`): duvar önce düz içeri, sonra yatay, sonra aşağı iner; kapak
  kenarının altındaki farların üstünden geçer. Dik açıklık (ızgara, bagaj kapısı) için `sk.Box(at, wall=...)`: duvarlar
  araba boyunca `y = at`'teki dik bir arka duvara gider; `sk.Box(None, rim=...)` yalnız çerçevedir (kabine açılan kapı:
  arka duvar camın arkasında görünürdü). Boşluğun ağız duvarı derisinin altına 3 mm eğik girer, panelin kenarıyla aynı
  düzlemde durmaz.
- **Üçgen tasarrufu:** panelin arka yüzü ve gövdedeki kopya `limit` derecesinden (öntanım 30) düz yerlerde birleşir;
  ağız duvarının dibi en çok 20 cm'de ya da 15 derecelik dönüşte bir köşe tutar. Bütçe sıkışırsa düz kapılara
  `limit=40` verilir.
- **Motor:** `cp.engine(geo, alt köşe, üst köşe, layout=..., lid=PO["body_panel_bonnet"], axle=...)` motor bölmesine
  gerçek boyutta bir motor ve şanzıman koyar (bölmeyle birlikte 2000–5000 üçgen). Boyut kutudan değil, motor türünden
  gelir (`engine_size`): sıra motor silindir başına 9–11 cm, V8 0,80 × 0,72, V12 0,92 m, boxer 0,85 geniş, 126'nın
  ikizi 0,50. Şanzıman: enine motorda sürücü tarafında (+X), boyuna motorda arkada (tünele iner), arka ve orta motorda
  transaxle. Kutu (`alt köşe`, `üst köşe`) bölmenin tamamıdır; alt z bölme tabanıdır: motor oradan kesilir, altı
  görünmeden aşağı iner. `lid` verilirse bölme kapağın altından ışınla ölçülür, her şey kapağın 3,5 cm altında, teker,
  çamurluk, far ve kabinin dışında kalır. Önce `sump` yüksekliği denenir, sonra motor 3 cm adımlarla iner, en son
  küçültülür; `ENGINE` satırı gerçek ölçüyü ve küçültmeyi (`scaled to`) yazar, `BAY` satırı konan parçaları. Bölme
  hiçbir gerçek motoru almıyorsa `fallback=(alt, üst)` eski davranışla kutuyu dolduran motor çizer (126p).
  `fill=True` ön bölmeyi doldurur: radyatör ve fan kovanı, amortisör kuleleri, akü, sigorta kutusu, hava kutusu ve
  borusu, fren servosu, cam suyu ve su depoları, kablo demeti, ısı kalkanı. `radiator="thin"` fansız ince radyatör,
  `False` hiç. Motor bloğu `cp.finish`'ten hemen önce kurulur (bölme ölçülürken çamurluk astarı ve tekerler hazır
  olsun). `check()` motorun başka bir nesneyi kesmediğini ve kapağa 2 cm'den yaklaşmadığını denetler (`ENGINECHECK`).
  Kapak kopunca oyun mesafesinden okunmalı: silindirler sayılır (bobin ya da buji kabloları, emme kolları, egzoz
  manifoldu borusu her silindire bir tane), metaller orta tonda, külbütör kapağı renkli. Biçimler:
  - `inline`: tek kapak, yağ kapağı; `v`: iki sıra, iki kapak, vadide plenum; `intake="cleaner"` yuvarlak parlak hava
    filtresi ve buji kabloları, `"trumpets"` yarış motorunun açık boğazları (her silindire bir).
  - `flat` + `aircooled`: dik fan ve kovanı, iki yanda kanatlı silindirler; `twin`: iki kanatlı silindir, yuvarlak fan
    kovanı.
  - `electric`: kaburgalı motor gövdesi, invertör kutusu, kalın turuncu kablolar, soğutma hortumları; `heart`: organik
    (malzemesi `mats` ile).
  - `diesel`: dökme demir blok, enjektörler ve boruları; `turbo`: salyangoz ve intercooler borusu.
  - Öndeki motorda kayış ucu (krank kasnağı, kayış, alternatör) ve radyatöre üst ve alt hortum.

  `cover=` kapak rengini verir (`"red"`, `"blue"`, `"silver"`, `"black"`, `"orange"`, malzeme adı ya da renk). Yazı,
  logo, rozet konmaz. Motor `body_engine` nesnesidir, panel değildir.
- **Far ünitesi:** `hl.Unit(..., panel="body_panel_headlamp_{s}")`; gövdeye ünitenin yerine koyu bir çanak için
  `HL.cavity(skin)` (`sh.build`'den sonra, `sh.finish`'ten önce). Bagaj kapağındaki stop ünitesi
  `tl.Unit(..., panel="body_panel_boot_lamps")` ile kapakla birlikte kopar.
- **Ayna, kapı kolu, ızgara çubukları:** ayna ayrı bir `Geo`'da kurulur ve `cp.side_pair(geo, "body_panel_mirror", body)`
  ile iki nesne olur; panele ait başka parçalar `cp.merge_into(sh.panel_objs[ad], geo, mirror=...)` ile eklenir.
- **Denetim:** `cp.finish(..., panels=cp.PANELS)` (dört kapılıda `cp.PANELS4`; arabada olmayan parça listeden çıkarılır).
  Günlükte her panel için `PANEL` (kesim) ve `PANELCHECK` (üçgen, boyut, açık kenar) satırı çıkar; eksik panel, gövdeyle
  üst üste binen yüz ve bir far / stop ünitesinin içinden geçen boşluk yüzeyi `CHECK ERROR` verir (panel olan bir
  lambada yalnız camı ve gövdesi sınanır; boyalı kenarı kendi boşluğunun ağzında durur). Far ünitesi panellerinin açık
  kenarları ünitenin çanağıdır (camı ayrı nesne), kesimden gelmez.
- **z-fighting düzeltmesi** (`realcar_zfix`) bir yüzü toplamda en çok 2 cm oynatır; daha fazlası gerekiyorsa yüz
  yerinde kalır ve günlüğe yazılır.

## Lastik dokusu
Lastiğe UV ya da doku konmaz; diş ve yanak oyunda sarılır (`CarTyre.shader`, `CarVisuals.Tyres.cs`). Modelde yalnız malzeme adı `Tire` olsun.
- Dokular `ArtSource/Tyres/gen_tyres.py` ile çizilir, `Assets/_Game/Resources/Tyres/`'e yazılır. Renk değil veridir: R, G eğim, B parlaklık / 2, A yükseklik.
- Türler: yol, spor, touring, klasik, arazi, slick. Yeni araba yol lastiği alır; başkası isteniyorsa `ModelTyres` tablosuna FBX adı yazılır.
- Modelde kesili oluk varsa çizilmiş oluk üstüne oturur: üç oluk 0 ve ±0,38'de, dört oluk ±0,15 ve ±0,46'da (yarım genişliğin oranı).
- Takozlu lastik (`tyre=dict(blocks=<derinlik>)`): yuvarlak gövde, omuzda yanağa sarkan 20 keskin takoz (`carwheels.py` `_lug_tyre`; garajınki `KitWheels.OffRoadTyre`).
  Takozu yarıçapı adım adım oynatarak yapma: dalgalı, boğumlu durur. Çizim takozların yerini ağdan kendisi bulur.
- Dönerken desen `_Smear` ile bulanır (`WheelBlur.cs`), yoksa geri dönüyor gibi titrer. Lastiğe yazı, marka konmaz.

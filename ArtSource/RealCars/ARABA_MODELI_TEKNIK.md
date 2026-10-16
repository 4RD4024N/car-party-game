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
| `ArtSource/RealCars/export_realcar.py` | Blender'dan FBX dışa aktarır |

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
  Kendi adını taşıyan bir model de `PrototypeBuilder.CarModels.cs`'teki `RealCarFor` tablosuyla bir Kenney modelinin
  yerini alır (aynı sıra; oyunda kendi adıyla görünür; `TuningFor`'da kendi adıyla ayarı yoksa yerini aldığı modelin
  ayarıyla sürülür). Şu anki eşleme: `sedan` → `mercedes-w124`, `hatchback-sports` → `lancia-delta-integrale`, `race-future` → `lamborghini-countach`, `suv` → `lada-niva`,
  `van` → `mitsubishi-l300`.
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
│   ├── body_hood ...   kaput, iç mekân, detaylar, camlar...
├── wheel-front-left    sol ön teker
├── wheel-front-right   sağ ön teker
├── wheel-back-left     sol arka teker
├── wheel-back-right    sağ arka teker
└── LampRig             lambalar (bkz. §6)
    ├── Headlight_L     Headlight_R
    ├── Brake_L         Brake_R
    ├── TurnFront_L     TurnFront_R
    └── TurnRear_L      TurnRear_R     (isteğe bağlı)
```

- **Tekerler ve LampRig dışındaki her şey gövdedir.** Oyun gövdeyi "tekerlerin altında olmayan bütün mesh'ler"
  diye tanır. Yani `body` adı yalnızca bir düzen kuralıdır: gövde parçaları başka adlarla da kökün altında
  durabilir. Teker node'larının altına gövde parçası koymayın; teker gibi döner.
- Node adları **birebir** yazılmalıdır (büyük/küçük harf ve tire dahil). Teker ve lamba adlarını oyun adıyla arar.
- Sol ve sağ, arabanın kendi soluna ve sağına göredir (sürücü koltuğundan bakınca).
- Modelde collider bırakmayın; oyun hepsini siler, arabanın kendi fizik kutusu vardır (§8).
- Kamera, ışık ve animasyon dışa aktarılmaz, içe aktarıcı da almaz.

## 4. Tekerler

- Her teker node'unun **pivotu tekerin tam ortasında** olmalıdır. Oyun tekeri node'un kendi noktası etrafında
  döndürür. Pivot başka bir yerdeyse teker döndükçe bir çember çizer.
- **Aks X ekseni boyuncadır.** Teker kendi X'i etrafında döner (yuvarlanma), Y'si etrafında döner (direksiyon,
  yalnız ön tekerler). Teker node'u dönüşsüz (0, 0, 0) olsun ki ekseni arabanınkiyle aynı olsun.
- Jant, lastik, kaliper vb. tekerle dönmesi gereken parçalar teker node'unun **altında** olsun.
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

## 6. Lambalar (LampRig)

Lambalar, gövdedeki camların/lenslerin **ayrı birer kopyasıdır**. Oyun bu kopyalara parlama malzemesi verir ve
lamba yanınca onları gösterir, sönünce gizler. Gövdedeki asıl lens hep yerinde kalır. Lamba node'larını gövdenin
lens parçası olarak kullanmayın, yoksa lamba sönünce lens de kaybolur.

| Node | Görev | Renk (oyun verir) |
|---|---|---|
| `Headlight_L`, `Headlight_R` | Farlar; far ışığı da bunların ortasından öne doğru çıkar | beyaz |
| `Brake_L`, `Brake_R` | Stop/arka lambalar; fren yapınca parlak, farlar açıkken sönük | kırmızı |
| `TurnFront_L`, `TurnFront_R` | Ön sinyaller | amber |
| `TurnRear_L`, `TurnRear_R` | Arka sinyaller. **İsteğe bağlı:** yoksa arka sinyal stop lambasında amber yanıp söner | amber |

- Her lamba node'u kendi mesh'ine sahip olmalıdır (MeshFilter ve MeshRenderer). Oyun lambanın yerini mesh'in sınır
  kutusunun ortasından bulur.
- Lamba mesh'i, altındaki lensin birkaç milimetre dışında (lensin normali yönünde) durmalıdır; tam üstünde olursa
  titreşir (z-fighting).
- Lamba mesh'lerinde UV gerekmez; malzemeyi oyun verir, modelin verdiği malzeme kullanılmaz.
- Sol ve sağ lamba, oyunda arabanın üstündeki gerçek konumlarından ayrılır. Ad ters verilse bile lamba doğru tarafta
  yanar, ama adları doğru vermek esastır.
- Lambalar gövdenin içinde durur: gövde virajda yattığında onunla yatar, çarpışmada gövdeyle birlikte göçer, göçen
  lamba titreyip söner.
- Oyunun açılış tanıtımında LampRig gizlenir.

`Car Party → Check Models` lambaların yerini denetler. Sınırlar arabanın kendi koordinatlarındadır, metre:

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

## 8. Oyunun modelden ölçtükleri (fizik)

Gerçekçi bir model kendi şasisini getirir. Oyun, model yerine yerleştirildikten sonra şunları ölçer
(`FitModel`):

| Ölçülen | Nasıl |
|---|---|
| Çarpışma kutusu (hull) | Gövdenin (tekerler hariç) sınır kutusunun genişliği ve uzunluğu, her yandan 0,1 m içeride; yüksekliği her arabada sabit: yerden 0,30 m ile 1,00 m arası |
| Teker bağlantı noktaları | Her tekerin ortasının tam üstünde, yerden 0,45 m yükseklikte |
| Teker yarıçapı | Dört tekerin ortalaması |
| Duruş yüksekliği | Model, tekerlerinin altı yere değecek şekilde yerleştirilir |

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
dönüştür. Bu yüzden iç içe bir node'a kasıtlı olarak tam bu dönüşü vermeyin.

Betik kullanılmadan, başka bir araçla hazırlanan bir modelin de bu belgedeki kurallara uyması yeterlidir.

## 10. Modeli oyuna eklemek

Her durumda son adım aynıdır: Unity'de **`Car Party → Rebuild Cars`**. Bu komut kütüphaneyi yeniden kurar, sürüş
ayarlarını uygular, lambaları bağlar ve prefab/sahnedeki gövdeleri yeniler. Sonra **`Car Party → Check Models`**
modelleri ve lambaları denetler; hatalar Console'da `[CarParty]` ile başlar.

**a) Kenney modelinin yerine:** FBX'i §1'deki adla koyun, `Rebuild Cars` çalıştırın. Sıra ve sürüş ayarı değişmez.

**b) Yeni bir model:** `PrototypeBuilder.CarModels.cs` içinde:

1. `CarModels` listesinin **sonuna** `("<ad>", "<oyunda görünen ad>")` ekleyin. Sona ekleyin: araya eklenen model,
   oyuncuların kaydedilmiş araba seçimini kaydırır.
2. `TuningFor` içine `"<ad>" => new CarTuning { ... }` ile sürüş ve ses ayarını ekleyin. Eklenmezse model temel
   arabanın ayarlarıyla sürülür.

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
- [ ] Her teker pivotu tekerin ortasında, aks X boyunca, dönen parçalar teker altında
- [ ] Dört teker aynı yarıçapta
- [ ] Boyanacak malzemenin adı `CarPaint` ile başlıyor; boyanmayacak parçaların kendi malzemesi var
- [ ] `LampRig` altında `Headlight_L/R`, `Brake_L/R`, `TurnFront_L/R` (ve varsa `TurnRear_L/R`); her biri ayrı bir
      kabuk mesh'i, lensin birkaç mm dışında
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

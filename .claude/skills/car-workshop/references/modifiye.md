# Modifiye (tuning) parçaları

Kapsam: yalnız **dış kozmetik**. Parça sürüşü, çarpışma kutusunu, hızı değiştirmez; çok oyunculuda kimseye avantaj vermez.

## Sistem nasıl çalışıyor
Parça bir dosyadır, ekleyince **kod yazılmaz**:

```
Assets/_Game/Art/RealCars/<araba>/parts/<yuva>-<varyant>.fbx      örnek: s13-coupe/parts/bonnet-vented.fbx
```
Dosya klasöre konunca (ya da silinince) editör araba kütüphanesini kendisi yeniler, parça o arabanın garajında görünür. Günlükte
`[CarParty] Part ...: replaces / adds ...` satırı ne yaptığını söyler; ad ya da düzen yanlışsa hata yazar ve parçayı almaz.

- Seçim **adla** saklanır ve gönderilir (`bonnet-vented,exhaust-twin`), sıra numarasıyla değil: parça eklemek, çıkarmak, sıralamak
  kimsenin kaydını bozmaz. Bilinmeyen ad stok parçada kalır. Bu yüzden yayınlanmış bir parçanın **dosya adını değiştirme**.
- Her araba kendi seçimini hatırlar; kayıtlı görünümler (preset) parçaları da tutar.
- Parça, gövde kurulurken takılır: boya, kir, göçme, kopma, lamba ve egzoz alevi ek iş istemeden çalışır.
- Çarpışma kutusu ve sürüş hep **stok** modelden gelir (`StockPoints`); geniş parça kimseye avantaj vermez.
- Kod: `CarParts.cs` (yuva tablosu, seçim), `CarVisuals.Parts.cs` (takma), `PrototypeBuilder.CarParts.cs` (klasörü tarama),
  `CarPartsTests.cs` (her parçayı her arabada takıp söker).

**Yeni yuva** (ör. difüzör): `CarParts.cs` içinde enum'un **sonuna** bir değer, tabloya bir satır; `tr.json` ve `en.json`'a `part.<yuva>`.
Garaj iğnesi ve sekmesi tablodan çıkar.

**Gövde yuvası (`body`)**: arabanın arkasını toptan değiştirir (L300 pikap, `gen_mitsubishi_l300_parts.py`). Bunun için stok üreticide gövde
bir derzden ikiye ayrılır: `body` önde kalır, arkası `body_rear`, `body_details_rear`, `body_interior_rear`, `body_under_rear` olur. Ayrım, kapı
derzi gibi zaten aralık olan yerden geçer; iki yarı aynı kabuğun normallerini taşıdığı için stok araçta görünmez. Yeni gövdenin kapakları stok
panellerin adını alır (yan kapak `body_panel_rdoor_L`): kopma ve onarma kendiliğinden çalışır. Sığmayan yuvalar `Without_` ile kapatılır. Kendi
gövde ağını adıyla arayan kod `CarVisuals.IsShell` kullanır, `"body"` diye karşılaştırmaz. Çarpışma kutusu ve sürüş yine stoktandır.

**Ad metni**: `part.<yuva>.<varyant>` (tr ve en). Yazılmazsa varyant adı olduğu gibi gösterilir.

Her arabaya uyan, koddan üretilenler ayrı durur (`CarKit`): jant biçimi, lastik, neon, anten süsü. Eski koddan çizilen spoyler, ön ek
ve yan etek kaldırıldı; onların yerine arabaya özel parça yapılır. Jantlar arabaya özel **değildir**, bkz. "Modellenmiş jantlar".

## Dosyanın içi
Kök boş nesne → `body` (ve lambası varsa `LampRig`) → parçanın node'ları. Arabanın **kendi koordinatında**, yeri (0,0,0), dönüşsüz.

| Node adı | Ne olur |
|---|---|
| Arabadakiyle **aynı** (`body_panel_bonnet`) | Stok olanı çıkarır, yerine geçer; kopma ve iç kısım çalışmaya devam eder |
| Bir panel adıyla **başlar** (`body_panel_bumper_front_lip`) | Eklenir, o panelle birlikte kopar |
| Başka (`body_skirt_L`) | Eklenir, gövdede kalır |
| Arabadakiyle aynı adlı **boş** nesne | Stok olanı çıkarır, yerine bir şey koymaz ("Spoylersiz") |
| `ExhaustMouth1`, `2`... ve `ExhaustMouth1_aim`... (boş) | Egzoz ağızları: alev, duman ve patlama buradan çıkar (aşağıda "Egzoz") |
| `Without_<yuva>` (boş), ör. `Without_lip` | Bu parça takılıyken o yuvaya yer yok: kendi dudağı olan tamponda ayrı dudak takılmaz ve garajda görünmez |

- Değişebilsin istenen şey stok arabada **ayrı node** olmalı (`body_exhaust`, `body_panel_boot_spoiler`). Eski arabaların çoğunda egzoz ve
  spoyler `body_details` içindedir: o arabaya egzoz ya da spoyler yapmadan önce `gen_<araba>.py`'de ayrı node'a çıkarıp yeniden üret.
- Lambalı parça (far, stop) kendi `LampRig` kabuklarını getirir; adlar aynı, stok kabuklar çıkar.
- Malzeme adları arabanınkiyle aynı: atlaslı arabada `CarPaint`, `Trim_Atlas`, `LampDark`; eski arabada kendi adları (`Trim`, `Chrome`,
  `GrilleDark`...). Oyun adı tutan malzemeyi arabanınkiyle değiştirir, parça
  ek malzeme ve doku getirmez. Adı tutmayan olduğu gibi çizilir ve uyarı verir.
- **Petek / delikli ızgara** `LampMesh` malzemesidir: atlasın alfa kanalında delikleri olan karo, alfa kırpmayla çizilir (ayarını
  `RealCarPostprocessor` bu adı görünce yapar). Teli 1,5-2 cm içeride, arkasını 6-11 cm derin ve dolu yap: koyu duvarlar, tabanda
  `core` karosu (radyatör). `mouth(..., mesh=.016)` hepsini kurar; `ATLAS.mesh_uv` gözleri her yüzde gerçek boyda tutar.
- Yatık siyah yüzeyler (dudak üstü, panjur içi) `LampDark` olsun; `Trim` gökyüzü parlamasıyla griye döner.

## Egzoz: ağız sayısı, yeri, çapı, yönü
Efektler egzozu **modeldeki işaretlerden** okur; hiçbir yerde koda ya da ayara yazılmaz. Her ağız için iki boş nesne vardır:

| Nesne | Ne söyler |
|---|---|
| `ExhaustMouth<n>` | Ağzın tam ortası (n: 1, 2, 3...) |
| `ExhaustMouth<n>_aim` | Gazın gittiği yönde, ağızdan **borunun yarıçapı kadar** uzakta: yönü ve çapı birlikte verir |

- Elle koyma: parçada `pipes(h, [(x, y, z, yarıçap, boy[, yön]), ...])` boruyu ve işaretleri birlikte kurar; stok arabada ya da kendi çizdiğin
  boruda her ağız için `cp.exhaust_mouth(n, (x, y, z), yarıçap, body[, yön])`.
- Kaç ağız varsa o kadar alev çıkar. Parça takılınca stok işaretlerin **hepsi** gider, parçanınkiler gelir: iki uçtan bire, birden dörde geçiş sorunsuzdur.
- Alevin, dumanın boyu çapa göre ölçeklenir (3,6 cm yarıçap = 1; 0,7 ile 1,6 arası). Yandan ya da yukarı çıkan boruda `yön` ver: (1, 0, 0) sola.
- Üçüncü ağızdan sonra parçacıklar paylaşılır, dört uç iki uçtan pahalı değildir. Yuvarlak olmayan ağızda yarıçap yerine yarı genişlikle
  yarı yüksekliğin arası bir değer ver. Dört gerçek uçtan fazlasını işaretleme.
- Sahte uç (tampondaki süs) işaretlenmez. Egzozsuz (elektrikli) arabada işaret de olmaz.
- Kendi boruları olan arka tampon işaretlerini kendisi getirir ve `Without_exhaust` taşır.
- Kim okuyor: `CarVisuals.ExhaustMouths` (tek okuyucu) → `CarFx` (nitro alevi, kıvılcım, rölanti dumanı) ve `CarFx.ExhaustAt` (Dyno'daki
  patlama). **Yeni bir egzoz efekti yazarken `CarFx.ExhaustCount` / `ExhaustAt` kullan**, arabanın arkasına sabit uzaklık yazma.
- Denetim: `exhaust-*` parçada işaret yoksa betik `PART ERROR`, editör `[CarParty]` hatası verir ve parçayı almaz; işaret borudan 6 cm'den uzaksa
  ya da `_aim` yoksa da. `car_shots.py --mouths` ağızları gösterir, `CarPartsTests` takıp çıkarınca doğru ağızların kaldığını dener.

## Turbo ve süperşarj (`engine-turbo`, `engine-supercharger`)
Oynanabilen her arabada vardır; tek betikten çıkar: `gen_induction_parts.py -- <araba>.blend <parts klasörü>`. İkisi de **kapağın altındadır**, kapaktan
hiçbir şey çıkmaz. Yerini ve boyunu `fit()` bulur: kapağın 2 cm altı, kapak açıkken en çok göründüğü yer, dış yüzeyi ve tekeri delmeden. `CARS` tablosuna
yalnız motoru arkada olan (`REAR`) ya da bölmesi sığ olan (`turn=90`) araba yazılır. Günlükteki `FIT` satırı ne kadarının göründüğünü söyler.
Node `body_inner_front_turbo` / `_blower` (arkada `body_inner_rear_`): oyun kapak açılınca ya da kopunca çizer. Garajda MOTOR seçilince kapağı `CarLid`
açar. Güç vermez, yalnız sesi değiştirir (`CarAudio` → `EngineSynth`: `TurboVoice.Open`, `Supercharged`). Atlas kullanmaz, kendi `Trim_Palette`'ini getirir.

## Parça üretme
Ortak takım `ArtSource/RealCars/cartuning.py`. Her parça `@part("<yuva>-<varyant>")` ile işaretli bir fonksiyondur, betik `export()` ile
biter. Arabaya iki yoldan ulaşılır:

| | **Her araba** (`from_blend`) | **Izgarayla kurulmuş araba** (`borrow`) |
|---|---|---|
| Kaynak | Arabanın `.blend`'i | Üreticisi (`gen_<araba>.py`, `cargrid.Skin`) |
| Başlangıç | `gen_parts_template.py`'yi `gen_<araba>_parts.py` diye kopyala | `gen_s13_parts.py` düzeni |
| Yapılabilen | Stok paneli bükme (`car.panel(...).bend(...)`: kubbe, çıkıntı), üstüne ekleme (etek, dudak, spoyler, egzoz) | Ayrıca paneli baştan kesme: yeni ağızlar, tekere uzanan tampon |
| Yer bulma | `car.side`, `car.front`, `car.rear`, `car.height`, `car.wheels` | Ayrıca satır ve sütunlar (`CI`, `RI`) |

```
blender -b --python gen_parts_template.py -- <araba>.blend <FBX klasörü> [<parça> ...]      # her araba
blender -b --python gen_<araba>_parts.py -- ../../Assets/_Game/Art/RealCars/<araba>/parts [<parça> ...]
```
Günlükte `PARTS OK` ara; `PART ERROR` arabada olmayan malzemeyi, rengi ve yere 8 cm'den alçak ineni söyler. Oyundaki gibi görmek için:
```
python3 .claude/skills/car-workshop/scripts/car_shots.py <klasör> <araba>+<parça>+<parça> --dent
```
Eski bir arabaya bambaşka ağızlı tampon gerekiyorsa stok paneli bükmek yetmez: paneli, stok derzini izleyen kendi küçük ızgarasıyla kur
ve arkasını `PanelCavity` ile kapat.

**Tampon gibi biçimi değişen parça (ızgaralı araba):** `with Reshaped(skin, move):` kabuğun noktalarını geçici olarak oynatır (satır, sütun,
nokta → yeni nokta) ve normalleri yeniden hesaplar; panel sonra her zamanki gibi `skin.skin_part` ile kesilir. Komşu panelle **derz
paylaşan** kenarda oynatma sıfıra inmeli; komşunun üstünü örten yerde ise onun dışında kalmalı. `punched` hücreleri çıkarır, `mouth`
yuvarlatılmış ağzı, koyu duvarını ve tabanını koyar. Ağız genişse arkasına bir de koyu kutu koy: kavisli yüzeyde duvarla taban arasında
aralık kalıyor. Egzoz penceresine kalın ve çift egzoz da sığmalı. FBX Blender'a geri alınınca yatık durur; bakmak için
`PARTS_BLEND=<dosya>` ile `.blend` olarak kaydettir.

## Önce gerçek parçayı bul ve resmi oku
Her arabanın, her takımın parçası farklıdır. **Biçimi bu dosyadan değil resimden çıkar**; buradaki örnekler ne aranacağını gösterir, ne
yapılacağını değil. Betiğe dokunmadan önce:

1. **O arabaya özel** gerçek parçayı ara: araba kodu + parça + istenen tarz (ör. "E30 rear bumper drift"). Parça satan sitelerin takılı
   araba fotoğrafları en iyisi; arama özetine değil **fotoğrafın kendisine** bak, büyüt.
2. **Aynı parçanın** en az üç açısını topla: önden ya da arkadan çapraz, **tam yan**, alçaktan. Farklı takımların resimlerini karıştırma.
   Bir de **stok** hâlinin resmini yanına koy: fark, parçanın kendisidir. Kullanıcı fotoğraf attıysa ölçüt odur.
3. Resme bakıp şunları **yaz**, sonra modelle. Görmediğine "görünmüyor" de ve başka resim ara; tahminle doldurma:
   - **Sınır:** parça nerede başlıyor, nerede bitiyor? Stok derzde mi kalıyor, komşu panelin **üstüne mi çıkıyor**, tekere kadar mı gidiyor?
     Derz çizgisini kenarından kenarına gözünle izle; gölge, kıvrım ya da renk değişimi derz değildir.
   - **Kesit:** yandan bakınca yüzey nerede dışarı, nerede içeri dönüyor? Alt kenar dik mi, dışa mı açılıyor, içe mi toplanıyor?
   - **Alt kenar:** yerden ne kadar yukarıda (teker yarıçapıyla kıyasla), düz mü, kademeli mi; yan etekle aynı hizada mı?
   - **Açıklıklar:** kaç tane, biçimleri, birbirine ve tampona göre boyları; içlerinde ne görünüyor (intercooler, petek, boşluk)?
   - **Üstündekiler:** plaka hangi yüzde, sinyal, sis farı, egzoz yeri, kanatçık, vida, çıta? Stoktan ne kaldırılmış?
   - **Malzeme:** neresi gövde rengi, neresi siyah plastik, neresi delikli?
4. Fotoğrafın **perspektifine** dikkat et (SKILL.md, "Referans"): yakından çekilmiş tampon ve kaput olduğundan bombeli ve büyük görünür.
   Bombeyi ve ölçüyü arabanın kendi yüzeyine ve ikinci bir açıya göre ver.
5. Önce **kaba hâlini** yap (sınır, kesit, alt kenar), fotoğrafla karşılaştır; açıklık ve ayrıntıya ondan sonra geç.
6. Bitince **aynı açıdan ve uzaklıktan** kare alıp (`car_shots.py --cam`) fotoğrafın yanına koy ve listeyi tek tek karşılaştır.

Marka, logo, çıkartma kopyalanmaz; biçim dili alınır. Resimler birbirini tutmuyorsa ya da kullanıcının istediği tarz belli değilse iki
resim gösterip sor.

### Tampon: her arabada geçerli olanlar
- Stok parçanın sınırını yeni parçanın sınırı **sayma**: kimi tampon stok derzde biter, kimi çamurluğu örtüp tekere kadar gider. Resim söyler.
- Komşusunun üstüne çıkan yer ondan birkaç mm dışarıda durur ve kendi kenarı vardır; altta kalan panel delip çıkmaz.
- Nerede biterse bitsin kenarı kapalıdır: boş tamponun içi görünmez.
- **Plaka** düz ve kendine ait bir yüzde durur; iki yüzün birleştiği hattın ya da keskin kıvrımın üstüne gelmez.
- Dolgun mu ince mi, keskin mi yumuşak mı olacağı **tasarım tercihidir**, kural değildir; resme ve kullanıcının isteğine göre seç.

### Örnek: S13 drift takımının resimlerinden okunan
İlk denemede resim yanlış okunmuş, tampon stok derzde kesilip kutu gibi kalmıştı. Doğru okuma şuydu (**yalnız o takım için**):
- Üst yarı stok derzde bitiyor; alt yarı çamurluğu örtüp teker yuvasının kenarına uzanıyor, üst kenarı yan şerit hizasında.
- Alt kenar yuvadan yuvaya tek çizgi, yan etekle aynı hizada, en altta etek gibi dışa açılıyor.
- Arkada egzoz için yuvarlak köşeli pencere var, alt kenar kesilmemiş. Yan siyah şerit tampona devam etmiyor.

**Hazır takım:** `K = ct.Kit(C, car)` ızgaralı her arabada çalışır: `intake` (ağız, petek ya da çubuk), `blade` (splitter), `skirts`, `flares` (çamurluk bandı),
`vented_bonnet`, `lid_lip`, `repaint` (stok panelin bir rengini boyaya ya da başka renge çevirir), `lowered` (yuvadan yuvaya giden stok tamponu alçaltır). Önce
buraya bak, arabanın dosyasında yalnız ölçüler kalsın. Örnekler: gen_golf_mk5_parts.py, gen_porsche_992_parts.py, gen_saloon_80s_parts.py.

Bu biçimin ızgaralı arabada hazırı var: `aero(skin, derz, yuva, iç, orta kesit, yan kesit)` noktaları oynatır, `over_wing()` örtülen çamurluk
hücrelerini verir, `foot()` alt kenarı ve yuva kenarını içe kapatır. Başka biçimli tamponda `Reshaped`'e kendi `move`'unu yaz.
`foot_z` alt kenarın yüksekliği, `flare` eteğin boyu, `proud`
çamurluktan payı; `Reshaped(..., creases=...)` yeni keskin hat ekler. Yan kesit, çamurluğun kendi kesitinin dışında kalmalı; yoksa
çamurluk tamponu deler.

## Parçanın oturması
1. Parça, arabanın kendi yüzeyinden başlar: ızgaralı arabada **aynı ızgara hücreleri**, eskide stok panelin kendi mesh'i (`car.panel`). Kenarı derzin ortasındadır.
2. Kabuktan ayrılan yerleri (güç kubbesi, hava girişi) hücreleri iterek kur; sınır sırası yerinde kalsın ki derz bozulmasın.
3. Derz payı, kalınlık, arka yüz stokla aynı: 7 mm, 14 mm, seyreltilmiş arka yüz.
4. Her varyantı **stok komşularıyla** ve birbiriyle dene: geniş çamurluk + stok tampon, geniş çamurluk + yan etek boşluk bırakmamalı.
5. Tekerle kontrol: ön teker tam kırıkken ve süspansiyon basıkken parçaya girmesin. Yere 8 cm'den alçak inme; kaldırım ve rampada gömülür.
6. Kaput çıkıntısı kaput/kokpit kamerasını (`HoodCamera`) kapatmasın.

## Yuvalar ve varyant fikirleri
Öncelik sırasıyla. Bütçe üçgen sayısıdır, orta boy araba içindir; stok parçanın iki katını geçme.

| Yuva | Varyantlar | Bütçe |
|---|---|---|
| Ön tampon `body_panel_bumper_front` | stok, sokak (büyük ağız), drift (açık ağız + intercooler görünür), yarış (dudaklı) | 2000 |
| Arka tampon `body_panel_bumper_rear` | stok, difüzörlü, kısa kesim (altı açık, demir görünür) | 1200 |
| Kaput `body_panel_bonnet` | stok, havalandırmalı, güç kubbesi, hava kepçesi, karbon (yalnız malzeme) | 1600 |
| Yan etek `body_skirt_L/R` | düz, kanatçıklı, kesik uçlu | 400 / yan |
| Bagaj ve spoyler `body_panel_boot`, `..._spoiler` | stok, ördek kuyruk, alçak kanat, GT kanadı, spoylersiz | 600 |
| Egzoz ucu | tek, çift, kalın tek ("kutu"), yandan çıkış, ortadan çift | 250 |
| Çamurluk `body_fender_*` | stok, dudaklı, perçinli geniş (jant ofsetiyle birlikte) | 600 / köşe |
| Izgara `body_panel_grille` | stok, petek, çubuksuz | 400 |
| Far / stop | stok, füme, projektörlü; açılır kapanır farlı arabada "uykulu" | stok kadar |
| Ayna `body_panel_mirror_*` | stok, yarış (küçük), karbon | 170 |
| Tavan | düz, hava kepçesi, portbagaj, cam tavan, tavan spoyleri | 400 |
| Ön dudak `..._bumper_front_lip` | sokak, kanatçıklı (canard) | 300 |

Ucuz ama çok fark eden, aklına gelmeyebilecekler:
- **Duruş**: yükseklik, kamber, jant ofseti (yalnız görsel; tekerin fizik yeri değişmez)
- **Kaliper rengi**, jant dudağı rengi, beyaz lastik yazısı
- **Cam filmi** (açık / orta / koyu; sürücünün görüşü karanlık haritada kapanmasın), ön cam üstü güneş bandı
- **İki renk**: tavan / kaput / ayna / spoyler ayrı boya ya da karbon. Parça ayrı node olduğu için yalnız malzeme ister
- **Şerit ve numara** (kapı numarası, yarış şeridi): gerçek marka çıkartması konmaz, oyunun kendi uydurma sponsorları olur
- **Çekme kancası**, kaput pimi, kaput amortisörü, kaldırma kayışı: 50-100 üçgenlik küçük ayrıntı
- **Takla kafesi** ve kova koltuk: camdan görünür, 600 üçgen
- **Plaka**: kişisel yazı ya da plakasız
- **Egzoz alevi rengi** ve neon zaten kod işi, yeni model istemez

Şimdilik uzak dur: açılan kapı/makas kapı, hidrolik süspansiyon, iç mekân modifiyesi. Maliyeti yüksek, oyun
kamerasından görünmüyor.

## Modellenmiş jantlar (karar verildi, HENÜZ YAPILMADI)
Bugün garajdaki 7 jant ve 5 lastik koddan üretilir (`KitWheels.cs`) ve her arabanın ölçüsüne uyar. Modellenmiş jant da **genel geçer**
olacak: bir jant bir kez modellenir, her arabaya takılır. Arabaya ayrı ayrı jant modelleme. Yaparken:

| Parça | Nereden | Arabaya uyması |
|---|---|---|
| Ön yüz (kollar, göbek, bijon) | Tek FBX | Yalnız çap yönünde ölçeklenir, dış kenara yaslanır; kalınlık ve bijon ölçeklenmez |
| Çanak ve kenar | Kod | Arabanın lastik genişliğine göre uzar |
| Lastik | Araba ya da garaj seçimi | **Dış çap hiç değişmez**: jant büyüyünce yanak incelir, sürüş aynı kalır |

1. **Önce kayıt:** `CarKit` seçimi 4 bitte sıra numarasıyla tutar, en çok 15 jant alır. İlk modellenmiş janttan önce seçim, parçalardaki gibi
   **adla** kaydedilir; eski kayıtlar doğru janta çevrilir.
2. Dosya klasöre atılınca her arabanın garajında görünür (yer önerisi: `Art/CarKit/rims/<ad>.fbx`). Boya ve kir için malzeme adları `Rim`, `RimShade`.
3. Kaliper payı bugünkü ölçümden gelir (`CarVisuals.Kit.cs`, `MeasureCaliper`): kollar kaliperin önünde kalır.
4. İlk jantı en uç üç arabada dene: Serçe (teker yarıçapı 25,5 cm), SUV (40,5 cm), 992 (geniş arka). Üçünde iyiyse gerisi yalnız çizimdir.

Hiçbir jant bir arabaya yasaklanmaz. Jant boyu, ofset, kamber ve arabaya özel jant sonradan, yalnız görsel olarak eklenebilir.

**Bugünden gereken:** yeni arabanın tekerinde lastik (`Tire`), jant (`Rim*`) ve disk (`BrakeDisc`) ayrı malzeme olsun, kaliper ayrı node olsun.
Oyun jant çapını ve genişliği lastiğin kendi köşelerinden ölçer; ayrım yoksa tahmin eder.

## Parça teslim listesi
- [ ] Gerçek parçanın fotoğrafıyla aynı açıdan yan yana bakıldı; başladığı ve bittiği yer, alt kenar, açıklıklar tutuyor
- [ ] Tam yandan bakıldı: tampon, çamurluk ve yan etek tek hat
- [ ] Node adı stokla aynı (ya da doğru panel adıyla başlıyor), koordinat (0,0,0)
- [ ] Takılıyken derz her yanda eşit, arka plan görünmüyor; `--dent` karesi pürüzsüz
- [ ] Koptuğunda arkası dolu; onarınca geri geliyor
- [ ] Egzozsa: `--mouths` karesinde çubuk sayısı uç sayısı kadar, her biri borunun içinden çıkıyor
- [ ] Teker tam kırık ve süspansiyon basıkken çarpmıyor
- [ ] Bütçe tutuyor; yeni malzeme ya da doku yok
- [ ] Garaj adı tr ve en dosyasında (`part.<yuva>.<varyant>`)
- [ ] `CarPartsTests` (EditMode) geçiyor

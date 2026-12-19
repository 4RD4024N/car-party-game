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

**Ad metni**: `part.<yuva>.<varyant>` (tr ve en). Yazılmazsa varyant adı olduğu gibi gösterilir.

Her arabaya uyan, koddan üretilenler ayrı durur (`CarKit`): jant biçimi, lastik, neon, anten süsü. Eski koddan çizilen spoyler, ön ek
ve yan etek kaldırıldı; onların yerine arabaya özel parça yapılır.

## Dosyanın içi
Kök boş nesne → `body` (ve lambası varsa `LampRig`) → parçanın node'ları. Arabanın **kendi koordinatında**, yeri (0,0,0), dönüşsüz.

| Node adı | Ne olur |
|---|---|
| Arabadakiyle **aynı** (`body_panel_bonnet`) | Stok olanı çıkarır, yerine geçer; kopma ve iç kısım çalışmaya devam eder |
| Bir panel adıyla **başlar** (`body_panel_bumper_front_lip`) | Eklenir, o panelle birlikte kopar |
| Başka (`body_skirt_L`) | Eklenir, gövdede kalır |
| Arabadakiyle aynı adlı **boş** nesne | Stok olanı çıkarır, yerine bir şey koymaz ("Spoylersiz") |
| `ExhaustMouth1`, `2`... (boş) | Egzoz ağzı: alev ve duman buradan çıkar |
| `Without_<yuva>` (boş), ör. `Without_lip` | Bu parça takılıyken o yuvaya yer yok: kendi dudağı olan tamponda ayrı dudak takılmaz ve garajda görünmez |

- Değişebilsin istenen şey stok arabada **ayrı node** olmalı (S13'te `body_exhaust`, `body_panel_boot_spoiler`).
- Lambalı parça (far, stop) kendi `LampRig` kabuklarını getirir; adlar aynı, stok kabuklar çıkar.
- Malzeme adları arabanınkiyle aynı: `CarPaint`, `Trim_Atlas`, `LampDark`. Oyun adı tutan malzemeyi arabanınkiyle değiştirir, parça
  ek malzeme ve doku getirmez. Adı tutmayan olduğu gibi çizilir ve uyarı verir.
- **Petek / delikli ızgara** `LampMesh` malzemesidir: atlasın alfa kanalında delikleri olan karo, alfa kırpmayla çizilir (ayarını
  `RealCarPostprocessor` bu adı görünce yapar). Teli 1,5-2 cm içeride, arkasını 6-11 cm derin ve dolu yap: koyu duvarlar, tabanda
  `core` karosu (radyatör). `mouth(..., mesh=.016)` hepsini kurar; `ATLAS.mesh_uv` gözleri her yüzde gerçek boyda tutar.
- Yatık siyah yüzeyler (dudak üstü, panjur içi) `LampDark` olsun; `Trim` gökyüzü parlamasıyla griye döner.

## Parça üretme
`ArtSource/RealCars/gen_s13_parts.py` örnektir: arabanın üreticisini çalıştırır, kabuğu elinde tutar, her parçayı bir fonksiyonla yapar.
```
blender -b --python gen_s13_parts.py -- ../../Assets/_Game/Art/RealCars/s13-coupe/parts [bonnet-vented ...]
```
Yeni S13 parçası: `@part("<yuva>-<varyant>")` ile bir fonksiyon ekle. Yeni araba: aynı düzende `gen_<araba>_parts.py`; arabanın üreticisi
`CAR_PARTS` ortam değişkeni varken kaydetmeden durmalı. Günlükte `PARTS OK` ara. Parçayı resimde görmek için:
```
python3 .claude/skills/car-workshop/scripts/car_shots.py <klasör> s13-coupe+bonnet-vented+exhaust-twin
```

**Tampon gibi biçimi değişen parça:** `with Reshaped(move):` kabuğun noktalarını geçici olarak oynatır (satır, sütun, nokta → yeni nokta) ve
normalleri yeniden hesaplar; panel sonra her zamanki gibi `skin_part` ile kesilir. Komşu panelle **derz paylaşan** kenarda oynatma
sıfıra inmeli; komşunun üstünü örten yerde ise onun dışında kalmalı. `punched` hücreleri çıkarır, `mouth` yuvarlatılmış ağzı, koyu duvarını ve tabanını koyar. Ağız genişse arkasına bir de
koyu kutu koy: kavisli yüzeyde duvarla taban arasında aralık kalıyor. Egzoz penceresine kalın ve çift egzoz da sığmalı. FBX Blender'a geri alınınca yatık durur; bakmak için `PARTS_BLEND=<dosya>` ile `.blend` olarak kaydettir.

S13'te hazır olanlar: `bumper_front-street`, `bumper_rear-street`, `bonnet-vented`, `lip-street`, `skirts-street`, `spoiler-none`, `spoiler-ducktail`, `spoiler-gt`, `exhaust-twin`,
`exhaust-cannon`.

## Önce gerçek parçayı bul
Parçayı kafadan çizme. Her yeni parçada, betiğe dokunmadan önce:

1. **O arabaya özel** gerçek parçayı ara: araba kodu + parça + "aero / drift / body kit" (ör. "S13 rear bumper"). Parça satan sitelerin takılı
   araba fotoğrafları en iyisi; arama özetine değil **fotoğrafın kendisine** bak.
2. En az üç açı topla: önden ya da arkadan çapraz, **tam yan**, alçaktan. Yan görünüş olmadan başlama; en büyük hata oradan çıkıyor.
   Kullanıcı fotoğraf attıysa ölçüt odur.
3. Fotoğrafa bakıp şunları **yaz**, sonra modelle:
   - Parça **nerede başlıyor, nerede bitiyor**? Hangi stok derzi aşıyor, hangi komşu panelin **üstünü örtüyor**?
   - Alt kenarı ne kadar alçak, düz mü, dışa açılıyor mu? Yan etekle aynı hizada mı?
   - Açıklıkların sayısı, biçimi, birbirine göre boyu; içinde ne görünüyor (intercooler, petek, boşluk)?
   - Stoktan ne kaldırılmış (çıta, şerit, sis farı)?
4. Bitince **aynı açıdan** kare alıp fotoğrafın yanına koy ve bu listeyi tek tek karşılaştır.

Stok parçanın sınırını yeni parçanın sınırı sanma. Marka, logo, çıkartma kopyalanmaz; biçim dili alınır.

### Tamponlar (aero / drift)
Stok derzde bitip aşağı dimdik inen tampon **yanlıştır**. Doğrusu:

- **Üst yarı** stok derzde biter (farın ve stopun arkasında). **Alt yarı** çamurluğun üstünü örterek **teker yuvasının kenarına kadar** uzanır;
  önde ve arkada aynı. Uzantının üst kenarı yan şerit hizasındadır ve kendi derzi vardır.
- Uzantı çamurluktan 6-10 mm dışarıda durur; arka kenarı teker yuvasının yayını izler.
- Alt kenar teker yuvasından teker yuvasına **tek, kesintisiz çizgidir** (z ≈ 0,17-0,18 m, yan etekle aynı; arkada ortaya doğru 3 cm yükselebilir),
  en altta etek gibi **dışa açılır**: önde son 4 cm'de 3-4 cm, arkada son 2,5 cm'de 2 cm.
- Arkada egzoz için sade, yuvarlak köşeli bir **pencere** olur. Alt kenarı kesip çentik açma, diş diş kanat koyma.
- **Plaka** düz ve kendine ait bir yüzde durur; iki yüzün birleştiği hattın ya da keskin kıvrımın üstüne gelmez.
- Dolgun mu ince mi, keskin mi yumuşak mı olacağı **tasarım tercihidir**, kural değildir; parçanın tarzına ve kullanıcının isteğine göre seç.
- Yan siyah şerit tampona ve uzantıya devam etmez; gövde rengi kalır.

Betikte hazırı var: (`foot_z` alt kenarın yüksekliği, `flare` eteğin boyu, `proud` çamurluktan payı; `Reshaped(move, creases=...)` yeni keskin hat)
 `aero(derz, yuva, iç, orta kesit, yan kesit)` noktaları oynatır, `over_wing()` örtülen çamurluk hücrelerini verir, `foot()` alt
kenarı ve yuva kenarını içe kapatır. Yan kesit, çamurluğun kendi kesitinin dışında kalmalı; yoksa çamurluk tamponu deler.

## Parçanın oturması
1. Parça, arabanın kabuğunun **aynı ızgara hücrelerinden** başlar (`s13_shell.py` satır/sütunları). Kenarı derzin ortasındadır.
2. Kabuktan ayrılan yerleri (güç kubbesi, hava girişi) hücreleri iterek kur; sınır sırası yerinde kalsın ki derz bozulmasın.
3. Derz payı, kalınlık, arka yüz stokla aynı: 7 mm, 14 mm, seyreltilmiş arka yüz.
4. Her varyantı **stok komşularıyla** ve birbiriyle dene: geniş çamurluk + stok tampon, geniş çamurluk + yan etek boşluk bırakmamalı.
5. Tekerle kontrol: ön teker tam kırıkken ve süspansiyon basıkken parçaya girmesin. Yere 8 cm'den alçak inme; kaldırım ve rampada gömülür.
6. Kaput çıkıntısı kaput/kokpit kamerasını (`HoodCamera`) kapatmasın.

Örnek kaput varyantları: `ArtSource/RealCars/experiments/sedan_sports_hoods.py` (Spor Sedan; deneme, oyunda değil).

## Yuvalar ve varyant fikirleri
Öncelik sırasıyla. Bütçe, stok parçanın üçgenine göre (S13).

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

Şimdilik uzak dur: açılan kapı/makas kapı, hidrolik süspansiyon, değişen gövde tipi, iç mekân modifiyesi. Maliyeti yüksek, oyun
kamerasından görünmüyor.

## Parça teslim listesi
- [ ] Gerçek parçanın fotoğrafıyla aynı açıdan yan yana bakıldı; başladığı ve bittiği yer, alt kenar, açıklıklar tutuyor
- [ ] Tam yandan bakıldı: tampon, çamurluk ve yan etek tek hat
- [ ] Node adı stokla aynı (ya da doğru panel adıyla başlıyor), koordinat (0,0,0)
- [ ] Takılıyken derz her yanda eşit, arka plan görünmüyor; `--dent` karesi pürüzsüz
- [ ] Koptuğunda arkası dolu; onarınca geri geliyor
- [ ] Teker tam kırık ve süspansiyon basıkken çarpmıyor
- [ ] Bütçe tutuyor; yeni malzeme ya da doku yok
- [ ] Garaj adı tr ve en dosyasında (`part.<yuva>.<varyant>`)
- [ ] `CarPartsTests` (EditMode) geçiyor

---
name: car-workshop
description: Fender Bender için sıfırdan araba modeli yapma, var olan arabayı düzeltme, doku ve üçgen hafifletme, modifiye (tuning) parçaları (tampon, kaput, yan etek, egzoz, spoyler, çamurluk, far...) ve bunları Blender betiğinden Unity'ye, garaja taşıma. "Araba yap", "yeni araba", "kaput/tampon/body kit ekle", "modifiye", "stoplar yamuk", "araba modelini hafiflet", "farlar yanmıyor", "reflections/yansıma bozuk" denince ya da ArtSource/RealCars, Assets/_Game/Art/RealCars altında bir şeye dokunulacaksa kullan.
---

# Araba atölyesi

Arabalar elle değil, **Blender'ı çalıştıran Python betiğiyle** üretilir. Kaynak betiktir; `.blend` ve `.fbx` çıktıdır.
Örnek iş: S13 kupe (`ArtSource/RealCars/gen_s13_coupe.py`, oyunda "Yanlama"). Buradaki kurallar o araba yapılırken
kullanıcının oyunda bulduğu hatalardan çıktı; hepsinin bir sebebi var.

**Önce oku**
- `ArtSource/RealCars/ARABA_MODELI_TEKNIK.md`: node adları, malzeme adları, lambalar, ölçüler. Ad tutmazsa oyun parçayı tanımaz.
- Modifiye parçası yapılacaksa [references/modifiye.md](references/modifiye.md).
- Bir şey bozuk görünüyorsa [references/hatalar.md](references/hatalar.md): belirti → neden → çözüm.

## Değişmez kurallar
- Marka, logo, rozet, gerçek model adı modele ve oyun metnine girmez. Oyundaki ad uydurma olur (Boksör, Kama, Yanlama).
- Kullanıcı istemeden oyunu başlatma, PlayMode testi çalıştırma (bellek yetmiyor). Derle, editörde kare al, denenecekleri yaz.
- Yalnız kendi dosyalarını commit'le, yol vererek. Başkasının commit edilmemiş işine dokunma. LFS hook'larını atlama.
- "Bitti" demeden önce oyunun kendi gölgelendiricileriyle, **bütün lambalar açıkken** kare alıp bak. Blender karesi yetmez:
  aşağıdaki hataların yarısı Blender'da görünmüyordu.

## Akış

### 1. Referans
Dört görünüşlü ölçülü çizim bul, fabrika ölçülerini yaz (uzunluk, genişlik, yükseklik, dingil arası, iz genişliği), birkaç gerçek
fotoğrafla derz yerlerini doğrula. Çizimi silüetin altına koyup **üst üste karşılaştır**; tavan ve cam eğrisi gözle tutmaz.
Emin olmadığın bir ayrıntıyı uydurma, fotoğrafta bak.

### 2. Dış kabuk (`s13_shell.py`)
- Tek bir dörtgen ızgara. **Izgaranın çizgileri arabanın kendi parça çizgileridir**: kaput kenarı, far, tampon, kapı, cam, çamurluk.
  Parça böylece kenar döngüsünden ayrılır; sonradan boolean kesip yamama, topoloji ve yansıma bozulur.
- Üç yama yeter: çevre (eteğin altından bele kadar), üst (kaput-cam-tavan-bagaj), yan camlar.
- Üstten görünüşte panel eğrileri **tek yönde** dönmeli. Gövde hattından içeri pay vererek kurulan paneli ayrıca sayıyla denetle:
  5 mm'lik bir çukur bile parlak boyada göçük gibi okunur (S13'ün stop paneli böyleydi).

### 3. Parçalara bölme
- Kopan parçalar `body_panel_*`, altlarındaki iç kısım `body_inner_front` / `body_inner_rear`. İç kısım parça kopana kadar çizilmez,
  o yüzden sade kalır: radyatör, fan, motor kapağı **doku**dur.
- Derz 7 mm. 4 mm'lik derz oyunda kesik kesik noktalara dönüşür. Derzin arkası dolu olsun; açıksa gökyüzü görünür.
- Panel, kendi normallerini değil **bütün kabuğun normallerini** taşır; yansıma derzin üstünden kesilmeden geçer.

### 4. Lamba, cam, fitil (`s13_fit.py`)
Her biri ayrı birimdir ve gövdedeki yuvaya oturur: yuvarlatılmış açıklık → fitil → cam. Gövde yüzeyine boyanmış lamba olmaz.
- Yanan kabuk (`LampRig`) **camın kendi ağından** üretilir, 3 mm dışarıda. Farklı bölünürse cam üçgen üçgen deler.
- Modeldeki **her** lamba camının yanan karşılığı vardır; çamurluktaki yan sinyal `TurnSide_L/R`.
- Stop ve far grubunun arkasına koyu bir taban koy; fitil aralığından arkası görünmesin.
- Stop gövdenin köşesini en çok 8-10 cm dönsün; fazlası yukarıdan bakınca yamuk görünür.

### 5. Hafifletme (game-ready)
Hedef: araba başına **45-60 bin üçgen**, en çok 10 malzeme, 1 doku (1024). S13: 43.037 üçgen, 10 malzeme, 79 ayrı çizim.
- Boyasız opak her şey tek malzemede toplanır: `Trim_Atlas` (`s13_atlas.py`). Düz renkler atlasta birer karedir.
- Dokuya bırak: petek, fan, ızgara dilimi, lastik dişi, far içi oluk, stop bölmesi ve prizması, gösterge, delikli fren diski,
  intercooler. Silüeti değiştiren şey geometri kalır. Düz tek renkli duran her yüzeye "burası doku ister mi" diye bak.
- Doku yalnız renktir (gölgelendirici normal haritası okumaz): ışık ve gölgeyi **boyayarak** ver. Deliğin içi koyu, telin alt kenarı
  açık, derin yer köşede daha koyu olsun.
- Arkası görünmesi gereken delikli yüzey (petek) boyanmaz, **gerçekten delinir**: `LampMesh` (modifiye.md). Göz 1,7 cm.
- Atlasın `.png.meta` ayarı: aniso 8, mip bias -0.5, yüksek kaliteli sıkıştırma; alfa varsa `mipMapsPreserveCoverage` açık, yoksa petek
  uzakta kaybolur.
- Ayrı kalması gerekenler: `CarPaint` (oyun boyar), `Glass*` (çatlar), `Tire` / `Rim*` / `BrakeDisc` (garaj değiştirir),
  `LampDark` (derz ve teker yuvası; adındaki "Lamp" gökyüzü parlamasını engeller).
- Boyalı yüzlerin UV'si **tek nokta** (0,0) olmalı. Blender'ın varsayılan UV'si her yüzü ayırır: köşe sayısı şişer ve araba darbe
  alınca gölge kare kare olur.
- Kimsenin bakmadığı arka yüzler `coarse()` ile seyreltilir. Park etmiş arabaların LOD'unu Unity kendisi üretir; elle LOD yapma.

### 6. Üretme ve aktarma
```
blender -b --python ArtSource/RealCars/gen_<araba>.py -- ArtSource/RealCars/<ad>.blend      # günlükte "CHECK OK" ara
blender -b ArtSource/RealCars/<ad>.blend --python ArtSource/RealCars/export_realcar.py -- <ad> <tam yol>/Assets/_Game/Art/RealCars/<ad>/<ad>.fbx
```
Betik `.blend`'in yanına `<ad>.png` (atlas) yazarsa onu da FBX'in yanına taşı. `build_all.sh <ad>` ikisini birden yapar ama bash 4
ister (Mac'in kendi bash'i 3.2'dir; `brew install bash` ya da yukarıdaki iki komut). Blender yolu: Mac'te
`/Applications/Blender.app/Contents/MacOS/Blender`, başka yerde `BLENDER=` değişkeni.

### 7. Oyuna ekleme (yeni araba)
1. `PrototypeBuilder.CarModels.cs`: `CarModels` listesinin **sonuna** ekle (araya koyma, oyuncuların kayıtlı seçimi kayar);
   `TuningFor`'a sürüş ayarı; LED farlıysa `LedModels`. Parçalar `parts/` klasöründen kendiliğinden gelir (modifiye.md).
2. `CarFx.cs` `ExhaustLocations`: egzoz ağzının arabanın kutusundaki yeri (0 sol/alt/arka – 1 sağ/üst/ön), lambalar hariç ölçülür.
3. `Progression.cs`: açılma seviyesi (isteğe bağlı). `tr.json` ve `en.json`: `car.<ad>` ve `car.<ad>.summary`.
4. Editör açıkken kütüphane kendiliğinden kurulur. Kapalıyken:
   `Unity -batchmode -nographics -quit -projectPath . -executeMethod CarParty.EditorTools.PrototypeBuilder.RunCarUpkeepOnce -logFile <log>`
   Günlükte lambaların hepsi bulunmuş, `missing` / `misplaced` yok olmalı.
5. Bu kurulum `Car.prefab`'ı yeniden yazar; fark yalnız kimlik numaralarıysa commit'e koyma.
6. `TuningFor`'daki `zeroToHundred`, `topSpeedKmh`, `skidpadKmh` ölçülmüş değerlerdir (`CarBalanceMeasure`, PlayMode). Ölçmeden
   uydurma, 0 bırak; garaj çubukları o zaman ölçeklerden hesaplanır.

### 8. Kontrol
Unity editörü açık ve MCP for Unity bağlıyken:
```
python3 .claude/skills/car-workshop/scripts/car_shots.py <çıktı klasörü> <ad> [başka-ad ...] [--dent]
```
Açık sahneye dokunmadan, oyunun boya / trim / lamba gölgelendiricileriyle, gökyüzü parlaması ve bütün lambalar açıkken kare alır.
`--dent` darbeden sonraki normal hesabını taklit eder, `--close` ayrıntıları çeker (ızgara, far, stop, teker), `--batch <Unity>` proje
kapalıyken kendi açar. Yanına var olan bir arabayı da koy (ör. `porsche-911`), kıyasla.
MCP yoksa: Unity'de `Car Party → Cars → Check Models` ve belgedeki `RenderCarLibrarySheet` komutu.

Bakılacaklar:
- [ ] Arkadan yüksek, önden çapraz, yandan, arkadan çapraz: lambalarda delik, üçgen, taşma yok; yan sinyal dahil hepsi yanıyor
- [ ] Derzler kesintisiz ve koyu; hiçbir aralıktan arka plan görünmüyor; teker yuvası koyu
- [ ] `--dent` karesinde gövde pürüzsüz
- [ ] Panel eğrilerinde çukur yok; düz olması gereken çizgiler kamera yukarıdayken de düz okunuyor
- [ ] Parçalar açılmış hâlde (kaput, tampon, kapı, bagaj çıkarılmış) içerisi dolu
- [ ] Üçgen, malzeme, doku bütçesi tutuyor
- [ ] Kullanıcıya oyunda denenecekler yazıldı: çarpma ve kopma, onarma, sinyal, fren, boya, jant, kir, sürüş

### 9. Push
`.blend`, `.fbx`, `.png` LFS'tedir (`.gitattributes`); `git lfs install` yapılmış olmalı. Commit'ten sonra `git lfs ls-files` içinde
görün. Kare ve ara çıktıları commit'leme. Bu projede push doğrudan `origin/main`'edir, yalnız kullanıcı isteyince.

## Parça eklerken
Önce gerçek parçanın fotoğraflarını bul, tam yandan görünüşüne bak, nerede başlayıp bittiğini yaz. Adımlar: modifiye.md, "Önce gerçek parçayı bul".

## Revizyon yaparken
Kullanıcının oyundan attığı fotoğrafı büyüt, **önce aynı hatayı kendi karelerinde üret**, sonra düzelt. Üretemiyorsan sebebini
bulmamışsın demektir. Sonra öncesi ve sonrasını yan yana göster. Aynı fotoğrafta başka bir kusur görürsen onu da söyle.

---
name: car-workshop
description: Fender Bender için sıfırdan araba modeli yapma, var olan arabayı düzeltme, doku ve üçgen hafifletme, modifiye (tuning) parçaları (tampon, kaput, yan etek, egzoz, spoyler, çamurluk, far...) ve bunları Blender betiğinden Unity'ye, garaja taşıma. "Araba yap", "yeni araba", "kaput/tampon/body kit ekle", "modifiye", "stoplar yamuk", "araba modelini hafiflet", "farlar yanmıyor", "reflections/yansıma bozuk" denince ya da ArtSource/RealCars, Assets/_Game/Art/RealCars altında bir şeye dokunulacaksa kullan.
---

# Araba atölyesi

Arabalar elle değil, **Blender'ı çalıştıran Python betiğiyle** üretilir. Kaynak betiktir; `.blend` ve `.fbx` çıktıdır.
Hat her araba için aynıdır: ortak kod ortak modüllerde durur, arabanın dosyalarında yalnız o arabanın ölçüleri ve biçimi olur.

**Hangi iş, hangi yol**

| İş | Yol |
|---|---|
| **Yeni araba** | Aşağıdaki akış, 1'den 9'a |
| **Var olan arabayı düzeltme, hafifletme** | Kendi `gen_<araba>.py`'si. Eski arabalar `carskin.py` ile kurulu (ARABA_MODELI_TEKNIK.md §13); yöntemini değiştirme, yalnız istenen yeri düzelt. Sonra 6, 8, 9 |
| **Modifiye parçası** (her arabaya) | [references/modifiye.md](references/modifiye.md), sonra 8, 9 |
| **Bir şey bozuk görünüyor** | [references/hatalar.md](references/hatalar.md): belirti → neden → çözüm |

Her durumda önce `ArtSource/RealCars/ARABA_MODELI_TEKNIK.md`: node adları, malzeme adları, lambalar, ölçüler. Ad tutmazsa oyun parçayı
tanımaz. Bitmiş bir örneğin sayıları ve kararları: [references/ornek-s13.md](references/ornek-s13.md); yuvarlak farlı, ızgarasız, arkadan motorlu bir gövde için
[references/ornek-992.md](references/ornek-992.md), dört yan kapılı ve bagaj kapaklı bir hatchback için
[references/ornek-golf-mk5.md](references/ornek-golf-mk5.md), dört kapılı sedan ve özgün tasarım için
[references/ornek-rally-sedan.md](references/ornek-rally-sedan.md), dik krom ızgaralı, köşeli farlı seksenler sedanı için
[references/ornek-saloon-80s.md](references/ornek-saloon-80s.md), gövdesine kutu çamurluk ve hava girişi eklenmiş araba için
[references/ornek-s1-quattro.md](references/ornek-s1-quattro.md), kısa burunlu küçük beş kapılı için
[references/ornek-yaris.md](references/ornek-yaris.md), geniş altıgen ızgaralı, baştan başa stoplu modern kupe ve resimden tasarım için
[references/ornek-g22.md](references/ornek-g22.md), keskin çizgili, ortadan motorlu kama için
[references/ornek-rally-wedge.md](references/ornek-rally-wedge.md), üstü açık, açılır farlı araba için
[references/ornek-roadster-90s.md](references/ornek-roadster-90s.md), takma çamurluklu geniş kama için [references/ornek-countach.md](references/ornek-countach.md), açık tekerli formula için
[references/ornek-race.md](references/ornek-race.md), burunsuz minibüs, fotoğraftan ölçü çıkarma ve van arkasını pikaba çeviren parça için
[references/ornek-l300.md](references/ornek-l300.md), sayı tablosundan kurulan sedan ve polis donanımı için
[references/ornek-polis.md](references/ornek-polis.md), burnu boydan boya tek ağızlı, dört yuvarlak farlı, krom tamponlu kupe için
[references/ornek-muscle-70.md](references/ornek-muscle-70.md), üst üste farlı, arka camı gömük kupe için
[references/ornek-muscle-66.md](references/ornek-muscle-66.md), köşeli, üç kapılı seksenler hatchback'i için
[references/ornek-hatch-80s.md](references/ornek-hatch-80s.md). Oradaki ölçüler **o arabanındır**;
yöntemi al, sayıyı alma.

**Dosyalar** (`ArtSource/RealCars/`)

| Dosya | İçinde |
|---|---|
| `cargrid.py` | Ortak kurucu: eğriler (`Spline`, `Mono`, `Outline`), kabuk (`Skin`: panel, açıklık, cam, far kesme), `Part`, malzemeler, denetim, doku, kaydetme |
| `carfit.py` | Yuvaya oturan birimler: yuvarlak açıklık, fitil, cam, muhafaza |
| `caratlas.py` | Arabanın tek dokusu: düz renk kareleri ve çizilmiş karolar |
| `carparts.py`, `carwheels.py` | Koltuk, direksiyon, silecek, ayna, egzoz, motor; teker ve jant |
| `sedan_grid.py`, `police_kit.py` | Dört kapılı sedan ızgarası (yalnız tablo ister); polis arabalarının ortak kurucusu |
| `cartuning.py` | Modifiye parçaları: her araba için |
| `gen_rims.py` | Garajın modellenmiş jantları (`rims.blend` → `Resources/Rims/rims.fbx`); oyunda her tekere `KitRims.cs` uydurur. Yenisi `KitRims.Ids`'in sonuna |
| `new_car.py` | Yeni arabayı çalışan bir iskeletle başlatır |
| `<ad>_shell.py`, `gen_<ad>.py`, `gen_<ad>_parts.py` | Arabanın kendisi: ölçüler; bölgeler, lambalar, iç; parçalar |

Ortak modüle bir arabanın ölçüsünü yazma; ikinci arabada da gereken bir şeyi ise arabanın dosyasında bırakma, ortak modüle taşı. Ortak
modülü değiştirince onu kullanan **bütün** arabaları yeniden üretip karşılaştır.

## Değişmez kurallar
- Marka, logo, rozet, gerçek model adı modele ve oyun metnine girmez. Oyundaki ad uydurma olur (Boksör, Kama, Yanlama).
- Kullanıcı istemeden oyunu başlatma, PlayMode testi çalıştırma (bellek yetmiyor). Derle, editörde kare al, denenecekleri yaz.
- Yalnız kendi dosyalarını commit'le, yol vererek. Başkasının commit edilmemiş işine dokunma. LFS hook'larını atlama.
- "Bitti" demeden önce oyunun kendi gölgelendiricileriyle, **bütün lambalar açıkken** kare alıp bak. Blender karesi yetmez:
  aşağıdaki hataların yarısı Blender'da görünmüyordu.

## Akış

### 1. Referans
Dört görünüşlü ölçülü çizim bul, fabrika ölçülerini yaz (uzunluk, genişlik, yükseklik, dingil arası, iz genişliği), birkaç gerçek
fotoğrafla derz yerlerini doğrula. Emin olmadığın bir ayrıntıyı uydurma, fotoğrafta bak. Yaz: kaç kapı, kaç yan cam, farlar ve stoplar
kaç birim, hangi derz nerede başlayıp bitiyor, o arabayı uzaktan tanıtan üç şey ne.

**Fotoğraf perspektifi yanıltır.** Yakından ya da geniş açıyla (telefon) çekilmiş fotoğrafta düz çizgi kavisli, düz yüzey bombeli, burun
büyük, uzaktaki teker ve tavan küçük çıkar. Modele bu bombe taşınmasın:
- **Ölçü ve eğrilik yalnız ölçülü çizimden** alınır. Fotoğraf neyin nerede olduğunu, derzleri ve ayrıntıyı gösterir; oranı ve bombeyi değil.
- Fotoğrafa önce şunu sor: yakından mı çekilmiş? Ön teker arkadakinden belirgin büyükse, kenardaki direk ya da ufuk eğriyse evet. Öyleyse
  uzaktan, uzun mercekle (70 mm ve üstü) çekilmiş başka bir fotoğraf bul.
- Bir yüzey bombeli görünüyorsa **en az iki farklı açıdan** doğrula ve çizimde kesitine bak. Parlak boyadaki yansıma ve gölge de düz yüzeyi
  kavisli gösterir. Kanıt yoksa az bombeli yap: gerçek araba panelleri neredeyse düzdür, fazlası oyuncak gibi durur.
- Çizim de perspektifli ya da kaymış olabilir: dört görünüşte uzunluk, yükseklik ve teker yerleri birbirini ve fabrika ölçüsünü tutmalı.

### 2. Başlat ve ölçüleri gir (`<ad>_shell.py`)
```
python3 ArtSource/RealCars/new_car.py <ad>
```
İlk dakikadan üretilen bir iskelet yazar (içi henüz örnek arabanın ölçüleri). Tabloları sırayla yeni arabanınkiyle değiştir, **her
adımda üret ve çizimin üstüne koyup karşılaştır**:
1. Dingiller, teker ve teker yuvası (`AXF`, `AXR`, `WR`, `ZC`, `RA`)
2. Üstten görünüş (`_O`), sonra bel / kaput / bagaj kenarı (`_ex`, `_ez`, `NOSE_*`, `TAIL_*`)
3. Sütunlar (`COLS`): **arabanın kendi parça çizgileri**. Dört kapılıda ikinci kapının sütunları eklenir, az parçalı burunda far sütunu
   çıkar; `CI` adları `gen_<ad>.py`'de bölgeleri belirler
4. Satırlar (`ROWZ` yükseklik, `ROWA` içeri pay): etek, tampon, şerit, far altı, far üstü
5. Kaput, tavan, bagaj yükseklikleri ve tavan kenarı. Tavan ve cam eğrisi gözle tutmaz, çizimle üst üste koy. Çizime karşı `--flat`
   kareleri (perspektifsiz) kullan; perspektifli kareyi çizimle karşılaştırma

Kurallar:
- Tek dörtgen ızgara, üç yama: çevre (eteğin altından bele), üst (kaput-cam-tavan-bagaj), yan camlar. Parça kenar döngüsünden ayrılır;
  sonradan boolean kesip yamama, topoloji ve yansıma bozulur.
- **Büyük yüzün kesitini de oku**, yalnız dış çizgisini değil: tampon, kapı altı ve arka yüz çoğu arabada düz değildir (çıkıntı, oluk, keskin
  hat). Silüet tutsa bile düz geçilen yüz kaba durur. Kesiti tam yan ve çapraz fotoğraftaki ışık bantlarından çıkar, gerekirse satır ekle.
- Bombeyi **sayıyla** denetle: kaput, tavan, kapı ve bagajda ortanın iki kenarı birleştiren düz çizgiden ne kadar yükseldiğini yazdır, çizimdeki
  kesitle karşılaştır.
- **Zebra ile bak**, gölgeli kare bombeyi saklar: `blender -b <araba>.blend --python .claude/skills/car-workshop/scripts/zebra.py -- <çıktı>`.
  Çizgi düzgün akmalı; şişen, ada olan ya da derzde sıçrayan çizgi bombe, çukur ya da kırıktır. Kaput, tavan, yan ve arka, hepsi.
- Bir yüzeyin kesiti boyunca kubbeden çanağa dönmesin: kenar yüksekliği ve eğimi tek kuraldan gelsin, kalan dalgayı `cargrid.fair` alsın
  (`axes=(2,)` yalnız yüksekliği oynatır, derzler yerinde kalır).
- Üstten görünüşte panel eğrileri **tek yönde** dönmeli; gövde hattından içeri pay vererek kurulan paneli ayrıca sayıyla denetle. 5 mm'lik
  bir çukur bile parlak boyada göçük gibi okunur.
- Cam, far ve derzler tablolardan izler; ama iç parçalar (motor bölmesi, radyatör, bagaj kutusu, koltuk, ayna, egzoz) `gen_<ad>.py`'de
  **düz sayılarla** durur. Boy ya da dingil arası değişince onları elden geçir.

### 3. Parçalara bölme (`gen_<ad>.py`)
- `zone()` her hücrenin hangi panele ait olduğunu söyler; `skin.skin_part` paneli, `with skin.holes(...)` açıklıklı paneli keser,
  `skin.recess` gömük yüzeyi kurar.
- Kopan parçalar `body_panel_*`, altlarındaki iç kısım `body_inner_front` / `body_inner_rear`. İç kısım parça kopana kadar çizilmez,
  o yüzden sade kalır: radyatör, fan, motor kapağı **doku**dur.
- Sonradan değişebilsin istenen her şey (egzoz ucu, spoyler, ızgara) **ayrı node** olsun. Egzoz ucu `body_exhaust`'tur ve ağızları işaretlenir.
- Derz 7 mm. 4 mm'lik derz oyunda kesik kesik noktalara dönüşür. Derzin arkası dolu olsun; açıksa gökyüzü görünür.
- Panel, kendi normallerini değil **bütün kabuğun normallerini** taşır; yansıma derzin üstünden kesilmeden geçer.

### 4. Lamba, cam, fitil
Her biri ayrı birimdir ve gövdedeki yuvaya oturur: yuvarlatılmış açıklık → fitil → cam. Gövde yüzeyine boyanmış lamba olmaz.
Hazırı: `skin.window` (cam), `skin.lamp_unit` (mercekli far), biçimi farklı olan için `skin.seat` ve `carfit.Seat` adımları.
- Yanan kabuk (`LampRig`) **camın kendi ağından** üretilir, 3 mm dışarıda (`glow`). Farklı bölünürse cam üçgen üçgen deler.
- **Cam köşeye kadar dolu olmalı.** `skin.window` bunu kendisi yapar (`ladder(..., exact=True)`: her köşe noktasında bir şerit biter). Camı elle
  kuruyorsan aynısını iste; yoksa eğik direk kenarında camsız üçgen kalır. Her camın **bütün köşelerine** yakından bak.
- Modeldeki **her** lamba camının yanan karşılığı vardır; çamurluktaki yan sinyal `TurnSide_L/R`.
- **Cam gövdeyi izler, içindeki optik yolu görür.** Cam köşeye döner; mercek, projektör, ışık bloğu dönmez: farda dümdüz öne (−Y), stopta dümdüz
  arkaya (+Y) bakar. Camın normaline göre konan parça yana ve yukarı bakar, hemen yapay durur. Projektörü kendi tüpüne koy; köşedeki stop bloğunu
  yüzü arkaya, yanı dışa bakan dolu parça yap. Yuva buna yetecek kadar derin olsun (kupede 7 cm). Tam önden, arkadan ve çaprazdan bak.
- **Çizgisel ayrıntıyı eğriyle çiz:** ışık çizgisi, stop şeridi, kıvrım, lamba kenarı. Birkaç noktadan `Spline` / `Mono` geçir ve eğriyi **uzayda** hesapla;
  noktaları düz parçayla birleştirme. Doku ile yanan kabuk aynı eğriyi okusun. Gerçekte düz ve keskin olan (altıgen çerçeve, çubuk) düz kalır.
- Stop ve far grubunun arkasına koyu bir taban koy; fitil aralığından arkası görünmesin.
- Stop gövdenin köşesini en çok 8-10 cm dönsün; fazlası yukarıdan bakınca yamuk görünür.
- Biçimi gerçek arabanın **sönük ve yanık** fotoğrafından al: kaç bölme, hangi renk nerede, birbirine oranları, çevresindeki çerçevenin
  kalınlığı. Uydurma bölme ekleme.
- Farın içi boş kutu olmasın: ışık kaynağı, yansıtıcı ve koyu muhafaza camdan seçilsin. Stopun bölmeleri sönükken de ayırt edilsin;
  stop da far gibi kurulur: içeride renkli gövde, önünde saydam cam (`GlassTail`; tek renkli stopta kırmızı, bölmeli stopta renksiz).

**Tampon tek yüzeydir.** Yapay duran tamponun nedeni çoğu zaman üstüne konmuş parçadır (bıçak, çubuk, kama, dilim).
- Az sayıda büyük biçim kur. Ağızları gövdenin kabuğundan kes; ağızların arasındaki boyalı bant ayrı parça değil, kabuğun kendisi olsun.
- Boya ağza yumuşak bir eğimle insin (`gen_coupe_g22.py`, `press()`): dış kenarda kırık yok, içte keskin dönüş var. Üstü geniş, altı dar olabilir.
  Hava çıkışı da böyledir: bir yanı keskin kenar, öteki yanı uzun yumuşak iniş.
- Kalın koyu çerçeve, onun içinde derinde petek. Difüzör, reflektör ve egzoz çerçevesi alttaki siyah parçanın içinden çıksın, üstüne yapışmasın.
- Resim verilmişse aynı kamerayla kare al, **yan yana koy**, farkları yaz, düzelt; en az iki tur.

### 5. Hafifletme (game-ready)
Hedef: araba başına **45-60 bin üçgen**, en çok 10 malzeme, 1 doku (1024). Günlükteki `GAME total` satırı
sayar, aşınca `BUDGET OVER` yazar.
- Boyasız opak her şey tek malzemede toplanır: `Trim_Atlas` (`caratlas.py`). Düz renkler atlasta birer karedir.
- Far içi, stop, ızgara karosu her arabada başkadır: `Atlas`'tan türet, yalnız o karonun çizimini (`_tail`, `_lamp`...) değiştir.
- Dokuya bırak: petek, fan, ızgara dilimi, lastik dişi, far içi oluk, stop bölmesi ve prizması, gösterge, delikli fren diski,
  intercooler. Silüeti değiştiren şey geometri kalır. Düz tek renkli duran her yüzeye "burası doku ister mi" diye bak.
- Neyin nasıl doku olacağını da **resimden** çıkar: yüzeyi büyüt, desen mi (petek, dilim, örgü), delik mi, düz renk mi bak; gözün boyunu yanındaki
  bilinen bir şeyle (teker; plaka: Avrupa 52 x 11, Japon 33 x 16,5 cm) ölç. Petek her ızgaraya yakışmaz: dilimli, baklava, dikey çubuklu ya da boş olabilir.
- Krom (egzoz ucu, ızgara çerçevesi, çıta) ayrı malzeme istemez: rengin adı `caratlas.py` `CHROME` tablosundaysa alfa kanalına yazılır, oyun yansımayı
  çizer. Düz gri kalan krom, tabloda olmayan bir ad demektir. Plastik ve lastik de böyledir (`KIND`): tampon `TrimGrey`, parlak siyah `Gloss`, fitil `Rubber`.
- Yeni karo: `caratlas.py`'de `TILES`'a yer (boş alan: 512, 176, 512 x 64) ve aynı adla `_ad(s, t)` çizimi ekle; kullanılmayan bir karo varsa
  arabanın alt sınıfında onu yeniden çiz. Delikliyse `_mesh` gibi `self.alpha`'ya da yaz. Sonra kareyi hem yakından hem küçük (`_small`) gör.
- Doku yalnız renktir (gölgelendirici normal haritası okumaz): ışık ve gölgeyi **boyayarak** ver. Deliğin içi koyu, telin alt kenarı
  açık, derin yer köşede daha koyu olsun.
- Arkası görünmesi gereken delikli yüzey (petek) boyanmaz, **gerçekten delinir**: `LampMesh` (modifiye.md). Göz 1,7 cm iyi okunuyor.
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
`new_car.py`'nin yazdığı satırla arabayı `build_all.sh`'ye ekle. Betik `.blend`'in yanına `<ad>.png` (atlas) yazarsa onu da FBX'in yanına taşı. `build_all.sh <ad>` ikisini birden yapar ama bash 4
ister (Mac'in kendi bash'i 3.2'dir; `brew install bash` ya da yukarıdaki iki komut). Blender yolu: Mac'te
`/Applications/Blender.app/Contents/MacOS/Blender`, başka yerde `BLENDER=` değişkeni.

### 7. Oyuna ekleme (yeni araba)
1. `PrototypeBuilder.CarModels.cs`: `CarModels` listesinin **sonuna** ekle (araya koyma, oyuncuların kayıtlı seçimi kayar);
   `TuningFor`'a sürüş ayarı; LED farlıysa `LedModels`. Parçalar `parts/` klasöründen kendiliğinden gelir (modifiye.md).
2. Egzoz ağızları modelde işaretlidir (`cp.exhaust_mouth`, bkz. modifiye.md "Egzoz"); koda yer yazılmaz. `CarFx.ExhaustLocations` yalnız işareti
   olmayan eski arabalar içindir, yeni araba eklenmez.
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
`--dent` darbeden sonraki normal hesabını taklit eder, `--close` ayrıntıları çeker (ızgara, far, stop, teker),
`--flat` perspektifsiz önden, yandan, arkadan ve üstten çeker (ölçülü çizimin üstüne koymak için), `--cam 35,1.5,6,50` fotoğrafın çekildiği
yerden bakar (açı, yükseklik, uzaklık, mercek), `--mouths` egzoz ağızlarını gösterir, `--batch <Unity>` proje
kapalıyken kendi açar. Yanına var olan bir arabayı da koy (ör. `porsche-911`), kıyasla.
MCP yoksa: Unity'de `Car Party → Cars → Check Models` ve belgedeki `RenderCarLibrarySheet` komutu.

**Önce: aslına benziyor mu?** (atlanmaz; yeni arabada, tamponda, büyük düzeltmede). Teknik liste temizken de araba kaba ya da yabancı durabilir.
1. Gerçek arabadan **beş bölgenin** yakın fotoğrafını aç: burun ve tampon, far çevresi, yan ve çamurluklar, arka, tavan ve camlar. Uzun mercekli olsun.
2. Modelden **aynı açı, yükseklik ve uzaklıktan** kare al (`--cam`; hızlı bakış için Blender). Fotoğraftakine yakın renkte, tercihen gümüş:
   yansıma bandı yüzeyin kesitini gösterir.
3. Her bölge için farkı **yaz**: nerede düz, nerede yuvarlak, omuz nerede, kenar eğik mi dik mi, yansıma bandı nereden geçiyor, neyin boyu ya da
   kalınlığı farklı. "Benziyor" bir cevap değildir; fark yoksa neye bakıp öyle dediğini yaz.
4. En çok göze batandan başla, düzelt, aynı kareyi yeniden al. Büyük fark kalmayınca dur; kalanı kullanıcıya söyle.
5. Kullanıcıya fotoğrafla değil **öncesi ve sonrasıyla** göster, neyi bilerek farklı bıraktığını ekle (oyun bütçesi, marka, eşit teker).

En çok kaçanlar: köşenin de orta gibi yuvarlanması (gerçekte çoğu zaman dikleşir), düz yüzün balon olması, yüzdeki omuz ve oluğun atlanması,
dikdörtgen bırakılan eğik ağızlar.

**Sonra zebra:** benzeyen yüzey pürüzsüz de olmalı (`scripts/zebra.py`, 2. bölüm).

Bakılacaklar:
- [ ] Beş bölge fotoğrafla yan yana kondu, farklar yazıldı, büyük olanlar giderildi
- [ ] Far ve stopun içi yola bakıyor: mercekler tam önden, stop blokları tam arkadan dümdüz görünüyor; çizgilerde köşe yok
- [ ] Tamponda sonradan konmuş gibi duran parça yok; boyalı bantlar kabuğun kendisi
- [ ] Arkadan yüksek, önden çapraz, yandan, arkadan çapraz: lambalarda delik, üçgen, taşma yok; yan sinyal dahil hepsi yanıyor
- [ ] **Fotoğrafın yanında** (`--cam`, çekildiği açı, yükseklik ve uzaklıkla; `--dark` ile sönük hâli de):
  - Tavan: tam yandan ve önden bombesi gerçeği kadar; kubbe gibi değil, çökük de değil. En yüksek yeri aynı noktada
  - Oranlar: camın kapıya, tavanın gövdeye, tekerin çamurluğa, ön ve arka çıkıntının dingil arasına oranı
  - Far ve stop: boyu, yeri, eğimi, bölmeleri, çerçevesi; iç derinliği; köşeyi ne kadar döndüğü
  - Kaput, kapı, bagaj: yüzeyler fotoğraftakinden bombeli değil; fark varsa önce fotoğrafın perspektifinden şüphelen
- [ ] Camların her köşesi dolu: kapı camının ve arka yan camın direk kenarı, arka camın dört köşesi (`--close` yetmezse Blender'da yakın plan)
- [ ] Egzoz: `--mouths` ile her ağızdan bir turuncu çubuk çıkıyor, borunun içinden ve gazın gittiği yöne; stok ve her egzoz parçasıyla
- [ ] Zebra karelerinde kaput, çamurluk, tavan, kapı ve arkada ada, şişme, sıçrama yok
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
Biçimi kuraldan değil **o arabanın, o parçanın resimlerinden** çıkar: sınırını, kesitini, açıklıklarını yaz, sonra modelle. Adımlar:
modifiye.md, "Önce gerçek parçayı bul ve resmi oku".

## Revizyon yaparken
Kullanıcının oyundan attığı fotoğrafı büyüt, **önce aynı hatayı kendi karelerinde üret**, sonra düzelt. Üretemiyorsan sebebini
bulmamışsın demektir. Sonra öncesi ve sonrasını yan yana göster. Aynı fotoğrafta başka bir kusur görürsen onu da söyle.

## Yeni bir şey öğrenince
Her arabada geçerli bir kural buraya ya da hatalar.md'ye, parça bilgisi modifiye.md'ye, yalnız bir arabayı ilgilendiren sayı ve karar
`references/ornek-<araba>.md`'ye yazılır. Beğeni (kaba, ince, keskin) kural değildir.

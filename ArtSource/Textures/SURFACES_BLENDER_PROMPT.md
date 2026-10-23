# Car Party — yüzey dokuları (Blender MCP'ye tek prompt, v5)

Car Party adlı Unity araba parti oyununun yüzeyleri için Blender'da **dikişsiz tekrar eden (tileable) PBR doku setleri**
üret. Bu dokular PNG olarak dışa aktarılacak. **Hiçbir modele, FBX'e ya da palete dokunma.**

## Neden ve nasıl kullanılacak (önce bunu anla)

Oyunun bütün modelleri tek bir palet dokusuyla boyanmış: `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si
paletin tek bir renk hücresine oturuyor. Yardımcı kod `ArtSource/Arenas/_build/arena_lib.py` içindeki `cell_of('#RRGGBB')`.
Koddan kurulan arenalar ise düz renkli malzeme kullanıyor; bu Unity tarafında
`Assets/_Game/Scripts/Runtime/Modes/Party/ArenaKit.cs` içindeki `Lit(color)`.

Bu yüzden modellerin UV'leri doku için kullanılamaz. Unity tarafında senin ürettiğin dokular **dünya koordinatlı triplanar**
bir shader ile uygulanacak. Hangi yüzeye hangi dokunun geleceği yüzeyin palet rengine göre seçilecek. Unity işi bu
oturumun işi değil, onu sonra ayrı yapacağız. Bu yüzden:

- **Her doku iki eksende de kusursuz tekrar etmeli.** Kenar dikişi, belirgin tekrar eden leke, merkezde toplanan detay
  olmasın.
- **Yön bağımsız olsun.** Triplanar, dokuyu duvarlara ve zemine aynı şekilde koyuyor. Yönü olan setler (tuğla, oluklu
  sac, kaya katmanları, tahta) aşağıda belirtildi. Onlarda desen dokunun **V (dikey) ekseninde yukarı** okunacak şekilde
  olsun.
- **Ölçek:** Her setin bir "karo boyu" var. Bu, dokunun bir tekrarının dünyada kaç metre tuttuğu. Detay boyutlarını buna
  göre ayarla (ör. 4 m'lik asfalt karosunda çakıllar 1–3 cm).

## Stil

- **Gerçekçi değil, stilize olsun.** Oyun keskin, köşeli, low-poly ve düz renkli. Kamera araçların 6–30 m arkasında.
  - Dokular bu dili bozmamalı, **sakin, düşük kontrastlı ve büyük ölçekli** detay vermeli.
  - Yüksek frekanslı kumlanma, uzaktan titreyen gürültü, fotoğraf gibi kirlilik olmasın.
  - Yakından bakınca malzeme belli olsun, uzaktan bakınca yüzey neredeyse düz renk kalsın.
- **Renkler orta doygunlukta, hafif sıcak olsun.** Tek ton olmasın, ama bir karo içindeki ton oynaması sınırlı kalsın
  (BaseColor parlaklığında ±%12 civarı).
- **Yazı, logo, numara, şerit, çizgi, ok koyma.** Yol çizgilerini, ızgarayı ve boyayı oyun kendisi çiziyor.

## Her set için üretilecek dosyalar

Klasör: `Assets/_Game/Art/Surfaces/<Anahtar>/`. Dosya adları anahtarla birebir aynı olmalı (büyük/küçük harf dahil).

| Dosya | İçerik | Renk uzayı |
|---|---|---|
| `<Anahtar>_BaseColor.png` | Malzemenin kendi rengi (RGB). | sRGB |
| `<Anahtar>_Detail.png` | Aynı dokunun **renksiz** hali. Gri tonlu, ortalama değer tam **0.5 (±0.02)**. Unity bunu palet rengiyle çarpıp ×2 yaparak renkli palet yüzeylerine malzeme hissi verecek; bu yüzden renk bilgisi taşımamalı. Proje Linear renk uzayında: Unity bu dokuyu **Linear** (sRGB kapalı) okuyacak, yani 0.5 değeri olduğu gibi 0.5 kalacak. Blender'da bu görüntünün colorspace'i **Non-Color** olsun. | Linear |
| `<Anahtar>_Normal.png` | Tangent-space normal, **OpenGL (Y+)**, Unity'nin beklediği gibi. Sakin, abartısız. | Linear |
| `<Anahtar>_MetallicSmoothness.png` | **R = metallic**, G = B = 0, **A = smoothness** (1 − roughness). URP Lit'in beklediği düzen. | Linear |

- **Çözünürlük:** Büyük zeminler (Asphalt, AsphaltWorn, Concrete, Grass, GrassPitch, Dirt, Sand, TronFloor) **2048²**,
  diğerleri **1024²**.
- **Bit derinliği:** BaseColor, Detail ve MetallicSmoothness PNG 8 bit olsun. **Normal PNG 16 bit olmak zorunda**; sakin
  bir normal haritası 8 bitte belirgin bantlanma verir.
- **.meta dosyası yazma.** Unity onları kendisi üretecek.

## Üretilecek setler

| Anahtar | Karo boyu | Malzeme | Nerede kullanılacak | Metallic / smoothness |
|---|---|---|---|---|
| `Asphalt` | 4 m | Koyu gri, ince agregalı yol asfaltı. Seyrek ince çatlaklar ve birkaç koyu zift yaması olsun, çizgi olmasın. | Şehir yolları, yarış pistleri, Drift parkı, Kırmızı Işık şeridi, trafik şehri | 0 / 0.15 |
| `AsphaltWorn` | 4 m | Daha açık, yamalı, yer yer yağ lekeli eski asfalt. | Lobi parkı, ara sokaklar, pist kenarları | 0 / 0.2 |
| `Concrete` | 3 m | Açık gri dökme beton. Hafif kalıp izi ve gözenekler olsun, derz olmasın. | Kaldırımlar, platformlar, arena zeminleri, duvarlar | 0 / 0.25 |
| `ConcretePanels` | 2 m | Beton plaka zemin. Karo kenarlarında ince derz olsun: karo içinde 2×2 plaka ve dikiş yerinde devam eden derz. | Spleef ve Sayı Zemini çevresi, tüneller, rampa altları | 0 / 0.25 |
| `Grass` | 4 m | Stilize çim. Hafif ton adacıkları ve küçük yonca öbekleri olsun, tek tek çim yaprağı çizilmesin. | Lobi parkı, şehir parkları, pist çevresi, Gece Avı | 0 / 0.1 |
| `GrassPitch` | 4 m | Daha düzgün ve daha kısa saha çimi, çok sakin. Biçme şeridi olmasın (yönlü olur). | Futbol stadyumu | 0 / 0.15 |
| `Dirt` | 4 m | Sıkışmış toprak. Küçük çakıl ve kuru çatlak adacıkları olsun, tekerlek izi olmasın. | Demolition Derby çanağı, Gece Avı yolları | 0 / 0.1 |
| `Sand` | 3 m | Yumuşak kum. Çok hafif rüzgâr dalgacıkları olsun, yön belli olmasın. | Sumo adaları, kum havuzları | 0 / 0.1 |
| `Gravel` | 2 m | İri çakıl. | Pist kaçış alanları, yol kenarları | 0 / 0.15 |
| `RockCliff` | 6 m | Katmanlı kaya. **Katmanlar yatay (V'ye dik)** olsun. | Sumo adalarının yanları, uçurumlar | 0 / 0.2 |
| `BrickWall` | 2 m | Kırmızı-kahve tuğla, yarım kaydırmalı dizi ve açık harç. **Sıralar yatay.** Karo boyuna **çift sayıda sıra** (kaydırma iki sırada bir tekrar eder) ve tam sayıda tuğla sığsın. | Şehir binaları | 0 / 0.15 |
| `Plaster` | 3 m | İnce sıva. Hafif sıva dokusu ve çok hafif yağmur lekesi olsun. | Şehir binalarının düz duvarları | 0 / 0.2 |
| `MetalCorrugated` | 2 m | Oluklu sac. **Oluklar dikey (V boyunca).** Hafif çizik ve pas noktaları olsun. | Depolar, Bomba fabrikası çatı ve duvarları | 1 / 0.45 |
| `MetalTread` | 1.5 m | Elmas desenli kaymaz metal sac. | Bomba fabrikası zemini, rampalar, köprüler | 1 / 0.5 |
| `PaintedMetal` | 2 m | Boyalı metal. Çok hafif portakal kabuğu yüzey ve seyrek ince çizikler olsun. Renk palet rengi olacağı için asıl iş `_Detail`'de. | Konteynerler, korkuluklar, direkler, tabelalar | 0.6 / 0.55 |
| `Rubber` | 1 m | Lastik ve kauçuk. İnce lastik dokusu olsun, diş deseni olmasın. | Lastik duvarlar, bariyerler | 0 / 0.3 |
| `WoodPlanks` | 2 m | Tahta. **Tahtalar dikey (V boyunca).** Karo genişliğine tam sayıda tahta sığsın. Damar ve arada ince boşluk olsun. | Sandıklar, çitler, iskeleler | 0 / 0.25 |
| `Hay` | 1 m | Sıkıştırılmış saman lifi. | Kırmızı Işık'taki saman balyaları | 0 / 0.1 |
| `Hedge` | 3 m | Sık yapraklı çit. Yaprak kümeleri olsun, tek tek yaprak çizilmesin. | Labirent duvarları, park çitleri | 0 / 0.1 |
| `Plastic` | 1 m | Oyuncak plastiği. Çok hafif mikro doku olsun. Renk paletten geleceği için asıl iş `_Detail`'de. | Dubalar, boya kutuları, küçük propslar, oyun objeleri | 0 / 0.65 |
| `TronFloor` | 4 m | Çok koyu, hafif parlak, ince fırçalanmış yüzey. Izgara olmasın (oyun çiziyor). | Tron arenası | 0.3 / 0.75 |

**Bunlara dokunma:**
- Otopark (`Art/Parking/Textures`) ve atölye (`Art/Workshop/Textures`) zaten dokulu.
- Arabalar (`Art/CarKit`, `Art/RealCars`) kapsam dışı.
- Su, cam, ışık ve neon yüzeyleri kapsam dışı.

Projeyi incelerken (aşağıya bak) bu listede olmayan ama sık kullanılan bir yüzey bulursan aynı kurallarla bir set daha
ekleyebilirsin. Raporda neden eklediğini yaz. En fazla 6 ek set üret.

## Hangi palet rengi hangi doku (eşleme tablosu)

Unity'nin triplanar shader'ı yüzeyin rengine bakıp dokuyu seçecek. Bunun için bir eşleme tablosu çıkar:

1. **Palet renklerini topla.** `ArtSource/*/_build/*.py` içindeki bütün `cell_of('#RRGGBB')` çağrılarını tara. Her rengin
   hangi parçada kullanıldığını değişken adından, yorumdan ve çağıran fonksiyondan çıkar.
2. **Koddan kurulan arena renklerini topla.** `Assets/_Game/Scripts/Runtime/Modes/**/*.cs` içindeki
   `static readonly Color ... = new(...)` tanımlarını ve `ArenaKit.Box/Cylinder/LongBox(... , <renk>)` çağrılarını
   **sadece oku**. Bu renkler de eşlemeye girsin; değerleri 0–1 float, hex'e çevir.
3. **Her renge bir doku anahtarı ver**, ya da `null` (dokusuz kalsın: neon, ışık, cam, su, araba boyası, oyuncu renkleri).
   - **Bir hex farklı malzemelerde kullanılıyorsa** (ör. aynı gri hem yolda hem bina duvarında): Unity renge göre
     seçtiği için tek bir anahtar zorunlu. En sık kullanılan yüzeyin anahtarını seç. Çakışmayı bütün kaynaklarıyla
     birlikte `surfaces.json` içindeki `conflicts` listesine yaz:
     `{ "hex": "...", "chosen": "Asphalt", "uses": [{ "source": "...", "wanted": "Plaster" }, ...] }`.
   - Dokunun yüzeyde nasıl kullanılacağını da yaz:
     - `"base"`: dokunun kendi rengi kullanılır (asfalt, çim, toprak, kum, kaya, tuğla).
     - `"detail"`: palet rengi korunur, `_Detail` ile çarpılır (boyalı metal, plastik, renkli beton).

Tabloyu `Assets/_Game/Art/Surfaces/surfaces.json` dosyasına yaz:

```json
{
  "sets": [
    { "key": "Asphalt", "tileMeters": 4, "resolution": 2048, "metallic": 0, "smoothness": 0.15,
      "directional": false, "files": ["Asphalt/Asphalt_BaseColor.png", "..."] }
  ],
  "palette": [
    { "hex": "#3A3D42", "source": "ArtSource/City/_build/build_city.py:road_surface", "surface": "Asphalt", "use": "base" },
    { "hex": "#D6D8DE", "source": "Modes/Party/PaintMode.cs:BareA", "surface": "Concrete", "use": "detail" },
    { "hex": "#FF3B30", "source": "...", "surface": null, "use": null, "why": "oyuncu rengi" }
  ],
  "conflicts": [
    { "hex": "#8A8D92", "chosen": "Concrete", "uses": [{ "source": "...", "wanted": "Concrete" }, { "source": "...", "wanted": "Plaster" }] }
  ]
}
```

## Teknik yöntem (Blender, kodla, yeniden üretilebilir)

- **Proje kökü:** `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- **Kod:** Her şeyi tek bir Python betiğiyle kur: `ArtSource/Textures/_build/build_surfaces.py`. Kaynak dosyayı
  `ArtSource/Textures/Surfaces.blend` olarak kaydet. Betik bir set anahtarı alıp yalnızca onu yeniden üretebilsin.
- **Prosedürel shader node'ları kullan:** Noise (Detail/Roughness/Lacunarity ayarlarıyla; Blender 4.1+'da Musgrave
  node'u yok, Noise'un içine birleşti), Voronoi, Brick (yalnız harç maskesi için), Math, ColorRamp, Bump. İnternetten doku indirme ve hazır doku
  kütüphanesi kullanma.
- **Dikişsizlik.** Gürültüleri **periyodik koordinatla** besle. Bake düzleminin UV'si (u, v ∈ [0,1]) için:
  - **4D Noise/Voronoi'ye ver:** `(cos 2πu, sin 2πu, cos 2πv)` vektörü ve `W = sin 2πv`.
  - **Frekans çarpanı:** Önce bu 4D vektörü bir yarıçapla ölçekle (ör. 1/2π × frekans). Gürültü karo içinde böyle döner,
    kenarda kendine bağlanır.
  - **Wave texture node'unu kullanma.** 4D almaz ve içeride koordinatı sabit bir katsayıyla çarpar; Scale = 3 üç tekrar
    vermez. Bands modu da x + y + z toplamını kullanır.
    - Dalgaları Math node'larıyla kendin kur: `sin(2π · k · u)` (ya da v), burada k tam sayı.
    - Kıvrım gerekiyorsa u'ya periyodik beslenen 4D Noise'dan küçük bir kayma ekle.
    - Bu özellikle `Sand` dalgacıkları, `WoodPlanks` damarı ve `MetalCorrugated` olukları için geçerli.
  - **Brick texture:** Scale = 1 ver. Vektöre UV ver ve tuğla genişliğini ve sıra yüksekliğini 1/N seç: genişlik için
    N tam sayı, sıra için N çift sayı.
    - **Brick'in tuğla başına rastgele rengini (Color1/Color2 karışımı) kullanma.** Kaydırmalı sıralarda karo kenarına
      denk gelen tuğlanın iki yarısı farklı renk alır ve dikiş olur.
    - Brick'ten yalnızca harç maskesini (Fac) al. Tuğla tonu oynamasını periyodik 4D Noise ile ver.
    - `WoodPlanks` tahta aralıkları ve `ConcretePanels` derzleri de aynı mantıkla: maske Math/Brick'ten, ton farkı
      periyodik gürültüden gelsin.
  - **Kare ve ızgara desenler** (`MetalTread` elmasları dahil): karo boyuna tam sayıda tekrar sığsın, `fract(u · N)`
    gibi Math node'larıyla kur.
  - **Karo kenarına denk gelen derz ve boşluklar** (`ConcretePanels` derzi, `BrickWall` harcı, `WoodPlanks` aralığı):
    kenarda her iki yana **yarım genişlikte** olsun. Böylece döşenince tam genişlik çıkar, çift kalınlıkta görünmez.
- **Bake ayarları:**
  - **Motor ve sahne:** Cycles, 1×1'lik düzlem, tam UV. Bake **düzlemin kendisine** yapılsın; Selected to Active
    kullanma.
  - **BaseColor:** Rengi Emission'a bağlayıp **EMIT** bake et.
  - **Detail bake edilmez.** BaseColor'dan numpy ile türetilir (aşağıda).
  - **Normal:** `Bump` node'unun çıkışını **Principled BSDF'in Normal girişine** bağla ve **NORMAL** bake et (tangent
    space; Swizzle +X +Y +Z, yani OpenGL, Y+).
    - **Normal bake görüntüsü float olsun:** `bpy.data.images.new(..., float_buffer=True)` ile oluştur, kayıtta
      `image_settings.color_depth = '16'` kullan. Görüntü 8 bit oluşturulursa Blender bake'i içeride 8 bit tutar ve PNG'yi
      16 bit kaydetmek bantlanmayı geri getirmez.
    - Roughness bake görüntüsünü de float oluşturmak zararsız; öyle yap.
    - **Bump Distance metre değil, karo oranıdır.** Bake düzlemi 1×1 ve karonun tamamına karşılık geliyor. Bu yüzden
      **Bump Distance = gerçek derinlik (m) / karo boyu (m)**. Örnek: 4 m'lik asfaltta 1 cm derinlik 0.0025, 1 m'lik
      plastikte 0.01.
    - Strength = 1 tut; şiddeti gerçek derinlikle ayarla ki setler birbirini tutsun.
    - Önerilen derinlikler:
      - derz, harç ve tahta aralığı 5–10 mm,
      - asfalt agregası ve çakıl 3–8 mm,
      - beton gözeneği 1–2 mm,
      - oluklu sac oluğu 15 mm,
      - elmas desen 2 mm,
      - plastik ve boyalı metal en fazla 0.5 mm.
  - **Roughness:** **ROUGHNESS** bake et. Bu ayrı bir görüntü üretir; birleştirme aşağıda.
    - **Roughness ortalaması hedefe oturmalı:** ColorRamp çıkışının ortalaması **1 − smoothness** (tablodaki) olsun,
      oynama ±0.08 içinde kalsın.
  - **Hedef görüntülerin colorspace'i belirleyicidir:**
    - BaseColor bake görüntüsü **sRGB** olsun.
    - Detail, Normal ve Roughness bake görüntüleri **Non-Color** olsun.
    - Kayıtta **"Save as Render" kapalı** olsun, böylece View Transform'un (Filmic/AgX) etkisi olmaz. Yine de sahneyi
      Standard'a almak zarar vermez.
  - **EMIT bake:** Emission Strength = 1 olsun, yoksa değerler kayar.
  - **Margin:** Bake margin 0 olsun (düzlem tam UV kaplıyor) ya da margin tipi Extend olsun.
  - **Kalite:** EMIT (BaseColor) bake'inde 1–4 sample yeter. **NORMAL ve ROUGHNESS bake'inde 16 sample** kullan, yoksa
    bump kenarları tırtıklı çıkar. Denoise kapalı.
- **Bake sonrası numpy ile son işler.** `image.pixels` ile tek tek okuma ve yazma 2048²'de çok yavaş, set başına
  dakikalar sürer. Bunun yerine `image.pixels.foreach_get(buf)` ile numpy dizisine al, `image.pixels.foreach_set(buf)`
  ile geri yaz, sonra kaydet.
  - **Detail:** BaseColor'dan luminance al (`0.2126 R + 0.7152 G + 0.0722 B`). Ortalamayı 0.5'e kaydır. Ton aralığını,
    değerlerin %1 ve %99 dilimleri **0.5 ± 0.06** içine girecek şekilde ölçekle (`d = 0.5 + (l − ort) × k`). Sonra
    [0,1]'e kırp ve gri olarak R = G = B'ye yaz.
    - Unity'de ×2 sonrası bu, palet rengini 0.88–1.12 arasında oynatır; BaseColor'daki ±%12 hedefiyle tutarlı.
    - **`PaintedMetal` ve `Plastic` için ±0.04** kullan.
    - Malzeme hissinin çoğu Normal ve Smoothness'tan gelecek; Detail'i sakin tut.
    - Yalnızca çarparak normalize etme, açık yüzeyler patlar.
    - Kırpmadan sonra ortalama 0.5 ± 0.02 dışına çıkarsa kaydırmayı bir kez daha yap.
  - **MetallicSmoothness:** Tek bir RGBA görüntüde birleştir: R = metallic (sabit değer ya da metallic maskesi),
    G = B = 0, A = 1 − roughness. Ortalama A'yı kontrol et; tablodaki smoothness'ten 0.03'ten fazla saparsa kaydır.
    - Kaydederken `image_settings.color_mode = 'RGBA'` olsun, yoksa alfa kaybolur.
    - Görüntü Non-Color olsun ve alpha mode straight olsun (premultiply yok).
- **Renk ile yüzey yüksekliği birbirine bağlı olsun:** çatlak ve derz gibi çukurlar biraz daha koyu, tepeler biraz daha
  açık. Detail haritası BaseColor'ın parlaklığından türesin ve ortalaması 0.5'e normalize edilsin.

## Kontrol (bitirmeden önce hepsini yap)

1. **Dikiş kontrolü:**
   - Her setin BaseColor'ını 3×3 yan yana döşeyip iç kenarlardaki piksel farkını ölç.
   - Sol-sağ ve üst-alt sınırdaki ortalama mutlak fark, karonun kendi içindeki komşu piksel farkının **1.5 katından az**
     olsun. Değilse düzelt.
   - Aynı kontrolü **Normal haritasına da** uygula; bump, dikişi BaseColor'dan daha kolay ele verir.
2. **Detail kontrolü:** Kaydedilmiş PNG'yi geri okuyup ham değerlere bak (Non-Color). Ortalama 0.5 ± 0.02 olsun, %1–%99
   dilimleri 0.5 ± 0.06 (`PaintedMetal` ve `Plastic`'te ±0.04) içinde kalsın, R, G ve B eşit olsun.
3. **MetallicSmoothness kontrolü:** PNG'yi geri okuyup alfa kanalının gerçekten kaydedildiğini (hep 1 değil) ve
   ortalama A'nın tablodaki smoothness'e **±0.03** yakın olduğunu doğrula (üretimdeki sınırla aynı). Normal haritasında ortalama renk ~(0.5, 0.5, 1)
   olsun.
4. **Önizleme:** Her setten bir render al: `ArtSource/Renders/surface_<Anahtar>.png`.
   - 3×3 döşenmiş bir zemin düzlemi, üstünde bir küp ve bir küre olsun (triplanar benzeri görünüm için küpe kutu izdüşümü
     kullan).
   - Öğle güneşi gibi tek sert ışık; kamera 10 m'den 30° açıyla baksın.
   - İkinci kare 2 m'den yakın çekim olsun.
5. **Rapor:** `ArtSource/Textures/_build/surfaces_report.json`. Her set için:
   - çözünürlük,
   - BaseColor ve Normal dikiş skorları,
   - Detail ortalaması,
   - metallic ve smoothness,
   - üretim süresi,
   - eklendiyse neden eklendiği.
6. **Kısa özet:** Bitince hangi setlerin üretildiğini, eşleme tablosunda kaç rengin hangi dokuya bağlandığını ve hangi
   renklerin bilerek dokusuz bırakıldığını yaz.

## Yapma listesi

- Modellere, FBX'lere, `city_palette.png`'ye, sahnelere, prefab'lara, materyallere ve `.cs` dosyalarına dokunma. Kodu
  yalnızca oku.
- `Assets/_Game/Art/Surfaces/` dışında `Assets` altına dosya yazma. `.meta` dosyası yazma.
- Yazı, logo, çizgi, numara ve ok çizme.
- Fotoğraf gerçekçiliğinde, yüksek kontrastlı ve kirli doku üretme.

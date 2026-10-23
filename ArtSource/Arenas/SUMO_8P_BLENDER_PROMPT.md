# Car Party — sumo adalarını 8 oyuncuya göre yeniden kur (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununda **Sumo** ve **Taç Kapma** modları aynı 6 havada uçan adada oynanıyor (Sumo:
rakibi platformdan it; Taç Kapma: ortadaki halkada tek başına kal). Oda 8 kişiye kadar çıkıyor, ama adalar 4 oyuncu için
çizilmiş:

- Her adada yalnızca 4 başlangıç işareti var. Oyun 5.–8. arabanın yerini o anda kendisi buluyor.
- Küçük adalar 8 araba için dar.

Bu 6 adayı 8 oyuncuya göre elden geçir: **her adanın kimliğini koru**, yeterince büyüt, 8 başlangıç işareti koy, Taç
Kapma halkasını büyüt ve FBX'i yeniden dışa aktar. Blender betiklerini değiştireceksin; **Unity kodu yazma**. Unity,
işaretleri ve halkayı modelden kendisi okuyor ve yeni FBX gelince adaları kendisi yeniden kuruyor.

## Önce mevcut sistemi incele

Hepsi `ArtSource/Arenas/_build/` altında. Adalar kodla kuruluyor; bu betikleri **değiştirerek** çalış, yeniden
üretilebilir kalsın:

| Dosya | Ne |
|---|---|
| `build_sumo.py` | Ana betik: 6 adayı kurar (`ARENA_01_dohyo` … `ARENA_06_islands`, X'te 150 m arayla), `SumoArenas.blend`'i kaydeder, `sumo_meta.json`'u yazar. |
| `sumo_arenas_a.py` | `a01` dohyo, `a02` hexagon, `a03` cross. |
| `sumo_arenas_b.py` | `a04` donut, `a05` tiers, `a06` islands. |
| `sumo_lib.py`, `arena_lib.py` | Yardımcılar (`MB`, `mk`, `loft_out`, `circle`, palet hücreleri `cell_of`, `markers` …). |
| `verify_sumo.py` | Doğrulama: yol yüzeyi, çevre süsleri, başlangıç aralıkları, üçgen sayıları. |
| `export_fbx.py`, `render_views.py`, `spec_sumo.json` | FBX dışa aktarımı ve önizleme render'ları. |
| `sumo_meta.json` | Her adanın yarıçapı (`rmax`), başlangıçları, halkası, engelleri. |

Önizlemeler `ArtSource/Renders/Arenas/Sumo_0N_<ad>_top.png` ve `_3q.png` dosyalarında. Çıktı:
`Assets/_Game/Art/Arenas/SumoArenas.fbx`.

Bugünkü durum (`sumo_meta.json`):

| Ada | Yarıçap | Başlangıç halkası | Not |
|---|---|---|---|
| 01 dohyo | 18 m | 11 m | Düz yuvarlak; halka ortada. |
| 02 hexagon | 22 m | 13 m | 6 tampon engel, ortada tepe ve halka. |
| 03 cross | 27 m | 14 m | Haç biçimi, dönen süpürücü kol, kırılabilir dubalar, variller, sandıklar. |
| 04 donut | 23.9 m | 16 m | Ortası boş halka, 2 duvar, kırılabilirler. |
| 05 tiers | 28.3 m | 19.8 m | Katlı, rampalar (eksenler boyunca), ortada yüksek tepe ve halka. |
| 06 islands | 25.5 m | 18.4 m | Aralarında boşluk olan adacıklar. |

## Ne yapılacak

### 1. Büyüt, kimliği koru

Her adanın oynanabilir zemini 8 araba için yetecek kadar büyüsün.

- **Hedef:** Oynanabilir zemin oyuncu başına en az **150 m²** olsun (8 oyuncuda en az ~1200 m²). Örneğin düz dohyo
  için yarıçap ≈ 20–21 m.
- **Oynanabilir zemin tanımı:** `ROAD_` nesnelerinin yukarı bakan yüzleri (normalin dikeyle açısı < 15°), XY
  izdüşüm alanlarının toplamı.
  - Tiers'ta üst kat (deck) sayılır, rampalar sayılmaz (13° eğimli bölümler 15°'nin altında kalsa bile rampa
    yüzlerini ayrıca hariç tut).
  - `DECO_` ve `SOLID_` sayılmaz.
- **Yöntem:** Bunu adanın planını (yarıçap, kol uzunluğu, adacık boyutları) büyüterek yap.
- **Ölçeklenmeyecekler** (yerleri yayılabilir, kendileri büyümez):
  - Araba ölçekli parçalar: tamponlar, dubalar, variller, sandıklar.
  - Duvar kalınlığı, rim yüksekliği ve kenar profili, rampa eğimi.
  - **Islands'taki adacıklar arası boşlukların genişliği.** Arabalar bu boşlukların üstünden atlıyor; boşluk büyürse
    atlanamaz. Adacıklar büyüsün, aralarındaki boşluk aynı kalsın.
- **Segment sayısı:** `circle()` ve benzeri çağrılardaki segment sayıları **aynı kalsın**. Yarıçap büyüyünce artırma;
  hem low-poly görünüm hem üçgen sınırı bunu gerektiriyor.
- **Gerekirse sayı artır:** Engel, kırılabilir ya da tampon sayısını orantılı artırabilirsin (ör. hexagon'da 6 tampon
  kalabilir; cross'ta kol başına dubalar artabilir).
- **Dönen kol:** Cross'taki süpürücü kol (`ROT_35_sweeper`) yeni kol boyuna uzasın. Kolun dışa aktarılan
  (başlangıç) konumu hiçbir başlangıç işaretinin üstünden geçmesin: kol ile her işaretin araba izdüşümü arasında
  ≥ 3.5 m olsun.
- **Kenar:** Kenardan düşme hissi aynı kalsın.

### 2. Tam 8 başlangıç işareti

İşaretler `MK_SPAWN_1` … `MK_SPAWN_8` adıyla adanın kökü altında olsun. `markers()` yardımcısı istenen sayıda işaret
yazabiliyor.

**Sıra (en önemli kural).** Unity işaretleri adlarına göre sıralayıp oyuncu i'ye `MK_SPAWN_i`'yi veriyor: 4 kişilik odada
yalnızca 1–4, 2 kişilikte 1–2 kullanılıyor. Bu yüzden numaralar halka boyunca sırayla gitmesin. Her oyuncu sayısında
dizilim simetrik olacak şekilde şu açılarla numarala (açı, adanın kendi dönüşüne göre bir başlangıç açısı θ'dan
ölçülür):

| İşaret | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Açı | θ+0° | θ+180° | θ+90° | θ+270° | θ+45° | θ+225° | θ+135° | θ+315° |

Böylece 2 oyuncu karşı karşıya, 4 oyuncu artı biçiminde, 8 oyuncu eşit aralıklı başlıyor. Hangi açıyla başladığın (θ)
serbest; halkayı engellerden, duvarlardan ve tamponlardan uzak kalacak şekilde döndürebilirsin.

**Yön:** Her işaret adanın merkezine baksın (cross'taki dış işaretler hariç, aşağıya bak).

**Yerleşim, adaya göre:**
- **dohyo, tiers:** Tek halka, eşit aralıklı (yukarıdaki tablo).
  - Tiers'ta θ'yı rampalardan uzak kalacak şekilde seç. Bugünkü rampalar eksenler boyunca; 45° kaydırılmış bir θ
    hepsini rampaların arasına koyar.
  - Tiers'ta işaretler alt katta olsun, rampaların ağzına ve ayağına değil.
- **hexagon:** Tek halka, ama θ tek başına yetmez. 6 tampon 60° arayla, 8 işaret 45° arayla duruyor; hangi θ seçilirse
  seçilsin işaretlerden biri bir tampona en fazla 7.5° uzak kalır (13 m yarıçapta ~1.7 m). Şunları serbestçe birleştir:
  - Başlangıç halkasını tampon halkasından belirgin biçimde farklı bir yarıçapa koy (tamponların içinde ya da dışında).
  - Açıları tablodakinden en fazla ±10° kaydır; sıra kuralı geçerli kalsın.
  - Tamponları yeniden dağıt (sayı 6 kalsın, hexagon'un altıgen düzeni bozulmasın).
- **donut:** Tek halka, halkanın düz kısmının üstünde (deliğe ya da duvarlara değil). Duvarlara denk gelmesin diye θ'yı
  ayarla. Eşit aralık tutmuyorsa açıları en fazla ±10° kaydırabilirsin; sıra kuralı geçerli kalsın.
- **cross:** Eşit 45°'lik halka haçta tutmaz: köşegendeki 4 işaret kolların arasındaki boşluğa düşer. Bunun yerine
  **kol başına 2 işaret** koy:
  - **Hangi kola:** 1–4 kolların dış konumunda (1: +X, 2: −X, 3: +Y, 4: −Y), 5–8 aynı kolların ikinci konumunda
    (5: +Y, 6: −Y, 7: −X, 8: +X). Böylece 2 ve 4 kişide yine simetrik.
  - **6 oyuncu:** 1–6 kullanılınca X kollarında birer, Y kollarında ikişer araba olur. Bu bilinçli bir seçim; özette
    belirt.
  - **Arka arkaya dizme.** Aynı kolun iki arabası tam arka arkaya durursa ikisi de merkeze baktığı için dıştakinin
    burnu içtekinin arkasına gelir; Sumo'da bu, içtekinin ilk saniyede arkadan itilmesi demek.
    - **Kol yeterince genişse:** İkisini çapraz diz, yani biri kol ekseninin bir yanına, öbürü öbür yanına kaysın.
      Yanal kayma, iki izdüşüm kolun uzunluğu boyunca üst üste binmeyecek kadar olsun; böylece dıştakinin önünde
      içteki değil, boş zemin olur.
    - **Kaymalar merkeze göre 180° dönel simetrik olsun.** +X kolundaki dış araba +Y yanına kaydıysa, −X kolundaki dış
      araba −Y yanına kaysın. +Y kolundaki dış araba −X yanına kaydıysa, −Y kolundaki +X yanına kaysın. İçtekiler de
      aynı kurala uysun.
    - **Neden:** Aynı yana kayarlarsa 1–2'nin ve 1–4'ün ağırlık merkezi kayma kadar (2–3 m) kayar ve aşağıdaki ≤ 2 m
      simetri kontrolü düşer. O kontrol cross'ta düşerse ilk bakacağın yer bu.
    - **Değilse:** Kolu bunun için genişletebilirsin. Ya da dıştakini birkaç derece (10–20°) içe döndür; burnu
      içtekinin arkasına değil yanından geçen bir çizgiye baksın.
- **islands:** Halka kuralı yok. Her işaret bir adacığın düz kısmında olsun; işaretler adacıklara olabildiğince eşit
  dağılsın (en az 2 adacığa).
  - 1–2 farklı adacıklarda ve merkeze göre karşı karşıya olsun.
  - 1–4 en az 2 adacığa yayılsın, merkeze göre simetrik olsun.

**Simetri ölçüsü** (cross ve islands için, doğrulamada da bu kullanılır): 1–2'nin ve 1–4'ün ağırlık merkezi (XY
ortalaması), ada merkezine **≤ 2 m** uzakta olsun.

**Araba izdüşümü:** İşaret, arabanın XY merkezidir (Unity arabanın pivotunu işarete koyar; pivot, gövdenin ortasından
en fazla 0.15 m uzakta). İzdüşüm, işaret merkezli ve işaretin yönünde **2.2 × 5.2 m**'lik dikdörtgendir. Bu boyut, oyunun
en büyük modelini (2.1 × 5.16 m) kapsar.

**Mesafeler** — hepsi **araba izdüşümünden** ölçülür, yani işaret noktasından değil, bu dikdörtgenin en yakın
noktasından. İşaret merkezleri için ayrı bir kural yok.
- Herhangi iki arabanın izdüşümleri arası **≥ 3.5 m** (cross'ta arka arkaya duranlar için bu, merkezler arası
  ≥ 8.7 m demek).
- Her izdüşüm en yakın kenardan (düşüş, delik, adacık kenarı) **≥ 3 m** uzakta (araba merkeze baktığı için en yakın
  nokta arka tampondur).
- Engellerden, rampalardan, kırılabilirlerden, dönen koldan ve tepenin eteğinden **≥ 3.5 m** uzakta.

**Zemin:** İşaretin altındaki izdüşüm tamamen **düz** zemin olsun (eğim < 3°). Tepe eteği ve rampa eğimi de buna dahil.

### 3. Taç Kapma halkası

Halka (`MK_HILL`) yalnızca halkası olan adalarda var: dohyo, hexagon, tiers.

- **Boyut:** Halka yarıçapı 4.5 m'den **6 m**'ye çıksın (8 araba sığsın, yine de dar kalsın). Zemindeki halka çizimi
  ya da decal'i ve hexagon'daki tepe tabanı (`hill_base_r`) buna göre büyüsün.
  - Hexagon'da tepe tabanı büyüyünce eteği başlangıç işaretlerine yaklaşır. 2. bölümdeki "tepe eteğinden 3.5 m" ve
    "eğim < 3°" kuralları buraya da uygulanır.
- **Unity halkayı nereden okuyor:** Halka yarıçapını `MK_HILL` boşluğunun **X ölçeğinden** okuyor. Unity'deki değer,
  sahneye yerleştirilmiş kopyanın `lossyScale.x`'i; kökler ölçeksiz olduğu için bu, boşluğun kendi ölçeğine eşit.
  - Bugün `sumo_lib.markers()` bunu `(4.5, 1, 1)` olarak sabit yazıyor ve mevcut `export_fbx.py` ayarlarıyla
    (`apply_unit_scale=True`, `apply_scale_options='FBX_SCALE_ALL'`) Unity'ye tam 4.5 olarak geliyor.
  - `markers()`'a bir `hill_r` parametresi ekle; ölçek `(hill_r, 1, 1)` olsun, dönüş yok.
  - **Dışa aktarım ayarlarını değiştirme.**
- **Ölçeği şöyle kontrol et:** Dışa aktardıktan sonra FBX'i boş bir Blender sahnesine geri içe aktar (`apply_unit_scale`
  açık, varsayılan ayarlar). Her `MK_HILL*` boşluğunun dünya ölçeğini (`matrix_world.to_scale().x`) ve kökünün dünya
  ölçeğini raporla.
  - Kökler 1.0, halka 6.0 (±0.01) olmalı.
  - 100 ya da 0.01 katı görürsen dur. Dışa aktarım ayarlarına dokunmadan, bulduğun değerlerle raporla.
- **Meta:** `sumo_meta.json`'a her ada için `hill_r` alanını yaz (halkası olmayanlarda `null`).

### 4. Çevre süsleri

Çevre süsleri (`_env_islets`, `_env_frames`, `_env_clouds`) adanın yeni boyuna göre dışarı kaysın.

- `verify_sumo.py`'deki "oynanan alandan en az 6 m" kuralı korunsun.
- **Süsler dahil her şey adanın kökünden X'te ±75 m içinde kalsın.** Adalar 150 m arayla duruyor; komşu adanın
  süsleriyle çakışmasın.

### 5. Merkez işareti

`MK_ARENA_CENTER` ve zemin yüksekliği aynı kalsın. Unity, zemin yüksekliğini merkez işaretinden okuyor; düşme
yüksekliği ona göre.

## Kurallar

- **Stil aynı:** Keskin, köşeli, low-poly, düz renk. Tek malzeme ve tek doku:
  `Assets/_Game/Art/City/city_palette.png`; her yüz bir palet hücresine.
  - **Palet dolu** (256 hücrenin hepsi kullanımda), **yeni renk ekleme**. Yalnızca mevcut hücreleri kullan; mevcut
    adaların renkleri zaten palette.
  - `L.finish` yeni hücre isterse betik dursun ve raporla.
- **Adlar aynı kalsın:** `ARENA_0N_<ad>`, `ROAD_`, `SOLID_`, `DECO_`, `ROT_`, `BRK_` önekleri ve `MK_` işaretleri. Unity bunlarla
  çalışıyor:
  - `ROAD_` sürülen zemin,
  - `SOLID_` çarpışan,
  - `DECO_` görsel,
  - `ROT_` dönen,
  - `BRK_` kırılabilir prop.
- **Konum:** Adaların kök konumları (X'te 150 m aralık) aynı kalsın.
- **Üçgen sayısı:** Ada başına mevcutların en fazla **1.6 katı**.
- **Dışa aktarım:** `export_fbx.py` ile, aynı ayarlarla `Assets/_Game/Art/Arenas/SumoArenas.fbx`'in **üstüne yaz**.
  Kaynağı `ArtSource/Arenas/SumoArenas.blend` olarak kaydet. **.meta dosyası yazma.**

## Kontrol (bitirmeden önce)

1. **`verify_sumo.py`'yi güncelle ve çalıştır.** Sonuç `vsumo_last.json`'a yazılsın.
   - **Tutmayan kontrol:** Düzeltip yeniden çalıştır. Makul birkaç denemeden sonra hâlâ düzeltemiyorsan dur ve hangi
     kontrolün, hangi adada, neden tutmadığını raporla; dönmeye devam etme.
   - **Mevcut kontroller:** `spawn_min_dist` yerine 8 işaretin tüm çiftleri arasındaki en kısa izdüşüm mesafesine
     baksın.
   - **Yeni kontroller:**
     - **İşaret sayısı ve sırası:**
       - Her adada tam 8 işaret.
       - dohyo, hexagon, tiers ve donut'ta 1–8'in açıları tablodakine ±10° uysun.
       - cross ve islands'ta 1–2'nin ve 1–4'ün ağırlık merkezi ada merkezine ≤ 2 m.
     - **Mesafeler:** Her izdüşüm için kenara, engele, kırılabilire, dönen kola ve tepe eteğine en kısa mesafe; her
       iki izdüşüm arası mesafe.
     - **Cross'ta arka arkaya:** Dış arabanın burnundan ileri doğru (5 m) çizilen çizgi, aynı koldaki içteki arabanın
       izdüşümüne değmesin.
     - **Zemin:** İzdüşümün dört köşesi ve merkezi için aşağı ray at. Beşi de bir `ROAD_` nesnesine çarpsın (`DECO_` yok
       sayılır; farklı `ROAD_` nesneleri olabilir), çarpma yükseklikleri birbirinden en fazla ±5 cm farklı olsun.
     - **Halka:** `MK_HILL` ölçeği ve 3. bölümdeki geri içe aktarma sonucu.
     - **Alan:** Oyuncu başına oynanabilir zemin (1. bölümdeki tanım).
     - **Sınır:** Her adanın her nesnesi (süsler dahil) kökten X'te ±75 m içinde.
2. **Önizleme:** `render_views.py` ile `ArtSource/Renders/Arenas/` altına her adanın tepe ve 3/4 görünüşünü yeniden al.
   Tepe görünüşünde 8 araba izdüşümünü numaralarıyla ve halkayı belirgin renkle göster (yalnızca render için,
   modelde değil).
3. **Kısa özet yaz.** Her ada için:
   - eski ve yeni yarıçap,
   - zemin alanı (oyuncu başına),
   - başlangıç düzeni ve seçtiğin θ (hexagon'da halka yarıçapı, açı kaymaları ve tampon yerleri; cross'ta çapraz mı
     döndürülmüş mü dizdiğin ve 6 oyunculu dağılım),
   - en kısa izdüşüm aralığı ve kenar mesafesi,
   - halka yarıçapı (geri içe aktarmadaki değeriyle),
   - üçgen sayısı,
   - kimliği korumak için verdiğin kararlar.

## Yapma listesi

- Unity sahnelerine, prefab'lara, `.cs` dosyalarına ve `.meta` dosyalarına dokunma.
- Palete yeni renk ekleme.
- Adaların temasını değiştirme (dohyo yine dohyo, donut yine donut).
- Araba ölçekli parçaları, adacıklar arası boşlukları ve segment sayılarını büyütme.
- Dışa aktarma ayarlarını değiştirme.

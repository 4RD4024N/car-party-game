# Car Party — yükleme ekranı için Blender görselleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununun yükleme ekranı için Blender'da sahneler kur ve **yukarıdan, ortografik
PNG render'ları** al. Bu iş 3D model teslimi değil, görsel teslimidir: oyun bu PNG'leri ekranda 2D olarak çiziyor.

**Ekran:** Siyah bir arka planın ortasında, yukarıdan bakılan dairesel bir toprak pist var. Pistin ortası çimenlik.
Pistin üstünde 10 araba saat yönünde dönüyor: tepeye çıkarken yavaşlıyorlar, aşağı inerken hızlanıyorlar. Arkalarından
hafif toz kalkıyor. Çimenliğin tam ortasında yüklenen oyun modunun logosu duruyor.

**Oyun bu ekranın neyini kendisi yapıyor:** arabaları pist üstünde döndürüp konumluyor, arabaları oyuncu renklerine
boyuyor, arabaların gölgesini çiziyor, tozu çiziyor, logoyu koyuyor. Bunların hiçbirini render'a koyma.

## Genel kurallar

- **Proje kökü:** `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- **Kamera:** Tam tepeden bakan, **ortografik** kamera (perspektif yok). Kamera aşağı (−Z) bakar, görüntünün üstü
  Blender +Y. Lens bozulması, alan derinliği, motion blur, vignette yok.
- **Render:** PNG, RGBA, 8 bit, **şeffaf arka plan** (Film → Transparent). Renk yönetimi: View Transform
  **Standard** (Filmic/AgX değil), Look None, Exposure 0, Gamma 1. Böylece renkler oyunda olduğu gibi görünür.
- **Motor:** Cycles ya da EEVEE, hangisi temiz sonuç verirse. Gürültü kalmasın (Cycles'ta denoise açık).
- **Işık:** Yumuşak, tepeden hafif sol üstten gelen bir güneş ve hafif bir gökyüzü dolgusu. Bütün render'larda
  **aynı ışık** kullanılsın, görseller yan yana tutarlı dursun.
- **Stil:** Temiz, hafif stilize, okunaklı bir oyun görseli. Fotogerçekçi değil ama düz renkli de değil: hafif
  pahlar, yumuşak gölgelenme, ince detay. Küçük boyda da okunmalı (araba ekranda 60–90 piksel boyunda görünecek).
- **Kod ile kur, yeniden üretilebilir olsun:** `ArtSource/UI/_build/build_loading.py` yaz. Betik sahneleri kurup
  bütün PNG'leri render alsın. Kaynak dosyayı `ArtSource/UI/Loading.blend` olarak kaydet.
- **Çıktı klasörü:** `Assets/_Game/UI/Resources/Loading/`. Dosya adları aşağıda yazdığı gibi, birebir (küçük harf).

## 1. Pist: `loading_track.png`

Tek görsel, **2048 × 2048** piksel, kare.

**Ölçüler kesin olsun.** Oyun bu görseli pist çizgisi bu oranlarda olacak şekilde yerleştiriyor; arabalar pistin orta
çizgisinde dönüyor. Sahneyi metre cinsinden şöyle kur (dünya merkezi = görselin merkezi):

| | Yarıçap (m) |
|---|---|
| Pistin orta çizgisi (arabaların yolu) | 10.0 |
| Pistin iç kenarı (çimin bittiği yer) | 8.3 |
| Pistin dış kenarı | 11.7 |
| Görselin kenarı (kamera ortografik ölçeği **24.6 m**, yani merkezden kenara 12.3 m) | 12.3 |

- **Toprak pist (8.3 – 11.7 m arası halka):** Sıkışmış, kuru, açık-orta kahverengi toprak yol.
  - Orta çizginin iki yanında, merkezden ~9.4 m ve ~10.6 m'de, iki silik tekerlek izi oluğu.
  - İnce çakıl ve taş benekleri, hafif çukurlar, renk dalgalanması.
  - Kenarlarda biraz kabarmış, düzensiz toprak sırtı.
  - Bütün halka boyunca **eşit yoğunlukta** olsun: arabalar her yerden geçiyor, hiçbir bölge ötekinden belirgin
    farklı durmasın. Pistin üstünde araba, tabela, iz kaydırıcı ya da çizgi gibi nesne yok.
- **Çimenlik (merkezden 8.3 m'ye kadar):** Kısa, hafif, canlı yeşil çim.
  - Kenarında, toprağa geçişte, düzensiz bir çim saçağı olsun; çim toprağın üstüne hafifçe taşabilir.
  - Ortaya doğru biraz daha açık ton.
  - Dağınık birkaç küçük ot tutamı ve birkaç minik kır çiçeği (beyaz/sarı) olsun, çok az.
  - **Merkezden 4.5 m'lik daire içinde detay sade kalsın:** oyun buraya mod logosunu koyuyor. Tutam ve çiçek koyma,
    yalnızca düz çim tonu kalsın.
- **Dış kenarın dışı (11.7 m'den 12.3 m'ye):** Görselin köşeleri dahil **tamamen şeffaf**. Pistin dış kenarı keskin
  bir çizgi olmasın. 11.7 m'den 12.1 m'ye toprak kırıntıları ve tek tük çim tutamlarıyla yumuşakça bitsin, sonra
  şeffaflık başlasın.
- Ağaç, bina, insan, araba, yazı yok. Yalnızca zemin.

## 2. Arabalar: 3 tip × 2 katman

Oyun 10 arabayı bu 3 tipten karışık seçip her birini farklı oyuncu rengine boyuyor. Bunun için her araba **iki ayrı
render** olarak teslim edilir: boyanacak kısım (`paint`) ve boyanmayacak her şey (`detail`). Oyun önce `paint`'i
seçtiği renkle çarparak çizer, üstüne `detail`'i olduğu gibi koyar.

| Tip | Ne | Ölçü (uzunluk × genişlik, m) |
|---|---|---|
| `sedan` | 4 kapılı klasik sedan, uzun kaput ve bagaj | 4.4 × 1.8 |
| `hatch` | Kısa, toplu, sportif hatchback | 3.9 × 1.75 |
| `pickup` | Kabinli, arkası açık kasalı küçük kamyonet; kasa boş | 4.6 × 1.85 |

- **Dosyalar:** `loading_car_<tip>_paint.png` ve `loading_car_<tip>_detail.png`. Toplam 6 dosya.
- **Boyut:** Her biri **512 × 256** piksel. Kamera ortografik ölçeği **5.0 m** (görselin uzun kenarı 5 m). Araba
  görselin tam ortasında.
- **Yön:** Arabanın **önü görselin sağına** (+X) bakar. Arabanın solu görselin üstünde, sağı altında kalır.
- **İki katman aynı kamerayla, aynı karede alınmalı** (piksel piksel üst üste oturacak). Sahneyi değiştirme,
  yalnızca görünürlüğü ya da malzemeyi değiştir.
- **`paint` katmanı:** Yalnızca gövde boyası görünen yüzeyler: kaput, tavan, kapılar, çamurluklar, bagaj, kasa
  kenarları.
  - Renk **beyaz/açık gri boya**, ışık ve gölgelenme işlenmiş hâliyle. Oyun bu görseli renkle çarpacak; kaputun
    kıvrımı, tavanın yumuşak parlaması böylece her renkte görünür.
  - Siyah ya da koyu ton kullanma: çarpınca renk kaybolur. En koyu boya pikseli orta gri (~%45) olsun.
  - Boya olmayan her şey bu görselde **şeffaf** olsun.
- **`detail` katmanı:** Boya dışındaki her şey: camlar (koyu, hafif mavi yansımalı), tekerler (yukarıdan görünen
  lastik kenarları), farlar, stop lambaları, krom ve plastik trimler, aynalar, tavan çizgileri, kapı aralıkları,
  kasanın içi (pikap).
  - Boya yüzeyleri bu görselde **şeffaf** olsun ki alttaki boyalı katman görünsün.
  - Kapı aralıkları ve panel çizgileri gibi boyanın üstüne düşen ince koyu çizgiler `detail`'de kalsın.
- **Gölge yok:** Arabanın yere düşen gölgesi, zemin, yansıtıcı yüzey yok. Arka plan şeffaf. Gölgeyi oyun çiziyor.
- **Tekerler:** Yukarıdan bakınca gövdenin yanından hafifçe taşan koyu lastik sırtları görünsün. Ön tekerler düz
  dursun (direksiyon kırık değil).
- **Okunurluk:** Araba ekranda küçük görünecek. Ön ve arka kolayca ayırt edilsin: ön camın büyük, arka camın küçük
  olması ve farların açık rengi bunu sağlar.

## 3. Önizleme (teslim kontrolü)

`ArtSource/Renders/loading_preview.png` adında **1920 × 1080** bir önizleme render'ı al. Bu dosya oyuna girmez,
yalnızca kontrol içindir:

- Siyah arka plan, ortada pist (ekran yüksekliğinin ~%70'i).
- Pistin orta çizgisi üstünde 10 araba: 3 tip karışık, 10 farklı renk.
- Arabalar saat yönüne bakıyor, tepede birbirine yakın, altta aralıklı dizilmiş.
- Boyalı katman renkle çarpılmış, `detail` üstünde.

Bu önizleme, katmanların ve ölçülerin doğru oturduğunu gösterir.

## Teslim listesi

- [ ] `Assets/_Game/UI/Resources/Loading/loading_track.png` (2048 × 2048, şeffaf köşeler, ölçüler §1'deki gibi)
- [ ] `Assets/_Game/UI/Resources/Loading/loading_car_sedan_paint.png` ve `..._detail.png`
- [ ] `Assets/_Game/UI/Resources/Loading/loading_car_hatch_paint.png` ve `..._detail.png`
- [ ] `Assets/_Game/UI/Resources/Loading/loading_car_pickup_paint.png` ve `..._detail.png`
- [ ] Her araba için `paint` ve `detail` piksel piksel üst üste oturuyor; önü sağa bakıyor; gölge ve arka plan yok
- [ ] `ArtSource/UI/_build/build_loading.py` ve `ArtSource/UI/Loading.blend`
- [ ] `ArtSource/Renders/loading_preview.png`

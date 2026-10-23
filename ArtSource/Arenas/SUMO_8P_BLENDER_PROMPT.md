# Car Party — sumo adalarını 8 oyuncuya göre yeniden kur (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununda **Sumo** ve **Taç Kapma** modları aynı 6 havada uçan adada oynanıyor (Sumo:
rakibi platformdan it; Taç Kapma: ortadaki halkada tek başına kal). Oda 8 kişiye kadar çıkıyor, ama adalar 4 oyuncu için
çizilmiş:

- Her adada yalnızca 4 başlangıç işareti var. Oyun 5.–8. arabayı o anda kendisi yerleştiriyor ve bunlar bazen kenara ya da
  bir engelin dibine düşüyor (bir testte 5. ve 8. araba iki tekeri boşta başlıyor).
- Küçük adalar 8 araba için dar.

Bu 6 adayı 8 oyuncuya göre elden geçir: **her adanın kimliğini koru**, yeterince büyüt, 8 başlangıç işareti koy, Taç
Kapma halkasını büyüt ve FBX'i yeniden dışa aktar. Unity tarafı işaretleri modelden kendisi okuyor, kod yazma.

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
| 05 tiers | 28.3 m | 19.8 m | Katlı, rampalar, ortada yüksek tepe ve halka. |
| 06 islands | 25.5 m | 18.4 m | Aralarında boşluk olan adacıklar. |

## Ne yapılacak

1. **Büyüt, kimliği koru.** Her adanın oynanan zemini 8 araba için yetecek kadar büyüsün.
   - **Hedef:** Oynanabilir zemin oyuncu başına en az **150 m²** olsun (8 oyuncuda en az ~1200 m²). Örneğin düz dohyo
     için yarıçap ≈ 20–21 m.
   - **Yöntem:** Bunu adanın planını (yarıçap, kol uzunluğu, adacık konumları) büyüterek yap.
   - **Ölçeklenmeyecekler:** Araba ölçekli parçalar (tamponlar, dubalar, variller, sandıklar, duvar kalınlığı, rim
     yüksekliği, rampa eğimi) **büyümesin**; sadece yerleri yayılsın.
   - **Gerekirse sayı artır:** Engel, kırılabilir ya da tampon sayısını orantılı artırabilirsin (ör. hexagon'da 6 tampon
     kalabilir; cross'ta kol başına dubalar artabilir).
   - **Dönen kol:** Cross'taki süpürücü kol (`ROT_35_sweeper`) yeni kol boyuna uzasın.
   - **Kenar:** Kenardan düşme hissi aynı kalsın. Rim ve kenar profili aynı.
2. **Tam 8 başlangıç işareti** (`MK_SPAWN_1` … `MK_SPAWN_8`, adanın kökü altında; `markers()` yardımcısı bunu yapıyor,
   8'e genişlet).
   - **Yerleşim:** Bir halka üzerinde eşit aralıklı olsun, her biri adanın merkezine baksın.
   - **Aralık:**
     - Komşu iki işaret arası **≥ 8 m**.
     - Her işaret, en yakın kenardan (düşüş, delik, adacık kenarı) **≥ 5 m** uzakta.
     - Engellerden, rampalardan ve kırılabilirlerden **≥ 3.5 m** uzakta.
   - **Zemin:** İşaretin altında **düz** zemin olsun (eğim < 3°); arabanın 4 tekeri de aynı düz yüzeye bassın (araba
     ~2 × 4.4 m).
   - **Donut:** İşaretler halkanın üstünde, deliğe değil.
   - **Islands:** İşaretler adacıkların ortasında, en az 2 adacığa dağılmış olsun.
   - **Tiers:** İşaretler alt katta olsun; rampaların ağzına koyma.
3. **Taç Kapma halkası** (`MK_HILL`, yalnızca halkası olan adalarda: dohyo, hexagon, tiers).
   - **Boyut:** Halka yarıçapı 4.5 m'den **6 m**'ye çıksın (8 araba sığsın, yine de dar kalsın). Zemindeki halka çizimi
     ya da decal'i ve hexagon'daki tepe tabanı (`hill_base_r`) buna göre büyüsün.
   - **Unity halkayı nereden okuyor:** Halka yarıçapını `MK_HILL` boşluğunun **X ölçeğinden** okuyor. `sumo_lib.markers()`
     bunu şu an `(4.5, 1, 1)` olarak sabit yazıyor. Ona bir `hill_r` parametresi ekle; ölçek `(hill_r, 1, 1)` olsun, dönüş
     yok. FBX'te bu ölçeğin korunduğunu dışa aktarımdan sonra kontrol et.
   - **Meta:** `sumo_meta.json`'a her ada için `hill_r` alanını yaz (halkası olmayanlarda `null`).
4. **Çevre süsleri** (`_env_islets`, `_env_frames`, `_env_clouds`) adanın yeni boyuna göre dışarı kaysın. `verify_sumo.py`'deki
   "oynanan alandan en az 6 m" kuralı korunsun.
5. **Merkez işareti** `MK_ARENA_CENTER` ve zemin yüksekliği aynı kalsın. Unity, zemin yüksekliğini merkez işaretinden
   okuyor; düşme yüksekliği ona göre.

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
- **Konum:** Adaların kök konumları (X'te 150 m aralık) aynı kalsın. Büyüyen ada 150 m'ye sığmalı (yarıçap < 60 m).
- **Üçgen sayısı:** Ada başına mevcutların en fazla **1.6 katı**.
- **Dışa aktarım:** `export_fbx.py` ile aynı ayarlarla `Assets/_Game/Art/Arenas/SumoArenas.fbx`'in **üstüne yaz**. Kaynağı
  `ArtSource/Arenas/SumoArenas.blend` olarak kaydet. **.meta dosyası yazma.**

## Kontrol (bitirmeden önce)

1. **`verify_sumo.py`'yi 8 başlangıca göre güncelle ve çalıştır.**
   - **Mevcut kontroller:** `spawn_min_dist` 8 işaretin tümüne bakacak.
   - **Yeni kontroller:**
     - Her işaret için kenara, engele ve kırılabilire en kısa mesafe.
     - İşaretin etrafında araba izdüşümünün (2.2 × 4.6 m, işaretin yönünde) dört köşesinin altına aşağı ray atılıp
       dördünün de aynı `ROAD_` yüzeyine, aynı yükseklikte (±5 cm) çarpması.
     - Halka yarıçapı.
     - Oyuncu başına zemin alanı.
   - Sonuç `vsumo_last.json`'a.
2. **Önizleme:** `render_views.py` ile `ArtSource/Renders/Arenas/` altına her adanın tepe ve 3/4 görünüşünü yeniden al.
   Tepe görünüşünde 8 başlangıç işaretini ve halkayı belirgin renkle göster (yalnızca render için, modelde değil).
3. **Kısa özet yaz.** Her ada için:
   - eski ve yeni yarıçap,
   - zemin alanı (oyuncu başına),
   - başlangıç halkası,
   - en kısa işaret aralığı ve kenar mesafesi,
   - halka yarıçapı,
   - üçgen sayısı,
   - kimliği korumak için verdiğin kararlar.

## Yapma listesi

- Unity sahnelerine, prefab'lara, `.cs` dosyalarına ve `.meta` dosyalarına dokunma.
- Palete yeni renk ekleme.
- Adaların temasını değiştirme (dohyo yine dohyo, donut yine donut).
- Araba ölçekli parçaları büyütme.

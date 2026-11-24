# Car Party — Harita Art Bible

Sürüm 0.1 (taslak, kullanıcı onayı bekliyor). Tarih: 2026-11-24. Kaynak: `SLOP_AUDIT.md` ölçümleri ve görüntüleri, `skills/car-party-map-art-direction/SKILL.md`.

**Tek cümle:** Yumuşak gün ışığında, sade ve okunur zeminlerin üzerinde, her haritada tek bir büyük hero, tek baskın renk ve sadece oyun bilgisine ayrılmış sarı.

## 1. Işık presetleri (kod: `CarParty.Fx.MapLook`)

Her amiral harita bu dört presetten birini, zaten sahip olduğu `DriftAtmosphere` üzerinden kullanır. Mevcut `Configure(...)` ya da `Air(...)` çağrısının yerine `atmosphere.UsePreset(MapLookPreset.Day, tweak)` yazılır. Bu yol kod arenaları ve sahne haritaları için aynıdır: sahne builder'ı aynı çağrıyı yapar ve seçim sahneye kaydedilir.

Preset kullanılmayan harita bugünkü gibi görünür. Postprocess (`PartyAtmosphere` taban: ACES, kontrast 10, doygunluk 20, bloom 0) değişmez.

| | Day | GoldenHour | Night | Interior |
|---|---|---|---|---|
| Güneş rengi | #FFF2D6 | #FFC98A | #9DB4FF (ay) | #FFF1DC |
| Güneş şiddeti | **1.35** | 1.25 | 0.35 | 0.6 + lokal ışıklar |
| Güneş eğimi | 42° | 24° | 38° | 55° |
| Güneş yönü | 325° (−35°) | 325° | 325° | 325° |
| Gölge gücü | 0.82 | 0.78 | 0.6 | 0.55 |
| Ortam: gök / ekvator / zemin | #70B8FF / #FFE8CC / #52669E | #8FA9D6 / #E8B98C / #4A4660 | #2B3A66 / #33405E / #161B2C | #C9CFD8 / #B5AE9F / #4C4A50 |
| Sis rengi, yoğunluğu (exp²) | #C2E6FF, 0.0012 | #F2C9A0, 0.0014 | #1C2440, 0.0045 | #8E8A84, 0.0008 |
| Gökyüzü: zenit / orta / ufuk | #247AF5 / #5CBDFF / #FAE0BD | #3E6FC2 / #8FB4E6 / #FFC48F | #070B1C / #142046 / #2E3C6E | #6C7A90 / #9AA8BC / #D8D0C2 |
| Bulut | 0.46 | 0.38 | 0.25 | 0.40 |
| Grade eki | yok | sıcaklık +8, doygunluk +2 | sıcaklık −6, doygunluk −4, pozlama +0.1 | yok |

**Bir haritanın yapabileceği ayar** (`MapLookTweak`; bunun dışına çıkılmaz):
- Güneş eğimi: sadece oynanış güneşin yönüne bağlıysa değiştirilebilir (Cam Sera'nın güneş ışını). Görünüş için değiştirilmez.
- Güneş yönü: kompozisyon için herhangi bir açı. Kural: oyun kamerasının ana bakış yönüne göre güneş yandan ya da çapraz arkadan gelsin; tam karşıdan gelmesin.
- Sis yoğunluğu ×0.5–2.
- Ufuk, sis ve ortam ışığının haritanın kimlik rengine en fazla %30 kayması.

**Kurallar**
- Gündüz haritasında güneş şiddeti **1.5'i geçmez**; sis 0.0025'i geçmez.
- Sıcak ve turuncu görünüm sadece `GoldenHour` ile gelir. **En fazla 4 amiral harita GoldenHour olabilir.**
- Gece haritasında oyun alanı ay ışığı ve sıcak ışık havuzlarıyla okunur. Ekranın büyük kısmı siyaha gömülemez: arabanın çevresi ve hedefler her zaman seçilir. Sis 0.008'i geçmez.
- Moda ait `Grade` (ör. kırmızı ışık, gece avı) presetin üstüne eklenir ve küçük kalır: sıcaklık ±15, doygunluk ±10.
- Lokal ışıklar dekoratif; bunlarla oyun alanı aydınlatılmaz. Gölgeli lokal ışık en fazla 4 tane.

### Amiral haritaların presetleri

| Preset | Haritalar |
|---|---|
| Day | Plaj Kupası, Yüzen Pazar, Grand Prix, Askeri Poligon, Liman, Bomba Fabrikası, Cam Sera, Lale Bahçeleri, Korsan Koyu, Kolezyum, Turnuva Meydanı, Mısır Tarlası, Holi Festivali, Saat Kulesi |
| GoldenHour (4) | Kapadokya, Savana, İstanbul Mahallesi, *(1 boş)* |
| Night | Lanetli Köy, Retrowave (neon tweak) |
| Interior | Sirk Çadırı, Yarışma Stüdyosu, AVM Otoparkı, Motorsport Atölyesi |

## 2. Postprocess
Tek kaynak `PartyAtmosphere` (taban) ve `ModeGrading` (mod grade'i + preset grade'i + boost vinyeti). Bunlara ek olarak:
- Harita kendi Volume'ünü açmaz. İstisna: AVM Otoparkı'nın mevcut baked Volume'ü; o da `Interior` ile hizalanır.
- Bloom kapalı kalır. Emissive yüzeyler HDR çarpanı 1.0–1.6 arasında tutulur ve parlaklıkla değil renkle okunur.

## 3. Palet

| Rol | Renk | Kullanım |
|---|---|---|
| Graphite | `#3A3F48` (asfalt) / `#292E36` (koyu yapı) | Yol, koyu yapı. Asfalt hiçbir zaman #20'nin altına inmez. |
| Warm chalk | `#F0E8D8` | Beton, açık taş, çizgiler |
| Signal yellow | `#FFD23F` | **Sadece** oyun bilgisi: checkpoint, hedef, tehlike kenarı, interaktif öğe |
| Petrol teal | `#32A6A3` | Ortak serin vurgu (bariyer, tabela arka planı, su kenarı) |
| Takım kırmızı / mavi | `#E5484D` / `#3E7BFA` | Sadece takım öğeleri, her zaman şekil veya ikonla birlikte |
| Harita kimliği | haritaya özel, tek renk | Arazi, mimari ya da hero |

**Denge:** %60 baskın çevre rengi, %30 destek, %10 vurgu.

**Zemin değeri:** oyun zemininin parlaklığı L* 35–75 aralığında kalır. Simsiyah asfalt da, bembeyaz kum da yasak; arabalar her renkte zeminden ayrılmalı.

**Doygunluk:** zemin ve büyük yüzeyler düşük-orta doygunlukta kalır; doygun renk küçük alanlara, vurgulara ve oyun öğelerine ayrılır. Boya ve Sayı Kapmaca gibi modlarda oyunun kendi renkleri tek doygun öğe olur.

**Renk = doku (önemli):** Palette her hücrenin bir yüzey dokusu vardır (`Assets/_Game/Art/Surfaces/surfaces.json` → `CarParty/Surface Triplanar`). Bir renk seçmek, o rengin dokusunu da seçmek demektir. Örneğin `#B8A56A` saman (Hay), `#5A5F66` boyalı metaldir (parlak, metalik).
- Oyun zemininde sadece zemin dokusu olan renkler kullanılır: Asphalt / AsphaltWorn, Concrete, Sand, Dirt, Grass / GrassPitch, Stone, Gravel.
- PaintedMetal, Plastic, Hay ve Ice zemine konmaz. Ice istisnası buz haritalarıdır.
- Zemin parlaklığı (smoothness) 0.3'ü geçmez.
- Yeni bir renk eklerken `surfaces.json`'daki karşılığına bakılır. Eşleşme gerekirse orada değiştirilir ve diğer kullanıcıları kontrol edilir.

| Zemin rolü | Renk | Doku | L* |
|---|---|---|---|
| Asfalt | `#55555E` | AsphaltWorn (kendi rengi) | 36 |
| Orta ton kum | `#B5A784` | Sand (detay) | 69 |
| Açık kum | `#E6D3A8` | Sand (detay) | 85 |
| Toprak | `#8C7F6B` | Dirt (detay) | 54 |
| Beton | `#B9B8B0` | Concrete (kendi rengi) | 75 |

**Materyaller:** kod arenaları `PartyArt` palet materyalinin hücrelerini kullanır, yeni rastgele materyal açılmaz. Gereken yeni ton bu tabloya eklenir, sonra palete hücre olarak girer (mevcut UV'ler kaydırılmaz).

## 4. Malzeme kuralları
| Yüzey | Smoothness | Metallic | Not |
|---|---|---|---|
| Asfalt, toprak, kum, çim | 0.1–0.3 | 0 | |
| Boyalı ahşap, sıva, plastik | 0.2–0.4 | 0 | |
| Metal yapı | 0.35–0.55 | 0.3–0.6 | aynalık yok |
| Su | 0.85–0.92 | 0 | ortak su materyali; renk haritanın kimliğine kayabilir |
| Cam | 0.9 | 0 | yarı saydam, açık teal |

- Doku detayı yok ya da çok az: low-poly düz renk ve faset gölge. Desen (dama, çizgi, tuğla) ancak büyük ölçekte ve iki yakın tonla kullanılır; uzaktan titreşmemeli.
- Decal ve yazı: sadece anlamlı tabelalar (mod adı, sponsor değil harita adı, yön oku). Rastgele yazı ve logo yok.

## 5. Ölçek referansı (araba ≈ 4.4 m uzunluk, 1.9 m genişlik, 1.4 m yükseklik)
| Öğe | Ölçü |
|---|---|
| İnsan figürü / seyirci | 1.8 m (kartlarda 1.6–1.8) |
| Kapı | 2.2 m yükseklik, garaj kapısı 3 m |
| Bir kat | 3–3.5 m |
| Ağaç | çam 8–14 m, palmiye 7–12 m, çalı 1–2 m |
| Bariyer / beton blok | 0.9–1.1 m |
| Tabela | 2–3 m yükseklik, yazı en az 0.6 m |
| Checkpoint kemeri | 6–7 m |
| Yol | şerit 4 m, yarış yolu en az 12 m |

Ölçek kasıtlı abartılacaksa (Oyuncak Odası gibi) bu bütün haritada tutarlı olur ve görsel brief'te yazılır.

## 6. Ortak sinyal dili
- **Sarı:** checkpoint, hedef halkası, tehlike kenarı, güçlendirme. Dekorda sarı yok. Sarı bir yüzeyde de koyu-sarı çizgi şeklinde kullanılır.
- **Takımlar:** renk + şekil. Kırmızı takım = üçgen ▲, mavi takım = daire ●. Kale, bayrak ve üs bunları taşır.
- **Spawn:** zeminde warm chalk numaralı plaka.
- **Sınır ve düşme kenarı:** yükseltilmiş kenar varsa kırmızı-beyaz kerb; düşme kenarı varsa sarı-graphite tehlike şeridi (dar).
- **Rota:** teal yön okları ve chevron tabelaları (sarı değil; sarı checkpoint'e ayrılmış).

## 7. Kompozisyon
1. **Hiyerarşi:** oyun zemini (sakin) → hedef/rota (sarı, okunur) → hero landmark (büyük, tek) → arka plan (açık, düşük kontrast, sise karışan).
2. Her harita **bir hero landmark** taşır. Hero, oyun kamerasından turun çoğunda görünür ve kameranın üstünde ya da yanında durur; önünde durmaz.
3. 2–3 ikincil motif yeter.
4. **Tekrar:** aynı model yan yana en fazla 2 kez aynı yön ve ölçekte kullanılır. Gruplar 3–5 öğeli olur; yön ±15–90°, ölçek ±15%, aralık düzensiz verilir. Izgara yerleşim sadece gerçekten ızgara olan şeyde kullanılır (otopark, tarla sırası).
5. **Kalabalık:** seyirci rastgele renkli piksel ya da siyah kutu olamaz. 2–3 tonlu "kalabalık kartları" bloklar halinde dizilir; ton, haritanın paletinden gelir.
6. **Zemin sakinliği:** oyun alanında konfeti, kâğıt, çakıl serpintisi yok. Süs kenara ve yapılara gider.
7. **Kamera koridoru:** oyun kamerasının araba ile hedef arasında baktığı hacim boş kalır. Direk, kablo ve kemer bu hacme girmez, girerse incelir.
8. **Backdrop zorunlu:** void yok. Kod arenalarında y=300'ün 20–60 m altında bir zemin eteği (arazi, deniz, şehir) ve sise karışan uzak siluetler bulunur (collider yok). İstisna: Akrobasi "Gökyüzü Pisti".

## 8. Bütçe ve teknik
- **Tri bütçesi:** prop < 1500, duvar parçası < 2500, zemin < 9000 (MapPlan §2.4). Bir haritanın tamamı için hedef 350k tri altı.
- **Lokal ışık:** gerçek zamanlı en fazla 24 (İstanbul'daki 204 lokal ışık incelenecek).
- **Collider:** görsel model `PartyArt` ile kutunun yerine geçer, collider kutu olarak kalır. Ağaç ve uzak siluetlerde collider yok.
- **Z-fighting:** yasak (MapPlan §2.2). Yeni modeller `ArenaZAudit`'ten geçer.
- **Düşme:** MapPlan §2.3 korunur.

## 9. Bir haritanın görsel brief şablonu (`STATUS.md`)
```
Fantezi: ...
Preset: Day | GoldenHour | Night | Interior (+ tweak)
Baskın renk / destek: ...
Hero: ...
Motifler: 1) ... 2) ... 3) ...
Hedef/rota okunuşu: ...
Bu haritadaki slop: (SLOP_AUDIT maddeleri)
```

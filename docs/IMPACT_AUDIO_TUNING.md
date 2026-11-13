# Çarpışma sesi — ayar tablosu (CS-05)

> Kaynak: `Impact/ImpactSoundSet.cs` (malzeme satırları), `Impact/ImpactSurfaceTable.cs` (duyulma mesafesi), `Impact/ImpactAudio.cs` (katman kuralları), `Audio/CarAudio.cs` (`Duck`).
> Değerler kodda varsayılan; `Resources/ImpactSoundSet` ve `Resources/ImpactSurfaceTable` varlığı oluşturulursa (Create → Car Party → …) o geçerli olur.
> Durum (2026-11-13): ilk değerler kodla yazıldı, **henüz kulakla dengelenmedi**. Derby, Sumo ve Yarış'ta birer tur dinleyip aşağıdaki "Not" sütununu doldurun; video kayıtları `Recordings/ImpactAudio/` altına.

## Katman kuralları

| Durum | Ne çalar |
|---|---|
| Araba ↔ araba, silah/mod vuruşu (`MetalCar`) | Bugünkü gövde katmanları (`Tap/Bump/Clank/Crunch/Glass`), eşdeğer hıza göre, aynen |
| Diğer malzemeler | Malzemenin kendi sesi: şiddet `speed`'e göre (1,5 → 18 m/s arası 0,35 → 1) |
| Sert katman | `speed ≥ hardFrom` iken (tahta çatırtısı, beton çakılı) |
| Gövde katmanı | Yalnızca eşdeğer hız ≥ 4 m/s; 4 → 12 m/s arası 0,55 → 1 ölçekli. Koni hiçbir hızda gövde sesi çalmaz |
| Perde | Prop'ta kütleye göre (v_eq / speed oranı): koni ~1,3, sandık ~1,1, sabit 1; ±%5 rastgele |
| Varyant | Her aileden 3 kayıt (farklı tohum + ±%7 perde), art arda aynısı çalmaz |
| Kaza kademesi (≥ 16 m/s), yerel oyuncu | Motor ve lastik sesleri 0,25 sn boyunca %35 kısılır (`CarAudio.Duck`) |

## Malzeme satırları

| Malzeme | Ses | Sert katman (m/s'den) | Ses seviyesi | Duyulma (m) | Not (dinleme sonrası) |
|---|---|---|---|---|---|
| MetalCar | gövde katmanları | — | 1,0 | 90 | |
| MetalBarrier | Metal (çınlayan sac) | — | 0,70 | 90 | |
| Concrete | Concrete (kuru vuruş) | Gravel, 10 | 0,95 | 70 | |
| Wood | Wood (tok vuruş) | WoodCrack, 9 | 0,90 | 50 | |
| Plastic | Plastic (içi boş "tok") | — | 0,80 | 30 | |
| Rubber | Rubber ("dup") | — | 0,95 | 35 | |
| Soft | Soft ("puf" + hışırtı) | — | 0,90 | 25 | |
| Glass | Glass (şangırtı) | — | 0,75 | 60 | |

## Sürtünme (CF-02, CS-04) — 2026-11-13 ikinci sürüm

**Isı (0..1):** `CarScrape.HeatOf(kayma hızı, bastırma)` — kayma hızı 2,1 → 26 m/s arası 0 → 1; sahipte temasın bastırma kuvveti (g) ×0,7 … ×1,25 ekler. Proxy'de seviye (1–3) ve tahmini hızdan.

**Ses:** "tak-kay" (stick-slip) sentezi: rastgele aralıklı mikro darbeler yüzeyin rezonanslarını çaldırır, üstüne sürtünme hışırtısı. Her malzemede iki bant döngü; hızla birbirine geçer (6 → 18 m/s), perde 0,85 → 1,2, rastgele titreşim (flutter) ±%20. Metal ve betonda üstüne kısa "tık"lar (saniyede 2 → 14, ısıya göre).

| Durum | Yavaş bant | Hızlı bant | Ek |
|---|---|---|---|
| Metal (araba/bariyer) | seyrek tıkırtılı, çınlayan (540–3950 Hz) | yoğun rasp + ince cızırtı (760–5300 Hz) | tık |
| Beton / tahta (×0,6) | boğuk, çakıllı (190–2100 Hz) | yoğun, kumlu (300–2900 Hz) | tık |
| Tavan (ters araba) | ağır, alçak (130–1500 Hz) | daha yoğun (170–1800 Hz) | — |
| Plastik, lastik, yumuşak, cam | yok | yok | — |

Ses seviyesi 0,3 → 0,95 (ısı); açılış 80 ms, kapanış 150 ms; en yakın 4 sürtünme duyulur; araba-araba çiftinde tek ses. Araba başına 2 `AudioSource` (görevde 1 yazıyordu; iki bant için).

**Görüntü (`FxBursts.Scrape`, saniyede, ısı h):**

| Katman | Metal / tavan | Beton | Diğer |
|---|---|---|---|
| Kıvılcım (arabayla sürüklenip geride kalan, zeminde seken) | 40 + 260h (tavan ×1,3) | 15 + 90h (iri) | — |
| Uzun iz bırakan kıvılcım | h > 0,45: (h − 0,45) × 80 | — | — |
| Parlayan çekirdek | h > 0,12 | h > 0,4 | — |
| Kor (süzülen) | 4 + 20h | — | — |
| Boya + çıplak metal pulu | h > 0,35: 3 + 12h | aynı | (saman hariç) |
| Toz / duman | h > 0,5: 2 + 6h | 6 + 22h + kırıntı 6 + 25h | tahta kıymık, saman, lastik dumanı, cam parıltısı |

**Işık:** temas noktasında titreyen nokta ışığı (yalnızca duyulan 4 sürtünmede). **İz:** duvarda arabanın boyasında (koyulaştırılmış) şerit, 10 sn'de solar; her sürtünme kendi izini bırakır (araba-araba, tavan, saman, cam hariç).

## Bütçe

- Tek seferlik sesler: 24 ses kaynağı havuzu, en çok 16 çarpışma sesi (`OneShotPool`).
- Kare başına en çok 3 çarpışma olayı; 4 m ve 0,15 sn içindeki ikinci olay birleşir (`SoundBank.BeginImpact`).
- Prop sesleri: prop başına 0,25 sn bekleme, sahne genelinde saniyede en çok 6 (`PropImpact`).

## Dinleme kontrol listesi

- [ ] Lab'da sekiz hedef gözü kapalı ayırt ediliyor
- [ ] Derby yığılmasında kırpılma (clipping) yok
- [ ] Sumo'da araba-araba sesi öncekinden zayıf değil
- [ ] Yarış'ta bariyer sürtünmesi motoru bastırmıyor
- [ ] Kaza anında motorun kısılması fark ediliyor ama rahatsız etmiyor

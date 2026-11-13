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

## Sürtünme döngüleri (CS-04)

| Durum | Döngü | Ses | Perde |
|---|---|---|---|
| Metal (araba/bariyer) | `ScrapeMetal` (rasp + ince cızırtı) | 0,25 → 0,8 (teğet hız 3 → 22 m/s) | 0,8 → 1,3 |
| Beton | `ScrapeGrind` | aynı | aynı |
| Tahta | `ScrapeGrind` | ×0,6 | aynı |
| Tavan (ters dönmüş araba) | `ScrapeRoof` | aynı | aynı |
| Plastik, lastik, yumuşak, cam | yok | — | — |

Açılış 80 ms, kapanış 150 ms; aynı anda en çok 4 sürtünme sesi (dinleyiciye en yakın); iki araba birbirine sürtünürken tek ses.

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

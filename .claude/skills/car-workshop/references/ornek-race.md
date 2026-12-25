# Örnek: formula arabası (`race`)

Açık tekerli, halolu, yer etkili tek kişilik. Çamurluk, kapı ve cam yok; `race_shell.py` + `gen_race.py`. 43 bin üçgen, 5 malzeme.

- **Gerçek metreyle modelle, sonda küçült.** Tablolar gerçek arabanın ölçüsü: `y` ön dingilden geriye metre. `at(x, y, z)` oyunun boyuna indirir
  (x .93, y .84, z .92). Teker, kask, direksiyon ve egzoz yuvarlak kalsın diye doğrudan oyun ölçüsünde.
- **Kabuk bir halka ızgara:** her istasyonda üstten alta anahtar noktalar (K0 tepe, K1 kokpit kenarı, Q omuz, J yan gövdenin ayrıldığı yer; önde
  S, E0, C0; arkada M1, M2, U, E). Aralar `curve()` ile. Kokpit açıklığı, atılmış hücrelerdir.
- **Dalga:** `Mono` tablo noktasında eğimi kırar, zebra yamalı çıkar. `_calm()` eğriyi komşuluğunda ortalar; uçlar yerinde kalır.
- **Yan hava girişi** yan gövdenin ilk istasyonudur; `shear()` dışa doğru geriye yatırır, `lip_row` ağzı içeri yuvarlar.
- **Paneller:** `bumper_front` burun ucu + ön kanat, `bonnet` burun üstü, `boot` motor kapağı + yüzgeç, `door_L/R` yan gövdeler,
  `bumper_rear` arka kanat, `headlamp_L/R` ön kanat ucundaki ışıklar. Yan gövde kapı sayıldığı için altı (radyatör, kanal) `body_under`'dadır,
  `body_inner_*` değil: iç kısım kapı kopunca açılmaz.
- **İki uçlu dolu parça** (`loft`): uç yüzü yan yüzlerle aynı köşeleri paylaşmalı. `Geo.grid` + `Geo.poly` ayrı köşe üretir, `solid()` uçları ters
  bırakabilir. Blender'da görünmez, oyunda kanat plakasının içi yok olur.
- Teker üstü kanatçığı yok: garajın jantı teker node'unu değiştirir, kaliper de jantın içine sığdırılır.
- Plaka: önde burnun üstü, arkada kanadın arka yüzü (`CarPlate.Heights`).

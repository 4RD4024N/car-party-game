# Örnek: 992 kupe (oyunda "Kurbağa", `porsche-992`)

Hattın ikinci arabası: motoru arkada, ızgarasız, yuvarlak farlı, tavanı tek çizgide kuyruğa inen bir gövde. Buradaki sayılar **bu arabanındır**.

- Dosyalar: `porsche_992_shell.py`, `gen_porsche_992.py`
- Gerçek ölçü: 4519 x 1852 x 1298 mm, dingil arası 2450, iz 1589 / 1557. Oyundaki teker dördünde de 0,345 m (gerçeği 0,335 / 0,357)
- Parçaları: `gen_porsche_992_parts.py`; stok ağızlar iki adet, dört uçlu parçada dört. Pist ön tamponu yalnız ağzın içini (`body_panel_grille`) değiştirir ve
  splitter ekler: sinyal çubuğu (`BARL`) yerinde kalmalı, yanan kabuğu stok arabadadır. Pist arka tamponu ortadan çift borusunu getirir. Kalçadaki hava girişi
  kesik değil, gövdenin üstüne konmuş çerçevedir (gövde parçayla değişmez)
- Sonuç: 49.120 üçgen, 10 malzeme, tek 1024 doku, 90 ayrı çizim
- Eski yöntemle yapılmış `porsche-911` (1990 kasası) ayrı bir arabadır, ona dokunulmadı

## S13'ten farklı kurulan yerler
- **Orta hat tek eğri** (`SIL`): kaput, ön cam, tavan, arka cam ve motor kapağının orta yüksekliği yan görünüşün siluetinden okunur. Yan
  görünüş böylece ilk denemede çizime oturdu.
- **Üst yama kenara eğimiyle varır**: çevrenin son satırının eğimi (`_em`) tavanın ve kaputun kenar eğimidir. Çamurluk tepesi ve arka
  kalça derz boyunca kırılmadan devam eder.
- **Kapanan satırlar**: burunda kaput doğrudan tampona, kuyrukta kapak doğrudan stop şeridine oturur. Aradaki satırlar tek noktaya toplanır
  (`Skin.add` sıfır alanlı hücreyi atar).
- **Teker yuvasının üstü**: satırlar yuvanın kenarından başlayıp komşu kesitin aynı eğrisinden örneklenir. Ayrı kurulunca yansıma her
  tekerin üstünde dalgalanıyordu.
- **Izgaraya uymayan oval far**: hücreler önden görünüşte ovale göre seçilir (`in_lamp`), açıklık `Seat.opening`'e elle verilen bir elipstir
  (`oval`: noktalar sınır köşelerine açıyla eşlenir).
- **Boydan boya açıklık**: iki yanı birden kapsayan `seat` için `whole` düzlemi (sağ yan eksi yay uzunluğu).
- **Arka yüz** (`FACE`): stopun altında 1 cm şişkinlik, altında 2 cm oluk, siyah panelin üstünde keskin hat; tekere doğru sıfırlanır (`_wt`). İlk hâli
  düz levhaydı ve kaba duruyordu. Siyah panelin dış kenarı eğiktir (`LG` sütunu), egzoz kalıplı oval yakada durur.
- **Ön tampon** (`fair_nose`): girişin üstünde dar omuz, sonra derze kadar neredeyse düz yüz; köşeye doğru dikleşir. İlk hâli balon gibiydi.
- **Kaput ve ön çamurluk tek yüzey** (`bonnet`, `faired`): kaput plan üstünde bir yükseklik alanı, sonra çamurlukla birlikte düzeltilir; kırışıklar
  (`crease`) en son eklenir. İlk hâlinde iki yanda birer kabarıklık vardı.
- **Stop şeridi** (`strip`): çevrenin kendi ağı üzerinde, bandın alt ya da üst kenarından ölçülen şerit. Yanan kabuk aynı çağrının 3 mm dışarıdakidir.

# Örnek: coupe-fd

Doksanların döner pistonlu alçak kupesi, son seri yüzü. `coupe_fd_shell.py`, `gen_coupe_fd.py`. 58,4 bin üçgen, 10 malzeme, tek 1024 doku.

## Sayılar
- 4285 x 1760 x 1230 mm. Dingil arası 2425 (`AXF -1,3125`, `AXR 1,1125`), `WR ,318`, `ZC ,325`, `RA ,365`; iz yarıları ,728 ve ,730.
- Dört görünüşlü çizim dingil arasına göre ölçeklendi; çizimin ön ve arka çıkıntısı fabrika boyundan kısaydı, yalnız çıkıntılar uzatıldı (1,040 ve 1,028).
- Açılır far: menteşe y -1,673, z ,693; model 30 derece açık durur.

## Kararlar
- Kabuk nokta ağıdır (dokuz satır, 27 ana sütun); tavan, ön cam ve bagaj kapağı tek yamadır. Kapağın yan derzi ile çevrenin son satırı aynı çizgidir.
- Bütün ağızlar, lambalar ve camlar kabuğa elle çizilmiş dış çizgidir: `opening()` çizginin değdiği hücreleri bulur, `drawn()` arasını doldurur. Hücre
  sınırı çizgiye uymak zorunda değildir.
- Dolgu yüzleri iki panele ait olabilir (stop ile bagaj kapağı, far kapağı ile kaput ve tampon): `spread()` yüzleri ortalarına göre dağıtır.
- Kapıda çerçeve yoktur: siyah fitil gövdede, cam ve kolun durduğu siyah üçgen kapıdadır.
- Arka cam büyük olduğundan içerideki halılı düzlük, yan kaplama ve kule çubuğu modellenmiştir.

## Bu arabada öğrenilenler
- `soft()` her köşeye nokta yığar; fitil ve seritlerle çarpılınca gövde 6 bin üçgen şişti. `ccw()` gereksiz noktaları atar (sapma ,4 mm).
- Kapalı lamba kaputu delmesin diye far kutusunun üst köşesi menteşe çevresinde geri döndürülüp kabukla karşılaştırılır (`assert`).
- Lambanın çevresindeki siyah duvar camın önünde kalırsa lamba kapkara görünür: duvar ,026 geriye alındı.
- Tampon arkasındaki düz sac ve kiriş, içe kıvrılan tampondan dışarı çıktı (plakada beyaz şerit, altta mavi leke): ,070 ile ,100 içeride durur.
- `ladder(exact=False)` eğik uçlu ağızda köşede ince bir yarık bırakır, gökyüzü görünür; ağızların dibi `exact=True` olmalı.
- Ön cam dibindeki siyah panel `Trim` iken oyunda soluk bir şerit gibi parladı; `LampDark` yapıldı.
- Motor bölmesindeki amortisör kulesi x ,530 iken çamurluğun içinden tekerlek boşluğuna çıktı (boya renginde leke); ,405 içeride durur.
- Camdan görünen bagaj düzlüğü `body_inner_rear` içindeydi: oyun onu parça kopana kadar çizmez, üstten bakınca yer görünüyordu. `body_interior`'a
  taşındı. Blender karesi bunu göstermez; Unity `--flat` üst görünüşüne bak.
- `backfaces.py` camda durur, arkasındaki ters yüzü saymaz; far kapağının ters dönmüş kenarını buldu (455 ışın), bagaj düzlüğünü bulamadı.
- Kapının alt arka derzi ızgaranın birkaç satırında kırık çizgi oluyordu: `door_line()` o sütunu tek eğriye oturtur (eşit aralıklı noktalar), komşu
  sütunlar kabuğun üstünde kayarak yer açar.
- Ön çamurluk ardındaki oyuk `ladder` ile basamaklı oldu; dış çizginin bir noktaya doğru küçülen halkaları düzgün durur. Köşeler paylaşılmalı
  (`part.vert` bir kez), yoksa yüzler tek tek görünür.
- Jantın fabrika rengi modelin `Rim` malzemesidir; `cg.materials(ATLAS, Rim=...)` ile koyulaştırıldı.
- Tekerlek davlumbazının üstü ,701: bagaj düzlüğü ,690 iken köşelerden boya rengi çıktı, düzlük ,705 oldu.
- Dudak, tamponun alt satırından yukarı çıkıyorsa tamponun o yükseklikteki yüzünü izlemeli (`off(z)`); yoksa kenarı testere gibi olur.

## Bilerek farklı
- Yazı ve amblem yok. Direksiyon öbür arabalardaki gibi solda. Sis farları yanmaz.

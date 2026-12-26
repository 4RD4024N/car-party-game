# Örnek: coupe-a80

Doksanların uzun kaputlu, sıralı altı silindirli kupesi: sabit tavan, arkasında yüksek halka kanat. `coupe_a80_shell.py`, `gen_coupe_a80.py`.
57 bin üçgen (2.250'si bir parça kopana kadar gizli), 10 malzeme, tek 1024 doku.

## Sayılar
- 4515 x 1810 x 1278 mm. Dingil arası 2550, `WR ,320`, iz yarıları ,760 ve ,7625; jant ,216, teker eni ,240.
- Arka plaka çukuru x ±,37 (boyası ±,47'ye kadar yumuşar), z ,496-,710; dibi üstte 1,6, altta 3,4 cm içeride: alttaki kıvrık basamak bundan doğar. Ön plaka orta ağzın üstündeki boyalı bantta (z ,50). Oyundaki yükseklik = z - ,160.
- Egzoz ucu `TIP (,545, 2,200, ,272)`: ağzı tamponun arka yüzünün 5 cm gerisinde. Yakıt kapağı sağda, y 1,64-1,82, z ,69-,835.

## Kararlar
- Kabuk ızgaradır. Yumuşatmadan (`cg.fair`) sonra kaputun ve bagaj kapağının yan derzi, yüzey boyunca çizilmiş yerine geri örneklenir; yoksa derz de kayar.
- Arka sütunlar eşit aralıklı değildir (`TAILF`, `share(c,k)`): bagaj kapağının kenarı lambaya tek sütunda iner.
- Far: tek kapağın altında üç göz (`EYES`), büyük reflektör ve iki mercek; hepsi düz karşıya bakar. Stop: koyu yuvada dört yuvarlak (`ROUNDS`),
  her biri yerden kalkan kendi halkasında, önünde bombeli tek cam.
- Ön tampon üç ağızlıdır; dış ağızlarda turuncu sinyal ve kıvrık çıtalar vardır. Arka tekerin önündeki hava girişi yandan görünüşte oval çizilir.
- Kanat `HOOP` tablosudur (x, ön kenar, arka kenar, kalınlık) ve ayrı parçadır (`body_panel_boot_spoiler`); egzoz ucu da ayrıdır (`body_exhaust`).
- Jantın kolu ortak modüle dokunmadan çalışırken eklenir: `cw.FACE["star"]`.

## Bu arabada öğrenilenler
- Bir yüzde aynı köşe iki kez geçerse `finish_root` içindeki üçgenleme hiç bitmez. `one_sheet()` birleştirdikten sonra böyle yüzleri temizler,
  `cut_up()` çok köşelileri önceden böler.
- Büyük arka camdan görünen bagaj `body_inner_rear` içinde kalmamalı: oyun onu parça kopana kadar çizmez, camdan yer görünür. `body_interior`'da durur.
- Bagaj eşiği ile kapak çerçevesinin iç sacı stopun dibini deliyordu: camın arkasında ince parlak bir çizgi. İç sac lambanın arkasından dolaşır.
  Böyle bir çizginin sahibini bulmak için kare aldığın kameradan ışın at, çarptığı nesneyi yazdır.
- `x >= 0` ile yarıya bölünen yanan kabuk orta noktayı yuvarlama yüzünden kaçırdı, üçüncü fren lambasının ortası sönük kaldı; küçük bir pay bırak.
- Lathe kesiti ters sırada yazılınca halka görünmez olur (arka yüz çizilmez).
- Ağzın eğik kenarı hücre sınırına uymuyorsa pres yüzü katlanır: bölge sınırını bir sütun dışarı al ya da sütun ekle.

- Koyu renkli araba fotoğrafı derzi gizler: arka tamponun düşey derzi lacivert arabada görünmüyor, gümüş olanda açık. Derz kararını açık renkli
  fotoğraftan ver. Üst köşesi yuvarlaktır; ızgara noktası `slide()` ile yüzey boyunca kaydırılır.
- `slide()` farın dış ucunu da yuvarlar: far kaputun köşesinde bitmez, çamurluğa 5 cm taşar.
- Yan yama kapandığı noktada sivri parlama yapıyordu: cam altındaki kıvrım 5 cm içinde sıfırlanıyordu. Kesitler `side()` sonunda yumuşak süzgeçten
  geçirilir, vadi genişler.
- Yumuşatma derzin köşe noktasını 3 cm içeri çekebilir (kanadın dibindeki kanca). Noktayı zorla geri itmek kapağı çökertti; derzin geri kalanını
  (`HW`) o noktaya yumuşak indirmek doğru çözüm.

## Bilerek farklı
- Yazı ve amblem yok. Direksiyon solda. Dört teker aynı ende.

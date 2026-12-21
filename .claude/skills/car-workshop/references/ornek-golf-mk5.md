# Örnek: beş kapılı hatchback (oyunda "Zıpkın", `golf-mk5`)

Hattın ilk dört yan kapılı ve bagaj kapaklı arabası. Buradaki sayılar **bu arabanındır**.

- Dosyalar: `golf_mk5_shell.py`, `gen_golf_mk5.py`
- Gerçek ölçü: 4216 x 1759 x 1469 mm, dingil arası 2578, iz 1539 / 1528; teker 225/45 R17 (0,316 m)
- Sonuç: 58.913 üçgen (2.506'ı bir parça kopana kadar gizli), 11 malzeme (onu aşan tek fazlalık stop camı `GlassTail`), tek 1024 doku, 96 ayrı çizim
- Kütüphane adı `Mk5` (yazı anahtarı `car.mk5`)

## Öncekilerden farklı kurulan yerler
- **Çizim seçimi**: en büyük çizimin ön ve arka çıkıntıları kendi ölçü yazısını tutmuyordu. Dingil arası / boy oranı (0,613) ile elendi; ölçü
  oranı tutan küçük dört görünüşten alındı.
- **Bagaj kapağı**: kuyrukta düz bir kapak yüzeyi yok; arka camın alt kenarı doğrudan çevrenin son satırıdır (`TAIL_*`). Yan cam yaması
  (`side`) arka camın alt köşesinde tek noktaya kapanır, aradaki geniş yüz arka direktir.
- **Stop tek parçadır** (`tail_lamp`), gerçekte kapak derzi onu ikiye böler: bu boyutta derz lambayı parçalanmış ve eğri gösterdi, kullanıcı tek
  parça istedi. Lamba gövdededir, kapak çevresinden kesilir; aradaki dolgu kime aitse ona yazılır (`lid`). Dış çizgisi ızgaradan değil, çizilmiş
  bir eğriden gelir; lamba köşeyi dönerken gerçek uzunlukla düzleştirilir (`along_`). Renkli gövde 16,5 mm içeride (`BED`), iki yuvarlak içine
  oyulmuş çanak (`RELIEF`), önünde tek kırmızı cam. Resim (`_cooler`) gerçek ölçüdedir, yansıma boyanmaz. Yanan kabuk camın arkasındadır: parlak
  daire, koyu yaka, dışında sönük yanan gövde (normalleri içeri bakar). Kapak kopunca lamba yerinde kalır.
- **Kalkan ızgara**: burundaki `grille` bölgesi alt petekten kaputa kadar tek paneldir; içi düz yüzeyde kurulan şeritlerdir (`band`, `mouth`).
  Petek gözü 34 mm: aynı karo, koordinat yarıya bölünerek.
- **Yan sinyal aynada** (`TurnSide`): ayna kopunca oyun onu da söndürür.
- **Arka kapı camının kavisi**: `side` içindeki `swell`, kapı kenarını belin üstünde geriye taşırır.
- Dört kapılıda `cg.finish(..., panels=cp.PANELS4)`.

## Bilerek farklı bırakılanlar
Marka ve yazı yok; sis farı yerine kör kapak (tamponla birlikte kopan lamba kabuğu havada kalırdı); üçüncü fren lambası yok (spoyler garajda
değişir); yan yüzdeki ince omuz çizgisi yok.

## Modifiye parçaları (`gen_golf_mk5_parts.py`)
- Pist takımı (`circuit`) markanın kendi geniş gösteri arabasından okundu: kalkan ızgara kalkar, yerine ince ızgara, boyalı bant ve tek geniş ağız gelir.
  Tampon bu yüzden `body_panel_grille`'i de getirir ve `Without_grille` taşır.
- Stok tamponlar zaten yuvadan yuvaya gider: `aero()` değil `Kit.lowered()`. Arka çamurluk bandı 121 derecede biter, sonrası tampondur.
- Arka pist tamponu dört borusunu kendi getirir (`Without_exhaust`). Tam pist takımı 61.600 üçgen: hedefin 1.600 üstünde, bilerek.

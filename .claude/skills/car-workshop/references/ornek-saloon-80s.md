# Örnek: seksenlerin kompakt sedanı (oyunda "Beyzade", `saloon-80s`)

Dört görünüşlü ölçülü çizimden kuruldu. Buradaki sayılar bu arabanındır.

- Dosyalar: `saloon_80s_shell.py`, `gen_saloon_80s.py`, `gen_saloon_80s_parts.py`.
- Boyut: 4420 x 1678 x 1390 mm, dingil arası 2665, iz 1428 / 1415, teker 185/65 R15 (0,311 m). Çizimin ölçeği dingil arasından alındı;
  toplam boy ve yükseklik 10 mm içinde tuttu.
- Sonuç: 52.700 üçgen (2.156'sı bir parça kopana kadar gizli), 10 malzeme, tek 1024 doku.

## Nasıl kuruldu
- İskelet rally-sedan'dan; tabloların hepsi yeni.
- Izgara farlardan yüksektir: ızgara kenarı (`F1`) ve far başı (`FG`) ayrı sütundur, `ch` satırı arada 6 cm iner. Basamağı krom çerçeve örter.
  Çerçeve burnun önünde duran ayrı bir halkadır; kaputun burnu da ızgaranın üstünde kabarır (`NOSE_Z`), geriye doğru yumuşar.
- Yandaki kat çizgisi kendi yüksekliğini bir eğriden alır (`WAIST`): satır oraya taşınır, eğrinin orada olmasını beklemez.
- Kuyruk dik durup dar bir yuvarlakla kapağa döner: `ring()` içinde süper elips (3,4). Bezier ile balon gibi duruyordu.
- Arka tampon çamurluğun arkasında biter (`SR`); raf ancak orada başlar, daha önde başlarsa çamurlukta parlama yapıyor.
- Stop beş yatay basamaktır (cam ve altındaki renkli yüzey birlikte). Sarı, kırmızı, kaydırmalı beyaz, kırmızı: `FIELDS`.
- Farın yansıtıcıları dokudadır, yalnız ampuller geometri. Yuvarlak çanak denendi, başka bir arabaya benzedi.
- Teker: ortası düz disk, kenarında on beş delik. Disk profilinde delik bandının iki yanında ayrı halka olmalı, yoksa gölge diş diş olur.
- Marka, yıldız ve yazı yoktur; plaka boştur.
- Sürüş ölçümü (`zeroToHundred` vb.) yapılmadı.

## Modifiye parçaları
- İki takım: `circuit` (geniş çamurluk, splitter, yüksek kanat, arka cam güneşliği) ve `sport` (sade, lamelli). Tekler: gövde rengi stok
  tampon, stok tampona dudak, karartılmış ızgara, havalandırmalı kaput, egzozlar.
- Arabada `LampMesh` yok (malzeme bütçesi dolu): ağızlarda petek yerine çubuk ve `core` karosu var (`intake`).
- Stok ön tampon zaten tekere kadar gider; `aero()`'da dikiş `LE`, yuva `A0`. Arka tampon `B1`'e uzar ve üst kenarı stok tamponun üst
  kenarıdır (`R_BI`): çamurluğun üstünde 5 mm dışarıda durmazsa titrer.
- Panel duvarı `wall_mat="LampDark"` ister, yoksa derz beyaz parlar.
- Arka çamurluk bandı kapı derzine 3 cm uzaklıkta daralır (34 mm); genişletirsen kapıya biner.
- Egzoz ağzı x 0,505'te: iki arka tamponun penceresi oradadır, yeni egzoz da oraya yapılmalı.

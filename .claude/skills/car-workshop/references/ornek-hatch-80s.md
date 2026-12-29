# Örnek: `hatch-80s` (oyunda "Afacan")

Seksenlerin köşeli, üç kapılı, önden çekişli hatchback'i. Ölçüler o sınıfın gerçek bir arabasının dört görünüşlü çiziminden okundu; ad, yazı, rozet yoktur.

- Dosyalar: `hatch_80s_shell.py`, `gen_hatch_80s.py`, `gen_hatch_80s_parts.py`. 3,98 x 1,67 x 1,40 m, dingil arası 2,475 m, teker yarıçapı 29 cm.
- Sonuç: 55.887 üçgen (2.716'sı parça kopana kadar gizli), tek doku, 9 malzeme.
- Tanıtan üç şey: çamurluktan çamurluğa tek siyah ızgarada dört yuvarlak far ve kırmızı çizgi, kalın arka direk, kalın siyah tampon bandı.

## Kararlar
- **Kabuk** `rally_hatch_shell.py` düzenidir: her ana sütun için on noktalı ağ, dış çizgi (`outline`) yoktur. Bu yüzden `Kit.skirts` ve `Kit.blade` çalışmaz;
  parçalar kenarı `off()`, `car.side` ve `on_side` ile bulur.
- **Çizimin arka ve ön görünüşünde zemin çizgisi 5 cm kaymıştı.** Yükseklikler yalnız yan görünüşten alındı, çünkü fabrika ölçüsünü o tutuyordu.
- **Yan çizgi** küçük bir basamaktır (`LEDGE` 6 mm): altındaki sıra normal yönünde içeri çekilir, iki sıra birden keskinleştirilir. Tek keskin sıra oyunda kaybolur.
- **Izgara, tamponlar ve tavan dudağı fonksiyondur** (`grille(lamps, bars, red)`, `front_bumper(band)`, `lip(reach, drop, mat)`): parça betiği aynı fonksiyonu
  başka değerle çağırır, stokla birebir oturur. `tone` alan her alt parçaya da geçmeli: sinyalin çerçevesi unutulunca boyalı tamponda siyah kare kaldı.
- **Arka camın üstündeki dudak** dolu bir kamadır, siperlik gibi ince levha değil. Kendi node'udur (`body_panel_boot_spoiler`); altı spoylersiz görünsün diye siyahtır.

## Görülen hatalar
- Teker yuvasında açık renkli ince çizgi: çamurluk şeridinin iç duvarı ters bakıyordu. Duvarın normali yana (X) dik olduğu için "yana bak" yönü onu şansa
  bırakır; yön verirken tekerin merkezini de ekle (`side_strip(look=...)`).
- Boyalı tamponda teker yanında koyu leke: keskin hat (`crease`) yuvaya varmadan bitiyordu. Siyah plastikte görünmez, boyada görünür. Bandın iki kenarı da yuvaya kadar keskin olmalı.
- Far kapağı ("kötü bakış") camın kubbesinin en az 2 cm önünde dursun, yoksa cam deler.

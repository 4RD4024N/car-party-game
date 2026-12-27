# Örnek: geniş çamurluklu arazi kamyoneti (`pickup-p703`)

Dört kapılı, açık kasalı, yüksek ve geniş kamyonet. Buradaki sayılar bu arabanındır.

- Dosyalar: `pickup_p703_shell.py`, `gen_pickup_p703.py`.
- Boyut: 5364 x 2028 (aynalarla 2208) x 1907 mm; fabrika 5357-5380 x 2027 (2202-2208) x 1926-1928 (tavandaki anten dahil). Dingil arası 3270,
  iz 1710, teker 0,410 m (285/70R17 yüksüz 0,415).
- Sonuç: 56.362 üçgen, 10 malzeme, tek 1024 doku.

## Ölçü
Beş fotoğrafın kamerası birlikte çözüldü. Asal nokta serbest bırakılınca çözüm dağıldı: onu ortaya yakın tut, teker göbeği ve kasa kenarı için
ön bilgi ver. Model aynı kameradan basılıp kenarları fotoğrafın üstüne çizilince fark hemen görülür (ayna 3 cm yüksekti, böyle bulundu).

## Nasıl kuruldu
- Dört yama: `ring` (etekten kuşağa ve kasa kenarına), `hood`, `cab` (camlar, arka duvar), `roof`.
- Çamurluk genişletmeleri gövdeden ayrı siyah şerittir (`body_flares`). Deriden ayrık durduğu için iç kenarı derinin içine geri girmeli;
  girmezse alttan bakınca boyalı ince bir çizgi görünür. Öndeki şerit siyah tampona kadar iner.
- Kaput derzi sütun payıyla (`u`) çizilirse köşede kırılır; x'i iki uç arasında düz götür, payı ondan bul.
- Kasa: iç duvar ve zemin teker yuvasının içinden geçmemeli. Kasadaki tümsek yuvanın kendi hattından, %5 büyütülerek çizilir; duvarın alt
  kenarı da o hattı izler. Kasa kapağı içerideki direkten kalındır, direk kapağın iç yüzünde biter.
- Jant: çatallı kol `carwheels` içinde yoktu; `cw.FACE["fork"]` bu dosyada eklenir. Lastik `blocks` ile, 20 omuz bloklu.
- Arka lamba deseni dokudadır (`_tail`), yanan kabuklar aynı koordinat listelerinden çizilir: C fren, üst pencere sinyal, alttakiler geri vites.
- Çok köşeli yüzü `finish` böler ve gövdenin ortak normalleri uygulanmaz (`SHADE ... faces changed`): arka yüzü üçgenlerle kur.
- `ZFIX ... stays` satırı aynı düzlemde iki yüz demektir: yuvanın astarı derinin kıvrımından binde sekiz dışarıda başlar.
- Marka ve yazı yoktur; ızgaradaki çubuğun levhaları boştur. İki egzoz ağzı işaretlidir.
- Yalnızca Blender'da denendi; Unity'de plaka yeri, lastik izi ve sürüş ayarı ayrıca bakılmalı.

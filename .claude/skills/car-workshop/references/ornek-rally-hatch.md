# Örnek: rally-hatch (oyundaki adı Lodos)

2015 model üç kapılı küçük ralli hatchback'i. `rally_hatch_shell.py`, `gen_rally_hatch.py`. 60,0 bin üçgen, 10 malzeme, tek 1024 doku.
Kabuk verilmiş nokta ağıdır (`s1_quattro_shell.py` gibi): her ana sütunda dokuz yükseklik.

## Sayılar
- Dingil arası 2,489, genişlik 1,82, tavan 1,393 m. `AXF -1,1834`, `AXR 1,3056`, `WR ,318`, `RA ,355`, `ZC ,335`.
- Teker merkezleri çizimden okundu; bütün boylar dingil arasına göre ölçeklendi.

## Bu arabada öğrenilenler
- **Çizilmiş açıklık (`drawn`) uzun ve kavisliyse açıyla eşleme bozulur.** Farda açıklığı hücre kenarına bağlayan şerit karşı kenara atladı:
  camın üst yarısı gövde boyasıyla örtüldü, mercekler düz bir çizgiyle kesildi. Bu dosyadaki `drawn` kenarı en yakın noktaya, sırayı bozmadan
  bağlar. Yeni arabada bunu al, `gen_yaris.py`'dekini değil. Şüphede kalınca kameradan ışın atıp ilk yüzün malzemesini yazdır.
- **Çizimden okunan biçim hücrelerin dışına taşar.** `clamp` onu kenardan `d` kadar içeride tutar ve ne kadar oynattığını yazar.
- Far ile tampon arasında ince boyalı şerit kalırsa çift derz gibi okunur: çizimi kenara taşır, `clamp`'e bırak.
- Kaputa konan yama kaputun kırığını geçiyorsa beş dilime bölünür; tek parça olursa kırık içinden çıkar.
- Tampon köşesi, far ile çamurluk arasında kırılıyordu; iki tamponun yüzü de `fair(axes=(0, 1))` ile düzeltildi (en çok 21 mm).
- İç panellerin arkası (`_bf`, `_br`) `coarse` ile seyreltilince lamba yuvalarına taşıyor: burada seyreltilmedi, bedeli 500 üçgen.
- Rüzgarlık tek banttır: iki yanda stoptan yükselip kanada döner. İstasyon listesi (`ST`) ile kurulur, köşeler oradan yuvarlanır.

- Kavisli stopta yanan kabuk ve arkadaki koyu taban, renkli zeminle aynı bölünmüyorsa birbirini deler (küçük koyu çizik). Kabuk 4 mm önde,
  taban 11 mm geride.
- `CarPlate.Heights` oyundaki yüksekliktir: modeldeki z'den kütüphanedeki `localPosition.y` kadar farklıdır (burada -0,158).
- `Gloss` büyük ve açıkta duran parçada (rüzgarlık) gökyüzünü alıp gümüş okunur; `Trim` siyah kalır.

## Bilerek farklı
- Ön dudak ve difüzör siyahtır, marka ve yazı yoktur, dört teker eşittir. Yan sinyal camı yoktur, `TurnSide` de yoktur.

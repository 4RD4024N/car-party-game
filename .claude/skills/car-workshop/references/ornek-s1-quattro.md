# Örnek: kısa dingilli B grubu ralli kupesi (oyunda "Karayel", `s1-quattro`)

Gövdesine kutu çamurluk, çit gibi yükselen ön etek ve hava girişi eklenmiş iki kapılı bir araba. Buradaki sayılar bu arabanındır.

- Dosyalar: `s1_quattro_shell.py`, `gen_s1_quattro.py`
- Ölçü: dört görünüşlü çizimden 4228 x 1850 x 1346 mm, dingil arası 2224; teker yarıçapı 0,305 m, genişliği 0,255 m
- Sonuç: 48.200 üçgen (1.900'ü bir parça kopana kadar gizli), 10 malzeme, tek 1024 doku

## Nasıl kuruldu
- **Çevre tek çizginin içeri dışarı kaydırılması değildir.** Eklenen parçalar gövdeden 15-20 cm dışarıda durduğu için o yöntem köşede
  katlanıyor. `COLS` her anahtar sütun için dokuz yükseklikte açık nokta verir; `Mono` sütunlar arasını doldurur, keskin köşede (`hard`)
  eğri kırılır. `Skin` kabuktan yalnız `col_s` ister, `Outline` gerekmez; derinlik için `across(satır)` var.
- Çitin üst kenarı `RIDGE` eğrisidir; altındaki siyah bant ayrı satır payıyla sabit genişlikte kalır (kemerin tepesinde yer dar, orada incelir).
- Kapının arkasındaki hava girişi iki sütun arasındaki dik yüzdür (`DR`-`IN`), arka panjur `FB`-`FI`. İkisi de `skin.recess`.
- `blades()` bütün panjurları kurar: arka yüz, kuyruk panelleri, kaput. Kenarı veren işlev noktayı ışınla kaputtan ya da yuvadan alır.
- Ön tampon, etek ve çitler tek parça olarak kopar; kemerin içe dönen kenarı da onunla gider (`LIP_F`).
- Köşe sinyali tek camdır, yanan kabuğu köşede ikiye bölünür: önü `TurnFront`, yanı `TurnSide`.

## Görülmüş hatalar
- `fair` far köşesini de içine alınca köşe yuvarlandı ve sinyalin altında katlanma çıktı. Yalnız teker arkasında kullanılıyor.
- Lambanın ya da panelin yuvası ızgaranın kenar satırına dayanınca derz yarıya iniyor ve kesik görünüyor. `lb` satır payları (0, .06, .5, .94)
  kenarda bir şerit bırakır.
- Motor bölmesi sacı teker yuvasının iç duvarıyla aynı hizadaydı, lastiğin üstünde açık renk şerit görünüyordu: `X_BAY + 0.005`.
- Far altındaki derzden iç boya görünüyordu: arkasında koyu şerit var. Şerit `body_inner_*` içinde değil
  gövdededir: iç kısım parça kopana kadar çizilmez, oraya konan kapatıcı Blender'da görünür, oyunda yoktur.
- Boyalı gövdedeki siyah bant ve paneller `Trim` ile gri kalıyor (gökyüzü parlaması); `LampDark` ile siyah.

## Bilerek farklı
Yazı, halka, plaka ve sponsor yok. Altı ek yuvarlak far, perçinler ve çamurluk paspasları yok. Kanat plakaları çizimdeki gibi düzdür
(bazı fotoğraflarda dışa kıvrılır). Dört teker eşit.

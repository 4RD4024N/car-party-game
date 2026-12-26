# Örnek: iki polis arabası (oyunda "Devriye", `patrol-sedan` ve "Atmaca", `interceptor`)

Aynı iskeletten çıkan iki dört kapılı sedan. **Özgün tasarımdır**; boyut ve oran sınıflarının yayımlanmış ölçülerinden, yüz ve ayrıntı kendimizden.
Buradaki sayılar bu arabalarındır.

| | Devriye | Atmaca |
|---|---|---|
| Boyut | 5385 x 1986 x 1443, dingil arası 2913 | 5040 x 1905 x 1470, dingil arası 3052 |
| Üçgen, malzeme | 60.000, 10 | 51.400, 11 |
| Tanıtan üç şey | krom çerçeveli dilimli ızgara, geniş iki parçalı far, yuvarlak tepe lambası | lambadan lambaya koyu ızgara, baştan başa halka stop, yassı LED tepe lambası |

## Dosyalar
- `sedan_grid.py`: ızgarayı kuran sınıf (`Sedan`). Yeni bir dört kapılı sedan için **buradan başla**: `<ad>_shell.py` yalnız sayı tablosudur.
- `patrol_sedan_shell.py`, `interceptor_shell.py`: tablolar
- `police_kit.py`: `build(car)` arabanın tamamını kurar; `bar_lens`, `push_bar`, `spotlight`, `decal`, `band` parçaları
- `gen_patrol_sedan.py`, `gen_interceptor.py`: yalnız o arabanın kendisi (far, stop, ızgara, ağız, yazısız süs, teker)

## Oyunla bağ
- Tepe lambasının camları `body_lightbar_red` / `body_lightbar_blue` adında ayrı node'lardır. `PoliceLights.cs` polis rolünde bunları yakar;
  bu node'lar yoksa eskisi gibi tavana kutu lamba koyar. Kırmızı arabanın solunda (+X).
- Kapılar (Devriye'de tavan da) `Livery` rengidir: atlasta parlak beyaz, garaj boyası değiştirmez. Geri kalan gövde `CarPaint`.
- Yıldız, kalkan ve şerit kabuğa ışınla oturtulmuş yüzdür (1,4-3 mm dışarıda), yazı yoktur.

## Öğrenilenler
- **Far ucunda siyah üçgen:** merceğin şeritleri eğik uçta köşeye yetişmiyordu. `skin.lamp_unit(..., exact=True)`.
- **`amber` karosunun yalnız sonu görünür:** karo bütün lamba boyunca yayılır, ara parça `split`'ten sonrasını gösterir. Çizerken s'yi ona göre aç.
- **Stop ucunda halka kendini kesiyordu:** arka sütunun (`SR`) kırığı lambanın yüksekliğine denk gelince uç kenarında iki köşe üst üste biner.
  Kırık lambanın altında, tamponda bitsin. Aynı kırık derzin altındaki dudağı da tamponun dışına çıkarıyordu.
- **Stop çerçevesinin dibinde boya rengi çizgi:** stop deliğinin içe dönen kenarı boyalıydı; `build` bunu `LampDark` yapar.
- **Baştan başa stop** iki yanı birden kapsayan tek yuvadır (`K.whole`); cam ve yanan kabuk `halves` ile ikiye ayrılır, `stops=(0,)` olmadan
  ortadaki yüz bir yana kayar.
- Far çanağı yanınca hilal gibi duruyordu: içbükey çanağın yanan kabuğu çanağı izlemesin, ağzını kapatan tek düz yüz olsun.
- **Yanan stop halkası oyunda parça parça:** yanan kabuk altındaki kabarık halkaya 2 mm kalıyordu, Blender'da görünmüyordu. En kabarık yerin 5 mm önünde dursun.
- **Farın üst kenarında boya rengi şerit:** kabuğun içe dönen kenarı (2 cm) camdan görünüyordu; `build` far ve stop deliğinde bunu `LampDark` yapar.
- İtme demirinin kolları (`arms`) boyalı tampona değsin; ağın içine giren kol tırtıklı görünür.

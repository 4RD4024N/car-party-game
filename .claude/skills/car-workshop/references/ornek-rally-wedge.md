# Örnek: rally-wedge (oyundaki adı Samyeli)

Yetmişlerin ortadan motorlu, kısa ralli kaması. `rally_wedge_shell.py`, `gen_rally_wedge.py`. 44,2 bin üçgen, 8 malzeme, tek 1024 doku.
Kabuk verilmiş nokta ağıdır (`rally_hatch_shell.py` gibi): her ana sütunda dokuz yükseklik.

## Sayılar
- Fabrika çizimi: 3710 x 1750 x 1110, dingil arası 2180. `AXF -,980`, `AXR 1,200`, `WR ,310`, `ZC ,312`, `RA ,355`.
- Arka çamurluk çizimdekinden geniştir (yarım genişlik ,915, stok ,857): yarış arabasının çamurluğu.
- Oyundaki yükseklik modeldeki z'den ,15 eksiktir (`CarPlate.Heights`).

## Bu arabada öğrenilenler
- **Keskin çizgiler arabanın kimliğidir.** Bel ve omuz çizgisi `skin.sharpen` ile kırık kalır; yalnız çamurluk bombesinde yumuşar.
- **Sert kenarın altındaki derz flanşı dışarı çıkar.** Burnun ucunda yüz geriye kaçtığı için gövdenin flanşı farın ve ızgaranın önünde siyah bir
  çubuk gibi durdu. `gen_rally_wedge.py` flanşın noktalarını alttaki yüzün 12 mm arkasına çeker; kamalı her burunda ve kuyrukta bakılır.
- **`(negatif ya da -0'a yakın sayı) ** 2.5` numpy'da NaN verir** ve kaputun ortası sessizce delik kalır: kuvvet almadan önce `abs`.
- Kuyruk kanadı gövdeden 7,5 mm yukarıda durur ve ön kenarı gövdeye gömülür. 4 mm ve az istasyonla gövde içinden çıkıyordu.
- İç kısım (`body_inner_*`) açık orta altın (difüzör boşluğu) önüne çıkmamalı: kuyruk çerçevesi alt yüzün eğimini izler.
- Yuvarlak lambanın bölmeleri (üst sarı, alt kırmızı) `round_face(lo, hi)` ile kesilir; doku ve yanan kabuk aynı `SPLIT` sayısını okur.
- Dört yuvarlak far `body_panel_headlamp_L/R` parçasıdır, gövdenin burnunda durur; kaput onların arkasında başlar. Böylece kaput açılınca havada kalmazlar.

## Bilerek farklı
- Yazı, marka, sponsor şeridi yoktur. Dört teker aynı genişliktedir. Açılır farlar kapalıdır ve hareket etmez.
- Motor kapağı yalnız ortadaki parçadır; gerçekte bütün kuyruk açılır.

# Örnek: lamborghini-countach (oyundaki adı Kama)

Seksenlerin geniş çamurluklu, ortadan motorlu kaması; eski modelin yerine sıfırdan kuruldu. `lamborghini_countach_shell.py`,
`gen_lamborghini_countach.py`. 53,8 bin üçgen, 10 malzeme, tek 1024 doku. Dosya adı ve garajdaki sırası aynı kaldı: kayıtlı seçimler bozulmaz.

## Bu arabada öğrenilenler
- **Çamurluklar gövdeye sonradan takılmış parçadır** (`body_fender_*`, `flare()`): gövde altında dar ve düz devam eder, parça takımı onları değiştirir.
  Uçları gövdenin kendi satırlarını izleyen bir ayakla (`foot_`) kapanır; yoksa eşikte aralık kalır.
- **Keskin burunda ve kuyrukta derz flanşı dışarı çıkar:** `sink()` gizli noktaları kabuğun içine iter.
- Teker açıklığına düşen ışın boş döner: yan yüzün yeri `skin_x()` ile sorulur, açıklıkta `S.flank` kullanılır.
- Kapının arka derzi iki yanında birer boya sütunu ister (`DP`, `DQ`); camın yanında yoksa derz kaybolur.
- **`CarPlate.Heights` yerden değil araba uzayındandır:** modeldeki z'den ,148 çıkar (kütüphanedeki `localPosition.y`). Çıkarılmazsa plaka kaputa ve
  stopların arasına takılır. `car_shots` plakayı ancak `Look.plate` doluysa çizer.
- Egzozların arasındaki delikli sacın arkasına ve üstüne koyu yüzey konur; yoksa arkası ve boruların dirseği görünür.

## Bilerek farklı
- Yazı ve rozet yoktur. Dört tekerin yarıçapı eşittir. Açılır farlar stokta kapalıdır.

## Modifiye takımları (`gen_lamborghini_countach_parts.py`, 20 parça)
- **Spor** (son seri): `skirts-sport`, `lip-sport`, `bumper_rear-sport`, `spoiler-sport`, `mirrors-painted`.
- **Pist** (geniş kasa): `fenders-circuit`, `lip-circuit`, `skirts-circuit`, `spoiler-gt`, `bumper_rear-diffuser`, `bonnet-vented`, `bonnet-carbon`,
  `exhaust-cannon`. Bu takımın fotoğrafı bulunamadı, yazılı tariften yapıldı.
- **Klasik** (ilk seri): `fenders-slim`, `spoiler-none`, `bumper_front-classic`, `headlamps-popup`, `exhaust-twin`, `grille-chrome`, `roof-louvres`.
- Kabukta `li` satırı yoktur: `Kit.lowered`, `Kit.skirts`, `Kit.on_outline` burada çalışmaz; parçalar `on_side`, `on_top`, `skin_x` ile oturur.

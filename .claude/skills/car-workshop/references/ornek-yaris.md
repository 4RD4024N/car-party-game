# Örnek: küçük beş kapılı şehir arabası (oyunda "Misket", `yaris`)

Kısa burunlu, yüksek tavanlı, bütün gövdesi yumuşak dönen bir hatchback. Buradaki sayılar bu arabanındır.

- Dosyalar: `yaris_shell.py`, `gen_yaris.py`, `gen_yaris_parts.py`
- Ölçü: 3750 x 1695 x 1530 mm, dingil arası 2460; teker yarıçapı 0,3015 m
- Sonuç: 57.200 üçgen (2.100'ü bir parça kopana kadar gizli), 10 malzeme, tek 1024 doku

## Nasıl kuruldu
- İki çizimden yalnız biri fabrika ölçüsünü tutuyordu; büyük olanın dingil arası 12 cm uzundu ve yalnız ayrıntı için kullanıldı.
- Burun tek yüzdür: alt ağızdan kaputun önüne kadar `face()` düzeltir, orta sütunun x'i 0'a zorlanır (yoksa iki yarı ortada ayrılır).
- Kaputtaki iki hafif kat `crease`: orta 8 mm yüksek durur, `proud()` kenara doğru yumuşak iner. Hızlı inerse kaput çizgisi kırılır.
- Lamba, ızgara ve stop ağızları ızgara hücresinden değil çizilmiş çizgiden gelir: `drawn()` + `dense()`.
- Stop tek parça gövdededir: önde cam, arkada resmi `_cooler` karosunda duran kırmızı gövde.

## Görülmüş hatalar
- Arka direk ile stopun üstü birleşirken buruşuyordu. `fair` üç eksende serbest kalınca yüzey kendi üstüne katlandı (kapı ve cam kenarında koyu
  leke); yalnız x ve z serbest (`axes=(0, 2)`), stopun baş satırı sabit olunca düzeldi. Ayar gözle değil, komşu dörtgenlerin arasındaki
  açıyı yazdırarak seçildi.
- `ladder(keep=...)` satırları yüksekliğin **payıdır**: üstü eğik lambada yanan şerit resimdeki bölmenin üstüne eğri düştü. Yanan her bölme
  kendi çizgisinden (`part_of`) kurulur.
- Stop camı yatağından 17 mm öndeyken kenardan bakınca arkasındaki manzara görünüyordu: 6 mm. Derinliği çanak verir, kenarda sıfıra iner.
- Kabinin ön köşeleri ve gösterge tablosu teker yuvasının içine giriyordu; ayaklık yuvanın iç duvarında (`XFW`) daralır.

## Bilerek farklı
Rozet, yazı ve plaka yok. Ön sis yuvaları kör (donanımsız sürümdeki gibi). Jantlar kapaklı değil, beş kollu; garajda değişir. Arka kapı
camının köşesi gerçekte yay, burada birkaç düz parça.

## Modifiye parçaları (`gen_yaris_parts.py`)
Üç hava: pist (`circuit`: tek ağızlı ön tampon, ortası koyu arka tampon, marşpiyel, çamurluk), fabrika sporu (`sport`: boyalı dudak, etek,
tavan spoyleri) ve ralli (`rally`: iki uzun levha arasında büyük kanat).
- Pist ön tamponu ızgarayı ve dudağı kendi taşır (`Without_grille`, `Without_lip`).
- Tavan spoyleri iki kanatta da aynı siperlikten (`visor`) başlar; uçları arka camın kenarı boyunca (`T[...][NX]`) aşağı iner.
- `Geo.grid`'de yön ipucu her yüze ayrı uygulanır. Siperliğin 1 cm'lik arka yüzü alt yüzle aynı ipucunu (0, .3, -1) alınca bazı yüzleri ters
  döndü ve kenarda çentik gibi göründü. Dönen kenarın her yüzü kendi ipucunu alır.
- Koyu kırmızı düz reflektör kırmızı boyada kayboluyordu: stop resminin dilimli kırmızısı (`_cooler`) `recess(tile=...)` ile kullanıldı.

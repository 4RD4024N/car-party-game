# Fender Bender: ajan notları

Unity 6 / URP araba parti oyunu. Genel bilgi: `README.md`.

## Görsel işlerden önce
Harita, model, materyal, shader, ışık, arayüz ya da tanıtım görseline dokunmadan önce **`docs/ART_DIRECTION.md`** dosyasını oku
ve ona uy. Özeti:

- Ölçüt TrackGen pistleridir (`Map_Race_Meadow`, `Map_Race_Valley`, `Map_Race_Summit`). Kerb, ağaç, kaya, çim ve asfalt oradan gelir.
- Paletli mesh'lerde `CarParty/Map Track Palette` (`Art/Arenas/Palette_Track*.mat`) kullanılır, `CityPalette` değil.
- Kalın form, temiz yüzey, doygun renk. Gerçekçi doku, kir, su birikintisi, ışık konisi ve ince direk yok.
- Boşta olan ışık kırmızı yanmaz: yeşil hedef, kırmızı dolu ya da tehlike.
- Bitince dosyadaki kontrol listesini oyuncu kamerasından alınmış karelerle geç.

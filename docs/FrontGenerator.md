# Cephe üreticisi (Mayın Tarlası haritaları)

`Assets/_Game/FrontGen`. Sahnede yalnızca `FrontGenerator` durur; harita sahne açılırken tohumdan kurulur, her makinede aynıdır.

| Dosya | Ne belirler |
|---|---|
| `Definitions/Front_*.asset` | Haritanın tohumu, teması, şeridi (`MineLane`: sütun, sıra, kare boyu, kıvrım) |
| `Themes/Front_*.asset` | Arazi biçimi, sınır türleri ve ağırlıkları, büyük parçalar, malzemeler, zemin türü, ışık |
| `Themes/Biome_Front_*.asset` | Etrafa saçılanlar ve çim (yarış pistlerindeki `ScatterRule`) |

- **Yeni harita:** `FrontGenMenu` içinde bir tema yaz, `CreateMap("Ad", tema, tohum)` çağır. Sahneyi kurar, build listesine ve modun
  `mapScenes` listesine ekler. Adını `map.Map_Mine_Gen_<Ad>` anahtarıyla iki dile, ortam sesini `MapAmbience.Beds`'e ekle.
- **Başka tohum:** sahnedeki `FrontGenerator` üzerinde **New seed**. Temalar bir kez üretilir; sonrasında geçerli olan asset'tir.
- **Kare ve yük:** `FrontGenMenu.Capture("Mountain", klasör)`; oyunu açmadan oyuncu kamerasından kareler ve üçgen, süre dökümü.
- **Sınır türleri** (`BorderKind`): kum torbası, dikenli tel, kütük, siper, çelik engel, kaya. Çizimleri `FrontBorder`'da. Arabayı durduran
  hepsinin arkasındaki tek düz `Barrier` çarpışma şerididir.
- **Mayınlar** haritaya değil tura aittir: `MineLane.LayMines` her turda yeniden döşer, iki güvenli yol hep kalır. Yerlerini yalnızca
  host bilir. Patlayan mayın araziyi gerçekten kazar (`MineFront.Dig`), yeni turda dolar.
- **Radar** (`MineRaceMode.Radar`, çizimi `MineRadar`): ekranın üstünde, ortada, sürenin altında; tepeden araba ve 10 m çevresindeki mayınlar, gerçek ölçekte.
  Dönen ışın bir yenilenmeyi gösterir, ardındaki yeşil iz soldukça tarama eskir; mayın ışın üstünden geçince belirir.
  Bilerek kısa: uzağı görürse oyuncu yavaşlamaz. Menzil ve yenilenme Playground'daki modun üzerinde. Host her sürücüye yalnızca yakınını söyler.
- **Ceza**: tek mayın yeter. Araba parçalanır ve yanar (`CarDamage.BlowApart`), `Wreck Seconds` sonra sağlam halde başlangıç çizgisine döner, ilerlemesi sıfırlanır.
  Botlar bu yüzden mayın yanında yavaşlar (`MineRaceMode.Radar`, `Threading`); hızlarını artırmak bitiren bot sayısını sert düşürür.
- **Kenar payı** (`verge`, `bulge`) mayınsızdır; toplamı araba geçecek kadar geniş olmamalı.
- **Öteki dört harita** (`map.mine.0-3`: siperler, çöl kalesi, çıkarma kumsalı, karlı geçit) tariften gelir: `ArtSource/Maps/_build/PartyMine.py` (yerler) ve
  `MineCourse.py` (parkur üreteci: orta çizgi, genişlikler, yan yollar, mayın yoğunluğu, yükseklikler). `PartyMaps.py -- mine_front` modeli, zemin malzemesini
  (`CarParty/Mine Ground`) ve oyunun okuduğu `Resources/PartyMaps/<ad>_course.bytes` dosyasını birlikte yazar; oyun tarafı `MineCourse.cs`.
  Yeni harita: tarife bir fonksiyon, `MineRaceMode.Arenas` içindeki `Recipes`'e adı, iki dile adı. `mapScenes` listesindekiler onların ardına eklenir.
  Radar hepsinde çalışır.
- Boya katmanları: 0 çim, 1 toprak, 2 kaya, 3 yanık (`Race Terrain`'de `_Scorch`; `_Trodden` sürülen toprağın dokusu).

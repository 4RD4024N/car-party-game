# Hırsız Polis: kurallar

Kod: kurallar `Modes/CopsRules.cs` (saf sayılar, testleri `CopsRulesTests`), akış ve botlar `CopsAndRobbersMode.cs`, ekran `CopsAndRobbersMode.Hud.cs`,
mini harita `UI/Hud/Modes/MiniMap.cs`, gösterge `UI/Hud/Modes/BustGauge.cs`.

## Tur
1. Şehirde çanta için 24 yer vardır; her tur hırsız sayısına göre bir kısmı dolar: **1 hırsız 12, 2 hırsız 18, 3 ve fazlası 24** (`BagsOut`). Yerler her tur
   değişir ama hep şehre yayılır (`SpreadBags`). Hepsi baştan açıktır, hırsız istediğinden başlar. Alınan çanta geri gelmez.
2. Şehirdeki **bütün çantalar** toplanınca kaçış açılır. Çantaları hangi hırsızın topladığı fark etmez.
3. Haritadaki aday noktalardan (sığınak ve şehir çıkışları) **biri rastgele** açılır; bir hırsızın 90 m yakınındaki nokta, başkası varsa seçilmez.
   Hangisi olduğunu yalnızca hırsızlara harita söyler. Polisler adayları görür, yanına gidince yeşil ışığından anlar.
4. Noktaya hangi hızla girerse girsin hırsız kaçmış olur. Çantası olmayan hırsız da kaçabilir.
5. Tur, serbest hırsız kalmayınca ya da 300 sn dolunca biter. Süre dolduğunda kaçmamış olan kaçamamış sayılır.

**Kazanan:** kaçan her hırsız 3 puan alır. Hiç kimse kaçamadıysa bütün polisler 3 puan alır. Yakalanan hırsız, arkadaşı kaçsa da puan almaz.
Polislerin hepsi oyundan çıkarsa serbest hırsızlar kazanır; hırsızların hepsi çıkarsa polisler kazanır.

## Takımlar
Her üç oyuncuya bir hırsız, en az bir. Bir arabayı kıstırmak birden çok araba istediği için hırsız başına en az iki polis düşer (2 oyuncu hariç).

| Oyuncu | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---|---|---|---|---|---|---|---|
| Polis | 1 | 2 | 3 | 4 | 4 | 5 | 6 | 6 |
| Hırsız | 1 | 1 | 1 | 1 | 2 | 2 | 2 | 3 |

Oda kurucusu sayıyı değiştirebilir ama polis her zaman çoğunlukta kalır. Roller her tur bir kişi kayar. Tek oyuncu hırsızdır, süreye karşı oynar.

## Çanta yükleme
- Çantayı almak için hırsız, çevresindeki 4 m'lik halkanın içinde 9 km/sa altında **2,5 sn** durur. Geçerken alınmaz.
- Halkadan çıkar ya da polis iterse yükleme 1,5 sn'de boşalır; başka çantaya geçince sıfırdan başlar.
- Süre yakalama göstergesine göre seçildi: tek polis 3,5 sn ister (çanta yetişir), iki polis 2,3 sn (yetişmez).
- Yerdeki halkanın kadranını herkes görür (`LootPad`); hırsızda ayrıca altın rengi "ÇANTA YÜKLENİYOR" göstergesi çıkar. Yakalanma göstergesi önce gelir.
- Neden 12: Kıyı'da 24 çantanın turu kuş uçuşu 2,2 km, 12 çantanınki 1,8 km. Her duruş yaklaşık 5 sn; tek hırsız 24 duruşu 300 sn'ye sığdıramaz.

## Yakalama
- Hırsız 18 km/sa altındayken 8 m içinde, arada duvar olmadan bir polis varsa gösterge dolar: 1 polisle 3,5 sn, 2 polisle 2,3 sn, 3 ve fazlasıyla 1,75 sn.
- Hırsız hızlanınca ya da yalnız kalınca gösterge 2,5 sn'de boşalır. Çarpmak tek başına yakalamaz, yavaşlatır.
- Yakalanan hırsız turdan çıkar, bütün çantaları alındıkları yere döner; kaçış için kalan hırsızlar onları yeniden toplar. Suya düşen ya da sıfırlayan en çok son 3 çantasını kaybeder.
- Kaçış açıldıktan sonra kaybedilen çanta geri gelmez, açık kaçış kapanmaz.
- Özel alet yoktur (dikenli şerit ve boya bombası kaldırıldı): kıstırmak da kurtulmak da sürüşle olur.
- Sığınak artık dokunulmaz değildir. Polis 25 m içindeyken sıfırlama tuşu çalışmaz.

## Harita
- Sol altta, araba yukarı bakar, yarıçapı 120 m. Yollar, takım arkadaşları, çantalar, kaçış noktaları.
- **Rakip yalnızca takımdan biri onu gözüyle görürken çıkar** (130 m, arada bina yok). Gözden kaybolunca son görüldüğü yerde 8 sn'de sönen bir halka kalır.
- Polis radarı (10 sn'de bir 3 sn) duruyor; o sırada hırsızlar haritada da görünür.
- Polis botları da hırsızı ancak takımları gördüyse kovalar.

Yolları haritaya şehri kuran verir (`StreetMap`). Yeni bir şehir üreticisi `StreetMap` eklemezse harita yolsuz çizilir.

## Ağ
Host yazar, geç katılan da görür: hırsızın çantası ve durumu `ModeValue` içinde (`CopsRules.Pack`), yakalama göstergesi `PartyModeNet.Gauge`, yükleme `SecondGauge` (yüzde 5'lik adımlar),
açık nokta ve çantalar `LootState`. Görüş her makinede kendi gördüğü arabalardan hesaplanır, ağa yazılmaz.

## Ayar
`CopsRules`: `BustSeconds`, `BustDrainSeconds`, `BustSpeed`, `BustReach`, `RoundSeconds`, `BagsSpilled`; çanta: `LoadSeconds`, `LoadDrainSeconds`, `LoadReach`, `LoadSpeed`, `BagsForOne`, `BagsPerExtraRobber`. Görüş: `RivalSight.Range`, `Remember`.
Oynanarak denenmeden bu sayılar tahmindir.

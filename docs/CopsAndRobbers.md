# Hırsız Polis: kurallar

Kod: kurallar `Modes/CopsRules.cs` (saf sayılar, testleri `CopsRulesTests`), akış ve botlar `CopsAndRobbersMode.cs`, ekran `CopsAndRobbersMode.Hud.cs`,
mini harita `UI/Hud/Modes/MiniMap.cs`, gösterge `UI/Hud/Modes/BustGauge.cs`.

## Tur
1. Şehirde çanta için 60 yer vardır (meydan, park, sahil, avlu, ara sokak, cadde); her tur hırsız sayısına göre bir kısmı dolar: **1 hırsız 10, 2 hırsız 13, 3 hırsız 16** (`BagsOut`). Yerler her tur
   rastgele seçilir, şehre yayılır (`SpreadBags`) ve bir önceki turun yerlerine çanta konmaz. Hepsi baştan açıktır, hırsız istediğinden başlar.
2. Hırsız çantanın halkasından (4 m) **geçerken** alır, beklemez. **Aynı anda tek çanta taşır**: teslim etmeden ikincisini alamaz.
3. **Tek teslim noktası hırsızların başladığı yerdir** (sığınağın avlusu) ve tur boyunca açıktır. Hangi hızla girerse girsin çanta teslim olur.
4. **Son çanta da teslim edilince tur biter, hırsızlar kazanır.** Çantaları hangi hırsızın teslim ettiği fark etmez.
5. Serbest hırsız kalmazsa ya da 480 sn dolarsa polisler kazanır.

**Kazanan:** son çanta teslim edildiğinde serbest olan her hırsız 3 puan alır; yakalanmış hırsız almaz. Yoksa bütün polisler 3 puan alır.
Polislerin hepsi oyundan çıkarsa serbest hırsızlar kazanır; hırsızların hepsi çıkarsa polisler kazanır.

## Takımlar
Her üç oyuncuya bir hırsız, en az bir. Bir arabayı kıstırmak birden çok araba istediği için hırsız başına en az iki polis düşer (2 oyuncu hariç).

| Oyuncu | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---|---|---|---|---|---|---|---|
| Polis | 1 | 2 | 3 | 4 | 4 | 5 | 6 | 6 |
| Hırsız | 1 | 1 | 1 | 1 | 2 | 2 | 2 | 3 |

Oda kurucusu sayıyı değiştirebilir ama polis her zaman çoğunlukta kalır. Roller her tur bir kişi kayar. Tek oyuncu hırsızdır, süreye karşı oynar.

## Çanta sayısı
- Eskiden çanta halkada 2,5 sn durarak yükleniyordu ve 12-24 çanta vardı; çok zor olduğu için kaldırıldı.
- Kıyı'da bir çanta yeri başlangıca ortalama 160 m. 10 çantanın alıp teslim turu kuş uçuşu ortalama 3,3 km (tura göre 2,5-4 km), yollardan yaklaşık 4,5 km: kovalayan yokken
  280 sn kadar (tahmin). Tur bu yüzden 300 sn'den 480 sn'ye uzatıldı; çanta sayısı değişirse süre de onunla değişmeli.

## Yakalama
- Hırsız 18 km/sa altındayken 8 m içinde, arada duvar olmadan bir polis varsa gösterge dolar: 1 polisle 3,5 sn, 2 polisle 2,3 sn, 3 ve fazlasıyla 1,75 sn.
- Hırsız hızlanınca ya da yalnız kalınca gösterge 2,5 sn'de boşalır. Çarpmak tek başına yakalamaz, yavaşlatır.
- Yakalanan hırsız turdan çıkar, üstündeki çanta alındığı yere döner; kalan hırsızlar onu yeniden alabilir. Suya düşen ya da sıfırlayan da çantasını böyle kaybeder.
- Teslim edilmiş çanta geri alınmaz.
- Özel alet yoktur (dikenli şerit ve boya bombası kaldırıldı): kıstırmak da kurtulmak da sürüşle olur.
- Sığınak artık dokunulmaz değildir. Polis 25 m içindeyken sıfırlama tuşu çalışmaz.

## Harita
- Sol altta, araba yukarı bakar, yarıçapı 120 m. Yollar, takım arkadaşları, çantalar, teslim noktası (çanta taşıyan hırsızda dolu yeşil, diğerlerinde çember).
- **Rakip yalnızca takımdan biri onu gözüyle görürken çıkar** (130 m, arada bina yok). Gözden kaybolunca son görüldüğü yerde 8 sn'de sönen bir halka kalır.
- Polis radarı (10 sn'de bir 3 sn) duruyor; o sırada hırsızlar haritada da görünür.
- Polis botları da hırsızı ancak takımları gördüyse kovalar.

Yolları haritaya şehri kuran verir (`StreetMap`). Yeni bir şehir üreticisi `StreetMap` eklemezse harita yolsuz çizilir.

## Ağ
Host yazar, geç katılan da görür: hırsızın çantası ve durumu `ModeValue` içinde (`CopsRules.Pack`), yakalama göstergesi `PartyModeNet.Gauge` (yüzde 5'lik adımlar),
yerdeki çantalar, teslim edilen ve toplam sayı `LootState`. Görüş her makinede kendi gördüğü arabalardan hesaplanır, ağa yazılmaz.

## Ayar
`CopsRules`: `BustSeconds`, `BustDrainSeconds`, `BustSpeed`, `BustReach`, `RoundSeconds`; çanta: `BagReach`, `BagsForOne`, `BagsPerExtraRobber`. Görüş: `RivalSight.Range`, `Remember`.
Oynanarak denenmeden bu sayılar tahmindir.

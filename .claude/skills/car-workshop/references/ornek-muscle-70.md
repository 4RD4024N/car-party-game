# Örnek: `muscle-70` (oyunda "Korsan")

Yetmişlerin başından geniş, alçak, B direği olmayan iki kapılı V8 kupe. Ölçüler o sınıfın gerçek bir arabasının dört görünüşlü çiziminden okundu; ad,
yazı, rozet yoktur.

- Dosyalar: `muscle_70_shell.py`, `gen_muscle_70.py`, `gen_muscle_70_parts.py`. 4,86 x 1,93 x 1,29 m, dingil arası 2,794 m, teker yarıçapı 33 cm.
- Sonuç: 59.438 üçgen (2.411'i parça kopana kadar gizli), tek doku, 11 malzeme (`GlassTail` ile `LampMesh` birlikte, pony-60s'teki gibi).
- Tanıtan üç şey: burnu boydan boya kaplayan tek ağızda dört yuvarlak far, arkada içe gömük siyah panelde uzun stoplar, kapıda inip arka tekerin üstünde yükselen
  yan çizgi.

## Kararlar
- **Burun ve kuyruğun altı** içeri çok kaçar. Normal boyunca içeri pay verilirse köşe yarıçapından büyük kaldığı için yüzey katlanır; onun yerine
  `TUCK_F` / `TUCK_R` noktayı **araba boyunca** kaydırır (`tuck(s, z)`), köşede sıfıra iner.
- **Ağız** tamponla aynı paneldedir, çukuru gövdededir; ızgara ve farlar o çukurun içinde ayrı durur. Tampon kopunca farlar havada kalmaz.
- **Stop paneli** `seat` düzleminde açılan tek açıklıktır; içindeki stop, geri vites ve çerçeveler aynı düzlemde `flat_outline` ile çizilir.
- **B direği yok**: kapı camı ile küçük yan camın arasındaki dar şerit kromdur; sütunları (`BF`, `DR`, `QF`) birbirine 2-3 cm yakındır.
- **Derz arkası**: kaput ve bagaj kapağına `flange` verildi. İç kısım parça kopana kadar çizilmediği için derzin arkasını o kapatamaz, gökyüzü görünür.
  Kaputun derinliği (`depth=.0165`) gövdeninkinden (14 mm) farklıdır, yoksa iki dudak üst üste biner (`CHECK ERROR ... lying on each other`).
- Tampon uçları `both_blade`'de karekökle incelir ve uçta sıralar sıklaşır; eşit aralıkta basamak görünür.
- Arka sinyal ayrı değildir, stop yanıp söner (`TurnRear` günlükte `missing` çıkar; Charger, Doru ve Yağız'da da öyle).

## Parçalar
Kaput: `plain`, `bulge`, `scoop`, `blower`. Tamponlar: `bare` (kromsuz), `painted`. `lip-street`, `spoiler-ducktail`, `spoiler-wing`, `roof-louvres`,
`exhaust-side`, `exhaust-cannon`, `engine-turbo`, `engine-supercharger`.
- Tampon parçaları üreticideki `front_bumper(blade)` ve `rear_bumper(blade)` işlevlerinden çıkar: `None` kromsuz, `"CarPaint"` boyalı.
- `bonnet-blower` kaputun 15 cm üstünü geçmez: kaput kamerası stok kaputun 24 cm üstündedir.
- Yuvarlak uçlu egzoz atlasta `ChromeDark` ister; stok araba o rengi kullanmadığı için üreticide `Part.swatch("ChromeDark")` ile ayrılır.

Sürüş ölçümü (`zeroToHundred` vb.) yapılmadı.

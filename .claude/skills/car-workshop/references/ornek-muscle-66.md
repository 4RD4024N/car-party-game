# Örnek: `muscle-66` (oyunda "Kabadayı")

Altmışların ortasından uzun, iki kapılı V8 kupe. Ölçüler o sınıfın gerçek bir arabasının yan ve ön çiziminden okundu; ad, yazı, rozet yoktur.

- Dosyalar: `muscle_66_shell.py`, `gen_muscle_66.py`, `gen_muscle_66_parts.py`. 5,21 x 1,90 x 1,37 m, dingil arası 2,921 m, teker yarıçapı 33 cm.
- Sonuç: 59.680 üçgen (2.439'u parça kopana kadar gizli), tek doku, 11 malzeme (`GlassTail` ile `LampMesh` birlikte, muscle-70'teki gibi).
- Tanıtan üç şey: çamurluğun önünü oluşturan krom yuvada üst üste iki yuvarlak far, iki yelken arasına gömük arka cam, arkada boyalı panelde dörder yarık stop.

## Kararlar
- **Gömük arka cam** ayrı parça değildir, üst yamanın kendisidir: `BX`..`B1` arasında 0-7. sütunlar camı ve arkasındaki düz rafı, 8-10. sütunlar yelkenin
  sırtını izler. 7 ile 8 arasındaki dar şerit yelkenin iç duvarıdır; ikisi de keskinleştirilir. Cam yalnız ilk `SILL` satırdır.
- **Far yuvası**: çamurluğun ön hücreleri (`pod_L/R`) kesilir, krom gövde deliğin kendi kenar döngüsünden yuvarlatılmış ön çerçeveye uzanır. Deliğin
  arkasındaki koyu kutu gövdededir; far kopunca gökyüzü görünmez.
- **Tamponlar** kabuktan kesilir ve `PROUD` (16 mm) kadar dışarı alınır. Aynı işlev `0` ile gövdeye sıfır, boyalı hâlini verir.
- **Teker yuvasının yüksekliği** önde ve arkada farklıdır: `ZCS` dingile göre okunur.
- **Çamurluk ağzındaki krom çıta** ayrı bir şerittir. Dudağı krom boyamak yetmez: kabuğun boyalı kıvrımı onu parça parça örter.
- **Açıklık komşu panele değiyorsa** (`grille`, `tailpanel`) kenarı `drawn_in` ile 3,6 mm içeri çekilir, yoksa derz yarı genişlikte kalır.
- Tampon üstündeki derzin arkasında gövdeye ait koyu bir şerit durur; tampon dışarıda durduğu için kendi dudağı orayı kapatamaz.

## Parçalar
muscle-70 ile aynı liste. `bonnet-plain` alçak hava girişi olmayan kaputtur. `bumper_*-bare` kromu kaldırıp gövdeye sıfır boyalı tampon takar.
`roof-louvres` yalnız yelkenlerin arasındaki sütunları izler, uçlarını yan levhalar tutar.
`lip-street` burnun köşeye döndüğü yerde (`FL`) biter: köşeyi dönerse tabaka katlanır. Hem dışarıda duran hem sıfır tampona oturur: üstünü kapatan bir sıra vardır.

Sürüş ölçümü (`zeroToHundred` vb.) yapılmadı.

# Yükselen Lav: sonsuz tırmanış planı

Bu dosya Volkan Bacası'nı (`map.lava.1`) anlatır. Tariften üretilen haritalar (Lav Kanyonu): `docs/LavaTrackGenerator.md`.

Durum: **yol, kovalayan lav, tek arabalık yollar, araba ve kaya yağmuru ile volkan görünümü yazıldı.** Hiçbiri sürülerek denenmedi. Hareketli
duvarlar denendi, beğenilmedi ve kaldırıldı. Yolun ve lavın sayıları `LavaClimbPath`, yağmurunkiler `LavaMode.Climb` başındadır.

## 1. Oyun
Volkan dağının çevresini dolanan bir yolda herkes yukarı kaçar, lav arkalarından gelir ve öne geçeni kovalar. Lavın değdiği araba yanar. Ayakta kalan
son araba kazanır. Yol tur boyunca bitmez ve her turda farklı kurulur.

- Bugünkü krater silinmez: yeni harita `map.lava.1` olur, krater `map.lava.0` kalır.
- Hedef süre: iyi sürücüler arasında 2,5-4 dakika.

## 2. Yolun biçimi
Tam daire yerine **köşeleri yuvarlak kare** sarmal. Dairede direksiyon dakikalarca aynı yöne kırık kalır; karede düz ve viraj sırayla gelir,
engeller düzlüğe, itişme viraja düşer.

Dağ **koniktir**: yol yukarı çıktıkça eksene yaklaşır, etekte geniş ve hızlı, tepede dar ve keskindir. Yol sonsuz olduğu için daralma da
yavaşlar ve 44 m'de biter (dik boyun).

| Ölçü | Etekte | 100 m yukarıda | 300 m yukarıda |
|---|---|---|---|
| Eksene uzaklık | 170 m | 110 m | 61 m |
| Köşe yarıçapı | 89 m | 60 m | 36 m |
| Bir çeyrek (bölüm) | 280 m | 185 m | 106 m |
| Yol genişliği | 12 m | 11 m | 9,5 m |

Eğim %10, köşede içe yatma 10°. İlk tur 950 m yol ve 95 m yükseliştir; üstteki yol bir turda 59 m içeri çekilir.

- **İç kenar** dağın yamacıdır. **Dış kenarda** savaş yarışı köprüsündeki kırılır korkuluk durur (`BreakableRailing`, `RailingSweep`; ikisi de
  artık `Runtime/Impact` altında, iki mod ortak kullanır). 4 m'lik parçalar sert çarpınca kopup uçar, yeni turda yerine gelir.
- Düzlüklerin yaklaşık üçte birinde korkuluk hiç yoktur (turuncu çizgi), ilk turda hepsi durur.
- Kenardan düşen araba yamaçtan yuvarlanıp alttaki yola inebilir: bir tur kaybeder ama lav orayı yutmadıysa yarışta kalır.
- **Tek arabalık yol:** her beş düzlükten ikisi, aradaki virajla birlikte 3,8 m genişliktedir (`Slim`). Yeri seed'den gelir, ilk üç düzlükte olmaz.
  Genişlik 16 m'de değişir; yol hiç hareket etmez.
- Yol **bölümlerden** oluşur: yarım düzlük, köşe, yarım düzlük. Her biri çeyrek tur döner ve bir öncekinden dardır. Hangi bölümde ne olduğu yalnızca seed ve bölüm numarasından
  hesaplanır; böylece her makine aynı yolu, sırayla ya da atlayarak kurabilir.
- Her makine, lavın biraz altından en öndeki arabanın yaklaşık bir tur üstüne kadarını tutar. Altta kalan bölüm havuza döner.

## 3. Lav
- 12 saniye bekler. Sonra iki hızdan büyüğüyle yükselir: kendi temposu ya da arabaları kovalama hızı.
- **Yavaş uyanır:** ilk 60 saniyede kendi temposu 0,45'ten 1,5 m/s'ye, kovalama hızının sınırı 1,3'ten 4,5 m/s'ye çıkar (`Wakes`). Tempo sonrasında da
  artar. Yaklaşık 90. saniyeden sonraki baskı eskisi gibidir.
- Kovalarken en öndeki arabanın 40 m, ortadakinin 28 m altında kalmaya çalışır; bu pay 180 saniyede 6 ve 4 m'ye iner. Yani hızlı gitmek farkı uzun süre açık tutmaz,
  geride kalan yanar.
- Yüksekliği host 0,4 saniyede bir hızıyla birlikte yayınlar (`LavaTide`), makineler arasını kendisi doldurur.
- **Süre sınırı yok**: saat ileri sayar, turu hızlanan lav bitirir. HUD'da kendi yüksekliğin ve bu haritadaki rekorun yazar (`KeepBest`, bu bilgisayarda saklanır).
- Teknik üst sınır 60 dakikadır (`ClimbTime`); dolarsa **en yüksekteki** kazanır.

## 4. Yukarıdan yağanlar
- Hurda arabalar ve 1,9-3,9 m'lik kayalar **rastgele** yağar: host, rastgele bir arabanın 2,4 sn sonra olacağı yerin çevresine bırakır; dörtte biri doğrudan arabaya
  nişanlıdır. Ara sıra art arda 2-4 tane gelir.
- Sıklık: 9. saniyede başlar, ortalama 1,5 saniyede bir; 140 saniye içinde 0,42 saniyeye iner.
- **Uyarı gölgedir:** 2,4 sn önce geniş ve soluk başlar, küçülüp koyulaşır, turuncu kenarı parlar (`Fall Shadow`). Cisim dış kenarın üstünden
  alev ve duman bırakarak kavis çizer (`FxEmitters.FallTrail`).
- İndiği yer yanar ve çatlar (`Fall Scar`), kor 7 saniyede söner; kayanın çatlakları da onunla soğur. Enkazlar (`Wreck0`, `Wreck1`) uzakta sade modele geçer.
- Kaya köprünün altına hiçbir şey düşmez (`UnderArch`).
- İnen cisim engel olarak kalır. Kayaların bir kısmı ve tek arabalık yola düşenlerin **hepsi** parçalanır; o yol hiç tıkanmaz.
- Ne kadar yağarsa yağsın en az 3,8 m geçit kalır (`LavaClimbHazards.MayFall`).
- Altında kalan yana savrulur; parçalanan kaya ayrıca yavaşlatır.
- Yeri, türü ve iniş anı `PartyModeNet` listesindedir (`ClimbFall`); her makine uçuşu saatten çizer (`LavaClimbFalls`).

## 5. Oyuncuları bir arada tutmak
- Lav öndekine göre yükseldiği için kopup gitmek kazandırmaz.
- Oyundaki rüzgâr arkası etkisi (tepe hızına %10'a kadar) zaten yakalamayı kolaylaştırır. Ek hız desteği ancak denemede yetmezse eklenir.
- **Bir dönüş hakkı:** ilk 60 saniyede yanan araba bir kez, ayaktaki en alt arabanın yakınına, var olan 2,5 saniyelik hayalet korumasıyla
  döner. İkinci yanış ya da 60. saniyeden sonraki yanış elenmedir.
- Ters dönen ya da takılan araba yeniden doğma tuşuyla bulunduğu bölümün başına konur, ileri alınmaz.

## 6. Teknik

| İş | Kaynak |
|---|---|
| Lav, elenme, HUD, süre | `LavaMode`, genişletilir |
| Seed, saat, lav, düşenler | `PartyModeNet`: `SetPhase`, `MazeSeed`, `SetLava`, düşenler listesi |
| Yol | Yeni. `StuntTrack` 12 m sabit genişlikte ve iki yanı korkuluklu, parça parça silinmez; oradan yalnızca kesit süpürme fikri alınır |
| Lav yüzeyi | Kraterdeki malzeme, daha geniş |

Yeni dosyalar: `LavaClimbPath` (seed'den yol, saf hesap), `LavaClimbRoad` (bölüm havuzu, mesh ve collider), `LavaClimbHazards` (geçit kuralı, saf hesap),
`LavaClimbFalls` (düşenler), `LavaMode.Climb.cs` (haritanın moda bağlanması).

- **Zemin:** her bölüm `DriveSurfaceTag` ile `Asphalt` alır. Havuzdan dönen bölüm aynı collider olduğu için yeniden işaretlenmez.
- **Birleşim yerleri:** düzlüğün ortasındadır, collider'lar orada 5 cm üst üste biner; tekerlek dikişe takılmaz.
- **Botlar:** orta çizgiyi izler, köşede yavaşlar, engelin açık şeridini seçer. Birkaçı bilerek geç tepki verir.
- **Şekil:** `LavaClimbShape` yolu, yamacı, zirveyi ve uzaktaki volkanları kurar. Yamaç bir bölümün altından bir tur aşağıdaki yolun iç kenarına
  iner; kabarıklığı yalnızca yerinden hesaplanır, komşu bölümler boşluksuz birleşir. Kaya `Lava Climb Rock` ile çizilir: bazalt sütunları, lav
  çatlakları, lava yakın yerde kızarma.
- **Süs:** yamacın dibinde bazalt sütun kümeleri (`Pipes0-2`), turda yaklaşık bir kez yolun üstünden geçen kaya köprü (`Arch`), köşenin iç kenarında kırmızı beyaz
  bloklar. Hepsi bölümün kendi mesh'ine katılır, ek çizim yalnızca kırmızı bloklardır. Modeller `ArtSource/Lava/lava.py`'dedir.
- **Yük:** karede en çok bir bölüm kurulur, collider'ı işçi iş parçacığında pişer. Ölçülen (başlangıç, 13 bölüm): 60 bin üçgen, 25 çizilen nesne,
  hepsinin kurulumu editörde 68 ms. Korkuluk bölüm başına tek mesh'tir; kopan parça o an kendi başına çizilir.

## 7. Aşamalar

1. **Yol ve lav.** Sade sarmal, bölüm havuzu, hızlanan lav, elenme, botlar.
   *Geçiş:* birleşimlerde sarsıntı yok, köşeler keyifli, lav baskısı hissediliyor.
2. **Yağmur ve dar yol.** Düşenler, tek arabalık yol, kovalayan lav. Dönüş hakkı yapılmadı.
   *Geçiş:* yanan oyuncu neden yandığını anlıyor; öndekiler kopup gitmiyor.
3. **Ağ denemesi.** İki makinede engellerin yeri ve anı aynı.
4. **Görsel ve ses.** Görsel kısmı yapıldı. Kalan: lav uğultusu, düşme sesi.
5. **Ek engeller.** Yalnızca ilk ikisi eğlenceliyse.

Yol, engel yerleşimi (geçit payı, nefes bölümü, aynı seed aynı sonuç) ve lav eğrisi EditMode testleriyle denetlenir. Oyunu başlatmak ve
sürüş hissi kullanıcıdadır.

## 8. Karar bekleyenler

| Soru | Öneri |
|---|---|
| Yanan bir kez dönsün mü? | Evet, yalnızca ilk 60 saniyede |
| Dış kenar açık olsun mu? | Yaklaşık üçte biri açık; ilk tur tamamen korkuluklu |
| Silah ya da güçlendirme olsun mu? | İlk sürümde hayır; önce itişme ve engeller denensin |

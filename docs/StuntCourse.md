# Akrobasi Yarışı: parçalardan kurulan pist

Durum: **modun tek haritası budur.** Aşama 1 (çekirdek) ve 2 (Wipeout engelleri) yazıldı, oyunda sürülmedi. Sonuçlar 9. ve 10. bölümdedir. Sayılar kodda `StuntPieceKit` ve `StuntAssembler`
başındadır.

## 1. Neden yeni bir sistem
Modda beş elle yapılmış pist ve bir "Sürpriz Pist" vardı. Sürpriz Pist parçaları seed ile dizerdi ama kesiti hep 12 m düz yol ve iki korkuluktu (tüp
olamazdı), viraj ve loop'ta eğrilik bir anda başlardı, görünüşü düz renkli kutulardı. Bu sistemde kesit değişebilir, eğrilik yumuşak başlar, atlayış
hıza göre hesaplanır, malzemeler TrackGen'dendir.

**2026-12-26'da sahibi eski altı haritayı iptal etti** (Gökyüzü, Aquapark, Saat Kulesi, Rüzgâr Santrali, Mini Bahçe, Sürpriz Pist); kodları ve
modelleri silindi, `f5264a98` commit'inde durur. `StuntAquaPalm` kaldı: savaş yarışının orman teması onu diker.
Mod her turda yeni bir pist kurar (`map.stunt`, "Cambaz Hattı"); denemek için `StuntRaceMode.onlySeed`.

## 2. İki sözün okunuşu
- **"Wipeout gibi şeyler":** engel parkuru yarışması olarak okundu (dönen kollar, itici duvarlar, sarkaçlar, toplar). Neden: modda zaten süpürücü
  kol, kayan blok ve sarkaç çekiç var, hepsi bu dilde. Fütüristik Wipeout oyununun yatık yolu ve hız şeritleri de parçaların kendisinde bulunur.
- **"360 virajlar":** ikisi de var. Dikey **loop** ve üstünden geçen tam tur **sarmal**.

## 3. Parça
Bir parça saf matematiktir: kendi uzayında, başı orijinde ve +Z'ye bakar.

| Alan | Anlamı |
|---|---|
| Giriş, çıkış (`StuntJoint`) | Konum, yön, eğim, yatma, yarı genişlik |
| `At(u)` | u metredeki kesit: orta nokta, ileri, yukarı, genişlik, `curl` (0 düz yol, 1 kapalı tüp) |
| Boşluk | Atlayışta yol olmayan aralık |
| Hız aralığı | Güvenle geçilen en yavaş ve en hızlı giriş |
| Hız sınırı | Botun o noktada aşmadığı hız |
| Hız şeritleri | Yeri ve hedef hızı |

**Birleşme kuralı:** iki uç aynı eğim, yatma ve genişlikteyse takılır. Bugün bütün uçlar düz, yatmasız ve 12 m'dir, böylece her parça her parçaya
takılır. Dar ya da yatık uçlu parça eklenirse kural bunu kendisi ayırır.

**Kesit:** düz yol kıvrılarak boruya dönüşür (`curl`). Orta çizgi hiç zıplamaz, tüpün ağzında basamak olmaz.

| Parça | Ölçü | Tür |
|---|---|---|
| Düz, hız şeritli düz | 45-75 m | nefes |
| Viraj, geniş dönüş | 45-180°, R 48-95 m, 35°'ye kadar yatık | nefes |
| Tepe, iniş | 110-140 m, 8-14 m | nefes |
| Atlayış | hız şeridi, 6,5-7,5° rampa, hesaplanan boşluk, 4-4,5° uzun iniş | numara |
| Loop | tepede R 21-24 m, damla biçimi, 18,5-20,5 m yana kayar | numara |
| Sarmal | 360-450°, R 50-60 m, turda 17,5-20 m yükseklik | numara |
| Süpürgeler (`arms`) | 2 tane, 2-3 kollu; yol orada 23 m'lik meydana açılır, kol uçlarının dışında hep bir arabalık yer kalır | engel |
| Yumruk duvarı (`rams`) | 6-8 sıra; beşte dördünde iki yanda da eldiven ya da tokmak var, sırayla vururlar; önce lamba ve titreme | engel |
| Tokmaklar (`mallets`) | 5-6 köprü, sallanan çekiç ya da top | engel |
| Eziciler (`presses`) | 4-5 köprü, iki yanı sırayla iner; önce lamba yanıp söner | engel |
| Pervaneler (`rotors`) | 5-6 dört kanatlı pervane, yolun bir yarısını süpürür | engel |
| Toplar (`balls`) | 3-4 oluk; top yola düşer, seker, karşı korkuluktan denize atlar | engel |
| Fıskiyeler (`jets`) | 7-9 sıra, çoğunda iki ızgara sırayla; gövdesi yok, üstündeki arabayı havaya kaldırır | engel |
| Diskler (`discs`) | 6-8 dönen disk; kapatmaz, arabayı yana sürükler ve çevirir | engel |
| Yarılan yol (`doors`) | 3-4 kapı, yolun bir yarısı düşer, sonra öteki; önce kırmızı yanıp söner | engel |
| İkiz kapılar (`gates`) | 4-6 sıra; yan yana iki geçitten biri açık, öteki kapalı. Hangisinin açılacağı belli değildir (en çok iki kez aynı yan). Açıkta yeşil ok, kapalıda kırmızı çarpı; kapanmadan önce çarpı yanıp söner | engel |
| Karışık (`mixed`) | tokmak, yumruk, ezici, pervane, fıskiye ve kapıdan 6-8 rastgele engel | engel |
| Tüp | iç yarıçap 6 m, düz ya da kıvrılan, 140-200 m | numara |

## 4. Dizme
1. Aynı seed aynı pist: tek `System.Random`, Unity rastgelesi yok.
2. Açılış düzlüğü, sonra **nefes, numara, nefes, numara**; numaralar karıştırılmış desteden
   çekilir. Destede atlayış, loop, sarmal, tüp ve on bir engel parçasından o pistte henüz çıkmamış altısı vardır.
3. **Kendini kesmez:** her 2 metrede yolun ve üstündeki araba ile kamera payının kapladığı sütun tutulur (yer, alt, üst). Yeni parça eski bir
   sütuna girerse çekilmez. Atlayışın havası da sütundur.
4. **Hız:** her numara kendi yaklaşma düzlüğünü ve hız şeridini getirir. Yeniden doğup duran bir araba da geçebilir.
5. **Atlayış ölçüsü hesaplanır, elle yazılmaz:** boşluğu en yavaş araba (rampa ucunda 31 m/s) payla geçer, inişin eğimli kısmı en hızlının
   (55 m/s) düştüğü yerden uzundur.
6. Zorluk: viraj yarıçapı sona doğru %22'ye kadar küçülür.
7. Sıkışınca son iki parça geri alınır. Olmazsa komşu seed denenir; sonuç yine herkeste aynıdır.

## 5. Oynanış
- **Geri konma yeri** `StuntTrack.PutBack`: yalnızca `LineRoom` olan yerler (düz, kıvrılmamış, engel erişmeyen yol). Tüp çıkışında arkada yer
  kalmadığı için sıralar ileri doğru dizilir. `PutBackCars_StandOnTheRoad_ClearOfEverything` her noktayı denetler.
- **Kontrol noktası** her parçanın sonundadır. Düşen araba son noktanın gerisindeki düz yola döner (moddaki kural aynen).
- **Botlar** var olan sürüşle orta çizgiyi izler; hız sınırını parça verir.
- **Araba fiziği** `StuntSurface` üstünde üç yerde ayrılır, başka yolda değişmez. Bekçisi `StuntLoopTests`:
  - Yol dik yerde arabayı kendine çeker (`CarController.StuntSurfaceStep`).
  - Loop arabaya ağırlığının 8-12 katı yük bindirir; yaylar bunu olağan yüksekliğinde taşır (`SimCarPhysics.StuntPress`). Taşımazsa araba
    takozlarının üstünde sürünür, burnu yola girip durur.
  - Mesh'te kayarken üçgenlerin arasındaki kenar basamak gibi çarpabilir; `StuntContacts` böyle sahte temasları eler. Sabit duran yeni bir yol
    collider'ı da `StuntContacts.Add` ile verilir.
- **Zemin:** collider'lar `DriveSurfaceTag` ile `Asphalt` alır.

## 6. Ağ
- Harita numarası seed'in kendisidir (`PickMapChoice`); ek mesaj yok, geç katılan da aynı pisti kurar.
- Hareketli engeller `StuntClock.Now` saatinden hesaplanır.
- **Açık risk:** işlemciler arasında kayan nokta farkı, sınırdaki bir "sığar mı" kararını değiştirebilir. Aşama 4'te pistin parmak izi host'unkiyle
  karşılaştırılır; tutmazsa parça listesi gönderilir.

## 7. Bütçe
| Ölçü | Sınır |
|---|---|
| Üçgen, bütün pist (LOD ile, oyuncunun yerinden) | 250 bin |
| Oyuncu bakışında üçgen | 0,6 milyon (bütün sahne) |
| Kurulum, editörde | 1 sn |
| Hareketli engel gövdesi, bütün pist | 70 (sahibi daha çok engel isteyince 30'dan çıkarıldı; oyunda ölçülmedi) |

Parça başına tek mesh, kesintisiz yol başına tek collider; collider'lar iş parçacığında pişer.

## 8. Aşamalar
| Aşama | İçerik | Geçiş ölçütü |
|---|---|---|
| 1. Çekirdek | Parça sistemi, dizici, düz, viraj, tepe, atlayış, loop, sarmal, tüp; mod, bot, kontrol noktası | EditMode testleri geçer; editör fiziğinde arabalar pisti baştan sona tamamlar; **kullanıcı sürer ve hızı, loop'u, tüpü onaylar** |
| 2. Wipeout | Dönen kollar, itici duvarlar, yuvarlanan toplar, yarılan yol, kapılar; her engelde geçilebilir aralık kuralı | Her an bir geçit var (test); net görünen tehlike; bot geçer |
| 3. Görsel | Loop ve tüp taşıyıcıları, tribün, tabela, tema (ada, gece), ses | Kareler `ART_DIRECTION` listesinden geçer; bütçe aşılmaz |
| 4. Ağ | Parmak izi, iki makine denemesi | İki makinede aynı pist ve aynı engel anı |
| 5. Çeşit | Duvar sürüşü, tirbuşon, çatal yol, dar parçalar, tüpte engel | Pistler birbirine benzemiyor |

## 9. Aşama 1 sonuçları
**Ölçülen**
- Pist 2,9-3,7 km. Yedi tohumda en çok 187 bin üçgen (bütçe 250 bin), en uzun kurulum 0,6 sn. Oyuncu bakışındaki toplam yük ve kare süresi
  oyunda ölçülmedi.
- Editör fiziğinde üç araba (Hatchback, Van, 992), iki hız ve üç tohumla 18 tur: son koşuda hepsi düşmeden bitti
  (bir önceki koşuda 1 kez, hızlı bir atlayıştan sonra devrilme). Bir tur 86-103 sn. Ayrıntı: `StuntDriveBench`, çıktısı `output/stunt_course/drive_<tohum>.txt`. Bu fizik gerçek arabanınkidir, sürücü ise basit
  bir takipçidir; oyundaki his değildir.

**Yeni parça yazarken** (dördü de bu aşamada arabayı devirdi ya da durdurdu)
- Yatış açılıp kapanırken geniş dörtgenler zeminde tırtık yapar: yol enine 10 şerit, yatan parçada 1 m'de bir kesit.
- Komşu parçaların çarpışma köşeleri birebir aynı olmalı: bütün parçalar aynı şerit bölmesini kullanır, bir parça öncekinin son kesitinden başlar.
- Loop'ta yük yarıçapla azalır. 17-19,5 m'de gövde yere değip üçgen kenarında duruyordu, 21-24 m'de 30 geçişte hiç vuruş olmadı.
- Loop'un yana kayması tepede değil, yükün az olduğu giriş ve çıkışta yön değiştirmeli.

## 10. Aşama 2: engeller nasıl kurulu
Sahibi ilk, kodla çizilmiş engelleri basit buldu; 2026-12-25'te verdiği iki resimden seçilenler Blender'da modellendi.
**Alınmayanlar:** merdane (yolu tümden kapatır), trambolin, tahterevalli ve yaylı toplar
(bu hızda iniş şansa kalır), dönen halka ve tünel (engel değil süs; 3. aşamada tüpe giydirilebilir).

- **Tek kaynak:** `StuntHazard` engelin yerini, neyi kapattığını ve ne zaman uyardığını sunucu saatinden hesaplar. Görünen gövde
  (`StuntHazardMover`, `StuntHazardShape`), botun yolu ve testler aynı hesabı okur.
- **Modeller:** `ArtSource/StuntKit/build_stunt_kit.py` hepsini 3 saniyede kurar (komut dosyanın başında), her parçanın LOD1'i vardır. Sonra Unity'de
  `CarParty > Stunt > Build obstacle kit`. Malzemeler `Art/StuntKit/Kit_*.mat`: elle ayarlanabilir, araç var olanın üstüne yazmaz.
- **Geçit kuralı:** test 60 engel dizisinde 30 sn boyunca her yarım saniyede bir gelişi dener. Durmadan (en az 12 m/s) geçen bir yol her zaman vardır;
  gelişlerin en az %20'si 28 m/s'de hiç yavaşlamaz (sahibi engelleri kolay bulunca %70'ten indirildi).
- **Üstüne inen engel arabayı ezmez:** kinematik gövde arabayı yolun içinden aşağı basıyordu. `Squeeze` ezici ya da top indiği anda çarpışmayı
  kapatır ve arabayı altından dışarı iter. Yukarıdan inen her yeni engel bunu kullanmalı (`StandingCars_AreShoved_NotFiredOff` yakalar).
- **Botlar:** `StuntHazardRun.Way` önündeki engellerin geleceğine bakıp şerit seçer; yol yoksa yavaşlar.
- **Yeni engel türü:** `StuntHazard.Sort`'a ekle, `Blocks` ve hareketini yaz, `StuntHazardMover.At` ve `StuntHazardShape.Stand` içinde kur,
  `StuntPieceKit.One`'da hızını, `ObstacleNames`'te adını ver. `Hazards_BlockWhereTheirBodiesAre` gövde ile hesabın ayrılmasını yakalar.
- **Kapı arabayı sıkıştırmaz:** kanat ile orta direk arasında kalan araba da `Squeeze` ile kapıdan dışarı itilir; yan duran arabanın genişliği hesaba katılır.
- **Ölçülen:** 18 tur bitti (118-155 sn, 3,8 km), tur başına 0-2 düşme. Dört tohumda, oyuncunun yerinden LOD ile bütün pist en çok 198 bin üçgen
  (LOD'suz 273 bin), 60 tohumda en çok 63 hareketli gövde, kurulum en çok 0,44 sn (editörün ilk kurulumu 1,1 sn).

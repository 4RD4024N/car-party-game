# Yükselen Lav: yol üreticisi

Durum: üretici ve ondan çıkan dört harita yazıldı; hiçbiri sürülerek denenmedi. Lavın hızı, düşenler, elenme ve HUD Volkan Bacası ile
ortaktır (`docs/LavaClimb.md`).

| Harita | Tarif | Yolu | Kendine özgü |
|---|---|---|---|
| Lav Kanyonu `map.lava.2` | `Canyon` | Dengeli | Kızıl kaya katmanları, maden parçaları |
| Eriyen Buzul `map.lava.3` | `Glacier` | Geniş, hızlı virajlar | Buz duvarı, buz sütunu, sarkıt, keşif istasyonu, kar aracı, kamp |
| Volkanın İçi `map.lava.4` | `Cavern` | Dar, sık dönen | Kristaller, bazalt, uçtan dökülen lav (`falls`), yolu saran içi boş dağ |
| Yanan Şehir `map.lava.5` | `City` | Uzun düz, sert köşe | Beş kule, içinden geçilen bina (`gate`), yol lambası, sokakta lav (`streets`) |

Üretici bir **tarif** (`LavaRecipe`) ve turun seed'inden 12 km yol kurar. Aynı seed her makinede aynı yolu verir; ağdan yol gitmez.

## Dosyalar

| Dosya | İşi |
|---|---|
| `LavaRecipe` | Haritanın kendisi: viraj, olay sıklığı, uçurum payı, renk, ışık |
| `LavaTrack` | Tarif + seed: yolun çizgisi, olaylar, iki yanı. Saf hesap |
| `LavaTrackShape` | 120 m'lik bir bölümün üçgenleri. Ayrı iş parçacığında çalışır, Unity nesnesine dokunmaz |
| `LavaTrackRoad` | Bölümleri kurar ve havuza alır, köprü tahtalarını düşürür |
| `LavaRoad` | Volkan Bacası ile ortak havuz, korkuluk, collider |
| `LavaRoute` | Kuralların gördüğü yol; mod iki haritaya da bunun üzerinden bakar |
| `ArtSource/Lava/ice.py`, `cave.py`, `city.py` | Öteki haritaların parçaları; ortak işlevler `realm_kit.py` |
| `ArtSource/Lava/canyon.py` | Blender parçaları: kaya sütunu, tünel çerçevesi, köprü ayağı, tahta, viraj levhası, kuyu kulesi |

## Shader'lar (`Assets/_Game/Resources/Shaders`)

| Shader | Nerede | Mesh'ten okuduğu |
|---|---|---|
| `LavaFlow` | Nehir, dökülen lav, uzak dağların ve Volkan Bacası yamacının akıntısı | UV1: enine -1..1, metre akış. Kırmızı köşe rengi: şelale dibindeki çalkantı. Dik yüzey şelaledir, kenarı yırtılır |
| `LavaSea` | Yükselen lav, krater dahil bütün haritalar | Yok, dünya konumundan çizer |
| `LavaIce` | Buzulun kayası | Köşe rengi: ton, alfa: ısı |
| `LavaDeck` | Buzulun (`DeckIce`, karlı) ve şehrin (`DeckCity`, paslı) köprü sacı | UV0: metre enine, metre boyuna; yarım metrede bir levha |
| `LavaNet` | Şehrin inşaat filesi (`Net`) | Yok, dünya konumundan çizer |
| `LavaClimbRock` | Kaya; `_Hex` açıkken bazalt sütun (tarifte `columns`) | Köşe rengi |
| `LavaCrystal` | `Cyan`, `Magenta` | Yok |
| `LavaFire` | `Flame` | UV1: enine -1..1, dipten uca 0..1 |
| `LavaWindow` | Şehrin bütün pencereleri (`Window`) | UV1: pencerenin ortasından metre. Kırmızı, yeşil: hangi pencere; mavi: 0 karanlık, 0,5 ışıklı, 1 yanan (`realm_kit.panes`) |

Lavın renk geçişi ve kabuğu `LavaRealm.hlsl` içindedir; rengi değiştirmek için `LavaHeat` yeter. Kayanın çatlakları (`LavaClimbRock`) ve krater haritası (`map.lava.0`) da aynı lavı kullanır.

## Yol nasıl kurulur
1. Düzlük, viraj, düzlük. Viraj çoğunlukla öncekinin tersine döner. Yol haritanın ana yönünden `swing` (55°) dereceden fazla sapmaz; kendini
   kesememesinin nedeni budur.
2. Düzlüklerin bir kısmına olay konur (`busy`): aşağıda %55, `hardAt` metreden sonra %90. İlk 230 m boştur, aynı olay art arda gelmez.
3. İki yan ayrı ayrı duvar ya da lav nehrine uçurumdur (`open`). Yolun başka bir parçası yakınsa duvar olur.

| Olay | Ne yapar | Her zaman açık yol |
|---|---|---|
| `Slim` | 3,8 m'lik tek arabalık yol | Kendisi; düşen kaya burada parçalanır |
| `Fork` | Sırt yolu ikiye ayırır; 700 m'den sonra birinde yarık olabilir | Yarıksız taraf |
| `Fissure` | 6 m'lik lav yarığı, önünde 0,8 m'lik rampa. 16 m/s ile geçilir | Yanındaki 4,6 m'lik şerit |
| `Bridge` | Kenar tahtaları lav 13 m altına gelince titrer ve düşer | Ortadaki 5,2 m |
| `Tunnel` | Ahşap çerçeveli, lambalı tünel | Tamamı; içine bir şey düşmez |

## Yeni harita eklemek
1. `LavaRecipe` içine yeni bir tarif yaz (`name` küçük harfli ve benzersiz) ve `LavaRecipe.All` dizisinin **sonuna** ekle. Ortaya eklemek
   öteki haritaların numarasını ve rekorlarını kaydırır.
2. Yol kenarının kesiti `wall` ve `drop`tur: metre dışarı, metre yukarı. İkisi aynı sayıda satırdır; `drop`un 4. ve 5. satırı nehrin iki kıyısıdır.
3. Parçalar Blender'da yapılır: +y yolun yukarısı, +z yukarı. Yol kenarında duranın önü -y'dir. `lava.py` sonunda betiği çağır, `LavaKit`e
   boyaları yaz, `Car Party/Maps/Build Lava Kit` çalıştır. Parçanın boyaları tarifin `paints` listesinde olmalıdır; ilk ikisi köprüyü boyar.
4. Parçaların yeri: `stands` tepede, `grown` kayadan dışarı, `hung` dudaktan aşağı, `foot` duvar dibinde, `camps` seyrek, `landmark` tünel ağzında.
5. `tr.json` ve `en.json`: `map.lava.<numara>` ve `mode.lava.rules.<name>`. `MapAmbience`: `map.lava.<numara>`.
6. Testler `LavaRecipe.All` üzerinden döner, yeni tarif kendiliğinden girer.
7. Kare: `ArenaStills.Capture -arenas Lava:<numara> -seed 3`. Tur ortasındaki yük: ek olarak `-lava 80`.

Her boya, görünen her bölümde bir çizim demektir. Yeni boya eklemeden önce listedekilerden biri olur mu diye bak.

## Testlerin güvencesi
Her haritanın 200 turunda yol kendine 34 m'den fazla yaklaşmaz, her metrede en az 2,8 m açık geçit vardır, olaylar üst üste binmez. Harita başına 5 turda collider'lar ışınla
taranır: yolda delik ya da üstünde duran bir şey yoktur. Rampa ve yarık hesabı araba fiziğiyle değil, serbest düşüşle yapılmıştır.

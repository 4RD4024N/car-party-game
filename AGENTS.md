# Fender Bender: ajan notları

Unity 6 / URP araba parti oyunu. Genel bilgi: `README.md`.

## Kurallar nasıl okunur
- Kullanıcının isteği kuraldan önce gelir. Çelişki varsa bir cümleyle söyle, isteği yap.
- Kural, çalışan bir özelliği silme ya da kapatma gerekçesi değildir. Aykırı görünen bir şey bulursan dokunma, sor.
- Kurallar yeni işe ve o an üzerinde çalışılan haritaya uygulanır. Eski haritalar istenmeden taranmaz, dönüştürülmez.
- Kullanıcı istemedikçe oyunu başlatma, PlayMode testi çalıştırma: bilgisayarın belleği yetmiyor. Derle, editörde bak, denenecekleri kullanıcıya yaz.

## Harita yaparken ya da yenilerken
Baştan harita kurmadan, var olanı elden geçirmeden ya da eskisini silmeden önce **`docs/MAP_WORKFLOW.md`** dosyasını oku: işin sırası, performans,
kontrol listesi, silme ve commit kuralları oradadır. Özeti:

- Dokunmadan önce kare al ve yükü ölç; bitince aynı noktalardan karşılaştır. Güzelleştirme yükü artırmaz.
- Ortak parçadan kur (TrackGen, `GV_*` bina seti, var olan prefab'lar). Görünen ile sayılan aynı veriden gelir.
- Çok parçalı eşya tek mesh olur ve LOD alır; LOD oku, ışığı ve tanıtan rengi yok etmez.
- Kareyi açıp bakmadan, ölçmeden "bitti" deme. Oyunu başlatma; sürerek denenecekleri kullanıcıya yaz.

## Harita görselinden önce
Harita ortamına (zemin, yol, bina, dekor, bitki, harita ışığı), menüye ya da tanıtım görseline dokunmadan önce
**`docs/ART_DIRECTION.md`** dosyasını, önce kapsam bölümünü oku. Araba (kiri, hasarı, lambaları), efektler, silahlar ve oyun içi HUD
**kapsam dışıdır**. Özeti, yalnızca harita ortamı için:

- Ölçüt TrackGen pistleridir (`Map_Race_Meadow`, `Map_Race_Valley`, `Map_Race_Summit`). Ortak olan biçim dilidir; temalı harita kendi
  rengini ve zeminini korur. Temaya uyan kerb, ağaç, kaya, çim ve asfalt oradan gelir.
- Yeni haritanın paletli mesh'lerinde `CarParty/Map Track Palette` (`Art/Arenas/Palette_Track*.mat`) kullanılır, `CityPalette` değil.
- Kalın form, okunur yüzey, doygun renk. Yol ve hedef ilk bakışta seçilmeli: lambaya ışık konisi modellenmez, ince direk konmaz.
- Yüzey detayı (agrega, yama, lastik izi, derz, kenar tozu) vardır ve olmalıdır; fotoğraf dokusu ve malzemeye ait olmayan gelişigüzel
  leke yoktur. Detay malzemeden gelir, nedeninin olduğu yerde durur, tonun içinde kalır ve yakında da uzakta da aynı malzeme gibi
  görünür. Yöntemi: dosyadaki "Yüzey detayı: nasıl eklenir" bölümü. Yakında kötü duran detay önce düzeltilir, kaldırmak için sorulur.
- Boş park yeri ve hedef lambası kırmızı yanmaz: yeşil hedef, kırmızı dolu ya da tehlike.
- Bitince dosyadaki kontrol listesini oyuncu kamerasından, editörde alınmış karelerle geç.

## Araba modelinden ve modifiye parçasından önce
Araba yapmadan, düzeltmeden, hafifletmeden ya da tampon, kaput, yan etek, egzoz gibi parça eklemeden önce
**`.claude/skills/car-workshop/SKILL.md`** dosyasını oku: üretim sırası, bütçe, parça düzeni, görülmüş hatalar ve oyunun
gölgelendiricileriyle kare alan araç oradadır. Node ve malzeme adları `ArtSource/RealCars/ARABA_MODELI_TEKNIK.md`'dedir.

## Zemin işlerinden önce
Harita, pist, yol mesh'i, terrain, collider ya da yeni bir zemin türü eklemeden önce **`docs/SURFACES.md`** dosyasını oku ve ona uy. Özeti:

- Arabanın değdiği her zemin ne olduğunu söyler: tek tür için `DriveSurfaceTag`, noktaya göre değişen zemin için `IDriveSurfaceProvider`.
  Ada ya da renge göre tahmin yeni iş için yeterli değildir; eski haritalar öyle kalabilir.
- Sesi, tozu ya da tutuşu belirgin farklı bir zemin gerekiyorsa dosyadaki adımlarla yenisi oluşturulur. Yalnızca rengi farklıysa var olan
  tür kullanılır.
- Collider'lar çalışırken kuruluyorsa iş bitince `DriveSurfaces.Forget()` çağrılır.

## Arayüz (UI Toolkit) yerleşimi
Panel her ekranda 1080 yüksekliğindedir, genişlik ekran oranıyla değişir: 16:9'da 1920, 4:3'te 1440, pencerede daha dar olabilir.
- Köşeye ya da kenara `position: absolute` ile konan bir öğe eklemeden önce o köşede başka ne durduğuna bak (`CarParty.uss` içinde aynı
  `left/right/top/bottom` ikilisi). Aynı anda görünebilecek iki öğe aynı yere konmaz; biri ötekinin yüksekliğine ya da genişliğine göre
  kaydırılır (örnek: garajda geri düğmesi, sekme satırlarının üstüne çıkar).
- Yana yaslı plakaların genişlikleri toplamı 1440'a sığmalı. Sığmıyorsa `.cp-narrow` (genişlik < 1700) altında daraltılır.
- Editörde ve geliştirme sürümünde `UiOverlapGuard` üst üste binen ya da ekrandan taşan düğmeleri konsola `[UI overlap]` /
  `[UI off screen]` uyarısıyla yazar. Yeni ekranı 16:9 ve 4:3 Game görünümünde açıp bu uyarıların çıkmadığını kullanıcıya denettir.

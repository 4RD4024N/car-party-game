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
- Kalın form, temiz yüzey, doygun renk. Yol ve hedef ilk bakışta seçilmeli: zemine gerçekçi doku ve leke serpilmez, lambaya ışık konisi
  modellenmez, ince direk konmaz.
- Boş park yeri ve hedef lambası kırmızı yanmaz: yeşil hedef, kırmızı dolu ya da tehlike.
- Bitince dosyadaki kontrol listesini oyuncu kamerasından, editörde alınmış karelerle geç.

## Zemin işlerinden önce
Harita, pist, yol mesh'i, terrain, collider ya da yeni bir zemin türü eklemeden önce **`docs/SURFACES.md`** dosyasını oku ve ona uy. Özeti:

- Arabanın değdiği her zemin ne olduğunu söyler: tek tür için `DriveSurfaceTag`, noktaya göre değişen zemin için `IDriveSurfaceProvider`.
  Ada ya da renge göre tahmin yeni iş için yeterli değildir; eski haritalar öyle kalabilir.
- Sesi, tozu ya da tutuşu belirgin farklı bir zemin gerekiyorsa dosyadaki adımlarla yenisi oluşturulur. Yalnızca rengi farklıysa var olan
  tür kullanılır.
- Collider'lar çalışırken kuruluyorsa iş bitince `DriveSurfaces.Forget()` çağrılır.

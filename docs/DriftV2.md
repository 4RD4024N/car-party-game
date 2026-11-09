# Drift V2 — chillDrift aktarımı

V2 ortak Car prefabında seçili; **yalnızca Drift modunda** devreye girer.
Serbest sürüş ve diğer mini oyunlar V1 kullanır. Drift moduna girerken seçilen sürüm açılır, çıkarken V1 geri gelir.
Mevcut raycast süspansiyon/lastik çözücüsü, çarpışma, ağ sahipliği ve boost altyapısı korunur.
V1 kod yolu ve ayarları korunmuştur. V2 ayrı `DriftHandlingV2.cs` dosyasındadır.

## Deneme ve geri dönüş

Oyun çalışırken **Esc → Ayarlar → Drift Modu Sürüşü** bölümündeki **V1 · Orijinal** / **V2 · chillDrift**
düğmelerini kullan. Seçim Drift modundaki araçlara hemen uygulanır; yeniden doğan/sonradan oluşturulan araçlar
ve mod değişimleri aynı seçimi korur. Aracın konumu ve gövde hızı korunur. Seçim oturumluk;
Play'den çıkınca prefab/sahne ayarları değiştirilmiş olmaz. Unity'nin Car Party → Cars → Driving menüsü de
Play sırasında aynı geçici seçimi yapar. Online oturumda bu cihazın simüle ettiği araçları etkiler,
diğer oyuncuların sürüş tercihini değiştirmez.

En kolay kalıcı toplu geçiş: Play kapalıyken **Car Party → Cars → Driving → Use V1 (Original)** veya
**Use V2 (chillDrift)**. Menü prefabı ve sahnelerdeki bağımsız araçları birlikte değiştirir.
Açık sahnelerde kaydedilmemiş değişiklik varsa Unity kaydetme penceresi gösterir.

Tek araç/prefab için:

1. Play kapalıyken `Assets/_Game/Prefabs/Cars/Car.prefab` dosyasını seç.
2. Car Controller → Physics model → Driving Version: **V2** (yeni) / **V1** (eski).
3. Playground sahnesini başlat. W/A/S/D ve Space ile dene.
4. Kalıcı geri dönüş için prefabı V1 yap ve kaydet; script kopyalamak gerekmez.

Sahnedeki bir araç bu alanı override ediyorsa onun Driving Version alanını da değiştir.
Kod üzerinden anında A/B karşılaştırma: `car.SetDrivingVersion(DrivingVersion.V1)` / `V2`.
Bu çağrı yardımcı direksiyon, gaz ve tekerlek dönme durumlarını temizler; karşılaştırmayı dururken yap.
Ağdaki her oyuncu aynı prefab/sürümle build kullanmalıdır; sürüm seçimi ağdan senkronize edilmez.

## V2 davranışı

- İleri hareket ederken kayma açısına göre ön tekerleklere otomatik kontra.
- Yardım eşiği 15 km/sa ve 5°; kayma 15° üzerine çıkınca 40° yerine 65° direksiyon sınırı.
- chillDrift prefabındaki yardım eğrisi ve RoadGeneration sahnesindeki hız/direksiyon eğrisi.
- Yardım sırasında oyuncu girdisi %100; oyuncu ve kontra ayrı yumuşatılır.
- El freni 0,1 saniyede gelir/gider; arka tutuş çarpanı 1 olarak kalır (ek tutuş azaltması yok; fren kuvveti uygulanır).
- Arka aksa güç; çekiş kontrolü ve ESP kapalı. Modelin güç/kütle ayarı korunur.
- V1 gövde dönüş, yana toparlama ve viraj içine çekme kuvvetleri V2'de uygulanmaz.
- Gazla 2 m/s² ek ileri ivme; havadayken, geri giderken uygulanmaz, gaz ve vites geçişiyle ölçeklenir.
- Havadayken ve geri giderken otomatik kontra kapalı; dikey hız kayma açısına katılmaz.

Bu bir mantık aktarımıdır: WheelCollider'a geçilmedi. El freni kuvveti mevcut lastik çözücüsünün
kütleye göre ölçeklenen kuvvetini kullanır; eski projedeki çok yüksek tork sayıları doğrudan kopyalanmadı.
V2 yalnızca Drift modunda kontra sistemini kullanır. V1'e özel Drift modu güç/yaw/carve
çarpanları V2'ye eklenmez. Agile modu V1 olarak çalışır; güç, tutuş ve yaw yardımcıları korunur.

## Ayrı yedek

`Backups/DriftV1-2026-10-29/` içinde işlem öncesi CarController, SimCarPhysics, SimCarProfile
ve Car.prefab, Playground/Map_Ground sahne kopyaları vardır. Yedek Assets dışında olduğundan Unity çift sınıf derlemez.
Prefab yedeği işlem öncesindeki kullanıcı değişikliklerini de içerir; sonraki model/görsel değişikliklerini
kaybetmemek için normal geri dönüşte dosyayı kopyalamak yerine Driving Version seçimini kullan.

## Doğrulama (29 Ekim 2026)

Unity 6000.6.7f1 derlemesi başarılı. İlk PlayMode koşusu: 31 test, 29 başarılı; iki görüntü testi
`-nographics` nedeniyle RenderTexture oluşturamadı. Grafik açık tekrar: V2'nin 5 testi ve
iki görüntü testi, 7/7 başarılı. Böylece 31 farklı testin tümü en az bir başarılı koşuya sahip.
V2 fizik testinde el freni 62,4° kayma oluşturdu, araç dik kaldı ve V1 profil değerleri geri yüklendi.
Sonuç XML dosyaları `output/drift-v2/` altında. Bu kontroller sürüş hissinin kullanıcı tarafından
oynanarak değerlendirilmesinin yerini tutmaz; online çok oyunculu sürüş bu çalışmada denenmedi.

Canlı sürüm değiştirme doğrulaması: açık Unity üzerinden 6/6 PlayMode testi geçti.
Mevcut/yeni/yeniden etkinleşen araçlar, mod değişimi, konum-hız korunması ve oturum seçimini
temizleyerek araç varsayılanına dönme kontrol edildi (`output/drift-v2/live-switch-tests.xml`).

Drift moduna özel kapsam: normal/Agile/diğer modlardaki drift mutatorü V1 kalır.
Drift Kralı için ayrı CarHandling.DriftMode değeri kullanılır. Son doğrulama 3/3 PlayMode testi:
moda giriş/çıkış, V1 drift mutatorü ve V2 sürüş/geri dönüş başarılı.

Güncel preset: normal lock 40°, drift lock 65°, steer/assist smoothness 10/10, assist strength 0,4,
minimum hız 15 km/sa, input share 1, el freni geçişi 0,1 s, arka tutuş çarpanı 1, ileri ivme 2 m/s².
Kod varsayılanları ile prefab ve sahnelerdeki kayıtlı ayarlar aynı değerlere güncellendi.

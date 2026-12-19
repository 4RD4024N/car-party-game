# Modifiye (tuning) parçaları

Kapsam: yalnız **dış kozmetik**. Parça sürüşü, çarpışma kutusunu, hızı değiştirmez; çok oyunculuda kimseye avantaj vermez.

## Şu an oyunda olan
`CarKit.cs` + `CarVisuals.Kit.cs`: spoyler (4), ön ek (dudak, koruma demiri), yan etek (etek, basamak), anten süsü, jant biçimi (7),
lastik (5), neon (9). Bunlar **koddan, her arabanın gövdesine göre** kurulur; modellenmiş dosya yoktur.

- Seçimler tek bir `int`'te, yuva başına 4 bit durur (en çok 15 seçenek). 7 yuva dolu, **yalnız 1 yuvalık yer kaldı**. Kaput, arka tampon,
  egzoz gibi yuvalar için ikinci bir `int` gerekir; bu ağ durumunu, kayıtlı görünümleri (preset) ve `StageTake` kaydını da etkiler.
- Seçenekler **sona** eklenir; sıra değişirse oyuncuların kaydı kayar. Adları `kit.<yuva>.<sıra>` (tr ve en).

## Henüz olmayan (önerilen düzen)
Arabaya özel modellenmiş parçayı yükleyen kod **daha yazılmadı**. Parçalar şimdiden şu düzende hazırlanırsa yükleyici basit kalır:

```
Assets/_Game/Art/RealCars/<araba>/parts/<yuva>-<varyant>.fbx      kaynağı: ArtSource/RealCars/gen_<araba>_parts.py
```
- Her parça arabanın **kendi koordinatında**, yeri (0,0,0), dönüşsüz. Takınca hizalama gerekmez.
- **Stok parçanın yerine geçen** (kaput, tampon): node adı stokla **aynı** olur, `body_panel_bonnet`. Yükleyici stoku gizler, yenisini koyar;
  kopma, göçme ve iç kısmın görünmesi kendiliğinden çalışır. Varyant adı dosya adındadır, node adında değil.
- **Stok parçanın üstüne eklenen** (ön dudak, canard): adı bağlı olduğu panelle başlar, `body_panel_bumper_front_lip`; panelle birlikte düşer.
- **Gövdede kalan** (yan etek, çamurluk eki): `body_skirt_L/R`, `body_fender_FL...`. Hiçbir panel adıyla başlamaz.
- Aynı `.fbx` içinde iki varyant **olmaz**: oyun paneli ad başından tanır, ikisini de aynı kaput sanar.
- Lambalı parça (far, stop) kendi `LampRig` kabuklarını da getirir, adlar aynı.
- Malzemeler arabanın kiyle aynı: `CarPaint`, `Trim_Atlas`, `LampDark`. Yeni renk gerekirse atlasta boş kare var, yeni doku açma.

## Parçanın oturması
1. Parça, arabanın kabuğunun **aynı ızgara hücrelerinden** başlar (`s13_shell.py` satır/sütunları). Kenarı derzin ortasındadır.
2. Kabuktan ayrılan yerleri (güç kubbesi, hava girişi) hücreleri iterek kur; sınır sırası yerinde kalsın ki derz bozulmasın.
3. Derz payı, kalınlık, arka yüz stokla aynı: 7 mm, 14 mm, seyreltilmiş arka yüz.
4. Her varyantı **stok komşularıyla** ve birbiriyle dene: geniş çamurluk + stok tampon, geniş çamurluk + yan etek boşluk bırakmamalı.
5. Tekerle kontrol: ön teker tam kırıkken ve süspansiyon basıkken parçaya girmesin. Yere 8 cm'den alçak inme; kaldırım ve rampada gömülür.
6. Kaput çıkıntısı kaput/kokpit kamerasını (`HoodCamera`) kapatmasın.

Örnek kaput varyantları: `ArtSource/RealCars/experiments/sedan_sports_hoods.py` (Spor Sedan; deneme, oyunda değil).

## Yuvalar ve varyant fikirleri
Öncelik sırasıyla. Bütçe, stok parçanın üçgenine göre (S13).

| Yuva | Varyantlar | Bütçe |
|---|---|---|
| Ön tampon `body_panel_bumper_front` | stok, sokak (büyük ağız), drift (açık ağız + intercooler görünür), yarış (dudaklı) | 2000 |
| Arka tampon `body_panel_bumper_rear` | stok, difüzörlü, kısa kesim (altı açık, demir görünür) | 1200 |
| Kaput `body_panel_bonnet` | stok, havalandırmalı, güç kubbesi, hava kepçesi, karbon (yalnız malzeme) | 1600 |
| Yan etek `body_skirt_L/R` | düz, kanatçıklı, kesik uçlu | 400 / yan |
| Bagaj ve spoyler `body_panel_boot`, `..._spoiler` | stok, ördek kuyruk, alçak kanat, GT kanadı, spoylersiz | 600 |
| Egzoz ucu | tek, çift, kalın tek ("kutu"), yandan çıkış, ortadan çift | 250 |
| Çamurluk `body_fender_*` | stok, dudaklı, perçinli geniş (jant ofsetiyle birlikte) | 600 / köşe |
| Izgara `body_panel_grille` | stok, petek, çubuksuz | 400 |
| Far / stop | stok, füme, projektörlü; açılır kapanır farlı arabada "uykulu" | stok kadar |
| Ayna `body_panel_mirror_*` | stok, yarış (küçük), karbon | 170 |
| Tavan | düz, hava kepçesi, portbagaj, cam tavan, tavan spoyleri | 400 |
| Ön dudak, canard, difüzör kanadı | tampona eklenir | 200 |

Ucuz ama çok fark eden, aklına gelmeyebilecekler:
- **Duruş**: yükseklik, kamber, jant ofseti (yalnız görsel; tekerin fizik yeri değişmez)
- **Kaliper rengi**, jant dudağı rengi, beyaz lastik yazısı
- **Cam filmi** (açık / orta / koyu; sürücünün görüşü karanlık haritada kapanmasın), ön cam üstü güneş bandı
- **İki renk**: tavan / kaput / ayna / spoyler ayrı boya ya da karbon. Parça ayrı node olduğu için yalnız malzeme ister
- **Şerit ve numara** (kapı numarası, yarış şeridi): gerçek marka çıkartması konmaz, oyunun kendi uydurma sponsorları olur
- **Çekme kancası**, kaput pimi, kaput amortisörü, kaldırma kayışı: 50-100 üçgenlik küçük ayrıntı
- **Takla kafesi** ve kova koltuk: camdan görünür, 600 üçgen
- **Plaka**: kişisel yazı ya da plakasız
- **Egzoz alevi rengi** ve neon zaten kod işi, yeni model istemez

Şimdilik uzak dur: açılan kapı/makas kapı, hidrolik süspansiyon, değişen gövde tipi, iç mekân modifiyesi. Maliyeti yüksek, oyun
kamerasından görünmüyor.

## Parça teslim listesi
- [ ] Node adı stokla aynı (ya da doğru panel adıyla başlıyor), koordinat (0,0,0)
- [ ] Takılıyken derz her yanda eşit, arka plan görünmüyor; `--dent` karesi pürüzsüz
- [ ] Koptuğunda arkası dolu; onarınca geri geliyor
- [ ] Teker tam kırık ve süspansiyon basıkken çarpmıyor
- [ ] Bütçe tutuyor; yeni malzeme ya da doku yok
- [ ] Garaj adı tr ve en dosyasında; seçenek listenin sonunda
- [ ] Bütün arabalara mı, yalnız bir arabaya mı ait olduğu yazılı

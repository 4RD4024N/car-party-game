# Car Party — "GECE AVI" saklanma yerleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununun korku modu "GECE AVI" için yeni harita parçaları yap ve FBX olarak dışa aktar.
Bu parçalar haritaya **saklanılabilecek yerler** ekliyor: arabanın içine girebileceği, altına ya da arkasına
sığabileceği, içine gömülüp görünmez olabileceği yerler.

**Mod:** Lanetli, terk edilmiş bir köyde gece. Hep karanlık, yoğun sis var. Saklanan oyuncular arabalarıyla bir yere
sinip yaratıklara (yine oyuncular) yakalanmadan süreyi doldurmaya çalışıyor. Harita 320 × 320 m, duvarla kapalı:
- ortada şapel,
- doğuda mezarlık,
- batıda ölü orman,
- güneyde terk edilmiş köy,
- kuzeyde yanık çiftlik,
- köşelerde hurdalık ve mozole çukuru.

Mevcut korku parçaları (`Haunt*`) zaten oyunda. Bu prompt sadece aşağıdaki **12 yeni parçayı** istiyor.

**Hava:** Korkutucu, tekinsiz, çürümüş, yanmış, paslı. Gerçekçi değil, oyunun keskin low-poly dilinde.

Oyun harita parçalarını düz kutuların yerine otomatik takıyor; çarpışma kutuları kodda kalıyor. Bu yüzden:
- **sadece görsel mesh** yap (collider yok),
- aşağıda yazan **iç boşluk ölçülerine** mutlaka uy. Arabanın gireceği yer kodda boş bırakıldı; model o boşluğu
  kapatırsa araba görünmez bir duvardan geçiyormuş gibi görünür, açık bırakırsa görünmez bir duvara çarpar.

Bir araba yaklaşık **2.0 m genişlik × 4.5 m uzunluk × 1.5 m yükseklik**.

## Genel kurallar (hepsine)

- **Proje kökü:** `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- **Birim ve eksen:** Birim metre, Blender Z yukarı. Her parça **tek mesh nesnesi** olsun (gerekirse Join). Modifier'lar
  uygulanmış, ölçek ve rotasyon apply edilmiş olsun.
- **Ölçüler kesin olsun.** Oyun her modeli, sınır kutusunu (bounding box) aşağıdaki boyuta sığdırmak için eksen eksen
  geriyor; model listede yazan boyutta değilse bozulur.
  - Boyutlar `X genişlik × Y derinlik × Z yükseklik` (Blender) olarak verildi.
  - Unity'de Blender Y = Unity Z (ileri), Blender Z = Unity Y (yukarı).
- **Ön yüz / giriş Blender +Y'ye baksın** (girişi olan parçalarda).
- **X'te simetrik:** Girişi ve iç boşluğu olan parçaları **X ekseninde ayna simetrik** yap; oyun bazılarını aynalanmış
  görebiliyor. Kırık kenar ve çatlak gibi küçük düzensizlikler serbest, ama duvarlar, direkler ve açıklıklar simetrik
  olsun.
- **"Boyuna gerilir"** diye işaretli parçalar oyunda farklı uzunluklara (Y ekseninde) gerilecek. O eksende tekrar eden
  detay koyma; detayı yükseklik ve kalınlık yönünde ver, uçlar düz kesik olsun.
- **Zemine oturma:** Her parçanın alt yüzü sınır kutusunun tabanı olsun, pivot sınır kutusunun merkezi. Normaller dışarı
  baksın, mesh kapalı olsun, çift yüz olmasın.
- **Stil:** Mevcut korku parçalarıyla (`ArtSource/Party/Horror.blend`) aynı keskin, köşeli, low-poly, düz renk dili
  kullan (flat shaded, gradient veya texture boyama yok).
  - Korku havasını biçimden ver: eğrilmiş, çökmüş, kırık, sarkmış, yamuk çizgiler, eksik parçalar, delikler, çatlaklar
    (geometri olarak).
  - Renkler koyu ve doygunluğu düşük: çürümüş tahta kahvesi, yosunlu taş grisi, pas turuncusu, kurumuş kan bordosu,
    küf yeşili, kömür siyahı, solgun saman sarısı. Harita neredeyse tamamen karanlık; çok koyu (#101010 altı) renk
    kullanma (deliğin dibi hariç).
  - Parça başına 50–2500 üçgen; çalı ve ot 300–1500.
- **Renk/malzeme:** Tek malzeme ve tek doku kullan: şehir paleti `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si
  paletin tek bir renk hücresine otursun.
  - Mevcut yardımcıyı kullan: `ArtSource/Arenas/_build/arena_lib.py` (`cell_of('#RRGGBB')`, `get_material()`,
    `MeshBuilder.face/box/loft`, `finish()`).
  - **Paletin mevcut hücrelerini değiştirme**, yalnızca boş hücrelere ekle.
  - Kod ile kur, yeniden üretilebilir olsun: `ArtSource/Party/_build/build_hideouts.py` yaz, kaynak dosyayı
    `ArtSource/Party/Hideouts.blend` olarak kaydet.
- **Dışa aktarım:** Her parça ayrı FBX olsun: `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx`. Dosya adı aşağıdaki anahtarla
  birebir aynı olmalı (büyük/küçük harf dahil).
  - Ayarlar `ArtSource/Arenas/_build/export_fbx.py` ile aynı: `axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', object_types={'MESH'},
    add_leaf_bones=False, bake_anim=False`.
- **Bitince:**
  - Her parçadan küçük bir önizleme render'ı al: `ArtSource/Renders/hideout_<Anahtar>.png`. Koyu bir zemin ve bir
    tarafta sıcak sarı bir spot ışık kullan (oyundaki far gibi). Girişi olanları girişe bakan açıdan çek.
  - Boyutları ve iç boşlukları bir tabloda raporla: `ArtSource/Party/_build/hideouts_report.json` (ölçülen bbox ile
    istenen).

## 1) İçine girilen yerler

- **HauntBarnWall** — `0.5 × 10 (boyuna gerilir, oyunda 4–20 m) × 6.0`. Büyük ahırın tahta duvarı.
  - Oyun bu duvardan altı parçayla, iki ucu açık 14 × 20 m'lik bir ahır kuruyor.
  - Yatay kalın kuşaklar, altta çürümüş taş temel, üst kenar düz (çatı oturuyor), yer yer kopmuş tahta delikleri
    (yükseklik yönünde).
  - Uzunluk yönünde tekrar eden dikey tahta yapma.
- **HauntBarnRoof** — `15 × 21 × 4`. Ahırın çökmüş beşik çatısı (uzun ekseni Y).
  - Büyük eğik sac/tahta düzlemler olsun, sırtı bir yerde çökmüş, bir iki büyük delik açılmış.
  - **Alt yüzü açık olsun:** kirişler görünsün. Kamera ve araba ahırın içinde dolaşıyor.
  - Çatının en alt kenarı sınır kutusunun tabanında (oyunda 6 m yükseklikte duvarların üstüne oturuyor).
- **HauntBigCrypt** — `12 × 14 × 7`. Kapıları içeri devrilmiş büyük aile mozolesi; bir araba içine giriyor.
  - **Giriş +Y yüzünde, ortada: 5.0 m genişlik × 6.0 m yükseklik**, kapı kanatları içeri yıkılmış (zemine yakın, alçak
    moloz olarak, 0.4 m'yi geçmesin).
  - Duvarlar 1 m kalınlıkta; iç boşluk **10 m genişlik × 12 m derinlik × 6 m yükseklik**, tamamen boş kalsın.
  - Tavan 1 m kalınlıkta (6–7 m arası).
  - Dışta sütunlar, üçgen alınlık, kırık heykel; içerde arka duvarda boş mezar nişleri (duvarın içine oyulmuş, boşluğa
    taşmayan).
- **HauntCulvert** — `5 × 12 × 4.6`. Toprağa yarı gömülmüş, yosunlu dev beton drenaj borusu (uzun ekseni Y).
  - İki ucu açık, araba içinden geçiyor. Dış çap 5 m; altı düz kesik (toprağa gömülü).
  - **İç boşluk: genişlik en az 3.8 m (zeminde), yükseklik en az 4.0 m.** Duvar kalınlığı yaklaşık 0.5 m.
  - Ağızlarda kırık beton halka, dışında yer yer çatlak ve sarkan kökler olsun.
- **HauntTarp** — `7 × 9 × 3`. Dört eğri direk üstüne gerilmiş, yırtık, sarkık branda; altına bir araba park ediyor.
  - Direkler köşelerde, merkezleri X = ±3.3, Y = ±4.3'te, en fazla 0.2 m kalınlıkta.
  - Branda ortada sarksın ama **altında en az 1.8 m boşluk** kalsın.
  - Yanlar açık, yer yer yırtık şeritler sarksın (1.8 m'nin altına inmesin).
  - Küf yeşili, pis haki.

## 2) Arkasına saklanılan yerler

- **HauntBus** — `2.6 × 11 × 3.2`. Yanmış, terk edilmiş eski bir otobüs.
  - Jantlarının üstüne çökmüş, camları kırık, kapısı sarkmış, çatısı bir yerde içe göçük.
  - Dolu bir kütle (çarpılıyor); içi gerekmiyor, cam boşlukları koyu yüz olabilir.
- **HauntWreckPile** — `2.4 × 5 × 3.4`. Hurdalıkta üst üste ezilmiş 2–3 araba kasası: pres altında kalmış, yassılmış
  gövdeler, sarkan tampon ve tekerlek. Dolu kütle, pas tonları.
- **HauntRuinCorner** — `7 × 7 × 7`. Yanmış bir evden geriye kalan.
  - **Arka duvar** -Y kenarı boyunca, X'te tam 7 m: 0.8 m kalınlık, 2.5–4.5 m arası kırık üst kenar.
  - **Ortasında hâlâ ayakta duran taş baca**: 1.5 × 1.5 m, 7 m'ye kadar.
  - **İki yanda kısa duvar kökleri**: X = ±3.1'de, -Y kenarından 3 m öne uzanan, 0.8 m kalınlık, 2–4 m yükseklik.
  - Öne (+Y) doğru açık, zeminde birkaç alçak moloz (0.3 m altı).
  - Kömür siyahı ve is grisi, tuğla kırmızısı izler.
- **HauntHayWall** — `3 × 10 (boyuna gerilir, oyunda 8.5–10 m) × 3`. Üst üste yığılmış, çürümüş saman balyalarından bir
  duvar.
  - Oyun üç tanesiyle U şeklinde bir "saman kalesi" kuruyor.
  - Balya sırası yükseklik yönünde (2–3 kat); uzunluk yönünde balya aralığı yapma, yer yer çökmüş, küf yeşili lekeler
    olsun.

## 3) İçine gömülünen yerler (arabayı durdurmuyor, sadece saklıyor)

Bunların collider'ı yok: araba içine girip kayboluyor. Bu yüzden **arabanın gövdesini (1.5 m) örtecek kadar sık** olsun,
ama kenarlardan bakınca da delikli, düzensiz görünsün.

- **HauntBush** — `3.5 × 3.5 × 1.7`. Ölü, dikenli çalılık: birbirine dolanmış kuru dallar, yer yer kurumuş kahve yaprak
  kümeleri. Her yandan iyi görünsün (oyun rastgele döndürüyor).
- **HauntTallGrass** — `6 × 6 × 1.8`. Kurumuş, boy vermiş ot ve kamış öbeği.
  - Uzun, sivri, hafif yatık yaprak demetleri olsun; uçlar düzensiz yükseklikte (1.2–1.8 m).
  - Solgun saman sarısı ve küf yeşili; her yandan iyi görünsün.
- **HauntGraveHole** — `2 × 3.5 × 0.8`. Yeni kazılmış bir mezar.
  - Zeminde çok koyu (#141012 civarı) dikdörtgen bir çukur ağzı (düz yüz, zeminin altına inmesin) ve etrafında 0.2 m'lik
    toprak kenarı olsun.
  - Bir yanında 0.8 m'ye kadar yükselen toprak yığını, yığına saplanmış paslı bir kürek olsun.

## Kontrol listesi (bitirmeden doğrula)

1. **12 FBX var**, hepsi `Assets/_Game/Art/Resources/Party/` içinde: HauntBarnWall, HauntBarnRoof, HauntBigCrypt, HauntCulvert,
   HauntTarp, HauntBus, HauntWreckPile, HauntRuinCorner, HauntHayWall, HauntBush, HauntTallGrass, HauntGraveHole.
2. Her birinin bbox'u istenen boyutun ±%1'i içinde. Pivot bbox merkezinde, alt yüz bbox tabanında.
3. İç boşluklar (BigCrypt girişi ve içi, Culvert içi, Tarp altı, RuinCorner'ın önü) yazılan ölçülerden küçük değil ve
   içinde hiçbir yüz yok.
4. Girişi olan parçalar X'te simetrik, girişleri +Y'de.
5. Tek malzeme (palet) kullanılmış, tüm UV'ler palet hücrelerinin içinde, paletin eski hücreleri değişmemiş.
   Collider, kamera, ışık ve armature yok.
6. `ArtSource/Party/Hideouts.blend` ve `ArtSource/Party/_build/build_hideouts.py` kaydedildi; script baştan
   çalıştırınca aynı sonucu üretiyor.

## Unity tarafında (modeller gelince)

Yerleşim kodu hazır: oyun bu parçaları köyün her bölgesine koyuyor. Proje açılınca otomatik bakım
(`PrototypeBuilder.Auto`) `Art/Resources/Party` içindeki yeni FBX'leri bulup takıyor (dosya adı = anahtar). Elle bir şey yapmaya
gerek yok. Model gelmeyen parça, yerinde düz renkli kutu olarak kalıyor.

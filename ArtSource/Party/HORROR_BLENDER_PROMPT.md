# Car Party — "GECE AVI" modu için Blender modelleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununun yeni korku modu "GECE AVI" için bütün modelleri Blender'da yap ve FBX olarak
dışa aktar. Modun haritası ve yaratık arabası bu modellerden oluşuyor.

**Mod:** Lanetli, terk edilmiş bir köyde gece. Hep karanlık, yoğun sis var. Saklanan oyuncular farlarını yakmadıkça
önlerini zor görüyor. Yaratıkları da oyuncular oynuyor; saklananları bulup arabalarına dokunarak yakalıyorlar.

**Harita** (200 × 200 m, duvarla kapalı):

| Yer | İçinde |
|---|---|
| Orta | Şapel (yaratıkların ini) |
| Doğu | Mezarlık ve mozole |
| Batı | Ölü orman ve korkuluklar |
| Güney | Terk edilmiş köy evleri, hurda arabalar, kuyu |
| Kuzey | Yanmış çiftlik |
| Patikalar | Titreyen lambalar |

**Hava:** Korkutucu, tekinsiz, çürümüş, yanmış, paslı. Gerçekçi değil, oyunun keskin low-poly dilinde.

Oyun harita parçalarını düz kutuların yerine otomatik takıyor; çarpışma kutuları kodda kalıyor. Harita parçalarında
**sadece görsel mesh** yap (collider yok). Yaratık arabası (bölüm 2) ise sürülebilir bir arabadır ve kendi kurallarına
uyar.

## Genel kurallar (harita parçalarının hepsine)

- **Proje kökü:** `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- **Birim ve eksen:** Birim metre, Blender Z yukarı. Her parça **tek mesh nesnesi** (gerekirse Join), modifier'lar
  uygulanmış, ölçek/rotasyon apply edilmiş.
- **Ölçüler kesin olsun.** Oyun her modeli, sınır kutusunu (bounding box) aşağıdaki boyuta sığdırmak için eksen eksen
  geriyor; model listede yazan boyutta değilse bozulur.
  - Boyutlar `X genişlik × Y uzunluk × Z yükseklik` (Blender) olarak verildi.
  - Unity'de Blender Y = Unity Z (ileri), Blender Z = Unity Y (yukarı).
- **"Boyuna gerilir"** diye işaretli parçalar oyunda farklı uzunluklara (Y ekseninde) gerilecek. O eksende tekrar eden
  detay koyma (tahta, tuğla, direk, parmaklık aralığı yok). Detayı yükseklik ve kalınlık yönünde ver (bantlar,
  süpürgelik, kırık üst kenar); uçlar düz kesik olsun. **"Z'de gerilir"** diye işaretlilerde aynısı yükseklik için
  geçerli.
- **Stil:** Oyunun şehri ve arenalarıyla aynı keskin, köşeli, low-poly, düz renk dili (flat shaded, gradient/texture
  boyama yok).
  - Korku havasını biçimden ver: eğrilmiş, çökmüş, kırık, sarkmış, yamuk çizgiler, eksik parçalar, çatlaklar
    (geometri olarak).
  - Renkler koyu ve doygunluğu düşük: çürümüş tahta kahvesi, yosunlu taş grisi, pas turuncusu, kurumuş kan bordosu,
    küf yeşili, kömür siyahı. Haritanın neredeyse tamamı karanlıkta, far ve lamba ışığında görünecek; çok koyu
    (#101010 altı) renk kullanma, yoksa ışıkta bile seçilmez.
  - Parça başına 20–1500 üçgen; büyük zeminler 200 altı.
- **Renk/malzeme:** Tek malzeme, tek doku: şehir paleti `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si
  paletin tek bir renk hücresine otursun.
  - Bunun için mevcut yardımcıyı kullan: `ArtSource/Arenas/_build/arena_lib.py`. `cell_of('#RRGGBB')` hücre verir, yoksa
    paletin boş hücresine ekler; `get_material()` palet malzemesini verir; `MeshBuilder.face/box/loft` ve `finish()`
    paleti kaydeder.
  - Kod ile kur, yeniden üretilebilir olsun: `ArtSource/Party/_build/build_horror.py` yaz, kaynak dosyayı
    `ArtSource/Party/Horror.blend` olarak kaydet. Paleti değiştirirsen yedeği `arena_lib` zaten alıyor.
- **Dışa aktarım:** Her parça ayrı FBX: `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx`. Dosya adı aşağıdaki anahtarla birebir
  aynı olmalı (büyük/küçük harf dahil). Ayarlar `ArtSource/Arenas/_build/export_fbx.py` ile aynı:
  `axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
  mesh_smooth_type='FACE', object_types={'MESH'}, add_leaf_bones=False, bake_anim=False`.
- **Pivot ve mesh:** Pivot sınır kutusunun merkezi (oyun zaten kutuya sığdırıyor). Normaller dışarı baksın, kapalı mesh,
  çift yüz yok.
- **Yön:** Parçaların çoğu oyunda rastgele döndürülüyor. Yönü önemli olanların yönü aşağıda yazıyor; yazmayanları her
  yandan bakılınca iyi görünecek şekilde yap.
- **Bitince:** Her parçadan küçük bir önizleme render'ı al (`ArtSource/Renders/horror_<Anahtar>.png`). Renderda koyu
  bir zemin ve bir tarafa sıcak sarı bir spot ışık kullan, oyundaki far ışığı gibi. Boyutları bir tabloda raporla
  (ölçülen bbox ile istenen).

## 1) Harita parçaları

### Zemin ve sınır
- **HauntFloor** — `204 × 204 × 1.0`. Bütün köyün zemini: çamurlu toprak (#2B2620 civarı). Üst yüz düz kalsın, araba
  üstünde sürüyor; birkaç çok sığ (en fazla 0.03 m) koyu çamur lekesi ve teker izi ayrı yüz olarak olabilir. Çok büyük,
  detayı az tut.
- **HauntWall** — `1.2 × 10 (boyuna gerilir, oyunda 202 m'ye) × 5.0`. Köyü çevreleyen yüksek, yosunlu, yer yer yıkık taş
  duvar: altta koyu taş, üstte kırık/düzensiz kenar silüeti (yalnız Z ve X yönünde), yer yer sarkmış dikenli tel.
  Uzunluk yönünde tekrar eden detay yok.

### Şapel (köyün ortası, yaratıkların ini)
- **HauntChapelWall** — `1.0 × 10 (boyuna gerilir, oyunda 7.5–30 m) × 8.0`. Taş şapel duvarı: altta kalın taş
  süpürgelik, yukarıda çatlaklar ve dökülmüş sıva, üst kenar düz (çatı oturuyor). Pencere yapma (uzunluğa göre
  gerilince bozulur); detay yatay bantlarla.
- **HauntChapelRoof** — `24 × 32 × 3.0`. Şapelin çökmüş, yamulmuş beşik çatısı. Uzun ekseni Blender Y.
  - Kiremit sırası değil, birkaç büyük eğik düzlem; yer yer delikler ve kırık kirişler.
  - **Alt yüzü açık olsun:** çatının içi boş, aşağıdan bakınca kirişler görünsün (arabalar şapelin içinde dolaşıyor,
    kamera çatının altında kalıyor).
- **HauntSteeple** — `6 × 6 × 18`. Şapelin yanındaki çan kulesi: kare taş gövde, üstte açık çan katı (içinde tek, eğik
  asılı paslı bir çan), en üstte eğilmiş bir haç. Dolu bir kütle (çarpılıyor).
- **HauntAltar** — `5 × 2 × 1.2`. Kırık taş sunak: üstünde erimiş mum kümeleri (küçük kutular), önünde yırtık bez.
- **HauntPew** — `6 × 1.2 × 1.0`. Devrilmeye yüz tutmuş tahta kilise sırası: oturma tahtası ve arkalık, birkaç kırık
  çıta.

### Mezarlık (doğu)
- **HauntGrave** — `1.0 × 0.35 × 1.4`. Eğri, ufalanmış mezar taşı: yuvarlatılmış (köşeli low-poly) üst, kenarında
  kırık, ön yüzde (Blender −Y) sığ bir oyuk çerçeve. Yazı yok.
- **HauntCross** — `1.2 × 0.25 × 2.2`. Taş ya da paslı demir mezar haçı. Kollar X yönünde, kollardan biri kırık ya da
  aşağı sarkmış. (Çarpışma yalnızca ortadaki gövdede; kollar görsel.)
- **HauntCrypt** — `10 × 8 × 5`. Mozole: taş yapı, sütunlu giriş, üçgen alınlık, kapı kanadı aralık.
  **İki kısa ucunda da (±X) kapı olsun** (oyun yönünü değiştirebiliyor). Dolu kütle.
- **HauntFence** — `0.3 × 10 (boyuna gerilir, oyunda 56–66 m) × 1.2`. Mezarlığın paslı demir çiti. Uzunluk yönünde
  tekrar eden parmaklık yapma; bunun yerine alt ve üst yatay lama, aralarda büyük, düzensiz "kırık/eğilmiş" dolgu
  şekilleri. Pas turuncusu ve koyu kahve.

### Ölü orman (batı)
- **HauntTree** — `5 × 5 × 10 (Z'de gerilir, oyunda 7–12 m)`. Yapraksız, çarpık ölü ağaç.
  - Gövde sınır kutusunun tam ortasında, dibi yaklaşık 0.8 m çapında, yukarı incelen ve hafif kıvrılan. Çarpışma 0.6–1 m
    çaplı bir silindir; gövde bunun dışına çok taşmasın.
  - 4–7 ana dal pençe gibi dışarı ve yukarı uzansın, uçları sivri, bir iki dal kırık sarksın.
  - Koyu gri-kahve (#2A231F civarı). Oyun her ağacı Z ekseninde farklı açıyla döndürüyor.
- **HauntScarecrow** — `1.6 × 0.5 × 2.8`. Korkuluk: kazık ve kollar, yırtık çuval gövde, sarkık kafa, oyulmuş göz
  delikleri, saman uçları. Yüzü Blender −Y'ye baksın. Çarpışmasız, sadece görsel.

### Terk edilmiş köy (güney)
- **HauntShedWall** — `0.4 × 8 (boyuna gerilir, oyunda 7–8 m) × 3.6`. Kulübe duvarı: eğrilmiş tahta, yatay bantlarla
  (dikey tahta aralığı yapma: uzunlukta gerilir). Üst kenarı düz, alt kenarda çürümüş, kırık uçlar. Oyun bu duvardan üç
  tanesiyle önü açık bir kulübe kuruyor; içine bir araba sığıyor.
- **HauntShedRoof** — `7.8 × 8.8 × 0.4`. Kulübenin sarkmış, delik deşik oluklu sac çatısı (ince levha; ortası hafif
  çökük, bir köşesi kopmuş). Pas tonları. Çarpışmasız.
- **HauntWell** — `3 × 3 × 1.2`. Taş kuyu bileziği: yuvarlak (en az 16 kenar), üstte çökmüş tahta kapak parçaları, kenarda
  kırık çıkrık direği. İçi karanlık bir çukur gibi görünsün (koyu üst yüz).
- **HauntWreck** — `2 × 4.4 × 1.6`. Paslı, terk edilmiş araba hurdası: tekerleri yok ya da yatık, camları kırık, kaputu
  açık, gövde göçük. Önü Blender +Y. Dolu kütle (çarpılıyor).
- **HauntCrate** — `1 × 1 × 1`. Çürümüş tahta sandık (oyun 1.1–1.6 m'ye eşit ölçekliyor): çaprazlı kapak, bir tahtası
  kırık.

### Yanmış çiftlik (kuzey)
- **HauntRuinWall** — `0.8 × 10 (boyuna gerilir, oyunda 9–26 m) × 4 (Z'de gerilir, oyunda 1.8–5 m)`. Yanmış evin kalan
  duvarı: is kaplı tuğla/taş (kömür siyahı ve koyu gri), üst kenar kırık ve düzensiz. Uzunluk yönünde tekrar eden detay
  yok; yanık izleri büyük yüzeyler olarak.
- **HauntHay** — `3 × 3 × 2`. Çürümüş, yarısı çökmüş saman balyası (yatık silindir ya da köşeli balya), koyu sarı ve
  küf yeşili.

### Lambalar (patikalar boyunca)
- **HauntLamp** — `1.4 × 1.4 × 5.2`. Eski, eğri demir sokak lambası.
  - Direk sınır kutusunun ortasında, 0.35 m kalınlığı geçmesin (çarpışma 0.35 m).
  - Tepede kısa bir kol ve kırık camlı fener. Oyun ışığı yerden 4.8 m'ye koyuyor; fener oraya gelsin, sınır kutusunun
    altından yaklaşık 4.6–5.0 m yukarıda.
  - Fenerin içi açık renk (#C8D88A civarı) bir yüz olsun: ışık kaynağı gibi görünsün.

## 2) Yaratık arabası

Yaratıkları oynayan oyuncuların arabası. Şimdilik yerine van kullanılıyor; bu model gelince onun yerini alacak.

**Kurallar:** Bu bir harita parçası değil, **sürülebilir bir araba**. Bu yüzden yukarıdaki palet ve tek-malzeme
kurallarına değil, projedeki araba şartnamesine uyar: `ArtSource/RealCars/ARABA_MODELI_TEKNIK.md`. Oradaki her kuralı
uygula. Kısaca:

| | |
|---|---|
| Dosya | `Assets/_Game/Art/RealCars/creature/creature.fbx`; kök node `creature`; dokular aynı klasörde |
| Eksen ve birim | Blender Z yukarı, ön −Y, zemin Z = 0, metre. `ArtSource/RealCars/export_realcar.py` ile dışa aktar |
| Teker node'ları | `wheel-front-left`, `wheel-front-right`, `wheel-back-left`, `wheel-back-right`; pivot teker merkezinde, aks X boyunca, dört teker aynı yarıçapta |
| Gövde | `body` ve altındaki parçalar; tekerlerin ve LampRig'in dışındaki her şey |
| Boya | Adı `CarPaint` ile başlayan malzeme. Bu modda neredeyse siyaha boyanıyor, o yüzden ana kaplamayı (ezilmiş metal sac) bu malzemeye ver. Organik kısımlar, dişler, damarlar ayrı malzeme olsun ki boyanmasın |
| Lambalar | `LampRig` altında `Headlight_L/R`, `Brake_L/R`, `TurnFront_L/R`; ayrı kabuk mesh'ler, lensin birkaç mm dışında. Farlar yaratığın "gözleri": ön yüzde, birbirine yakın, çekik iki göz şeklinde lens |
| Boyut | Bir van kadar: yaklaşık 2.0 m genişlik, 4.8–5.2 m uzunluk. Gövdenin ana kütlesi yerden 0.3–1.0 m arasında olsun (çarpışma kutusu orası); üstteki çıkıntılar serbest |

**Görünüş:** Yarısı araba yarısı yaratık: et ile kaynamış, çarpılmış bir van ya da cenaze arabası. Önde dişli bir
ağız gibi açılmış ızgara, gövdeden çıkan kemik/diken sıraları, sarkan zincirler, kirli lastikler. Oyunun low-poly
diliyle uyumlu ama haritadakilerden daha detaylı olabilir: 3.000–15.000 üçgen. Dokulu PBR malzeme serbest (araba
modelleri kendi malzemeleriyle geliyor).

## Kontrol listesi (bitirmeden doğrula)

1. **21 FBX var**, hepsi `Assets/_Game/Art/Resources/Party/` içinde: HauntFloor, HauntWall, HauntChapelWall, HauntChapelRoof,
   HauntSteeple, HauntAltar, HauntPew, HauntGrave, HauntCross, HauntCrypt, HauntFence, HauntTree, HauntScarecrow,
   HauntShedWall, HauntShedRoof, HauntWell, HauntWreck, HauntCrate, HauntRuinWall, HauntHay, HauntLamp.
2. Her birinin bbox'u istenen boyutun ±%1'i içinde.
3. Tek malzeme (palet), tüm UV'ler palet hücrelerinin içinde, collider/kamera/ışık/armature yok.
4. `ArtSource/Party/Horror.blend` ve `ArtSource/Party/_build/build_horror.py` kaydedildi; script baştan çalıştırınca
   aynı sonucu üretiyor.
5. Yaratık arabası `Assets/_Game/Art/RealCars/creature/creature.fbx` olarak ve `ARABA_MODELI_TEKNIK.md`'nin
   §11'deki kontrol listesinin her maddesini sağlayarak geldi.

## Unity tarafında (modeller gelince)

- **Harita parçaları:** proje açıkken otomatik bakım onları bulup takar (dosya adı = anahtar); elle
  **Car Party → Update Playground From Models**.
- **Yaratık arabası:** `PrototypeBuilder.CarModels.cs` içinde `CarModels` listesinin sonuna `("creature", "Yaratık")`
  ve `TuningFor` içine bir sürüş ayarı eklenir, sonra **Car Party → Cars → Rebuild Cars**. Mod, kütüphanede `creature` adlı
  bir model bulunca vanın yerine onu kullanır.

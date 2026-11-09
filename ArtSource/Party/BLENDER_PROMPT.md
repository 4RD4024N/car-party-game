# Car Party — Parti modları için Blender modelleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyunu için, kodla kurulan 6 yeni mini oyun arenasının görsel parçalarını Blender'da modelle ve FBX olarak dışa aktar. Oyun bu modelleri düz kutuların yerine otomatik takıyor; çarpışma kutuları kodda kalıyor, sen **sadece görsel mesh** yap (collider yok).

## Genel kurallar (hepsine uyacak)
- Proje kökü: `C:\Users\arda0\OneDrive\Masaüstü\car-party-game`.
- Birim metre, Blender Z yukarı. Her parça **tek mesh nesnesi** (gerekirse Join), modifier'lar uygulanmış, ölçek/rotasyon apply edilmiş.
- **Ölçüler kesin olsun:** oyun her modeli sınır kutusunu (bounding box) aşağıdaki boyuta sığdırmak için eksen eksen geriyor. Model listede yazan boyutta değilse bozulur. Boyutlar `X genişlik × Y uzunluk × Z yükseklik` (Blender) olarak verildi; Unity'de Blender Y = Unity Z (ileri), Blender Z = Unity Y (yukarı).
- "Boyuna gerilir" diye işaretli parçalar oyunda farklı uzunluklara (Y ekseninde) gerilecek: o eksende tekrar eden detay koyma (tuğla, direk, yazı yok). Detayı yükseklik ve kalınlık yönünde ver (bantlar, süpürgelik, başlık), uçlar düz kesik olsun.
- Stil: oyunun şehri ve arenalarıyla aynı **keskin, köşeli, low-poly, düz renk** (flat shaded, gradient/texture boyama yok). Parça başına 20–1500 üçgen; büyük zeminler 200 altı.
- **Renk/malzeme:** tek malzeme, tek doku: şehir paleti `Assets/_Game/Art/City/city_palette.png`. Her yüzün UV'si paletin tek bir renk hücresine otursun. Bunun için mevcut yardımcıyı kullan: `ArtSource/Arenas/_build/arena_lib.py` (`cell_of('#RRGGBB')` hücre verir/yoksa paletin boş hücresine ekler, `get_material()` palet malzemesi, `MeshBuilder.face/box/loft` ve `finish()` paleti kaydeder). Kod ile kur, yeniden üretilebilir olsun: `ArtSource/Party/_build/build_party.py` yaz, kaynak dosyayı `ArtSource/Party/Party.blend` olarak kaydet. Paleti değiştirirsen yedeği `arena_lib` zaten alıyor.
- **Dışa aktarım:** her parça ayrı FBX: `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx` (dosya adı = aşağıdaki anahtar, birebir, büyük/küçük harf dahil). Ayarlar `ArtSource/Arenas/_build/export_fbx.py` ile aynı: `axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', object_types={'MESH'}, add_leaf_bones=False, bake_anim=False`.
- Pivot: aksi yazmıyorsa sınır kutusunun merkezi (oyun zaten kutuya sığdırıyor). Normaller dışarı baksın, kapalı mesh, çift yüz yok.
- Bitince her parçadan küçük bir önizleme render'ı al (`ArtSource/Renders/party_<Anahtar>.png`) ve boyutları bir tabloda raporla (ölçülen bbox vs istenen).

## Parçalar

### 1) ÇÖKEN ZEMİN (gökyüzünde 25×25 karo, araba üstünde sürüyor; geçilen karo 2 sn'de çöküyor)
- **SpleefCell** — `7.92 × 7.92 × 1.0`. Havada asılı arcade zemin karosu: üst yüzey tamamen düz ve yatay (araba sürüyor), ince pah/bevel'li kenar, üstte biraz daha açık bir çerçeve, alt yüzde koyu "alt tabaka". Renkler: açık buz mavisi üst (#5CC8F2 civarı), kenar beyaz, alt koyu lacivert. (Oyun çökme uyarısında bu karoyu turuncuya boyar; üst yüzey tek renk ağırlıklı olsun.)

### 2) SAYI KAPMACA (10×10 karo; karoların üstüne oyun kendi 1-2-3-4 sayısını yazar)
- **NumberCell** — `4.92 × 4.92 × 1.0`. Üst yüzey düz, çok açık gri/kırık beyaz (#E6E6EA) ki üstündeki renkli rakamlar okunsun; 0.15 m'lik koyu gri çerçeve, hafif pah. **Rakam koyma.**

### 3) LABİRENT (sisli, tepeden kamera; duvarlar kameradan yüksek: 14 m)
- **MazeWall** — `1.0 (kalınlık X) × 7.0 (uzunluk Y, boyuna gerilir) × 14.0 (Z)`. Yüksek çit-labirent duvarı: altta 0.8 m taş süpürgelik (gri), gövde koyu yeşil budanmış çit (#3B5A35 / #2F4A2B iki ton, yatay bantlar, hafif dışa taşmalar yalnızca Z boyunca), üstte 0.4 m düz kapak. Uzunluk yönünde tekrar eden detay yok.
- **MazeBlock** — `7.0 × 7.0 × 14.0`. Aynı dilde dolu köşe bloğu (iki bölge arasındaki dolu hücreler).
- **MazeFloor** — `224 × 224 × 1.0`. Düz zemin levhası: üst yüz toprak/çakıl rengi (#8C7F6B), kenar şeridi biraz koyu. Detay yok (çok büyük ölçeğe gerilebilir).
- **MazeExit** — `6.3 × 6.3 × 0.06`. Yere yatık parlak yeşil (#4CF26A) çıkış işareti: dışarıyı gösteren 2–3 köşeli ok/chevron + çerçeve, ince levha. Ok Blender **+Y** yönünü göstersin (oyun işareti her çıkışta dışarı bakacak şekilde döndürüyor).

### 4) BAYRAK KAPMA (140 × 76 m duvarlı arena, iki üs)
- **CtfFloor** — `140 × 76 × 1.0`. Çim saha levhası (#6B9E5C), üstte hafif kabarık (0.02 m) beyaz orta çizgi ve iki uçta (X = ±56) 16 m çaplı açık daire izleri. Üst yüz düz kalsın.
- **CtfWall** — `1.0 × 10 (boyuna gerilir) × 3.0`. Beton bariyer: alt geniş, üst daralan profil (New Jersey bariyeri gibi), üstte kırmızı-beyaz şerit bandı yalnızca Z yönünde.
- **CtfBlock** — `8 × 14 × 3`. Siper bloğu: istif edilmiş konteyner/kasa görünümü (gri-mavi, köşe takviyeleri), üst düz. Oyun bunu 14×4×3 ve 4×10×3 boyutlara da gerecek; uzun kenarlarda tekrar eden detayı azalt.
- **CtfRamp** — `10 × 8 × 0.5` düz atlama tahtası (oyun yana 12° yatırıyor): üst yüzde sarı-siyah çapraz şeritler (ayrı yüzler olarak), kenarları koyu.
- **CtfBase_Red** ve **CtfBase_Blue** — `16 × 16 × 0.06` yuvarlak üs pedi (en az 32 kenar): dış halka takım rengi (kırmızı #E63C32 / mavi #2878F0), iç kısım koyu, ortada köşeli kalkan/yıldız amblemi biraz kabarık.
- **Flag_Red** ve **Flag_Blue** — gerçek boyutta (gerilmez), **pivot direğin dibinin ortası (0,0,0)**: 4.0 m beyaz direk (çap 0.15, 8 kenar), tepede küçük top; bayrak bezi direğin üst kısmından **Blender +Y yönüne** doğru 1.7 m uzun × 1.1 m yüksek, hafif dalgalı (2–3 kırık yüz), takım renginde, üstünde basit beyaz amblem. Altında 1.2 m çaplı ince taban diski.

### 5) DYNO (arabalar 8 bölmede merdaneler üstünde; ekranda tuş QTE'si)
- **DynoFloor** — `62 × 30 × 1.0`. Atölye zemini: koyu gri epoksi (#47494F), ön tarafta (−Y) sarı yaya şeridi.
- **DynoWall** — `62 × 1.0 × 10`. Arka duvar: koyu panel duvar, yatay bantlar, üst kısımda büyük köşeli "DYNO" yazısı (çıkıntılı geometri, turuncu #FF8A1F), yazı Blender −Y yüzünde (salona bakan yüz).
- **DynoScreen** — `49.6 × 0.2 × 4.0`. Büyük ekran çerçevesi: siyah çerçeve, ekran yüzü koyu mavi (#1A4F8C), alt kenarda ince LED şeridi; ekran yüzü −Y'ye baksın.
- **DynoBay** — `5.8 × 7.0 × 0.02` yere yatık bölme işareti: sarı-siyah kenar çizgileri, ortada merdane yerleri için iki koyu dikdörtgen.
- **DynoRoller** — silindir, **ekseni Blender Z**: çap 0.5, uzunluk 2.4 (yani bbox `0.5 × 0.5 × 2.4`). Oluklu çelik merdane (16 kenar), iki uçta koyu göbek. Oyun bunu kendi ekseninde döndürüyor.
- **DynoPost** — `0.3 × 6.0 × 2.0` bölmeler arası alçak ayırıcı duvar: gri gövde, üstte sarı kapak.

### 6) AKROBASİ YARIŞI (pist yüzeyi kodla süpürülüyor; sadece pist aksesuarları model)
- **StuntFinishPost** — `0.8 × 0.8 × 6.0` bitiş direği: siyah-beyaz damalı bantlı köşeli pilon, üstte küçük ışık kutusu.
- **StuntFinishBanner** — `15.2 × 0.4 × 1.2` bitiş pankartı: damalı desen (ayrı yüzlerle siyah/beyaz kareler), ortada "FİNİŞ" yazısı çıkıntılı geometri olarak, her iki yüzde (±Y) okunur.
- **StuntSweeper** — `10.2 × 0.9 × 1.2` dönen süpürücü kol: kırmızı-beyaz yastıklı tampon çubuk, iki ucu yuvarlatılmış (köşeli low-poly), ortası göbeğe takılı görünecek şekilde boş.
- **StuntHub** — silindir, ekseni Blender Z: çap 1.2, yükseklik 2.0 (bbox `1.2 × 1.2 × 2.0`). Koyu metal göbek, üstte uyarı sarısı halka.

## Kontrol listesi (bitirmeden doğrula)
1. 24 FBX var: SpleefCell, NumberCell, MazeWall, MazeBlock, MazeFloor, MazeExit, CtfFloor, CtfWall, CtfBlock, CtfRamp, CtfBase_Red, CtfBase_Blue, Flag_Red, Flag_Blue, DynoFloor, DynoWall, DynoScreen, DynoBay, DynoRoller, DynoPost, StuntFinishPost, StuntFinishBanner, StuntSweeper, StuntHub — hepsi `Assets/_Game/Art/Resources/Party/` içinde.
2. Her birinin bbox'u istenen boyutun ±%1'i içinde (bayraklar hariç: onlar gerçek boyutta, pivot direğin dibi).
3. Tek malzeme (palet), tüm UV'ler palet hücrelerinin içinde, collider/kamera/ışık/armature yok.
4. `ArtSource/Party/Party.blend` ve `ArtSource/Party/_build/build_party.py` kaydedildi; script baştan çalıştırınca aynı sonucu üretiyor.

Unity tarafında: modeller gelince proje açıkken otomatik bakım onları bulup takar (dosya adı = anahtar); elle
**Car Party → Update Playground From Models**.

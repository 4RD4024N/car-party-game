# Örnek: geniş altıgen ızgaralı modern kupe (oyunda "Kunduz", `coupe-g22`)

Oranları dört görünüşlü ölçülü çizimden, burnu ve arkası kullanıcının verdiği tasarım resminden. Buradaki sayılar bu arabanındır.

- Dosyalar: `coupe_g22_shell.py`, `gen_coupe_g22.py`, `gen_coupe_g22_parts.py` (13 parça).
- Boyut: 4768 x 1852 x 1390 mm, dingil arası 2851, iz 1573 / 1612.
- Sonuç: 58.897 üçgen (2.061'i bir parça kopana kadar gizli), 11 malzeme (stop camı `GlassTail` ve petek `LampMesh` birlikte), tek 1024 doku.

## Nasıl kuruldu
- **Resimden tasarım:** resmin kameraları kendi karelerimle aynıydı, ölçüler doğrudan okundu. Yarım dış çizgi `across([(x, z, yarıçap)...])` ile yazılır,
  sağ yarısı aynalanır.
- **Çok köşeli ya da içbükey ağız:** `outline()` uzun kenarlara ara nokta koyar ve ızgara köşelerine sırayla eşler. Açıya göre eşleme (`shaped`)
  içbükey ağızda yüzleri katlıyordu.
- **Ön tampon tek yüzey:** ızgaranın altındaki yarık yan hava girişleriyle tek ağızdır (`high`), ayağın ağzı ayrıdır (`low`); aradaki boyalı bant kabuğun
  kendisidir. Boya girişe `press()` ile iner. İlk sürümde ağızda ayrı kama, çubuk ve bıçak vardı, yapay durdu.
- **Arka:** siyah bölüm `rear_insert()` ile kabukla hemyüz, hava çıkışı `outlets()`: tekerlek yanı keskin, stop yanı uzun ve yumuşak.
- **Stop köşesi:** `block()`, yüzü düz arkaya bakan dolu parça. Beş basamaklı sürüm yandan ayrı dikmeler gibi okundu.
- **Baştan başa stop:** bölge iki yanı birden kapsar, orta çizgide yuvarlatma yoktur. Cam sol ve sağ diye ikiye ayrılır; kapaktaki kenar şeridi `LID`.
  Yanan çizgilerin yeri tek tablodadır (`TAIL_LINES`): doku da yanan kabuk da onu okur.
- Izgara peteği kendi karosudur (`_cooler`), göz ölçüsü `GRILLE`. Bir yüz karodan büyük olamaz, betik denetler.
- Fardaki ışık çizgisi `curve()`: birkaç noktadan geçen eğri, **uzayda** hesaplanır. (a, f) üzerinde yumuşatılırsa farın köşeli kenarını izler, kırık kalır.
  Çubukların kökü çizginin içine gömülür, ayrıldığı yerde basamak görünmez.
- Far mercekleri camın eğimini izlemez, **düz karşıya bakar**: cam köşeye döner, optik dönmez. Her biri kendi tüpündedir; yuva bunun için 7 cm derin
  (5 cm'de iç kenarları yansıtıcının arkasında kalıyor, küçülmek zorunda kalıyorlardı).
- Farın iç ucu (`FG`) 4 cm'dir. `lb` ya da `ch` satırı burada sıçrarsa kaputun önü kırılır.
- `flanks()` tekerlerin arasını `mb` satırından bele kadar birlikte düzeltir; yalnız üstünü düzeltince `lb` satırında kabarma kalıyordu.
- `s_y` yalnız yan kısımda geçerlidir (arkada y 2,11'e kadar); köşede `s_tail(x)` kullan, yoksa parça ezilir.
- Tampon kirişi ızgara boşluğunun arkasında kalmalı (burundan 11 cm).
- Armadaki yıldızlı kalkan uydurmadır. Ön plaka yok, arka plaka boş.
- Sürüş ölçümü (`zeroToHundred` vb.) yapılmadı.

## Parçalar
Stok tamponlar zaten spor görünüşlü, o yüzden ayrı spor tampon yok. Yarış takımı: ön ve arka tampon, etek, çamurluk, kanat. Tekler: ön dudak, spor etek,
siyah ızgara, havalıklı kaput, siyah ayna, dörtlü ve tek büyük egzoz, bagaj dudağı. Arka yarış tamponu kendi dört borusunu getirir (`Without_exhaust`).

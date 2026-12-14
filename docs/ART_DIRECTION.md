# Fender Bender: görsel kural seti

Harita, model, materyal, shader, ışık, arayüz veya tanıtım görseli yapan herkes (insan ya da yapay zekâ ajanı) önce
bunu okur. Bir kural ile yeni bir fikir çelişirse kural kazanır; kural yanlışsa önce bu dosya değişir.

**Tek cümle:** kalın formlu, temiz yüzeyli, doygun renkli bir arcade yarış dünyası. Oyun içindeki ölçüt, TrackGen ile
üretilen pistlerdir (`Map_Race_Meadow`, `Map_Race_Valley`, `Map_Race_Summit`): yeni bir harita o pistlerden birinin
yanına konduğunda aynı oyundan çıkmış gibi durmalı.

![Referans: TrackGen pistleri](art/01_referans_pist.jpg)

## 1. Öncelik sırası

1. TrackGen pistlerindeki öğe: kerb, ağaç, kaya, çim, asfalt, bariyer, tribün. Aynısı varsa yenisi yapılmaz.
2. Projede hazır prefab: `Art/Drift/Prefabs/Individual`, `Prefabs/Props`, `Prefabs/Party`.
3. Yeni model: yalnızca ilk ikisinde yoksa, aşağıdaki biçim kurallarıyla.

## 2. Dünya dili (oyun içi)

### Zemin
| Yüzey | Görünüş | Kaynak |
|---|---|---|
| Asfalt | Mavimsi koyu gri (slate). Geniş ve sakin ton geçişi, az sayıda net kenarlı yama | `Map Track Palette` (haritalar), `Race Asphalt` (pistler) |
| Çim | Canlı, doygun yeşil; geniş ton adaları | `Map Track Palette`, `Race Ground Strip`, `Race Terrain` |
| Toprak yol | Sakin toprak tonu, iki şerit sıkışmış teker izi, az sayıda gevşek taş, araziye düzensiz karışan kenar | `Combat Dirt` |
| Kaçış alanı, meydan | Krem ya da açık gri, düz | pistlerin run-off'u, palet |
| Çizgi | Beyaz `#EBEBE6`, uyarıda sarı. Kalın ve net | palet |

Asfalt ile çim, kaldırım ve duvar arasında ton farkı uzaktan seçilmeli. Zeminler arası sınır kerb ya da çizgiyle kapanır.

### Kerb
Kırmızı-beyaz, 1,5 m bloklu, ortası 6 cm bombeli. Oyunun imzasıdır: virajda, adanın çevresinde, duvarın dibinde kullanılır.
Yalnızca görseldir, çarpışması yoktur. Açık geçişten ve kapıdan geçmez. Materyal: pistte `M_Race_*_Kerb`, haritada `Park_Kerb`.

### Yarış kapısı ve start
- Kapı, start damalısı ve grid kutuları `RaceGateKit` ile kurulur; yeni yarış haritası bunları kullanır, kendi kapısını yapmaz.
- Kapı sadedir: iki direk, tek renk bant, "CHECKPOINT" yazısı. Süs, ok ve numara eklenmez.
- Işıklı yüzün rengi anlam taşır: sarı sıradaki kapı, yeşil az önce geçilen, gri diğerleri.
- Toprakta boya olmaz: damalı yerine tek kireç çizgi, grid kutuları da silinmiş kireçtir (`RaceStartLime`). `StartPaint` bunu `onEarth` ile yapar.
- Yol boyaları (damalı, grid, ok) ince mesh'tir, decal projector değil: yarış shader'ları decal almaz.

### Ağaç ve kaya
- Ağaç: `Art/Drift/PassGenerated/Vegetation/Pine0-2`, `Art/Drift/TeaGenerated/Vegetation/Spruce0-1`. Keskin yüzlü, koyu yeşil
  çamlar. Yuvarlak "lolipop" ağaç modellenmez.
- Kaya: `TrackGen/Biomes/Rocks`.
- Boyları karışık ve dönüşleri rastgele konur; asker gibi dizilmez. Karlı haritada karlı çam olabilir (Kayak Merkezi).

### Biçim
- Önce siluet: uzaktan ne olduğu anlaşılmalı. Her haritada bir iki büyük simge yapı olur.
- Arabanın ulaştığı hiçbir şey incecik olmaz. Direk en az 14 cm, aydınlatma direği 35-40 cm, kaldırım en az 12 cm yüksek.
- Keskin yüzler korunur (flat shading). Küçük detay yerine büyük ve az parça.
- "Oyuncak" iyi anlamda: kalın, net, canlı. İnce, lekeli ve boş bir maket değil.

### Yüzey ve materyal
- Paletli her mesh `CarParty/Map Track Palette` kullanır (`Art/Arenas/Palette_Track.mat`). Renk `Art/City/city_palette.png`
  hücresinden gelir. Shader asfalt ve çim hücrelerini pist gibi çizer, kalanı temiz boya olarak bırakır.
  - `Palette_Track_Painted`: yeşil ama çim olmayan zemin (feribot güvertesi).
  - `Palette_Track_Meadow`: harita çevresindeki arazi, baştan başa çim.
  - `Palette_Track_Calm`: asfaltı desenli modellenmiş zemini düzler.
- Yeni haritada `CityPalette` (Surface Triplanar) kullanılmaz: üstüne gerçekçi doku, toz ve akıntı basar, renkleri soldurur.
  Ortak bir materyal olduğu için kendisi de değiştirilmez, eski haritalar ona bağlıdır.
- Boyada metallic 0, smoothness yaklaşık 0,3. Cam 0,7-0,85.
- Pistlerin kendi shader'larındaki hafif lastik izi ve yama kalabilir; bunlar yarışın izidir. Yarış olmayan haritaya taşınmaz.

### Işık
| Zaman | Güneş | Kural |
|---|---|---|
| Gündüz | 45-50° yükseklik, sıcak beyaz, 1,6 | Varsayılan. Gölge net, gökyüzü mavi |
| Akşam | 18-20°, şeftali, 1,3 | Ortam ışığı mavimsi kalır; her şeyi pembeye boyamaz |
| Gece | 42°, soluk mavi, 0,55-0,6 | Zemin ve arabalar seçilir; simsiyah bölge kalmaz |

Gökyüzü oyunun kendi gökyüzüdür (`DriftAtmosphere` + `SkyStyle`). Modelden gökyüzü kubbesi yapılmaz.

### Renk ve anlam
- **Yeşil ışık** "buraya git", **kırmızı ışık** "dolu ya da tehlike". Boşta olan hiçbir şey kırmızı yanmaz: kırmızı kerb'e,
  simge yapıya ve arabaya kalır.
- Sarı uyarı, turuncu küçük vurgu.

## 3. Yasaklar (oyun içi)

- Gerçekçi doku seti, kir, pas, yağ izi, akıntı, çatlak, su birikintisi.
- Işık hüzmesi (koni) ve hale. Lamba ve ampul düz, açık renkli bir yüzeydir.
- Çok sayıda ince ve birbirinin aynısı parça.
- Her harita için ayrı zemin shader'ı. Ortak shader yetmiyorsa ona özellik eklenir.
- Soluk pastel ya da kirli ton, saf siyah (`#000000`).

## 4. Marka renkleri ve tanıtım

| Ad | Kod | Rol |
|---|---|---|
| Arcade Sarısı | `#F6B926` | Profil ikonu, kapak, menü ve bannerda düz zemin |
| Yarış Kırmızısı | `#E63946` | `FENDER` satırı, ana buton, kahraman araç |
| Saf Beyaz | `#FFFFFF` | `BENDER` satırı, arayüz metni |
| Gece Laciverti | `#161E2E` | Kontur, panel, gölge; siyah yerine |
| Sıcak Turuncu | `#F97316` | Küçük vurgu, konturun alt-sağ çizgisi |

- **Logo:** üstte kırmızı FENDER, altta beyaz BENDER; kalın, sağa eğik, tek lacivert kontur bloğu içinde. Araç logonun alt
  kenarını hafifçe keser.
- **Tanıtım karesi ve ikon:** 3/4 üst-çapraz kamera, üst-soldan yumuşak ışık, tek temas gölgesi, düz sarı zemin.
- **İkon (1:1):** tek araç ve logo, ortadaki %65-70'lik alanda; 32×32 pikselde okunmalı.
- **Banner (16:9):** yazı bir yanda, araç öbür yanda, arada boşluk.
- **Arayüz:** çıkartma dili; düz dolgu, kalın lacivert kontur, hafif sağa eğik form. İnce font, el yazısı ve karmaşık geçiş yok.
- **Tanıtımda yasak:** güneş ışını deseni, ızgara, çerçeve, kıvılcım, toz, patlama, neon parlama, hız çizgisi.
- **Araç renkleri:** doygun tonlar (turkuaz, canlı yeşil, kobalt, mor, pembe).

## 5. Yeni harita kontrol listesi

1. TrackGen pistinden bir kareyle yan yana koy: aynı oyun mu?
2. Oyuncu kamerasından bak (arabanın 8 m arkası, 3,4 m yukarısı). Zemin, yol ve hedef ilk bakışta ayrılıyor mu?
3. Ağaç, kerb, kaya ve bariyer pistlerden mi geliyor?
4. Paletli mesh'lerde `Palette_Track*` var mı, `CityPalette` kalmış mı?
5. İnce direk, kırmızı yanan boş lamba, ışık konisi, kir kalmış mı?
6. Gece ve akşam haritasında araba ve zemin seçiliyor mu?
7. Zeminler arabaya doğru hissettiriyor mu? (`SURFACES.md`)

## 6. Uygulandığı yerler

### Savaş yarışı
`CombatGen/Editor/CombatLook.cs` dört haritanın toprak yolunu, asfaltını ve arazisini tek renk tablosundan kurar
(menü: **Car Party → Combat Track Generator → Apply Ground Look**). Renk değişikliği materyalde değil bu tabloda yapılır. Yolun kenarı,
banketi ve arazinin toprağı aynı rengi (`land`) kullanır; ayrılırsa yolun kenarında çizgi görünür. Yeni tema tabloya bir satır ekler.

### Park Ustası

`Assets/_Game/Scripts/Editor/PrototypeBuilder.ParkLook.cs` kuralları yedi park haritasına uygular
(menü: **Car Party → Maps → Parking → Apply Track Look To All**). Kurucusu yeniden çalışan sahneye katman kendiliğinden
tekrar gelir. Görsel değişiklik kurucuda değil `ParkLooks` tablosunda yapılır; değişince `ParkLookVersion` artırılır. Yalnızca
görüntüye dokunur, çarpışmalar aynı kalır.

![Havalimanı, önce ve sonra](art/02_havalimani_once_sonra.jpg)
![Dinlenme Tesisi, önce ve sonra](art/03_dinlenme_once_sonra.jpg)

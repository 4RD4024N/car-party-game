# Harita Revizyonu — Durum

Durumlar: `audit / brief / blockout / art / polish / done`. Her faz sonunda güncellenir.

| # | Mod | Amiral harita | Durum | Işık preseti | Son commit | Notlar / görsel brief |
|---|---|---|---|---|---|---|
| 1 | Futbol | Plaj Kupası | brief | Day | | pilot |
| 2 | Sumo | Yüzen Pazar | polish | Day (güneş −58°, yeşim %10) | | Faz 2 |
| 3 | Taç Kapma | Sirk Çadırı | polish | Interior (kanvas %8) | | Faz 2 |
| 4 | Yarış | Anadolu Grand Prix | polish | Day (sıcak %6) | | Faz 3 |
| 5 | Savaş Yarışı | Askeri Poligon | polish | Day (bozkır tonu %12) | | Faz 3 |
| 6 | Drift Kralı | Liman | done (değişiklik gerekmedi) | Day (gündüz zaten taban = Day) | | Faz 5 |
| 7 | Hırsız Polis | Kapadokya | brief | GoldenHour | | |
| 8 | Park Ustası | AVM Otoparkı | brief | Interior | | |
| 9 | Dyno | Motorsport Atölyesi | brief | Interior | | |
| 10 | Bomba | Bomba Fabrikası | brief | Day | | pilot |
| 11 | Çöken Zemin | Cam Sera | polish | Day (güneş 62°/−40°: güneş ışını mekaniği; yeşil %8) | | Faz 2 |
| 12 | Sayı Kapmaca | Yarışma Stüdyosu | polish | Interior (lacivert %30) | | Faz 3 |
| 13 | Kırmızı Işık | Lale Bahçeleri | polish | Day (güneş −52°, yeşil %6) | | Faz 4 |
| 14 | Bayrak Kapma | Korsan Koyu | polish | Day (güneş −65°, lagün %8) | | Faz 4 |
| 15 | Demolition Derby | Gladyatör Kolezyumu | polish | Day (traverten %8) | | Faz 4 |
| 16 | Kral Arabası | Turnuva Meydanı | polish | Day (güneş −38°) | | Faz 5 |
| 17 | Labirent | Mısır Tarlası | polish | GoldenHour (güneş −60°, mısır sisi %15) | | Faz 5 |
| 18 | Mayın Tarlası | Savana | brief | GoldenHour | | |
| 19 | Boya Savaşı | Holi Festivali | brief | Day | | |
| 20 | Tron | Retrowave Gün Batımı | brief | Night (neon) | | |
| 21 | Gece Avı | Lanetli Köy | brief | Night | | |
| 22 | Trafikte Saklambaç | İstanbul Mahallesi | brief | GoldenHour | | |
| 23 | Akrobasi Yarışı | Saat Kulesi | brief | Day | | |

## Görsel brief'ler

### Plaj Kupası (Faz 1 pilotu)
- **Fantezi:** tropik öğlen, bir koyda kum futbolu.
- **Preset:** Day. Güneş −150° yönünde kalıyor (bar tarafının karşısından vuruyor); ufuk ve sis turkuaza %10 kayıyor.
- **Baskın / destek renk:** sıkıştırılmış saha kumu `#B8A56A` (L* 68) / açık plaj kumu `#E6D3A8` çerçeve; deniz turkuazı.
- **Hero:** cankurtaran kuleleri ve koy. *Daha güçlü bir hero sonraki turda: bar tribünü.*
- **Motifler:** palmiyeler, kum tepesi rampaları, şemsiyeler.
- **Okunuş:** krem `#F4ECD8` saha çizgileri; kale ağları takım rengi (kırmızı/mavi) ve ▲/● ile.
- **Giderilen slop:** bembeyaz saha (L* 85 → 68); mavi çizgilerin mavi takımla karışması; 12 renk rastgele seyirci tişörtü (→ 3 ton).

### Bomba Fabrikası (Faz 1 pilotu)
- **Fantezi:** gün ışığında bir bomba fabrikasının avlusu.
- **Preset:** Day, pas tonuna %5.
- **Baskın / destek renk:** orta gri asfalt `#5A5F66` (L* ~40) ve beton / pas turuncusu (vinç `#E63C32`, kazan, sundurmalar).
- **Hero:** plazadaki dev bomba ve kule vinç.
- **Motifler:** konteyner sıraları, konveyörlü sundurmalar, uzakta kırmızı-krem bantlı iki baca.
- **Okunuş:** sarı sadece oyun bilgisinde: başlangıç halkası, plaza düşme kenarı, kicker ve rampa kenarları, köprü açıklığı, kolon dibi uyarısı.
- **Giderilen slop:**
  - simsiyah asfalt (#2B2B30 → #5A5F66);
  - duvar başlığı, köprü korkuluğu, vinç, merdiven ve konveyör kenarındaki dekor sarısı;
  - duvar dibi boyunca sarı-siyah bant (yerine krem kenar çizgisi);
  - sarı tabelalar (→ krem);
  - void arka plan (→ 40 m aşağıda sanayi bölgesi: hangar kümeleri, tanklar, iki bantlı baca; collider ve gölge yok).

### Yüzen Pazar (Faz 2)
- **Fantezi:** sabah, bir lagünde yüzen pazar mavnaları.
- **Preset:** Day; güneş doğuda (−58°), ufuk yeşime %10 kayıyor.
- **Baskın / destek renk:** tik tahta güverte (dört tonun hepsi WoodPlanks dokusunda) / lagün yeşimi.
- **Hero:** lagünün ortasındaki tapınak ve stupa siluetleri.
- **Motifler:** ayaklı ev mahalleleri, satıcı kayıkları, şemsiyeler.
- **Okunuş:** düşme kenarı sarı-koyu kerb; hasırın çevresinde tek krem halka.
- **Giderilen slop:**
  - güverte tonlarından birinin saman dokusuna denk gelmesi (zeytin lekeler);
  - zemindeki kâğıt gibi kesik teal/beyaz çizgiler, kenar kesikleri ve pembe nilüferler;
  - 22 evin eşit aralıkla halka diziliş (→ 2–4 evlik 7 mahalle, yön ve mesafe varyasyonuyla);
  - fazla güneş (1.6) ve pus (0.0026).

### Sirk Çadırı (Faz 2)
- **Fantezi:** büyük çadırın içinde bir gösteri gecesi.
- **Preset:** Interior; kanvas tonuna %8. Gösteri ışıkları renk olarak üstte kalıyor.
- **Baskın / destek renk:** talaş (Sand dokusu) / mat terra-krem halka bantları, lacivert.
- **Hero:** insan topu, filler, kral direkleri.
- **Okunuş:** halka ve ring artık okunuyor (önce güneş 0.06'ydı ve neredeyse simsiyahtı).
- **Giderilen slop:**
  - plastik dokulu (parlak) zemin bantları;
  - 5 tonlu siyah kutu seyirci (→ 3 mat tonlu kalabalık kartları);
  - karanlık.
- **Açık kalan:** kral direklerinden biri bazı açılarda kameranın önüne giriyor.

### Cam Sera (Faz 2)
- **Fantezi:** güneşli bir Viktorya serası.
- **Preset:** Day. Güneşin eğimi ve yönü güneş ışını mekaniğinden geliyor (62°, −40°); yeşile %8.
- **Baskın / destek renk:** yeşil demir çerçeve / soluk mavi mat cam.
- **Hero:** ortadaki saksı ve palmiye.
- **Okunuş:** hücreler çerçeveyle net ayrılıyor.
- **Giderilen slop:**
  - neredeyse beyaz neon nane camlar (L* 93);
  - camlara boyanmış sahte parlama ve yaprak gölgesi şeritleri.
- **Açık kalan:** saksının çevresindeki renkli çakıllar hâlâ serpinti gibi duruyor (bahçe modelinde; hücre zemininde değil).

### Anadolu Grand Prix (Faz 3)
- **Preset:** Day, sıcak tona %6.
- **Yol:** AsphaltWorn dokusu (önce beton dokusundaydı); omuzlar açık beton; çizgiler krem (önce plastik beyazdı).
- **Kum tuzakları:** taş dokusu (önce plastikti, parlıyordu).
- **Tribün:** seyirci 3 ton; reklam panoları tek sıra teal, arada bir krem (önce 7 rastgele renk).
- **Çim:** 16 m'lik dama deseni yerine iki yakın yeşil, yavaş geçişlerle.
- **Ağaçlar:** 700 çam düzgün serpinti yerine 42 koru halinde, aralarda açıklık.
- **Pipeline:** `ArtSource/Tracks/_build` script'leri sabit Windows yolu yerine kendi konumlarından çalışıyor (build_grandprix.py, arena_lib.py).

### Askeri Poligon (Faz 3)
- **Preset:** Day, bozkır tonuna %12. Önceki 74° / 1.6 öğle güneşi gölgesizdi, yolu tozda kaybettiriyordu.
- **Yol:** AsphaltWorn, tozdan bir ton koyu, artık okunuyor.
- **Toz:** iki ton saman dokusu yerine kum dokusu.
- **Pipeline:** `CombatPoligon.py` sabit Windows yolu yerine kendi konumundan çalışıyor.

### Yarışma Stüdyosu (Faz 3)
- **Preset:** Interior, stüdyonun lacivertine %30 (salon karanlık bir çerçeve olarak kalıyor).
- **Hücreler:** neredeyse siyah plastik paneller yerine mat lacivert (Plaster).
- **Rampa hücreleri:** sarı-lacivert şeritler yerine krem ok işaretleri (eğim yine okunur).
- **Seyirci:** 12 rastgele tişört rengi yerine 3 ton; LED bandı tek renk.
- **Açık kalan:** hücre kenarlarındaki sarı/cyan/magenta yükseklik ışıkları oyun bilgisi olduğu için kaldı; zemin hâlâ yoğun.

### Lale Bahçeleri (Faz 4)
- **Yol:** doygun kırmızı tuğla (`#7A3E30`) yerine gri taş parke (`#8A8A85`, Stone). Yol artık kırmızı ışık sinyaliyle karışmıyor.
- **Preset:** Day; alçak güneydoğu güneşi korundu.
- **Açık kalan:** parke dokusunun ölçeği biraz iri.

### Korsan Koyu (Faz 4)
- **Preset:** Day; güneş deniz üstünde korundu, lagün tonuna %8. Önceki 17° ve 1.7 golden hour her şeyi turuncuya boyuyordu, takım renkleri kayboluyordu.
- **Zemin:** kum orta tona çekildi (L* 85 → 69, Sand); ıslak kum bir ton koyu; dere yatağı Dirt (önce saman dokusuydu).
- **Gemi güvertesi:** saman dokusuna denk gelen tahta tonu WoodPlanks oldu.
- **Açık kalan:** lagün suyu Ice dokusunda ve çok parlak cyan.

### Gladyatör Kolezyumu (Faz 4)
- **Preset:** Day. Önceki 1.85 öğle güneşi kumu beyaza yakıyordu.
- **Zemin:** arena kumu orta tona çekildi (Sand, L* 69); yıpranmış halka Dirt. Önceki rastgele sarı lekeler saman dokusundan geliyordu, kaldırıldı.
- **Seyirci:** 12 renk toga yerine 3 ton (krem, bordo, mor).

### Liman (Faz 5)
- **Işık:** değişiklik gerekmedi. Gündüz ışığı denetimde ölçülen haliyle `Day` preseti ile birebir aynı (1.35, 42°/325°, aynı ortam ışığı ve sis); gece varyantı `PortDaylight` ile yönetiliyor.
- **Materyaller:** kendi dokulu materyallerini kullanıyor ve parlaklık değerleri bible sınırları içinde (asfalt 0.28, beton 0.14–0.18, konteyner 0.35).
- **Açık kalan:** geniş gri avlu alanları ve bazı açılarda kameranın önüne giren aydınlatma direği. Builder büyük (1900 satır); ayrı bir turda ele alınabilir.

### Turnuva Meydanı (Faz 5)
- **Zemin:** turnuva alanı (`#B08A5A`) ve kapı yolları (`#A8845A`) WoodPlanks'e denk geliyordu, tırmıklı toprak tahta zemin gibi okunuyordu. Alan kum (Sand, L* 69), yollar toprak (Dirt) oldu; avlular toprak kaldı.
- **Preset:** Day; önceki güneş 1.7'ydi.
- **Açık kalan:** alanın ortası hâlâ boş ("ölü alan"); çit, bayrak ve saman balyası kümeleri eklenmedi.

### Mısır Tarlası (Faz 5)
- **Preset:** GoldenHour (4 GoldenHour hakkının sonuncusu); güneş batıda korundu. Labirentin kendi yakın sisi (ThemeFog, lineer) mod oyunu olduğu için olduğu gibi kaldı.
- **Ekin çemberleri:** saman renkleri PaintedMetal'e denk geliyordu (metalik parlama); Hay dokusuna çekildi.
- **Tarla zemini:** lekeler WoodPlanks'e denk geliyordu (toprakta tahta damarı); RockCliff'e çekildi. Saman tutamları Hay oldu.
- **Ortak script:** zemin `build_maze_number_themes.py` içinde ve bu script başka arenalarla ortak; sadece `MazeCornFloor` yeniden üretildi. Aynı renk anahtarlarını kullanan diğer arenalar bir sonraki üretimde aynı iyileştirmeyi alacak.

## Faz 0 (2026-11-24)
- Denetim: `SLOP_AUDIT.md` (görüntüler `Recordings/MapRevision/_audit`, kontak sayfaları `_sheets`; Recordings git'e girmez).
- Bible taslağı: `ART_BIBLE.md` v0.1 (kullanıcı onayı bekliyor).
- Dyno denetlenemedi (kendi kamerası); Faz 7'de.

## Ortak kit değişiklik günlüğü
- `Fx/MapLook.cs`: 4 preset (Day / GoldenHour / Night / Interior), `MapLookTweak`, preset gökyüzü ve grade'i.
- `Fx/DriftAtmosphere.cs`: `UsePreset(preset, tweak)`; preset açıkken gölge gücü ve gökyüzü de presetten gelir, harita gidince geri alınır. Preset kullanmayan harita değişmez.
- `Fx/ModeGrading.cs`: preset grade'i + mod grade'i (`ScreenGrade.Add`).
- `Fx/PartyAtmosphere.cs`: preset açıkken taban görünüm ortam ışığını ezmiyor.
- `Tests/PlayMode/MapAuditShots.cs`: amiral harita denetim ve önce/sonra görüntüleri (`MAPAUDIT_MODES`, `MAPAUDIT_LOOK`, `MAPAUDIT_TAG`).
- `Tools/compile_check.sh`, `Tools/playtest.sh`: macOS desteği.
- `Tools/surface_check.py`: bir build script'indeki renklerin hangi palet hücresine ve yüzey dokusuna denk geldiğini ve L* değerini listeler (renk = doku kuralı).
- `MapLookTweak.SunPitch`: güneş eğimi istisnası; sadece oynanış güneşe bağlıysa kullanılır.

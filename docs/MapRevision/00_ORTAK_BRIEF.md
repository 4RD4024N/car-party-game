# Harita Revizyonu — Brief

Tarih: 2026-11-24. Tek ajanla, sırayla yürütülür (makine 8 GB RAM: aynı anda tek Unity, tek Blender). Ajan promptu: `AGENT_PROMPT.md`.

## Amaç
1. **Slop hissini gidermek.** 23 modun her biri için en az **bir "amiral" harita** bitmiş, el yapımı hissi veren kaliteye gelecek.
2. **Art stil bütünlüğü.** Bütün haritalar aynı oyunun parçası gibi görünecek: ortak ışık, palet, malzeme, ölçek ve sinyal dili.
3. Diğer haritalar silinmez, bozulmaz. Amiral haritalarda kurulan ortak dil sonradan onlara da uygulanabilecek şekilde **paylaşımlı** kurulur.

## Mevcut durum (inceleme özeti)
- 23 mod, ~96 harita (`docs/MapPlan.md` §0 ve §6). Planın büyük kısmı zaten üretildi: `ArtSource/Maps/*.blend` (~75 dosya), `Assets/_Game/Art/Resources/Party/*.fbx` (~180), `Assets/_Game/Scenes/Maps/*.unity`, her tema için `*Rig.cs / *Arena.cs / *Layout.cs`.
- Hızlı ve çok sayıda üretildiği için sorun **nicelik var, bütünlük yok**: her harita kendi ışığını, sisini, paletini, malzemesini seçmiş.
- Mevcut art yönü: `skills/car-party-map-art-direction/SKILL.md` ("stylized low-poly arcade motorsport festival"). Palet rolleri: Graphite `#292E36`, Warm chalk `#F0E8D8`, Signal yellow `#FFD23F` (sadece oyun bilgisi), Petrol teal `#32A6A3`, + harita başına tek baskın renk; 60/30/10 dengesi.
- Kurallar zaten var, korunur: `docs/MapPlan.md` §2.2 (z-fighting yok), §2.3 (dünyadan düşülmez), §2.4 (build kuralları), `docs/audit/map_audit.md`.
- İki tip boru hattı:
  - **Sahne modları** (Blender FBX → `PrototypeBuilder.<Harita>.cs` editor builder → `.unity` + ışık/probe/bake; `Playground.unity` içinde `mapScenes`).
  - **Kod arenaları** (`<Mode>.Arenas.cs` + `Build<Tema>()`, `ArenaKit` + `PartyArt` ile FBX parçaları, y=300'de gökte, palet materyali `CityPalette.mat`; denemek için `onlyArena`).

## "Slop" tanımı — her amiral harita bunlardan arındırılır
- Rastgele serpiştirilmiş, amaçsız prop'lar; aynı modülün damga gibi tekrarı (aynı yön/ölçek/aralık).
- Model yerine kalmış çıplak primitif kutular / silindirler; gri "placeholder" yüzeyler.
- Tutarsız ölçek: kapı, ağaç, insan, tabela araca göre yanlış boyda.
- Havada duran / yere gömülü objeler, z-fighting, açık dikiş, arka yüzü görünen mesh.
- Boş ölü alanlar ya da tersine kameradan oyunu kapatan kalabalık.
- Çok fazla doymuş renk; sarının dekor için harcanması; her yerde emissive/bloom.
- Haritaya özel, diğerleriyle uyumsuz pozlama, gökyüzü, sis, gölge yumuşaklığı.
- Hero landmark yok; arka plan boşluk/void (Akrobasi "Gökyüzü Pisti" hariç).
- Anlamsız yazı/tabela, rastgele logo, temaya ait olmayan "festival" süsü.
- Oyun kamerasından okunmayan hedef/rota; takımın sadece renkle ayrılması.

## Ortak stil sözleşmesi (Faz 0'da kurulur)
Faz 0 çıktısı **`docs/MapRevision/ART_BIBLE.md`** ve bir **ortak stil kiti** olur. Somut sayılarla şunları sabitler:
1. **Işık presetleri** (az sayıda, ör. `Day`, `GoldenHour`, `Night`, `Interior`): güneş yönü/rengi/şiddeti, ambient, gölge mesafesi ve yumuşaklığı, sis rengi/mesafesi, exposure. Her harita bir preset seçer, sadece sınırlı ton kaydırma yapar.
2. **Post/grade**: `ScreenGrade.cs` ve URP Volume ayarları tek profil ailesinde (bloom eşiği, renk grade, vinyet).
3. **Palet**: `CityPalette.mat` / PartyArt palette'i için hücre rol tablosu; yeni haritalar palet hücreleriyle boyanır, rastgele yeni materyal açılmaz. Yeni hücreler mevcut UV'leri kaydırmadan eklenir.
4. **Malzeme kuralları**: smoothness/metallic aralıkları, emissive ne zaman kullanılır, su/cam/şeffaf için ortak materyaller.
5. **Ölçek referansı**: araba boyuna göre kapı, insan figürü, ağaç, bariyer, tabela ölçüleri.
6. **Ortak sinyal dili**: sarı = oyun bilgisi (checkpoint, hedef, tehlike); takım renkleri + şekil/ikon; spawn, sınır ve düşme kenarı nasıl görünür.
7. **Kompozisyon**: oyun alanı → hedef/rota → hero landmark → arka plan; her harita 1 hero landmark + 2–3 ikincil motif; skybox/backdrop zorunlu.
8. **Tri bütçeleri** (§2.4: prop < 1500, duvar < 2500, zemin < 9000), LOD/collider kuralları.

Kit **kodla uygulanabilir** olmalı: hem sahne builder'ları hem kod arenaları bir preseti tek satırla uygular. Preset uygulanmamış haritalar bugünkü gibi davranır.

## Amiral harita listesi (mod başına 1; Faz 0 denetiminde gerekçeyle değişebilir)

| # | Mod | Amiral harita | Boru hattı |
|---|---|---|---|
| 1 | Futbol | Plaj Kupası (`Map_Football_Beach`) | sahne |
| 2 | Sumo | Yüzen Pazar (`Map_Sumo_06_market`) | sahne |
| 3 | Taç Kapma | Sirk Çadırı (`Map_Hill_01`) | sahne |
| 4 | Yarış | Anadolu Grand Prix (`Map_Race_GrandPrix`) | sahne |
| 5 | Savaş Yarışı | Askeri Poligon (`Map_Combat_Poligon`) | sahne |
| 6 | Drift Kralı | Liman (`Map_Drift_Port`) | sahne + DriftCourse |
| 7 | Hırsız Polis | Kapadokya (`Map_Cops_Capp`) | sahne |
| 8 | Park Ustası | AVM Otoparkı (`Map_Parking`) | sahne (baked) |
| 9 | Dyno | Motorsport Atölyesi (`Map_Dyno` + `DynoLayouts`) | sahne |
| 10 | Bomba | Bomba Fabrikası | kod |
| 11 | Çöken Zemin | Cam Sera | kod |
| 12 | Sayı Kapmaca | Yarışma Stüdyosu | kod |
| 13 | Kırmızı Işık | Lale Bahçeleri | kod |
| 14 | Bayrak Kapma | Korsan Koyu | kod |
| 15 | Demolition Derby | Gladyatör Kolezyumu | kod |
| 16 | Kral Arabası | Turnuva Meydanı (Joust) | kod |
| 17 | Labirent | Mısır Tarlası | kod |
| 18 | Mayın Tarlası | Savana | kod |
| 19 | Boya Savaşı | Holi Festivali | kod |
| 20 | Tron | Retrowave Gün Batımı | kod |
| 21 | Gece Avı | Lanetli Köy | kod |
| 22 | Trafikte Saklambaç | İstanbul Mahallesi | kod (TrafficCity) |
| 23 | Akrobasi Yarışı | Saat Kulesi | kod (StuntTrack) |

## Değiştirilmeyecekler
- Mod oyun mantığı (puanlama, fazlar), ağ kodu, araç fiziği.
- Amiral olmayan haritalar (aynı `.Arenas.cs` içindeki diğer `Build<Tema>()` metotları ve diğer sahneler çalışmaya devam eder).
- Layout değişirse spawn, bot verisi (BotNavGraph/BotGrid/road points), kill-plane ve collider'lar birlikte güncellenir. Hareketli tehlikeler host zamanlı kalır.
- Sahneler elle düzenlenmez; builder üzerinden yeniden kurulur ("no manual steps" kuralı).

## Çalışma ortamı (8 GB RAM)
- Tek klasör (`/Users/barankoca/car-party-game`), branch `maps/revision`. Worktree yok.
- Kullanıcının commit edilmemiş değişiklikleri (yerelleştirme, trailer, Unity yeniden kayıtları, `output/`) yerinde kalır; ajan **yalnızca kendi yaptığı değişiklikleri** tek tek yol vererek commit edip push eder. Ayrıntı: `AGENT_PROMPT.md` → "Kullanıcının commit edilmemiş değişiklikleri".
- Aynı anda **ya Unity ya Blender** ağır iş yapar; Blender headless çalışırken Unity'de play mode / bake / test çalıştırma. Gerekmeyen sahneleri kapalı tut.
- Blender: `/Applications/Blender.app/Contents/MacOS/Blender -b ... --python ...` (PATH'te yok).
- Unity: 6000.6.7f1. `Tools/compile_check.sh` ve `Tools/playtest.sh` Windows yollarıyla yazılmış; Faz 0'da macOS'a uyarlanır ya da Unity MCP `run_tests` / `read_console` kullanılır.

## Her faz için kalite kapısı ("bitti" tanımı)
1. Derleme temiz.
2. İlgili testler yeşil (ArenaZAudit, MapSanity, `<Mode>MapsPlaytest` / `<Mode>ArenasPlaytest`, ArenaTests, BotMapTests).
3. Botlarla bir tur sonuna kadar oynanır (bot rotası, spawn, düşme kurtarma çalışıyor).
4. **Oyun kamerasından** en az 4 ekran görüntüsü (araç yakın plan, genel, iki kenar/sıyırma açısı) `Recordings/MapRevision/<Harita>/` altına; önce/sonra.
5. Slop listesi maddeleri kontrol edilip `STATUS.md`'de haritanın satırına not düşülür.
6. ART_BIBLE uyumu yazılı: preset, baskın renk, hero landmark, motifler.
7. Performans: belirgin FPS düşüşü yok, tri bütçesi aşılmadı.
8. `onlyArena` gibi deneme ayarları geri alındı.

Kullanıcı kuralı: **her faz sonunda hızlı kontrol (unit test + lab/playtest) yapılmadan push yok; her faz ayrı push.**

## Fazlar
- **Faz 0 — Denetim + Bible + Kit**: 23 amiral haritanın oyun kamerası denetimi (`SLOP_AUDIT.md`), ART_BIBLE, stil kiti, araç uyarlaması. Kullanıcı onayı.
- **Faz 1 — Pilotlar**: Plaj Kupası (sahne) + Bomba Fabrikası (kod). İki boru hattı için "referans kalite". Kullanıcı onayı; bible gerekirse güncellenir.
- **Faz 2**: Sumo Yüzen Pazar + Taç Kapma Sirk Çadırı + Çöken Zemin Cam Sera.
- **Faz 3**: Grand Prix + Askeri Poligon (ortak pist kenarı dili) + Sayı Kapmaca Yarışma Stüdyosu.
- **Faz 4**: Kırmızı Işık Lale Bahçeleri + Bayrak Korsan Koyu + Derby Kolezyum.
- **Faz 5**: Drift Liman + Kral Arabası Turnuva Meydanı + Labirent Mısır Tarlası.
- **Faz 6**: Hırsız Polis Kapadokya + Mayın Savana + Boya Holi Festivali.
- **Faz 7**: AVM Otoparkı + Motorsport Atölyesi (iç mekan preseti) + Akrobasi Saat Kulesi.
- **Faz 8**: Tron Retrowave + Gece Avı Lanetli Köy (gece/neon preseti) + Trafik İstanbul Mahallesi.
- **Son faz — Bütünlük geçişi**: 23 haritanın kontak sayfası (`Recordings/MapRevision/contact_sheet.png`); uyumsuz duranlar düzeltilir.

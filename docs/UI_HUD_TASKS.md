# Car Party — UI & HUD Görevleri

> Tasarım kaynağı: `docs/UI_HUD_PLAN.md` (bölüm numaraları oraya atıftır). Görsel hedef: "Car Party — HUD Mockup'ları" tasarım tuvali.
> Her görev tek bir agent'a verilebilecek şekilde yazıldı: amaç, dokunacağı dosyalar, bağımlılık, kabul ölçütü.

## Tüm agent'lar için ortak kurallar

1. Önce `docs/UI_HUD_PLAN.md` içindeki ilgili bölümü oku; plan ile görev çelişirse plan geçerlidir, çelişkiyi raporla.
2. **Yalnızca görevinde yazan dosyalara dokun.** `GameUI.cs` ve `CarParty.uss` ortak dosyalardır; T-01 bitmeden bu dosyalarda iki görev aynı anda çalışmaz.
3. **Yeni metin = anahtar.** L-01 bittikten sonra koda gömülü Türkçe metin yazılmaz; `Loc.T(...)` kullanılır, anahtar TR ve EN tablosuna eklenir (Bölüm 11).
4. **Yeni tuş ipucu = eylem kimliği.** G-01 bittikten sonra metne tuş adı yazılmaz (Bölüm 12).
5. Modlar HUD'a metin değil veri verir (H-01 sözleşmesi). Kurallar host'ta kalır; HUD yalnızca çoğaltılmış durumu okur.
6. Renk, font boyutu ve boşluk için USS değişkenlerini kullan; 20 px altı metin yok (1080p referansı).
7. Bitirirken: PlayMode testleri geçer, ilgili modun bir ekran görüntüsü eklenir, README'nin etkilenen satırı güncellenir.

## Bağımlılık özeti

```
T-00 ──┐
T-01 ──┼─→ H-02 ─→ H-03 ─┬─→ M-01 … M-09 (paralel) ─→ A-01, A-02
H-01 ──┘                 │
L-01 ───────────────────┼─→ L-02 (alan alan, paralel) ─→ L-03
G-01 ───────────────────┴─→ G-02, G-03
A-03, A-04: H-02'den sonra, modlardan bağımsız
Q-01: sürekli; Q-02, Q-03: en sonda
```

Aynı anda çalışabilecek dalgalar:

| Dalga | Paralel görevler | Not |
|---|---|---|
| 1 | T-00, T-01\*, H-01, L-01, G-01 | \*T-00 ve T-01 aynı dosyalara dokunur: önce T-00, hemen ardından T-01 |
| 2 | H-02, sonra H-03 | L-01 ve G-01 burada birleşmiş olmalı |
| 3 | M-01 … M-09, A-03, A-04, L-02 (menü alanları), G-02 | Dokuz mod paketi birbirinden bağımsız |
| 4 | A-01, A-02, G-03, L-02 (mod alanları), L-03 | |
| 5 | Q-02, Q-03 | |

---

## Faz 0 · Temizlik

### T-00 · HUD hızlı düzeltmeler
- **Amaç:** Yeni tasarım gerektirmeyen kusurları kapatmak (Bölüm 1 tablosu, 3–7. satırlar).
- **Dosyalar:** `Scripts/Runtime/UI/GameUI.cs` (`BuildHud`, `RefreshHud`, `RefreshScoreboard`), `UI/CarParty.uss`.
- **İş:** Hız birimi `KM/H`. Tablodaki rakip boost çubuğunu kaldır. Durum satırından süre tekrarını çıkar (saat yalnızca başlıkta). Boş sol alt plakayı gizle. `--muted` rengini aç, 20 px altı HUD metinlerini 20'ye çek.
- **Bağımlılık:** yok.
- **Kabul:** Savaş Yarışı ekranında süre tek yerde; tabloda boost çubuğu yok; speedo "KM/H" yazıyor; ana menü alt notu okunur.

---

## Faz 1 · Temel

### T-01 · `GameUI.cs` dosyasını böl (davranış değişmeden)
- **Amaç:** 125 KB'lık tek dosyayı paralel çalışmaya uygun hale getirmek.
- **Dosyalar:** `Scripts/Runtime/UI/GameUI.cs` → `GameUI.Menu.cs`, `GameUI.Room.cs`, `GameUI.Garage.cs`, `GameUI.Settings.cs`, `GameUI.Hud.cs`, `GameUI.Results.cs`, `GameUI.Chat.cs` (partial class). `CarParty.uss` → bölüm başlıklarıyla aynı sıraya dizilir (tek dosya kalabilir).
- **Bağımlılık:** T-00'dan hemen sonra; bitene kadar başka görev bu dosyalara girmez.
- **Kabul:** Görsel ve davranış farkı yok; tüm PlayMode testleri geçer; hiçbir parça 1.500 satırı aşmaz.

### H-01 · Yapılandırılmış HUD verisi sözleşmesi
- **Amaç:** Modların HUD'a metin yerine veri vermesi (Bölüm 10 tablosu). Lokalizasyonun ön koşulu: host metin göndermez.
- **Dosyalar:** yeni `Scripts/Runtime/Modes/Hud/` (`HudArchetype`, `HudRankEntry`, `HudObjective`, `HudPersonal`, `HudSlot`, `HudArrow`, `HudEvent`), `Modes/GameMode.cs` (sanal üyeler), `Modes/Party/PartyModeNet.cs` ve `Players/NetworkPlayer.cs` (gerekirse çoğaltılan alanlar).
- **İş:** Veri tipleri yalnızca sayı, enum, oyuncu kimliği ve **metin anahtarı** taşır. Her makine `HudRank(player)` vb. çağrıları çoğaltılmış durumdan hesaplar. `Status` / `DescribeForPlayer` / `CenterText` geçiş süresince yedek olarak kalır ve `[Obsolete]` işaretlenir.
- **Bağımlılık:** yok (UI dosyalarına dokunmaz).
- **Kabul:** Sözleşme belgelenmiş (XML yorum + `docs/` altında kısa not); bir örnek mod (Yarış) yeni üyeleri dolduruyor; istemci makinede host'tan metin gelmeden aynı veri hesaplanıyor (test).

### L-01 · Lokalizasyon altyapısı
- **Amaç:** Bölüm 11'deki kuralların aracı.
- **Dosyalar:** yeni `Scripts/Runtime/Loc/` (`Loc.T`, `Loc.Number/Time/Distance`, dil değişim olayı), dil tabloları `Assets/_Game/Resources/Loc/tr.*` ve `en.*`, `Core/GameSettings.cs` (dil ayarı), ayarlar ekranına dil seçici.
- **İş:** Anahtar → metin tablosu, adlandırılmış yer tutucular (`{player}`, `{n}`, `{Boost}` eylem yer tutucusu G-01 ile ortak), çoğul biçimi, kültüre göre sayı/süre. İlk açılışta Steam dili. Eksik anahtar editörde uyarı + ekranda `⟦anahtar⟧`. **Sahte yerelleştirme** dili (uzatılmış + aksanlı). Font yedek zinciri için kanca.
- **Karar gerekir:** Unity Localization paketi mi, hafif CSV/JSON tablo mu (UI kodla kurulduğu için hafif tablo önerilir).
- **Bağımlılık:** yok.
- **Kabul:** Ayarlardan dil değişince açık ekran yeniden başlatmadan güncelleniyor; sahte dilde çalışıyor; birim testleri (yer tutucu, çoğul, sayı biçimi).

### G-01 · Girdi glifi ve eylem ipucu sistemi
- **Amaç:** Tuş ipuçlarının cihazdan bağımsız olması (Bölüm 12).
- **Dosyalar:** yeni `Scripts/Runtime/UI/InputGlyphs.cs`, glif görselleri `UI/Resources/Glyphs/` (klavye, Xbox, PlayStation, Steam Deck), `Input/` altında cihaz izleme; `GameUI`'daki `KeyHints` yardımcıları.
- **İş:** Son kullanılan cihazı izle; `{Eylem}` yer tutucusunu tuş etiketi/glif olarak çiz; cihaz değişince tüm ipuçları anında değişsin. Mevcut ipucu satırları yeni bileşene taşınır (metinleri L-02'de anahtara çevrilecek).
- **Bağımlılık:** T-01.
- **Kabul:** Gamepad'e dokununca ipuçları glife, klavyeye dokununca tuşa dönüyor; yeniden bağlanan tuş ipucunda doğru görünüyor.

### H-02 · HUD iskeleti: bölgeler, tur kulesi, maç şeridi, maç tablosu
- **Amaç:** Bölüm 5'teki A–I bölgeleri ve Bölüm 8.1.
- **Dosyalar:** `GameUI.Hud.cs`, yeni `UI/Hud/HudTower.cs`, `HudHeader.cs`, `HudMatchStrip.cs`, `HudScoreTable.cs`, `HudPersonal.cs`; `CarParty.uss` HUD bölümü.
- **İş:** Kule tur metriğine göre sıralar (H-01 verisi), satırlar yeniden yaratılmadan yer değiştirir; yerel oyuncu sarı çerçeveli; elenen soluk ve altta; 5–8 oyuncuda kompakt; takımlı turda iki grup. Sağ üstte maç şeridi + mutatör çipi + "MAÇ PUANI" çipi. Tab (basılı) tam maç tablosu. H-01'i doldurmayan modlar için eski metin yedeği yeni bölgelerde gösterilir.
- **Bağımlılık:** T-01, H-01, L-01, G-01.
- **Kabul:** 23 modun hepsi yeni iskelette açılıyor (eski metinle de olsa); 8 oyuncuda kule yolu kapatmıyor; mockup "Yarış arketipi" ile yerleşim uyumlu.

### H-03 · Ortak HUD bileşenleri
- **Amaç:** Arketiplerin kullanacağı parçalar (Bölüm 3.3).
- **Dosyalar:** yeni `UI/Hud/HudSlots.cs`, `HudArrows.cs`, `HudChips.cs`, `HudProgressStrip.cs`, `HudCenter.cs`; `UI/MatchFeed.cs` (D bölgesine taşıma); `UI/WorldLabels.cs` (ok için ekran dışı hesap).
- **İş:** Yuva (ikon, eylem glifi, adet, bekleme halkası). Ekran kenarı yön oku + mesafe. Çip (mutatör/olay/uyarı). İlerleme şeridi (START→BİTİŞ, oyuncu noktaları). Merkez olay kuyruğu (aynı anda tek büyük olay). Olay akışı ikon + iki isimle, cümlesiz.
- **Bağımlılık:** H-02.
- **Kabul:** Her bileşen için küçük bir demo durumu (debug menüsünden tetiklenir); 8 oyunculu ilerleme şeridinde noktalar ayırt edilir.

---

## Faz 2 · Mod HUD paketleri (paralel)

Her paket: ilgili mod sınıflarında H-01 üyelerini doldurur, Bölüm 7'deki satırını uygular, eski `Status`/`DescribeForPlayer` metnini o mod için kaldırır. Paketler yalnızca kendi mod dosyalarına ve kendi `UI/Hud/Modes/<Paket>.cs` dosyasına dokunur. Bağımlılık hepsinde: **H-03**.

| Görev | Modlar | Arketip | Öne çıkan iş | Dosyalar (Scripts/Runtime/Modes/…) |
|---|---|---|---|---|
| **M-01** | Yarış, Akrobasi Yarışı, Mayın Tarlası, Kırmızı Işık, Labirent | R | Sıra + fark, **ilerleme şeridi**, kapı/kontrol noktası, ters yön, bitiş sonrası sayaç; Kırmızı Işık'ta lamba kopyası ve kenar çerçevesi; Labirent'te ilerleme gizli + duvar kır yuvası | `RaceMode.cs`, `Party/StuntRaceMode.cs`, `Party/MineRaceMode.cs`, `Party/RedLightMode.cs`, `Party/LabyrinthMode.cs` |
| **M-02** | Savaş Yarışı | R + yuva | Güçlendirici yuvaları (ileri/geri), "?" açılışı, kalkan halkası, kilitlenme uyarısı, EMP tuş haritası | `CombatRaceMode.cs`, `CombatRaceNet.cs`, `Weapons.cs` |
| **M-03** | Sumo (+ Takım Sumo), Çöken Zemin, Sayı Kapmaca, Tron | E | "N KALDI", eleme sırası, ani ölüm bandı; Çöken Zemin ve Tron'da küçük tepeden harita; Sayı Kapmaca faz çubuğu; Tron iz kes yuvası ve yavaşlık halkası | `SumoMode.cs`, `Party/SpleefMode.cs`, `Party/NumberFloorMode.cs`, `Party/TronMode.cs` |
| **M-04** | Bomba | E | **Sayısız fitil çubuğu** (başlıkta + bombacının rozetinde), bomba sende vinyeti, fırlat yuvası (menzil ışığı), iki bomba durumu | `BombMode.cs` |
| **M-05** | Demolition Derby | E + can | Kulede can çubukları, kişisel can plakası, hasar sayıları, burun çipi, tamir kiti sayacı ve oku | `Party/DerbyMode.cs` |
| **M-06** | Futbol, Bayrak Kapma, Kral Arabası | T | Takım skoru başlığı (▲/●), top/bayrak/kral yön okları, bayrak durum ikonları, rol plakası, olay çipleri (kale daralıyor, ikinci top) | `FootballMode.cs`, `Party/CaptureTheFlagMode.cs`, `Party/KingCarMode.cs`, `Teams.cs` |
| **M-07** | Hırsız Polis, Gece Avı, Trafikte Saklambaç | A | Rol plakası, iki taraflı hedef sayaçları, salınma sayacı, eşya yuvaları, radar sayacı, gürültü göstergesi, "görünüyorsun" uyarısı; **kimlik sızdırmama** denetimi | `CopsAndRobbersMode.cs`, `Party/NightHuntMode.cs`, `Party/TrafficHuntMode.cs` |
| **M-08** | Taç Kapma, Park Ustası, Boya Savaşı, Drift Kralı | P | Puan kulesi, kazanım pop-up'ları, halka durumu, park tutma halkası, yığılmış yüzde şeridi; Drift'te **kombo plakası** (puan × çarpan, çarpan halkası, 2X ve tandem çipleri, kayıt/kayıp animasyonu) | `KingOfTheHillMode.cs`, `Party/ParkingMode.cs`, `Party/PaintMode.cs`, `Party/DriftMode.cs` |
| **M-09** | Dyno | Ö | Tuş şeridi, vites istemi, devir saati + vites (hız göstergesinin yerinde), ısı hakları, soğuma çubuğu, seri | `Party/DynoMode.cs`, `Party/DynoHallView.cs` |

**Her paketin kabulü:** Bölüm 7 satırındaki tüm parçalar çalışıyor; izleyici ve drone durumunda HUD doğru; 2, 4 ve 8 oyuncuyla ekran görüntüsü; mod için eski metin yolu silinmiş; tüm metinler anahtarlı (TR + EN).

Önerilen pilot sıra (bileşenleri olgunlaştırmak için): M-01 → M-02 → M-05 → M-08 → M-06 → M-07, diğerleri paralel.

**M-01 durumu (2026-11-12, kod yazıldı; Unity'de derleme, PlayMode testleri ve ekran görüntüleri bekliyor):**
- Yarış: eski `Status` / `DescribeForPlayer` / `CenterText` silindi (HUD verisi H-01'de zaten vardı).
- Akrobasi Yarışı, Mayın Tarlası, Kırmızı Işık, Labirent: `HudLayout = Race`, kule / başlık / kişisel plaka / yuva / ok / merkez verileri; eski metin yolları silindi. Ortak sunum durumu `Modes/Party/RaceHudKit.cs` (sıra ▲/▼, hareketsizlik, ışınlanma, bitiren saati, olayların bir kez tetiklenmesi).
- Kırmızı Işık lambası + ekran kenarı çerçevesi: `UI/Hud/Modes/RaceHud.cs` (+ `GameUI.Hud.cs`'de 4 satırlık bağlantı, USS'te `race-lamp` / `race-edge`).
- Bitiş sonrası sayaç: "BİTİŞE YETİŞ · N" uyarı çipi + ilk bitirende merkez olayı. Labirentte ilerleme gizli; ipuçları kelime değil ok (çıkış yönü → doğru yol). Duvar kır yuvası `{Horn}` ile.
- Plandan sapmalar: Labirent kulesinde "ÇIKTI 1:02" yerine saniye ("62 sn"; saat biçimi için `HudValueKind` eklemek H-01 sözleşmesine dokunurdu). Mayın Tarlası ve Kırmızı Işık'ta bitiriş sırası ağdan gelmediği için her makine kendi gördüğü sırayı kullanır. "Speedo küçülür" (Labirent) yapılmadı: speedo `GameUI`'nin.
- Testler: `HudContractTests` içine dört mod için istemci-gözü testi; `SoloTests` durum satırı denetimi artık yalnızca eski metinli modlar için.


**M-02 durumu (2026-11-12, kod yazıldı; derleme + test bekliyor):**
- Savaş Yarışı: eski `Status` / `DescribeForPlayer` silindi; `CombatRaceNet`'in IMGUI güçlendirici kartı ve kırmızı uyarı bandı kaldırıldı (kilit köşeli parantezleri ve sis grisi dünya üstünde kaldı, etiketleri anahtarlı).
- Yuva (F): eldeki güçlendirici; araca nişan alanlarda iki yuva (`{Fire}` ileri, `{FireBack}` geri), bırakılan/kendine olanlarda tek yuva; hedef varken yanar; alınınca 0,45 sn "?" sonra döner. Kalkan / ayna / hayalet süresi halkalı yuva (`CombatRaceNet.Protection`).
- Kule: silahlı oyuncunun satırında güçlendirici ikonu. Merkez: EMP > kilit (mesafe, önden/arkadan; elde kalkan/ayna/hayalet varsa "{Fire}: KALKANI AÇ") > taranıyorsun > yarışın kendi uyarıları.
- EMP sağ-sol takası: `UI/Hud/Modes/CombatRaceHud.cs`, yalnızca iki ok çifti (basılan yön → arabanın gittiği yön), dilden ve cihazdan bağımsız.
- `Weapons`: `Name` artık yalnızca ağ kimliği (rozet); ekran için `NameKey` / `HintKey` / `Icon`; `Hint` `[Obsolete]`. 18 güçlendirici adı + kullanım metni TR/EN.
- Açık kalan: araba üstündeki dünya içi rozet hâlâ `Badge` metnini (Türkçe güçlendirici adı) gösteriyor (L-02 / `WorldLabels`). İkonu olmayan 6 güçlendirici (EMP, teleport, kanca, sis, zıpla, ayna) yuvada adıyla görünür.
- Test: `HudContractTests.CombatRace_PowerUpInTheSlots`.

**Yerleşim revizyonu (2026-11-12, M-02 sonrası; plan Bölüm 3.3 ve 5 güncellendi):**
- F · Yuvalar sol alttan **alt ortaya** taşındı; her yuva artık kart: kare + altında tuş/glif ve **adı** (tablodan). Resmi olmayan eşya genel ikonla. `HudSlots`, USS.
- G · Kişisel plaka alt ortadan **sol üste, kulenin başına** taşındı (sıra "4/8" + alt satır + ▲/▼). Bağlamsal ipucu plakadan ayrıldı (`HudPersonalPlate.Hint`), alt ortada yuvaların altında. `GameUI.Hud.cs` (`hud-left` sütunu), `HudPersonalPlate`, USS.
- Sonraki paketler için: her `HudSlot` bir `NameKey` taşımalı. M-08 (Drift kombo plakası) G'yi sol üstte değil ortada isteyebilir; o pakette ayrıca bakılacak.
- Bitiren satırı yeşil + damalı bayrak; ilk bitiren daha parlak yeşil + kupa + "WINNER / KAZANAN"; kişisel plaka bitince yeşil ("1ST PLACE!" / "FINISHED · P3"). `HudPersonal.Done` eklendi. EN `hud.state.finished` = "FINISHED".

**M-05 durumu (2026-11-12, kod yazıldı; derleme + test bekliyor):**
- Demolition Derby: `HudLayout = Elimination`; eski `Status` / `DescribeForPlayer` / `CenterText` silindi; Kolezyum asansör uyarısı anahtara çevrildi.
- Kule: can çubuğu (100), cana göre sıralı (eşitler aynı sıra), hurdalar soluk + üstü çizili + kafatası, ısınan arabada ısı ikonu; takım derby'de ▲/● gruplu.
- Başlık: "N KALDI" (takımda ▲ n / ● n), çipler: ANİ ÖLÜM (sayaçlı), TAMİR KİTİ (sayaçlı), MOTOR ISINIYOR, BURUN x1,5. Tamir kiti yön oku.
- Kişisel plaka: büyük "%72" + "PUAN 340"; takılınca "{Reset}: Kurtul (motora hasar)". Hurda olunca "HURDA OLDUN".
- Hasar sayıları: yeni ortak parça `UI/Hud/HudPopups.cs` + `HudEventPlace.Popup` / `HudTone` (sözleşmeye eklendi; M-08'in kazanım pop-up'ları da bunu kullanacak). Alınan kırmızı "-18", verilen sarı "+24", kit "+45 ONARIM".
- Merkez olayları (bir kez): MOTOR ISINIYOR, HURDA OLDUN, TAMİR KİTİ DÜŞTÜ, ANİ ÖLÜM; olay akışında patlayan araba.
- Test: `HudContractTests.Derby_HealthOnTheTower` (+ ortak istemci-gözü kontrolü).

**M-08 durumu (2026-11-12, kod yazıldı; derleme + test bekliyor):**
- Taç Kapma, Park Ustası, Boya Savaşı, Drift Kralı: `HudLayout = Points`; eski `Status` / `DescribeForPlayer` / `CenterText` silindi. Dördünde de lider değişince olay akışına taç (takımlıda yok).
- **Taç Kapma:** kule halkada geçen süre (çubuk, hedefe göre), kralda taç; halka durum çipi BOŞ / SENDE (sarı) / DOLU / ÇEKİŞMELİ (kırmızı) + UZATMA; halka yön oku; kişisel "7/15" + HALKADASIN / HALKAYA GİR / ÇEKİŞME!; merkez: "{oyuncu} KAZANMAK ÜZERE!", "Dayan, az kaldı!", "UZATMA!". Halka istemcide host'un seçimi olarak değil, kendi arabasına en yakın arena halkası olarak bulunur (PrepareRound yalnızca host'ta).
- **Park Ustası:** kule puan; başlık BOŞ YER n + dönem çipi (PARK ET · 30 / YENİ YERLER · 4); tüm yanan yerlere ok (en yakını sarı); park tutma halkası yuvası (1 sn); kazanım pop-up'ları "+3 PARK", "+1 DÜZ", "+1 GERİ GERİ", "+1 TABLA" (yerel arabanın duruşundan host'un aynı ölçüsüyle); "PARK ETTİN!", "YER ÇALINDI", "YENİ YERLER!"; molada büyük geri sayım, eğri durunca "Hizala". `turnStartValue` kaldırıldı.
- **Boya Savaşı:** kule alan %; başlığın altında yığılmış yüzde şeridi (`PointsHud.Strip`); takımlıda ▲ %n / ● %n sayaçları; boya bombası okları; bomba alınca "+%8 BOMBA"; son saniyelerde "BOMBA YAĞMURU".
- **Drift Kralı:** **kombo plakası alt ortada, yuvaların üstünde** (`PointsHud.Combo`): büyük anlık puan, x1–x5 çarpan, düzleşince dolan kayıt halkası, 2X BÖLGE / TANDEM x1,5 çipleri, "Yön değiştir → x3"; kayıtta yeşil "+4.250 Kaydedildi", kayıpta kırmızı + sallanma. Toplam puan sol üstteki kişisel plakada. Merkez: "KOMBO +4.250", "KOMBO GİTTİ".
- `RaceHudKit.LeaderChanged` eklendi. Harita adları (tepe, otopark, drift, boya) TR/EN.
- Test: `HudContractTests` içinde dört mod için istemci-gözü testi (harita kodla kurulan modlarda harita adı aranmaz).

**M-06 durumu (2026-11-12, kod yazıldı; derleme + test bekliyor):**
- Futbol, Bayrak Kapma, Kral Arabası: `HudLayout = Team`; eski `Status` / `DescribeForPlayer` / `CenterText` silindi. Kule takımlara göre gruplu (▲ / ●).
- **Futbol:** skor artık her makineye arabaların `ModeValue`'su ile gidiyor (takım golü + kendi golü × 100; host'ta `PublishScore`) — önceden yalnızca host'un durum metnindeydi. Başlık ▲ n · ● n; çipler ALTIN GOL (tek gol kazandırıyorsa), KALELER DARALIYOR (son 60 sn), İKİNCİ TOP (son 45 sn), ALEVLİ TOP. Top yön okları (ikinci top sahadayken iki ok; alevliyse patlama ikonu). Gol: merkezde "GOL!" + atanın adı, olay akışında top ikonu.
- **Bayrak Kapma:** başlık ▲ n/3 · ● n/3 (takım skoru = takımdaki arabaların yakalamaları toplamı); iki bayrak durum çipi ÜSTE / TAŞINIYOR / YERDE (yerdeyken eve dönüş sayacı, bu makinenin gördüğü düşüş anından). Oklar: rakip bayrak, taşırken kendi üssün, kendi bayrağın evde değilken. Kişisel: BAYRAK SENDE + "Üssüne götür · boost kapalı" ya da rol. Olaylar: BAYRAK SENDE, BAYRAĞINIZ ÇALINDI, SAYI! + taşıyıcının adı.
- **Kral Arabası:** kulede krallarda taç + "KRAL"; başlıkta iki kral durumu (SERBEST / TEHLİKEDE: 15 m içinde rakip). Kişisel KRAL SENSİN (+ en yakın rakip m) / MUHAFIZ (+ karşı kral m). Oklar: karşı kral (sarı), kendi kralın. Merkez: kral iken rakip yakında "KAÇ!".
- Testler: `ModeTests` (futbol) ve `PartyModeTests` (bayrak) artık host'un durum metni yerine `ModeValue`'ya bakıyor; `HudContractTests` içinde üç mod için istemci-gözü testi.
- Plandan sapma: Kral Arabası başlığında kralların adı yok (sayaçlar oyuncu adı taşımıyor); adlar kuledeki taçlı satırlarda.

**M-07 durumu (2026-11-12, kod yazıldı; derleme + test bekliyor):**
- Hırsız Polis, Gece Avı, Trafikte Saklambaç: `HudLayout = Asymmetric`; eski `Status` / `DescribeForPlayer` / `CenterText` silindi.
- **Kimlik sızdırmama:** kule yalnızca yerel oyuncunun kendi tarafını listeler (`HudRanks` override); karşı taraf başlıkta sayı olarak (KASA / TUTUKLAMA, SAKLANAN n/m, KAÇAK n/m). Olay akışına isim taşıyan satır eklenmedi; olaylar yalnızca yerel oyuncuya merkezde (TUTUKLANDIN, YAKALANDIN, ÇANTA KASADA +n).
- **Gece Avı ve Trafikte Saklambaç'ta host metnine bağımlılık kaldırıldı:** yaratıkların/polisin bekleme süresi ve çan/telsiz anı önceden istemcide host'un durum satırının içinden okunuyordu (`ModeStatus.StartsWith("Yaratıklar")` vb.). Artık host bunları `PartyModeNet.SetPhase` ile yayıyor (ReleasePhase / BellPhase / RadioPhase), her makine fazdan okuyor. Sıradaki çan/telsiz sayacı her makinede turun saatinden hesaplanıyor.
- **Hırsız Polis:** kasa artık her makineye gidiyor: hırsızın `ModeValue`'su = taşıdığı çanta + 100 × kasaya koyduğu (önceden yalnızca taşıdığı). Başlık KASA n/m + TUTUKLAMA n/m; polise radar çipi (sayaçlı / AÇIK). Yuva: polis dikenli şerit, hırsız boya bombası (`{Horn}`, adetli). Hırsıza oklar: en yakın çanta, taşırken en yakın teslim noktası. Kişisel: rol + görev (sığınakta / n/3 çanta / topla; polis: kör · n sn / radar açık).
- **Gece Avı:** saklananın yuvaları: gürültü halkası (gaz/boost/korna ile dolar) ve far (`{Headlights}`, açıkken yanar). Merkez: BEKLE... / SAKLAN!, YERİN BELLİ OLDU! (çan / egzoz), ÇAN ÇALDI! (yaratığa), mantar ışığı (anahtarlı). YARATIKLAR SALINDI olayı.
- **Trafikte Saklambaç:** kaçağın "görünmek üzere" halkası (yavaş / aynı yerde kaldıkça dolar, görününce GÖRÜNÜYORSUN), merkezde geri sayım; polisin yanlış araba cezası halkalı yuva + YANLIŞ ARABA! olayı. POLİS ÇIKTI olayı.
- Testler: `CopsAndRobbersTests` artık host metni yerine HUD sayaçlarına bakıyor ve kulede yalnızca kendi tarafın göründüğünü denetliyor; `HudContractTests` içinde üç mod için istemci-gözü testi.
- Açık kalan: arabaların üstündeki dünya içi rozetler (HIRSIZ $2, POLİS) hâlâ Türkçe `Badge` metni (L-02).

**M-03 durumu (2026-11-12, kod yazıldı; derleme + test bekliyor):**
- Sumo (+ Takım Sumo), Çöken Zemin, Sayı Kapmaca, Tron: `HudLayout = Elimination`; eski `Status` / `DescribeForPlayer` / `CenterText` silindi (Opera'nın avize metni anahtara çevrildi).
- Ortak eleme parçaları `RaceHudKit`'e eklendi (M-04 Bomba da kullanacak): düşüşleri bir kez görme (`ObserveFalls`), kulede ayaktakiler üstte, düşenler düşüş sırasına göre altta ve yerleriyle (son düşen en üstte, `EliminationRow`), kişisel plaka "5 KALDI" / "ELENDİN · 4. SIRA" (`EliminationPlate`), yerel düşüşte merkezde ELENDİN, diğerlerinde olay akışı (`RaiseFalls`).
- **Sumo:** kulede düşürme sayısı; olay akışında "itilen ← iten" (düşüşle aynı anda artan düşürme sayısından); başlık "N KALDI" / takımlıda ▲ n · ● n; son 20 sn ANİ ÖLÜM çipi + merkez olayı. Kişisel alt satır DÜŞÜRDÜĞÜN n.
- **Çöken Zemin:** başlıkta HALKA ÇÖKÜYOR · n (kırmızı) / DARALMA · n / SON ALAN; işaretli halka için merkez olayı, çökerken merkezde "DIŞ HALKA ÇÖKÜYOR!". Host kendi sayacını, istemci turun saatini kullanır.
- **Sayı Kapmaca:** faz çipi KARIŞIYOR · n / SEÇİLDİ · n / ÇÖKÜYOR; merkezde dev sayı kendi renginde (renk, dil tablosundaki anahtarın metninde `<color>` etiketiyle); kişisel alt satır TUR n (bu makinenin gördüğü seçimlerden) / n GÜVENLİ KARE.
- **Tron:** kulede iz uzunluğu (m), iz kesen arabada iz ikonu; başlıkta ALAN DARALIYOR; yuvalar: iz kes (`{Horn}`, bekleme halkası, hazırken yanar) ve yavaşken dolan YAVAŞ halkası; merkezde "YAVAŞLAMA!" + kalan saniye.
- Testler: `SpleefModeTests` host metni yerine başlık çipine bakıyor; `PartyModeTests` (Sayı Kapmaca) `HudCenter`'a; `HudContractTests` içinde dört mod için istemci-gözü testi.
- **Ertelenen:** Çöken Zemin ve Tron için sağ üstte küçük tepeden harita (ayrı bir UI parçası; istenirse ayrı görev). Sumo'da kenara yaklaşma uyarısı ve Çöken Zemin'de aynı hücrede bekleme halkası (modlarda karşılığı olan kural yok) yapılmadı.

**M-04 durumu (2026-11-13, kod yazıldı; derleme + test bekliyor):**
- Bomba: `HudLayout = Elimination`; eski `Status` / `DescribeForPlayer` / `CenterText` silindi. Taşıyıcı = bomba rozeti, fitil = taşıyıcının `ModeValue`'su (onda bir saniye); hepsi zaten ağdan geliyordu.
- Başlık: N KALDI; iki bomba yanarken ikinci sayaç "2 BOMBA"; turun son 10 sn'sinde (yeni bomba gelmez) SON BOMBA çipi; harita adı `map.bomb.0..3`. **Fitil çubuğu sayısız:** bomba sendeyse kendi fitilin, değilse sana en yakın bombacının; son çeyrekte kırmızı (`hud-fuse--short`). Bombacının üstündeki dünya içi bombanın kısalan fitili zaten vardı.
- Kule: eleme sırası (`RaceHudKit`); her taşıyıcının satırında bomba ikonu. Kişisel plaka: N KALDI + "BOMBA SENDE" / "KAÇ!", taşırken ipucu "Birine hızla çarp · {Horn}: fırlat".
- Yuva: FIRLAT (`{Horn}`), yalnızca taşıyıcıda; bomba gelince 1 sn, fırlatınca 4 sn halka (bu makine kendi korna basışından görür); önündeki 35° koni içinde 14 m'de bombasız araba varsa yanar.
- Olaylar: bomba sana geçince merkezde "BOMBA SENDE!" + kırmızı vinyet flaşı (`UI/Hud/Modes/BombHud.cs`); taşıdıkça vinyet fitil kısaldıkça hızlanan nabızla atar. Pas olay akışında "veren 💣 alan"; patlayan 💥, düşen 💀; kendin patlarsan merkezde PATLADIN!. Son 5 sn taşıyıcıya merkezde "BOMBA PATLIYOR!".
- Testler: `ModeTests.Bomb_SomeoneCarriesIt` durum satırı yerine fırlat yuvasına bakıyor; `HudContractTests.Bomb_FuseAndThrow` (istemci-gözü + fitil, kule rozeti, yuva, plaka).
- **Yapılmayan:** kule satırındaki bomba ikonunun nabız atması (kulede ikon animasyonu yok); pas sayısı kulede gösterilmiyor (yalnızca host'ta tutuluyor).

**M-09 durumu (2026-11-13, kod yazıldı; derleme + test bekliyor):**
- Dyno: `HudLayout = Special`; eski `Status` / `DescribeForPlayer` / `CenterText` (ve `showCenterHudText`) silindi.
- **Büyük ekran:** salonun tek ortak ekranı, her makine kendi oyuncusununkini çizer. Ortadaki eski 3D yazılar (`QteKeys/Left/Right`, süre çubuğu) yerine HUD'un UI Toolkit'iyle bir dokuya çizilen konsol (`UI/Hud/Modes/DynoScreen.cs`): üstte 3 ısı hakkı (termometre ikonları) · durum sözü (VİTES!, sarı yanıp sönen vites istemi / yeşil başarı) · VİTES n ve SERİ ×n; ortada tuş şeridi (basılacak tuş büyük, sonraki üçü küçük, her basışta sola kayar; doğruda yeşil, yanlışta kırmızı + sarsıntı; SPACE geniş ve sarı, altında VİTES); altta tuş süresi çubuğu (vites sarı, azalınca kırmızı) ve ANLIK · REKOR HP; arkada soluk güç eğrisi + rekorun kesik çizgisi. Hararette konsol kırmızı, ortada HARARET!, çubuk soğuma; geri sayımda HAZIR OL!, bitince KOŞUN BİTTİ. Bölmelerin güç sütunları (herkesin) aynen kaldı.
- Konsolun yeri her salonda eski yazıların bandından hesaplanır (en üst satırın biraz üstünden süre çubuğunun biraz altına, süre çubuğu genişliğinde, yazının yönünde); Laboratuvar'da ekranla birlikte döner. Panel ayarları ve stil `GameUI.SharedPanel` / `SharedStyle`'dan kopyalanır (UI yoksa — test — konsol kurulmaz).
- Sağ alt: hız göstergesinin yerine devir saati + vites (`UI/Hud/Modes/DynoHud.cs`): ibre o vitesteki basışlarla kırmızıya tırmanır, vites zamanı kırmızıda titrer ve vites rakamı yanıp söner; hararette düşer.
- Kule: herkesin bu makinenin gördüğü en iyi gücü (kendininki tam), en iyi üstte. Başlık: harita adı (`map.dyno.0..3`), EN İYİ n HP. Kişisel plaka: REKOR n HP / ANLIK n HP.
- Test: `HudContractTests.Dyno_ConsoleFromTheLocalRun` (istemci-gözü + konsol verisi, plaka, kuledeki rekor).
- **Plandan sapma:** "VİTES!" ve "HARARET" merkez olayı olarak değil büyük ekranda gösteriliyor (kamera zaten oraya bakıyor; ikisi birden kalabalık olurdu).

---

## Faz 3 · Akış ekranları

### A-01 · Tur sonu sekansı
- **Amaç:** Bölüm 8.2: afiş → tur sıralaması (mod metriğiyle) → +3/+2/+1 → maç tablosu → başarılar.
- **Dosyalar:** `UI/RoundShow.cs`, `GameUI.Results.cs`, `Core/GameManager.cs` (yalnızca zamanlama ve tur sırası verisi), USS.
- **Bağımlılık:** H-02; mod metrikleri için en az M-01.
- **Kabul:** Beraberlik, takımlı tur, drone +1 ve "maç puanı" durumları doğru; sekans oylamadan önce bitiyor; mockup "Tur sonu" ile uyumlu.

**A-01 durumu (2026-11-13, kod yazıldı; derleme + test bekliyor):**
- Tur sonu artık en az `GameManager.RoundShowSeconds` (9 sn) sürer, oylama ondan sonra açılır; `RoundShow` oylama açılınca kapanır.
- `UI/RoundShow.cs` baştan yazıldı, adımlar: 0 sn afiş (TUR BİTTİ / TURU KAZANDIN! + kazananların adı; beraberlikte BERABERE · PUAN YOK; konfeti ve kazanan araba kamerası korundu) → 1,4 sn tur sıralaması (satırlar sırayla düşer; sıra, isim, **modun metriği** — tur bitmeden önce bu makinenin kulede gördüğü değer, `HudFormat.Value`; elenenler soluk) → 3,4 sn puanlar (+3 / +2 / +1 rozetleri skor farkından; drone vuruşu `GameManager.ChaosScored`'dan sayılıp ayrı "+1 DRONE") → 5 sn maç tablosu (başlık değişir; rozetler yatay uçup maç puanının üstüne iner; puan tur öncesinden yeni değere sayarak artar, satır sarı parlar, sayı vurgulanır; çubuğun bu tura ait kısmı açık tonda büyür; yanında "+N" kalır; ardından satırlar yeni sıraya kayar, tek lider taçlanır, hedefe ≤3 kalan satır sarı atar, LİDER DEĞİŞTİ!) → 7,6 sn başarılar (turun `RoundFeats`'i ve bu makinenin yeni rekoru, tek satırlık kartlar; yoksa gösterilmez).
- Başarıların istemcilere gitmesi için host maç günlüğüne tur başına en çok 3 "F" satırı yazar (`GameManager.RoundFeatsOf`); yerel rekor `LocalRecord` / `LocalRecordRound`.
- Tablonun sütun başlıkları: OYUNCU · modun ölçüsü (`GameMode.HudMetricKey`; vermeyen modda sayının türünden: PUAN, SÜRE, FARK, CAN, ORAN, MESAFE, DURUM) · TUR PUANI · MAÇ PUANI. Ölçü adı verenler: Sumo DÜŞÜRME, Futbol GOL, Bayrak BAYRAK, üç av modu SKOR, Akrobasi KAPI / SÜRE, Taç TEPEDE, Boya ALAN, Tron İZ, Dyno GÜÇ (HP).
- Mod kartı: final turunda kırmızı "FİNAL" çipi, birisi maç puanındaysa "MAÇ PUANI · isim" çipi (ad üstünde).
- Test: `RoundExtrasTests` oylama beklemesi tur sonu süresine göre uzatıldı; tur sonunun en az 8 sn sürdüğü denetleniyor.
- Not: eski `round-banner` / `round-standings` USS sınıfları artık kullanılmıyor (L-03'te temizlenebilir). Başarı başlıkları ve rekor adı hâlâ modların Türkçe metni (L-02).

### A-02 · Maç sonu ekranı
- **Amaç:** Bölüm 8.3: podyum + sonuç paneli (maç puanı, kazanılan tur, ünvan), XP ve kilitler, iki buton.
- **Dosyalar:** `UI/PodiumStage.cs`, `GameUI.Results.cs`.
- **Bağımlılık:** A-01.

**A-02 durumu (2026-11-13, kod yazıldı; derleme + test bekliyor):**
- Podyum (mevcut `PodiumStage`) ortada kaldı; sağdaki sonuç paneli (`GameUI.Results.cs`) yenilendi: sütun başlıkları SIRA · OYUNCU · TUR · PUAN; her satırda sıra (beraberlik aynı sırayı paylaşır), renk noktası, isim ve altında aldığı ünvan(lar) sarı, kazandığı tur sayısı, maç puanı; ilk üç altın/gümüş/bronz, yerel oyuncu sarı çerçeveli. Eski ÜNVANLAR ve TURLAR listeleri kaldırıldı (ünvanlar satırlarda).
- Kazanılan turlar: host her turun kazananlarını maç günlüğüne "W" satırıyla yazar (`GameManager.RoundWinsOf`); maçın ortasında katılan da doğru sayıyı görür.
- XP çubuğu ve açılan kilitler aynen; metinleri anahtarlı (SEVİYE n, SEVİYE ATLADIN!).
- İki buton: **LOBİYE DÖN** (birincil) ve **ODADAN AYRIL**. Host basınca herkes hemen odaya döner; diğer oyuncu basınca "BEKLENİYOR · 2/4" olur, herkes basınca döner; kimse basmazsa süre dolunca döner. Maç sonu en az `MatchEndMinSeconds` (15 sn) sürer.
- Not: ünvan adları hâlâ modların Türkçe metni (L-02).

### A-03 · Lobi paneli
- **Amaç:** Bölüm 9 "Lobi": 520 px sekmeli panel (Oyuncular · Modlar · Ayarlar), mini lobi çubuğu, mod ızgarası ve kategori filtreleri, birincil buton durumları.
- **Dosyalar:** `GameUI.Room.cs`, `UI/ModeCard.cs` (liste kartı), USS oda bölümü.
- **Bağımlılık:** T-01, L-01, G-01.
- **Kabul:** 23 mod kaydırmasız ya da tek kısa kaydırmayla görünüyor; panel kapalıyken oda kodu, oyuncu ve hazır sayısı görünür; host olmayan oyuncu salt okunur görüyor.

**A-03 durumu (2026-11-13, kod yazıldı; derleme + test bekliyor):**
- Oda paneli 700 → 520 px; üç sekme **OYUNCULAR 4/8 · MODLAR 23/23 · OYUN AYARLARI** (planda "AYARLAR"; kişisel Ayarlar butonuyla karışmasın diye). Kaydırma yalnızca sekme içinde; garaj ve kişisel ayarlar açılınca sekmelerin yerini alır, bir sekmeye basınca kapanır.
- Oyuncu satırı: slot rengi üstünde slot numarası, isim, HOST / SEN / BOT / HAZIR etiketleri, ping; At / Çıkar butonu yalnızca fare satırın üstündeyken.
- Modlar sekmesi: "23/23 SEÇİLİ" + Hepsi / Hiçbiri / Rastgele 8 (host; `GameManager.SetRandomModes`), filtreler HEPSİ · YARIŞ · ELEME · TAKIM · AV · PUAN (modun HUD arketipinden), dört sütunlu kart ızgarası (ikon, ad, HERKES TEK / TAKIMLI); kapalı kart gri + kırmızı çarpı.
- Başlat butonu: herkes hazır değilken gri "2 OYUNCU BEKLENİYOR" (ya da "OYUN SEÇ", "EN AZ n OYUNCU GEREKLİ"), hazırken sarı "MAÇI BAŞLAT".
- Mini lobi çubuğu (panel kapalıyken sağ üstte): ODA kodu · 4/8 OYUNCU · 2 HAZIR ve tuşlar (host'ta {Start}: Başlat da).
- Yapılmayan: oyuncu satırında araba küçük görseli (hazır bir küçük resim yok) ve mod kartında süre. Test: `UiScreenshots` yeni başlat metnine göre güncellendi.

### A-04 · Menü, garaj, istatistik, yükleme, mod kartı, duraklatma
- **Amaç:** Bölüm 9'un kalan maddeleri.
- **Dosyalar:** `GameUI.Menu.cs`, `GameUI.Garage.cs`, `GameUI.Settings.cs`, `UI/ModeCard.cs` (tur kartı), `UI/Loading*.cs`.
- **Bağımlılık:** T-01, L-01, G-01. A-03 ile `ModeCard.cs` üzerinde sıralı çalışılır.
- **Not:** Büyükse ikiye bölünebilir: (a) menü + garaj + istatistik, (b) yükleme + mod kartı + duraklatma.

**A-04 durumu (2026-11-13, kod yazıldı; derleme + test bekliyor):**
- Ana menü: alt satır ve slogan `--text`'e yakın; Steam kapalıyken alt satır teal çip, ONLINE OYNA satırında "STEAM KAPALI" etiketi (kilit ikonu yerine). Sağ altta oyuncu kartı: isim (Steam adı ya da "Oyuncu"), seviye + XP çubuğu + sonraki kilit; başlık her açıldığında yenilenir. Menü satırında hover'da artık yalnızca sol çizgi sarı.
- Garaj: araba listesi denendi, kalabalık olduğu için geri alındı (◀ ▶ seçici ve kilitli arabada "Seviye n'de açılır" yazısı kalır). Garaj sayfası artık kaydırılabilir; parçaları sıkışıp üst üste binmez.
- İstatistikler: seviye/XP üstte, maç ve tur sayıları; REKORLAR listesi yerine mod başına kart (ikon, ad kendi renginde, "n tur · n galibiyet", rekor tutan modda rekor). Mod başına tur/galibiyet artık sayılıyor (`PlayerStats.AddModeRound`, tur sonunda `GameManager.CountForStats`'tan); önceki maçlar için 0 başlar.
- Yükleme: mod adının altında kuralın ilk cümlesi ve ortak tuş ipucu ({Throttle} · {Boost} · {Reset}).
- Duraklatma: Devam · Ayarlar · **Kontroller** (yalnızca kontrol listesi, `BuildControls`) · Odadan Ayrıl / Oyunu Sonlandır; online'da üstte teal "OYUN DEVAM EDİYOR" çipi. Metinler anahtarlı.
- Yapılmayan: mod kartında modun kendi 3 tuş etiketi (modların eylem listesi yok) ve "herkes hazırsa kartı atla" (ağda yeni bir oylama gerekir); oyuncu kartında avatar.

---

## Faz 4 · Dil, gamepad, cila

### L-02 · Eski metinlerin anahtara taşınması + İngilizce
- **Amaç:** Koda gömülü tüm Türkçe metinleri `Loc`'a taşımak ve İngilizce tabloyu doldurmak.
- **Alanlar (ayrı agent'lara verilebilir):** (a) menü, ayarlar, oda, hata mesajları · (b) mod adları, kural cümleleri, mod kartları, mutatörler · (c) arabalar, ünvanlar, rekorlar, XP/kilit · (d) sohbet sistem mesajları, emote kelimeleri, olay akışı.
- **Bağımlılık:** L-01; (b) için ilgili M paketleri bitmiş olmalı.
- **Kabul:** Depoda Türkçe karakter içeren kullanıcıya dönük string sabiti kalmıyor (Q-01 taraması); EN tabloda eksik anahtar yok.

### L-03 · Taşma ve font denetimi
- **Amaç:** Sahte yerelleştirme dilinde tüm ekranları gezip taşan/kesilen metni düzeltmek; hedef diller için yedek fontu bağlamak.
- **Bağımlılık:** L-02, M paketleri, A-01–A-04.
- **Kabul:** Sahte dilde hiçbir plaka taşmıyor; karar verilen her dil için örnek ekran görüntüsü.

### G-02 · Gamepad bağ haritasının tamamlanması
- **Amaç:** Bölüm 12 tablosundaki boşluklar: kamera, izleyici geçişi, maç tablosu, emote çarkı, drone, çakışmalar.
- **Dosyalar:** `Assets/InputSystem_Actions.inputactions`, `Scripts/Runtime/Cars/CarInput.cs`, `Cameras/`, emote çarkı için yeni `UI/Hud/EmoteWheel.cs`.
- **Bağımlılık:** G-01, H-02.
- **Kabul:** Bir maç baştan sona yalnızca gamepad'le oynanabiliyor (izleme ve drone dahil); README kontrol tablosu güncel.

### G-03 · Gamepad'le menü gezinme
- **Amaç:** Tüm ekranlarda odak gezinme, odak çerçevesi, A/B/LB/RB/Start kuralları, Steam ekran klavyesi.
- **Dosyalar:** `GameUI.*.cs` (odak sırası), USS (`:focus` stilleri), `Networking/SteamBootstrap.cs` (metin girişi çağrısı).
- **Bağımlılık:** G-01, A-03, A-04.
- **Kabul:** Fare ve klavye olmadan: oda kur, mod seç, araba değiştir, ayar değiştir, maça gir, odadan ayrıl.

**G-02 + G-03 durumu (2026-11-13, kod yazıldı; derleme + gamepad'le deneme bekliyor):**
- Bağ haritası (plan tablosuna göre): **R3** kamera değiştir (C), **RB basılı** arkaya bak (B), izleyiciyken **LB / RB** izlenen oyuncu (Q / E), **Select kısa** başa dön · **Select basılı** (0,3 sn+) maç tablosu ve bırakınca başa döndürmez (`Controls.PadInput`), **D-pad ↑ kısa** far · **D-pad ↑ basılı + sağ çubuk** emote çarkı (bırakınca seçilen gider), drone'da **RT / LT** yakınlaş / uzaklaş, **Start** menü (Esc gibi: oda paneli, duraklatma, başlığa dönüş). Korna ve Savaş Yarışı'nın geri ateşi LB'de (o modda korna yok), ileri ateş / drone bırak / oy 1 X'te — aynı anda geçerli değiller. Start artık maçı başlatmaz (F1 kalır); host gamepad'le oda panelinde odaklı **MAÇI BAŞLAT**'a A ile basar. `InputGlyphs` ipuçları buna göre (Emote, Table, Spectate, LookBack, DroneZoom'un gamepad karşılıkları).
- Menülerde gezinme (`UI/GameUI.Pad.cs`): gamepad kullanılırken açık panelin (sonuçlar, duraklatma, oda, menü sayfaları, başlık) butonları, seçimleri, kaydırıcıları ve metin kutuları 3 px sarı odak çerçevesi alır; D-pad / sol çubuk o yöndeki en yakına geçer (basılı tutunca tekrarlar), **A** basar (kaydırıcıda sol/sağ değeri değiştirir; metin kutusunda Steam ekran klavyesi açılır), **B** geri (sayfa, paneldeki garaj/ayarlar, panel), **LB / RB** sekme (odanın, online sayfasının). Açılışta varsayılan odak panelin birincil butonu (odada BAŞLAT / HAZIRIM). Gamepad'le oda paneli açıkken araba sürülmez; "At / Çıkar" butonları gamepad'de hep görünür. UI Toolkit'in kendi odağı kullanılmıyor (Space ve oklar arabayı sürdüğü için butonlar odaklanamaz kalıyor); çerçeve bu dosyanın.
- Sohbet gamepad'de yok; yerine emote çarkı (oda ve maç). Titreşim kancaları yapılmadı.

### Q-01 · Test ve denetim araçları (erken başlar, sürekli)
- **İş:** Koda gömülü kullanıcı metni taraması (CI'da kırmızı); eksik/kullanılmayan anahtar raporu; her arketip için PlayMode HUD testi (kule sırası, eleme, bitiş); 20 px altı font taraması (USS).
- **Bağımlılık:** L-01, H-02.

### Q-02 · Erişilebilirlik
- **İş:** HUD ölçeği (%80–130), güvenli alan / ultrawide tutunma, renk körlüğü denetimi (slot numarası + takım şekli her yerde), azaltılmış hareket ayarı (Bölüm 10).
- **Bağımlılık:** H-02, M paketleri.

### Q-03 · Steam Deck geçişi
- **İş:** 1280×800'de tüm ekranlar, glifler, ekran klavyesi, varsayılan kontrol şeması; "Deck Verified" ölçütlerine göre kontrol listesi.
- **Bağımlılık:** G-02, G-03, Q-02.

---

## Görev özeti

| Kimlik | Görev | Faz | Bağımlılık | Paralel mi |
|---|---|---|---|---|
| T-00 | HUD hızlı düzeltmeler | 0 | — | T-01'den önce |
| T-01 | `GameUI.cs` bölme | 1 | T-00 | Tek başına |
| H-01 | HUD veri sözleşmesi | 1 | — | Evet |
| L-01 | Lokalizasyon altyapısı | 1 | — | Evet |
| G-01 | Girdi glifi sistemi | 1 | T-01 | Evet |
| H-02 | HUD iskeleti | 1 | T-01, H-01, L-01, G-01 | Hayır |
| H-03 | Ortak HUD bileşenleri | 1 | H-02 | Hayır |
| M-01…M-09 | Mod HUD paketleri | 2 | H-03 | Evet (9 paket) |
| A-01 | Tur sonu sekansı | 3 | H-02, M-01 | Evet |
| A-02 | Maç sonu | 3 | A-01 | — |
| A-03 | Lobi paneli | 3 | T-01, L-01, G-01 | Evet |
| A-04 | Menü ve diğer ekranlar | 3 | T-01, L-01, G-01 | Evet (ModeCard için A-03 ile sıralı) |
| L-02 | Metin taşıma + EN | 4 | L-01 | Evet (4 alan) |
| L-03 | Taşma ve font denetimi | 4 | L-02, M, A | — |
| G-02 | Gamepad bağ haritası | 4 | G-01, H-02 | Evet |
| G-03 | Gamepad menü gezinme | 4 | G-01, A-03, A-04 | — |
| Q-01 | Test ve denetim araçları | sürekli | L-01, H-02 | Evet |
| Q-02 | Erişilebilirlik | 4 | H-02, M | Evet |
| Q-03 | Steam Deck | 4 | G-02, G-03, Q-02 | — |

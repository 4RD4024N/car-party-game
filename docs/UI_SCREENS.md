# Arayüz ekranları

Oyundaki bütün ekranların listesi ve durumu. Unity'de **Car Party → UI Gallery** penceresi bu dosyayı okur: soldaki renk noktası ve
üstteki bilgi satırı buradan gelir. Oyunu başlatmadan her ekran örnek veriyle, oyunun kendi koduyla çizilir. Garaj ekranları gerçek 3B garajla
gelir ve tıklanarak gezilir: etiketler, noktalar, oklar ve Online sekmeleri çalışır; oyun başlatan ya da gerçek ayarı değiştiren düğmeler kapalıdır.

**Durumlar:** `eski` → `tasarlandı` → `yapıldı` → `onaylandı`. Son adımı yalnızca kullanıcı verir. Bir ekranı değiştiren, durumunu da değiştirir.

**Sıra:** ortak parçalar → ana menü → oda → HUD → tur sonu ve sonuç → garaj → ayarlar.

Maç içindeki göstergelerin sadeleştirme planı: [HUD_SIMPLIFY.md](HUD_SIMPLIFY.md) (bütün modlarda açık; hangi yazının çıkacağı `HudSay.cs`'de).

**Ölçü: oyunu ilk kez açan biri ne yapacağını okumadan anlamalı**
- Ekranda tek sarı büyük düğme olur ve sıradaki adımı söyler. Basılamıyorsa nedeni hemen üstünde yazar ("Hazır olması beklenen: Egzoz").
- Seçim yapılan yer (modlar, maç ayarları, ayarlar) tam ekran sayfadır, dar çekmece değil. Yalnızca garaj yanda, ince bir panelde durur, araba görünsün diye.
- Çoklu seçimde seçili olan yeşil tikle işaretlenir. Kırmızı çarpı kullanılmaz.
- Bir işin seçenekleri yan yana kaydırılarak değil, liste halinde seçilir: renkler karo, araba ve parçalar tek sütun. Liste ekranın altına kadar
  uzamaz; sığmayan aşağı kaydırılır.
- Sekmeler her ekranda üsttedir.
- Ayar satırında ad ya da açıklama solda, seçenekler sağdadır. Az kullanılanlar "Gelişmiş" altında durur, her bölümün sonunda "Varsayılana dön" vardır
  ve ikinci basışta çalışır.
- En küçük yazı 20 px. 3B sahnenin üstündeki yazının arkasında plaka olur.
- Önce hazır seçenek görünür; ince ayar bir düğmenin arkasındadır.
- Terim yerine düz söz: "mutatör" değil "sürpriz kural", "preset" değil "kayıtlı araba".

**Biçim ve renk: her ekranda aynı**
- Düğme ve plaka düz, köşesi hafif yuvarlaktır. Kesik ya da eğik kenar yoktur.
- Sarı yalnızca basılacak ana düğmedir. Beyaz seçili olandır. Yeşil hazır ya da açık, kırmızı yazı ayrılma ve kapatmadır.
- Yan yana sekmeler her zaman tek çubuktur (`.segments` içinde `.tab` ya da `.chip`); ayrı ayrı duran sekme yapılmaz.
- Sekme çubuğunun iki ucunda geçiş tuşu yazar (`BarKey`): klavyede Q / E, gamepad'de LB / RB. Altındaki ikinci seçim Tab ve LT / RT'dir.
- Fareyle yapılan her iş gamepad'le de yapılır: A seçer, B geri gider, sağ çubuk arabayı çevirir. Tuş ipuçları `GlyphText` ile yazılır.
- Araba değiştirilirken ekranda yalnızca seçenekler durur; oda ve seviye bilgisi gizlenir, panel ince kalır.
- Renkler `CarParty.uss` başındaki değişkenlerden gelir; palet oradan değişir.

**Bir ekranı yenilerken**
1. Galeride "Bu ekranı kaydet" ile önceki halini al (`Recordings/UiGallery`, git'e girmez).
2. Referansa bak, düzeni seç; durum `tasarlandı`.
3. Değiştir, 16:9 ve 4:3'te, Türkçe ve İngilizcede, 8 oyuncu ve uzun isimlerle bak, sonraki halini al; durum `yapıldı`.
4. Kullanıcı onaylayınca `onaylandı`.

Yeni ekran eklenince buraya bir satır, `GameUI.Gallery.cs` içine bir önizleme eklenir. Önizlemesi olmayan satır galeride soluk görünür.
Referans sütunu [Game UI Database](https://www.gameuidatabase.com) içinde aranacak oyun önerisidir; sitede bulundukları tek tek kontrol
edilmedi. Düzen ve hiyerarşi için bakılır, görsel kopyalanmaz.

Tablo biçimini bozma: kimlik ters tırnak içinde, altı sütun (kimlik, ekran, durum, dosya, referans, not).

## Ortak parçalar
| Kimlik | Ekran | Durum | Dosya | Referans | Not |
|---|---|---|---|---|---|
| `parts.colours` | Renkler | yapıldı | CarParty.uss | | Değişkenlerden okunur; elle yazılmış renkler burada görünmez |
| `parts.controls` | Düğmeler ve alanlar | yapıldı | CarParty.uss | Forza Horizon 5 | |
| `parts.text` | Yazı boyutları | yapıldı | CarParty.uss | | En küçük yazı 20 px |
| `parts.icons` | HUD ikonları | eski | CarParty.uss, HudSlots.cs | | Arrow ikonunun görseli yok |

## Menü
| Kimlik | Ekran | Durum | Dosya | Referans | Not |
|---|---|---|---|---|---|
| `menu.title` | Ana menü | eski | GameUI.MenuGarage.cs, GameUI.Menu.cs | Forza Horizon 5, Rocket League | Gerçek garaj ve kendi araban; düz menü yalnızca garaj açılamazsa görünür |
| `menu.online` | Online oyna | yapıldı | GameUI.Menu.cs, GameUI.MenuGarage.cs | Fall Guys, Rocket League | Garajdaki televizyonda durur |
| `menu.settings` | Ayarlar | yapıldı | GameUI.Settings.cs, GameUI.SettingsChest.cs | Forza Horizon 5 | Önce takım dolabı, çekmece açılınca üstte sekme çubuğu; Kontroller'de alt sekmeler, Oyun'da kısa ipuçları seçimi. Geri doğrudan ana menüye döner. Değerler bu bilgisayarın ayarlarıdır |
| `menu.stats` | İstatistikler | yapıldı | GameUI.Menu.cs | Rocket League | Kupa rafındaki ekranda durur; değerler bu bilgisayarın kayıtlarıdır. DEV: maksimum seviye düğmesi burada |
| `menu.pause` | Duraklatma | yapıldı | GameUI.Menu.cs | | |
| `menu.garage` | Garaj ve modifiye | yapıldı | GameUI.GarageEditor.cs, GameUI.Garage.cs | Need for Speed Heat, Forza Horizon 5 | Üstte tek parça çubuğu, sağda tek sütun, kaydırılan seçenek listesi. Boya: 12 ailede 96 ton, kodu ve HEX değeriyle (`PaintCatalog.cs`; yeni ton listenin sonuna). Motor (turbo, süperşarj) kendi sekmesinde; kaput yalnızca oyunda açılır. Tıklanabilir; seçimler kaydedilmez |
| `menu.presets` | Kayıtlı araba görünümleri | yapıldı | GameUI.Presets.cs | Forza Horizon 5 | Garaj çubuğunun son yeri (KAYITLI) |
| `menu.trophies` | Kupa odası | yapıldı | GameUI.Trophies.cs | | Üstte kazanılan sayısı ve madenleri. Bütün kupalar kazanılmış gibi durur; oyunda denenmedi |
| `menu.quit` | Çıkış onayı | yapıldı | GameUI.MenuGarage.cs | | Enter çıkar, Esc kalır; oyunda denenmedi |
| `menu.opening` | Açılış kartı ve tanıtım | yapıldı | OpeningCard.cs, IntroSequence.cs | | Bakıldı, tasarımı değişmedi. Galeride son anı; arabalı tanıtımın önizlemesi yok |

## Oda
| Kimlik | Ekran | Durum | Dosya | Referans | Not |
|---|---|---|---|---|---|
| `room.main` | Oda | yapıldı | GameUI.Room.cs | Fall Guys, Rocket League | Durumlar: özet, modlar, kurallar, ayarlar, araban (garajdaki modifiye ekranının aynısı, tam ekran). Sekmeler tek çubukta. Kurucuda tek düğme MAÇI BAŞLAT, misafirde HAZIRIM |
| `room.drive` | Lobide sürerken | yapıldı | GameUI.Room.cs | Fall Guys, Rocket League | Sol üstte kim hazır, ne bekleniyor, hangi tuş |
| `room.garage` | Odada araba seçimi | eski | GameUI.Room.cs, GameUI.Showroom.cs | Need for Speed Heat | 3B arabaya bağlı, önizlemesi yok |
| `room.chat` | Sohbet | yapıldı | GameUI.Chat.cs | Rocket League | Yazılmadığında yalnızca son satırlar, hafif zeminde; oyunda denenmedi |

## Maç akışı
| Kimlik | Ekran | Durum | Dosya | Referans | Not |
|---|---|---|---|---|---|
| `match.loading` | Maç yükleme | yapıldı | GameUI.LoadingStage.cs, MatchLoading.cs, LoadingRoster.cs, MapPicture.cs | Mario Kart 8 Deluxe, Fall Guys | Örnek: yalnız Vadi Pisti ve Gece Hayvanat Bahçesi (Gökdelen İnşaatı'nın yeri `MapPictures.cs`'de hazır, resmi çekilecek) görselli, ötekiler modun çizimini gösterir. Görseller `Car Party > Loading Pictures` ile yeniden çekilir (MapPictures.cs). Kısa anlatım `brief.<mod>.goal/how/watch`; olmayan mod kurallarından keser. |
| `match.card` | Mod kartı | yapıldı | ModeCard.cs | Fall Guys, Mario Party Superstars | |
| `match.countdown` | Geri sayım | yapıldı | GameUI.Hud.cs, HudGauge.cs | Mario Kart 8 Deluxe | Beyaz, sarı, kırmızı, BAŞLA yeşil; oyunda denenmedi |
| `match.roundend` | Tur sonu | yapıldı | RoundShow.cs | Mario Kart 8 Deluxe, Rocket League |  |
| `match.vote` | Oylama | yapıldı | VotePanel.cs | Mario Kart 8 Deluxe | |
| `match.podium` | Podyum | yapıldı | PodiumStage.cs, PodiumNames.cs | Rocket League | İsimler arayüzde çizilir. Galeride son geniş açı, oyunun gökyüzü yok; oyunda denenmedi |
| `match.results` | Maç sonucu | yapıldı | GameUI.Results.cs | Rocket League, Fall Guys | Altı oyuncudan sonra satırlar sıkışır (results-panel--full) |

## HUD
| Kimlik | Ekran | Durum | Dosya | Referans | Not |
|---|---|---|---|---|---|
| `hud.race` | Yarış | yapıldı | GameUI.Hud.cs, HudTower.cs, HudLapTimes.cs | F1 23, Forza Horizon 5 | Küçük kartlar, geçiş işareti ve mor tur rekoru; oyunda denenmedi |
| `hud.elimination` | Eleme | yapıldı | HudPips.cs, HudPersonalPlate.cs | Fall Guys | Oyunda denenmedi |
| `hud.team` | Takım | yapıldı | HudPips.cs, HudHeader.cs | Rocket League | Oyunda denenmedi |
| `hud.points` | Puan | yapıldı | HudTower.cs, PointsHud.cs | | Oyunda denenmedi |
| `hud.items` | Savaş Yarışı | yapıldı | GameUI.HudPlain.cs, HudCarRing.cs, HudSlots.cs | Mario Kart World, Split/Second | Yol fotoğrafının üstünde. Q basılı tutulunca kart kızarıp küçülür; oyunda denenmedi |
| `hud.signs` | Dünyadaki işaretler, izleme satırı | yapıldı | GameUI.HudPlain.cs, HudSigns.cs, HudSign.cs | | 14 an, yol fotoğrafının üstünde. Sönen iz ışığı ve yanıp sönen taç 3B olduğu için galeride yok; oyunda denenmedi |
| `hud.events` | Olaylar ve akış | yapıldı | HudCenter.cs, HudPopups.cs, MatchFeed.cs | Rocket League | Ne yazılacağını HudSay.cs seçer; oyunda denenmedi |
| `hud.table` | Skor tablosu (Tab) | yapıldı | HudScoreTable.cs | Rocket League | 4:3'te açıkken soldaki sıralama gizlenir |
| `hud.modes` | Moda özel göstergeler | eski | RaceHud.cs, PointsHud.cs, BombHud.cs, BustGauge.cs, DynoHud.cs, MineRadar.cs, MiniMap.cs, CombatRaceHud.cs | | Gerçek moda bağlı, önizlemesi yok |
| `hud.world` | Araba üstü isim ve oklar | yapıldı | WorldLabels.cs, HudArrows.cs | Mario Kart 8 Deluxe | Üst üste binince öndeki kalır; oklar değişmedi, galeride yok. Oyunda denenmedi |
| `hud.damage` | Hasar şeması | oyunda yok | HudCarDamage.cs | | Oyundan kaldırılmıştı (be61387f), yalnızca dosyası duruyor |
| `hud.link` | Bağlantı uyarısı | yapıldı | HudLinkWarning.cs | | Oyunda denenmedi |

## Gamepad ve stüdyo
| Kimlik | Ekran | Durum | Dosya | Referans | Not |
|---|---|---|---|---|---|
| `pad.emotes` | Gamepad odağı ve ifade çarkı | yapıldı | GameUI.Pad.cs | Rocket League | Bakıldı, tasarımı değişmedi |
| `studio.main` | Stüdyo kamera | eski | GameUI.Studio.cs | Forza Horizon 5 | Önizlemesi yok |

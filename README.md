# Car Party Game

Arabalarla oynanan, Steam üzerinden online çok oyunculu bir parti oyunu (en fazla 4 oyuncu).

## Teknik
- **Motor:** Unity 6000.3.10f1 (Unity 6.3 LTS)
- **Render:** Universal Render Pipeline (URP 17.3)
- **Ağ:** Netcode for GameObjects 2.13 + Steamworks.NET (Steam lobileri + Steam Networking Sockets P2P)
- **Steam App ID:** `480` (Spacewar, Valve'ın herkese açık test uygulaması) — kendi App ID alınınca `steam_appid.txt` ve `SteamBootstrap.AppId` güncellenmeli.
- **Girdi:** Input System 1.18

## Kurulum
1. Git LFS kurulu olmalı: `git lfs install`
2. Repoyu klonla: `git clone https://github.com/4RD4024N/car-party-game.git`
3. Unity Hub → **Add project from disk** → klonlanan klasörü seç (Unity 6000.3.10f1).
4. **Steam açık ve giriş yapılmış olmalı** (Steam odaları için).
5. `Assets/_Game/Scenes/Arenas/SumoArena.unity` sahnesini aç ve Play'e bas (online oda sistemi).

**Hızlı sürüş testi:** `Assets/_Game/Scenes/Playground.unity` — ağ yok, direkt Play'e bas ve sür. Rampalar, devrilen kasalar,
slalom dubaları ve çarpılacak park halindeki arabalar var. **Backspace** ile başa dön.

## Oda sistemi
| Özellik | Nasıl |
|---|---|
| Oda kurma | Menü → **Oda Kur** → ad + herkese açık/gizli seç. Host aynı zamanda oyuncudur. |
| Oda listesi | Menü → **Odalar** → herkese açık, dolu olmayan ve maçta olmayan odalar listelenir. |
| Kodla katılma | Her odanın 6 haneli kodu var (oda panelinde, **Kopyala** ile). Gizli odalara sadece kodla/davetle girilir. |
| Steam daveti | Odada **Arkadaş Davet Et** → Steam overlay. Arkadaş listesinden "Oyuna Katıl" da çalışır. |
| Hazır / Başlat | Herkes **R** (veya gamepad Y) ile hazır olur, host **F1** / **Başlat** ile maçı açar. |
| Oyuncu atma | Host oda panelinde **At** butonu. |
| Ayrılma | Oda panelinde **Odadan Ayrıl** veya maç sırasında **Esc**. Host ayrılırsa oda kapanır. |

Odaya katılma kuralları (host doğrular): oda dolu değil (4), oyun sürümü aynı, maç devam etmiyor.
Maç sırasında oda Steam'de "katılınamaz" olarak işaretlenir ve listeden düşer.

> App 480 tüm Steamworks geliştiricileriyle paylaşılır; bizim odalarımız `cp_game=carparty` ve sürüm etiketiyle filtrelenir.

## Test etme
- **Steam ile:** İki farklı bilgisayar ve **iki farklı Steam hesabı** gerekir (aynı hesap kendi odasına katılamaz).
- **Steam olmadan (tek bilgisayar):** Window → Multiplayer → **Multiplayer Play Mode** ile sanal oyuncu aç.
  Ana editörde menü → **Yerel Test → Yerel Oda Aç**, sanal oyuncuda **Yerel Odaya Katıl** (127.0.0.1, port 7790).

## Oynanış
| | Klavye | Gamepad |
|---|---|---|
| Gaz / Fren-Geri | W / S veya ↑ / ↓ | RT / LT |
| Direksiyon | A / D veya ← / → | Sol çubuk |
| El freni | Space / Sağ Ctrl | B veya RB |
| Boost | Shift | A |
| Hazır | R | Y |

İlk **3 puana** ulaşan şampiyon olur. **Sumo:** Rakiplerini platformdan it, ayakta kalan son araba turu kazanır.

## Mimari
```
Assets/_Game/
  Scripts/Runtime/
    Networking/
      SteamBootstrap            Steam API başlatma (App 480) ve callback döngüsü
      SteamNetworkingTransport  NGO transport'u: Steam Networking Sockets P2P (relay, port açmaya gerek yok)
      SteamLobbyService         Steam lobileri: kur, listele, kodla bul, katıl, ayrıl, davet
      SessionManager            Oda yaşam döngüsü: kur/katıl/ayrıl, bağlantı onayı, atma, yerel test modu
      NetworkBootstrapper       Kalıcı NetworkRoot prefab'ını bir kez oluşturur
    Players/NetworkPlayer       Ağ oyuncusu (araba üstünde): isim, slot/renk, hazır, skor, girdi
    Core/GameManager            Host otoriteli maç döngüsü: Oda → Geri sayım → Tur → Tur sonu → Şampiyon
    Cars/CarController          Raycast süspansiyonlu arcade fizik (sadece host'ta simüle edilir)
    Cars/CarInput               Yerel kontroller → CarInputState (sahibi host'a gönderir)
    Modes/GameMode, SumoMode    Mini oyun altyapısı (host'ta çalışır)
    Cameras/SharedCamera        Tüm arabaları kadraja alan kamera
    UI/MenuUI, GameHud          Geçici IMGUI ekranları (menü, oda paneli, maç arayüzü)
  Prefabs/Network/NetworkRoot   NetworkManager + transport'lar + Steam + SessionManager
  Scripts/Editor/PrototypeBuilder   Prefab'ları ve sahneyi üretir (Car Party → Build Prototype)
  Tests/PlayMode/                   Araba fiziği testleri
```

**Ağ modeli:** Host otoriteli. Tüm fizik host'ta çalışır (çarpışmalar herkes için tutarlı); istemciler sadece
girdi gönderir ve arabaların konumunu NetworkTransform ile alır. İstemcilerde host'a olan ping kadar girdi gecikmesi olur;
ileride istemci tarafı tahmin (prediction) eklenebilir.

### Yeni mini oyun eklemek
1. `GameMode`'dan türeyen bir sınıf yaz (`DisplayName`, `IsRoundOver`, `EndRound` zorunlu). Host'ta çalışır;
   oyunculara etki için `NetworkPlayer.SetInWorld / Teleport / SetScore` kullan.
2. `GameSystems` objesine ekle ve `GameManager.gameMode` alanına bağla.

### Testler
**Window → General → Test Runner → PlayMode → Run All**

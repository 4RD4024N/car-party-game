# Car Party Game

Arabalarla oynanan, yerel çok oyunculu bir parti oyunu.

## Teknik
- **Motor:** Unity 6000.3.10f1 (Unity 6.3 LTS)
- **Render:** Universal Render Pipeline (URP 17.3)
- **Girdi:** Input System 1.18

## Kurulum
1. Git LFS kurulu olmalı: `git lfs install`
2. Repoyu klonla: `git clone https://github.com/4RD4024N/car-party-game.git`
3. Unity Hub → **Add project from disk** → klonlanan klasörü seç (Unity 6000.3.10f1).
4. `Assets/_Game/Scenes/Arenas/SumoArena.unity` sahnesini aç ve Play'e bas.

## Oynanış
| | Oyuncu 1 (klavye sol) | Oyuncu 2 (klavye sağ) | Gamepad |
|---|---|---|---|
| Katıl | Space | Enter | A |
| Gaz / Fren-Geri | W / S | ↑ / ↓ | RT / LT |
| Direksiyon | A / D | ← / → | Sol çubuk |
| El freni | Space | Sağ Ctrl | B veya RB |
| Boost | Sol Shift | Sağ Shift | A |

Lobide **F1** veya **Gamepad Start** ile maç başlar. İlk **3 puana** ulaşan şampiyon olur.

**Sumo:** Rakiplerini platformdan it, ayakta kalan son araba turu kazanır.

## Mimari
```
Assets/_Game/
  Input/CarControls.inputactions   Kontrol şemaları: KeyboardLeft, KeyboardRight, Gamepad
  Scripts/Runtime/
    Core/GameManager          Maç döngüsü: Lobi → Geri sayım → Tur → Tur sonu → Şampiyon
    Players/PlayerJoinManager Yerel katılım (aynı klavyede 2 kişi + gamepad'ler), en fazla 4 oyuncu
    Cars/CarController        Raycast süspansiyonlu arcade araba fiziği, boost, çarpışma itmesi
    Cars/CarInput             PlayerInput → CarController köprüsü
    Modes/GameMode            Mini oyun taban sınıfı
    Modes/SumoMode            Örnek mod
    Cameras/SharedCamera      Tüm arabaları kadraja alan ortak kamera
    UI/DebugHud               Geçici IMGUI arayüzü
  Scripts/Editor/PrototypeBuilder   Araba prefab'ı ve Sumo arenasını üretir
  Tests/PlayMode/                   Araba fiziği testleri
```

### Yeni mini oyun eklemek
1. `GameMode`'dan türeyen bir sınıf yaz (`DisplayName`, `IsRoundOver`, `EndRound` zorunlu).
2. Sahnedeki `GameSystems` objesine ekle ve `GameManager.gameMode` alanına bağla.

### Prototipi yeniden üretmek
**Car Party → Build Prototype** menüsü `Car.prefab` ve `SumoArena.unity` dosyalarını yeniden oluşturur (elle yapılan değişikliklerin üzerine yazar).

### Testler
**Window → General → Test Runner → PlayMode → Run All**

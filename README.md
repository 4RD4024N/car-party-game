# Car Party Game

Arabalarla oynanan, Steam üzerinden online çok oyunculu bir parti oyunu (en fazla 4 oyuncu, 7 mini oyun).

## Teknik
- **Motor:** Unity 6000.3.10f1 (Unity 6.3 LTS)
- **Render:** Universal Render Pipeline (URP 17.3)
- **Ağ:** Netcode for GameObjects 2.13 + Steamworks.NET (Steam lobileri + Steam Networking Sockets P2P)
- **Steam App ID:** `480` (Spacewar, Valve'ın herkese açık test uygulaması) — kendi App ID alınınca `steam_appid.txt` ve `SteamBootstrap.AppId` güncellenmeli.
- **Girdi:** Input System 1.18
- **Arayüz:** UI Toolkit (kodla kurulur, `Assets/_Game/UI/CarParty.uss` ile stillenir)
- **Arabalar:** [Kenney Car Kit](https://kenney.nl/assets/car-kit) (CC0) — `Assets/_Game/Art/CarKit`

## Kurulum
1. Git LFS kurulu olmalı: `git lfs install`
2. Repoyu klonla: `git clone https://github.com/4RD4024N/car-party-game.git`
3. Unity Hub → **Add project from disk** → klonlanan klasörü seç (Unity 6000.3.10f1).
4. **Steam açık ve giriş yapılmış olmalı** (Steam odaları için).
5. `Assets/_Game/Scenes/Playground.unity` sahnesini aç ve Play'e bas.

Oyun açılırken ~3,5 sn'lik bir intro oynar (`UI/IntroSequence`): arabalar Grand Prix'nin start düzlüğünde kameranın
önünden geçer, logo belirir; herhangi bir tuş geçer. Testlerde ve `-batchmode`'da oynamaz.

**Playground** ana sahnedir: açılınca direkt sürersin (rampalar, devrilen kasalar, slalom dubaları, park halindeki arabalar).
**Esc** ile menü açılır: oda kur, odalar listesi, kodla katıl, **Garaj** (araba modeli ve renk), yerel test.
Odaya girince (kuran da katılan da) herkes **Parti Meydanı** lobisine gelir (Playground'un güneyi, z ≈ −600):
meydan ve CAR PARTY tabelası, havuz (atlama rampalı), köprülü 8 şeklinde mini pist, rampa parkı (kase, quarter-pipe),
toplu mini saha ve mini sumo halkası. Maç bitince de buraya dönülür; host bir mini oyun seçip maçı başlatır.

`Assets/_Game/Scenes/Arenas/SumoArena.unity` sadece Sumo platformundan oluşan, menüsü hep açık olan sade arenadır
(Sumo ve Taç Kapma).

**Build:** Car Party → **Build Windows** (`Builds/Windows/CarParty.exe`, `steam_appid.txt` yanına kopyalanır).

## Kamera ve izleyici modu
**C**: Takip → Uzak takip → Kaput → Arena kameraları arasında geçiş. Mouse’u hareket ettirerek oynarken veya izlerken doğrudan etrafa bak; 1,5 saniye hareket ettirmezsen kamera yumuşakça öne döner. Oyun sırasında imleç kilitlenir; menü açılınca veya pencere odağını kaybedince serbest kalır. Arena kamerası yaşayan arabaları birlikte gösterir.

Takip, uzak takip ve kaput kamerasında ileri hız arttıkça FOV yavaşça 60° → 68° genişler (36 km/h’den sonra başlar, 234 km/h’de maksimum); yavaşlarken daralır. Takip kameraları dönüş ve ivmeye yumuşak gecikmeyle tepki verir; gaz/ivme kamerayı en fazla 0,65 m geriye iter; fren ve geri vites 0,3 m öne çeker. Yüksek hızda mikro titreşim, ani frende ve çarpmada yönlü sarsıntı uygulanır; kaput modunda sarsıntı daha hafiftir. Arena kamerası sabit FOV kullanır.

Minigamede elenince otomatik olarak yaşayan bir oyuncuyu (botlar dahil) izlersin. **Q/E** önceki/sonraki oyuncuya geçer; izlenen oyuncu elenir veya ayrılırsa kamera başka birine geçer. Kimse kalmazsa son görüntü korunur. Yeniden doğunca veya yeni tur başlayınca kamera kendi arabana döner. Menü açıkken kamera kontrolleri durur.

## Mini oyunlar
Host odada modu seçer ya da **Karışık** der (her tur rastgele, aynı mod üst üste gelmez). İlk **3 puana** ulaşan şampiyon olur.

| Mod | Nerede | Kural |
|---|---|---|
| **Sumo** | Kuzey duvarının ötesindeki havada duran platform | Rakiplerini platformdan it, ayakta kalan son araba turu alır. |
| **Taç Kapma** | Aynı platform | Ortadaki halkada **tek başına** kal; 15 saniyeyi ilk dolduran (ya da süre bitince en çok kalan) kazanır. Düşen 1,5 sn sonra geri gelir. |
| **Futbol** | Güney duvarının ötesindeki duvarlı saha | Çift slotlar KIRMIZI, tek slotlar MAVİ (arabalar takım rengine boyanır). Topu rakibin rengindeki kaleye sok; ilk gol turu kazandırır. |
| **Yarış** | Her tur 3 pistten biri (aynısı üst üste gelmez), 1 tur, 4 dk: **Kartal Geçidi** (dağ, ~3,4 km, x ≈ −1500), **Anadolu Grand Prix** (~3,2 km, z ≈ 1400), **Ege Sahil Yolu** (~2,8 km, z ≈ −1500) | Kapılardan sırayla geç (sıradaki kapı sarı yanar; iki direğin arasından geçmek yeter). Takılırsan **Backspace** → son kapı. Botlar pistin orta çizgisini izler, 8 sn ilerleyemezse son kapıya döner. |
| **Bomba** | Playground'un ortası | Bomba kimdeyse ismi üstünde yazar; başka arabaya **yaklaşarak/çarparak** geçir. Fitil 28-38 sn; bombacının arabası daha çevik (daha çok yol tutuşu, keskin dönüş). Süre bitince bombacı patlar ve elenir, son kalan kazanır. |
| **Savaş Yarışı** | Yarışla aynı pistler (Blur tarzı) | Yolda sıra sıra güçlendirici kutuları var; içinden geçen alır (aynı anda bir tane, arabanın üstünde yazar). **F** ileri, **G** geri kullanır. Roket (düz), Güdümlü (öndekine kilitlenir), Taramalı (2,5 sn otomatik nişan), Mayın ve Yağ (arkaya bırakılır), Şok (etraftakileri savurur), Nitro (anlık hız + dolu boost), Kalkan (6 sn koruma), EMP (öndekinin kontrollerini 4 sn ters çevirir). Kutuların ~%30'u **?** çıkar: içinden ne çıkacağı alınınca belli olur. Geride kalana güçlü güçlendirici çıkma şansı artar. Alınan kutu 8 sn sonra başka bir güçlendiriciyle geri gelir. Kurallar yarışla aynı: kapılardan geçip ilk bitiren kazanır. Botlar da toplar ve kullanır. |
| **Hırsız Polis** | Playground'un doğusundaki şehir (x ≈ 700) | Oyuncuların yarısı (aşağı yuvarlanır) polis arabasında (lacivert, tepe lambası, siren), diğerleri hırsız; takımlar her tur döner. Herkes aynı anda çıkar (polis beklemesi yok); araçların üstünde isim yazmaz. Hırsızlar altın çantaları toplayıp (en fazla 3) sığınağa ya da yeşil kaçış noktalarına götürür; hırsız başına 3 çanta kasaya girerse hırsızlar kazanır. Polis hırsıza **en az 6 m/s ile vurursa** tutuklar (yanında durmak ya da sürtünmek saymaz): çantalar düşer, hırsız 6 sn sonra sığınaktan döner. Dereye, kanala ya da denize düşen araba en yakın sokağa geri konur. Hırsız başına 2 tutuklama ya da 3 dakika dolarsa polisler kazanır. Polisler her 10 sn'de bir, 3 sn boyunca arabalarının üstünde her hırsızı gösteren kırmızı bir ok ve mesafesini görür (NFS Underground 2 gibi). Backspace: en yakın sokağa (hırsız çantalarını kaybeder). |
| **Bayrak Kapma** | Gökyüzünde duvarlı arena (0, 300, 1000) | Çift slotlar KIRMIZI, tek slotlar MAVİ. Rakibin bayrağının üstünden geçerek kap, kendi bayrağın üssündeyken kendi üssüne getir. Taşıyana rakip **çarparsa** bayrak düşer; sahibi üstünden geçerse eve döner, 12 sn yerde kalırsa kendiliğinden döner. 3 bayrak ya da süre sonunda çok olan kazanır. |
| **Dyno** | Dyno salonu (0, 300, 400) | Arabalar merdanelerde. Ekrana sırayla tuşlar gelir (W A S D / oklar, J K L); doğru tuş gücü artırır (seri bonusu), yanlış tuş ya da geç kalmak bir hak götürür. 3 hata = koşu biter. Tuşlar gittikçe hızlanır. En yüksek güç kazanır. |
| **Labirent** | (−500, 300, −600) | Her tur yeni labirent, sisli, sabit yükseklikte tepeden kamera (C ile değişmez); duvarlar kameradan yüksek, yan koridor görünmez. Labirent 8 kapalı bölgeden oluşur: hepsi aynı labirentin döndürülmüş/aynalanmış kopyası, her birinin ortada kendi başlangıcı ve dışarıda kendi çıkışı var (8 çıkış). Her oyuncu kendi bölgesinde, kimse kimseyi takip edemez, tüm yollar eşit uzunlukta. İlk çıkan kazanır. |
| **Akrobasi Yarışı** | Gökyüzü pistleri (x ≈ 1500/2400/3300, y 300) | GTA stunt yarışı / Fall Guys tarzı: duvar sürüşleri, takla atan döngüler, eğimli virajlar, spiral kule, boşluk üstünden atlamalar, dönen engeller. Her tur 3 haritadan biri. Pist yüzeyleri "manyetik": hızlıysan duvarda ve döngüde yapışırsın. Düşersen ya da Backspace: son kontrol noktası. İlk bitiren kazanır. |
| **Çöken Zemin** | (−500, 300, 400), oyuncu sayısına göre 13×13–25×25 hücre, hücre 8 m | Geçtiğin hücre 2 sn sonra çöker; aynı hücrede 3 sn beklemek de çökmeyi başlatır. 35. saniyeden itibaren her 8 sn'de bir dış halka 4 sn uyarı vererek çöker; ortada en az 5×5 alan kalır. Başlangıçlar oyunculara eşit dağıtılır. Zeminde kalan son araç kazanır; süre sonunda birden fazla kişi kalırsa veya herkes düşerse puansız beraberlik olur. |
| **Sayı Kapmaca** | (−500, 300, −100), 10×10 hücre, hücre 5 m | Her 10 sn: 4,5 sn boyunca ekranda ve hücrelerde 1-2-3-4 rastgele yanıp söner; sonra bir sayı seçilir ve 4 sn gösterilir, hücrelerdeki sayılar sabitlenir; o sayı yazmayan hücreler 1,5 sn yanıp sönüp yok olur, üstündekiler düşer. Düşen hücreler bir sonraki seçimde geri gelir; seçilen sayıya sahip hücre sayısı her seferinde azalır (40 → 34 → ... → 2). Son kalan kazanır. |

Gökyüzündeki arenalar kodla kurulur (`Modes/Party`); Blender modelleri `Assets/_Game/Art/Party/<Anahtar>.fbx` olarak gelince
**Car Party → Add Party Modes** onları düz şekillerin yerine takar (çarpışma kutuları aynı kalır).

## Tek oyuncu ve botlar
Ana menü → **TEK OYUNCU**: kimsenin katılamadığı yerel bir oda 3 botla açılır; mod seç, **Maçı Başlat** (hazır olmak gerekmez).
Oda panelinde **+ Bot Ekle / − Bot Çıkar** (online odalarda da boş yerleri botlarla doldurur; dolu odaya gerçek oyuncu
gelince bir bot yer açar). Botlar host'ta sürülür (`BotDriver`): her mod bota hedef verir (`GameMode.GetBotGoal`) —
sumo/taç kapmada rakibe çarpar, futbolda topun arkasına geçip kaleye sürer, yarışta kapıları takip eder, bombada
kaçar/kovalar, hırsız-polis'te çanta → sığınak / hırsız kovalama. Şehirde sokak işaretçilerinden kurulan yol grafiğiyle
(`BotNavGraph`) binaların etrafından dolaşırlar.

## Oda sistemi
| Özellik | Nasıl |
|---|---|
| Menü | Playground'da **Esc** ile açılır/kapanır. Odadayken Esc oda panelini gizler/gösterir, maçta duraklatma menüsünü açar. |
| Oda kurma | Menü → **Oda Kur** → ad + herkese açık/gizli seç. Host aynı zamanda oyuncudur. |
| Oda listesi | Menü → **Odalar** → herkese açık, dolu olmayan ve maçta olmayan odalar listelenir. |
| Kodla katılma | Her odanın 6 haneli kodu var (oda panelinde, **Kopyala** ile). Gizli odalara sadece kodla/davetle girilir. |
| Steam daveti | Odada **Davet Et** → Steam overlay. |
| Arkadaş listesinden katılma | Oyun açıkken Steam'de **Spacewar** oynuyor görünürsün. Odadayken arkadaşın Steam arkadaş listesinde sana sağ tıklayıp **Oyuna Katıl** diyebilir (maç sürerken kapalıdır). Arkadaşının da Car Party'yi açmış olması gerekir; kapalıysa Steam gerçek Spacewar'ı başlatır (App 480 kısıtı). |
| Araba / renk | Menü → **Garaj** veya oda panelinde **Arabanı Seç**: 8 model, 8 renk (+ Otomatik = slot rengi). Seçim kaydedilir. Her modelin kendi sürüşü ve motor sesi var (aşağıda). |
| Hazır / Başlat | Herkes **R** (veya gamepad Y) ile hazır olur, host **F1** / **Maçı Başlat** ile açar. |
| Oyuncu atma | Host oda panelinde **At** butonu. |
| Ayrılma | Oda panelinde **Odadan Ayrıl** veya maçta **Esc → Odadan Ayrıl**. Host ayrılırsa oda kapanır. |

Odaya katılma kuralları (host doğrular): oda dolu değil (4), oyun sürümü aynı, maç devam etmiyor.
Maç sırasında oda Steam'de "katılınamaz" olarak işaretlenir ve listeden düşer.

> App 480 tüm Steamworks geliştiricileriyle paylaşılır; bizim odalarımız `cp_game=carparty` ve sürüm etiketiyle filtrelenir.

## Arabalar
Gaz tepkisi yaklaşık 0,12 saniyede tam güce ulaşır; direksiyon ve tekerlek dönüşleri daha çeviktir. Gazda burun kalkar, frende dalar, virajda gövde dışa yatar; model farkları korunur. Tekerleklerin görsel dönüşü %20 hızlandırılmıştır. **Space + direksiyon** ile arka lastikler kayma eşiğini aşar; el frenini bırakınca tutuş 0,65 saniyede geri gelir. Kontra direksiyonla kaymayı toparlayabilirsin.

Fizik Muavin Sim'den gelir (`Cars/Physics`: kayma tabanlı lastikler, alt adımlı lastik çözücü, süspansiyon,
diferansiyel, ABS/ASR). Her model temel arabaya göre farklı sürülür ve farklı ses çıkarır
(`CarModelLibrary` → `tuning`; değerler `PrototypeBuilder.TuningFor`, **Car Party → Rebuild Cars** ile yazılır).

| Model | Karakter | Motor sesi |
|---|---|---|
| Sedan | Dengeli dört çeker | Dört silindir |
| Spor Sedan | Güçlü, arkadan itişli, kuyruk kayar | Sıra altı |
| Hatchback | Hafif, önden çekişli, keskin döner | Tiz, cızırtılı dört |
| Formula | En hızlı, yere basar; hafif, çarpınca uçar | Yüksek devirli yarış motoru |
| Fütüristik | Elektrikli, anında tork, en güçlü boost | Elektrik motoru vınlaması |
| SUV | Ağır, güçlü, yumuşak süspansiyon | Kalın V8 |
| Kamyonet | Arkadan itişli, ağır, drift sever | Dizel |
| Van | En ağırı: sumo tankı, yavaş döner | Dizel |

Ağır araba çarptığında daha sert iter, kendisi daha az savrulur.

Lastik sesi Muavin Sim'den (`Audio/TireSoundMixer`, `TireAudioSynth`): üç dikişsiz döngü (scrub → squeal → skid),
lastiğin tutuş sınırını ne kadar aştığına göre birbirine geçer; perde sürtünme hızıyla, ses yük ve kayan teker
sayısıyla değişir, tutuş birden kopunca kısa bir "cık" çalar. Arabayı süren makinede gerçek lastik değerleri,
diğer makinelerde görünen hareketten tahmin kullanılır. Sesler açılışta arka planda üretilir.

Basit otomatik şanzıman (`Cars/Gearbox.cs`): vites ve devir hızdan çıkar, motor sesi her viteste yükselip vites
atınca düşer. Geçiş süresi modele göre değişir: Formula 0,25 s · Spor Sedan 0,45 · Hatchback 0,55 · Sedan 0,7 ·
SUV 0,9 · Kamyonet 1,05 · Van 1,2; Fütüristik tek vitesli elektriklidir.

Gövde yatışı: süspansiyonun yatışına ek olarak gövde virajda dışa yatar, frende burnunu kırar. Yük araçları
(SUV, Kamyonet, Van) en çok, Formula neredeyse hiç yatmaz (`bodyRollPerG`, `bodyPitchPerG`, `antiRollScale`).

## Oynanış
| | Klavye | Gamepad |
|---|---|---|
| Gaz / Fren-Geri | W / S veya ↑ / ↓ | RT / LT |
| Direksiyon | A / D veya ← / → | Sol çubuk |
| El freni (drift) | Space / Sağ Ctrl | B veya RB |
| Boost | Shift | A |
| Başa / son kapıya dön | Backspace | Select |
| Güçlendirici ileri / geri (Savaş Yarışı) | F veya sol tık / G veya sağ tık | X / LB |
| Hazır | R | Y |

## Test etme
- **Steam ile:** İki farklı bilgisayar ve **iki farklı Steam hesabı** gerekir (aynı hesap kendi odasına katılamaz).
- **Steam olmadan (tek bilgisayar):** Window → Multiplayer → **Multiplayer Play Mode** ile sanal oyuncu aç.
  Ana editörde menü → **Yerel → Yerel Oda Aç**, sanal oyuncuda **Yerel Odaya Katıl** (127.0.0.1, port 7790).
- **PlayMode testleri:** Window → General → Test Runner → PlayMode → Run All (araba fiziği, oda akışı, Playground, her mini oyun).
- **İki süreçli duman testi:** Windows build'ini iki kez başlat:
  `CarParty.exe -batchmode -nographics -nosteam -smoketest host` ve aynısı `client` ile (`-smokemode football` ile futbol).
  Sürüş tepkisi, ışınlama, çarpışma, top vuruşu ve araba seçimi iki tarafta kontrol edilir; sonuç `[Smoke] PASS/FAIL` log satırları.

## Mimari
```
Assets/_Game/
  Scripts/Runtime/
    Networking/
      SteamBootstrap            Steam API başlatma (App 480) ve callback döngüsü (-nosteam ile kapatılır)
      SteamNetworkingTransport  NGO transport'u: Steam Networking Sockets P2P (relay, port açmaya gerek yok)
      SteamLobbyService         Steam lobileri: kur, listele, kodla bul, katıl, ayrıl, davet, rich presence
      SessionManager            Oda yaşam döngüsü: kur/katıl/ayrıl, bağlantı onayı, atma, yerel test modu
      NetworkBootstrapper       Kalıcı NetworkRoot prefab'ını bir kez oluşturur
      NetworkProp               Paylaşılan fizik objesi (kasa, duba, park halindeki araba, top): host simüle eder
      OfflineOnly               Online oturum başlayınca offline arabayı kaldırır
    Players/
      NetworkPlayer             Ağ oyuncusu: isim, slot, renk/model, hazır, skor, rozet, ışınlama ve efekt RPC'leri
      NameTag, PlayerProfile    Araba üstü isim etiketi; kayıtlı araba/renk seçimi
    Core/GameManager            Host otoriteli maç döngüsü ve mod seçimi: Oda → Geri sayım → Tur → Tur sonu → Şampiyon
    Modes/                      GameMode + Sumo, KingOfTheHill, Football, Race, Bomb (kurallar host'ta)
    Modes/Party/                Bayrak kapma, Dyno, Labirent, Akrobasi yarışı, Çöken zemin, Sayı kapmaca; arenaları kodla
                                (ArenaKit, StuntTrack), ortak ağ durumu PartyModeNet, modeller PartyArt
    Cars/
      CarController             Raycast süspansiyonlu arcade fizik (sahibinin makinesinde simüle edilir)
      CarInput, LocalCarDriver  Yerel kontroller; offline sürüş
      CarVisuals, CarModelLibrary  Kenney gövdeleri, gövde şeridini oyuncu rengine boyama
    Audio/                      Kodla sentezlenen sesler (SoundBank), motor/drift/boost (CarAudio), maç sesleri
    Fx/CarFx                    Boost alevi, drift izi ve dumanı, çarpışma kıvılcımı, patlama
    Cameras/                    ChaseCamera (Playground), SharedCamera (SumoArena), CameraShake
    UI/GameUI                   UI Toolkit: menü, garaj, oda paneli, duraklatma, HUD, skor tablosu
    Dev/SmokeTest               İki süreçli çok oyunculu duman testi
  Prefabs/Network/NetworkRoot   NetworkManager + transport'lar + Steam + SessionManager
  Scripts/Editor/PrototypeBuilder   Prefab'ları, arabaları ve sahneleri üretir (Car Party → Rebuild Everything From Scratch)
  Art/Lobby/                        Oda lobisi (Blender'da, ArtSource/Lobby); Car Party → Update Playground From Models
  Art/Tracks/                       Yarış pistleri (Blender'da, ArtSource/Tracks); Car Party → Update Playground From Models
                                    ile sahneye kurulur. Pist değişince ArtSource/Tracks/_build/export_path.py ile
                                    <Pist>.path.json (botların orta çizgisi) yeniden üretilmeli.
  Tests/PlayMode/                   Fizik, oda akışı, Playground ve mod testleri
```

**Ağ modeli:** Her oyuncu **kendi arabasını kendi makinesinde simüle eder** (girdi gecikmesi yok); NetworkTransform
sahip otoritesiyle konumu yayınlar, diğer makinelerde araba Rigidbody üzerinden hareket eden kinematik bir vekildir
(çarpışmalarda hız aktarır). Kurallar host'ta: girdi kilidi, elenme, skor, rozetler NetworkVariable; ışınlamalar sahibine
RPC ile gider. Çarpışmayı darbe alan oyuncunun makinesi hisseder ve efekti herkese RPC ile oynatır.
Kasa/duba/top gibi objeleri host simüle eder; istemcinin arabası (tekerlek altındaki tampon collider'lar dahil) bunların
vekillerinin içinden geçer ve dokunduğunu kendi güncel görüşüyle host'a bildirir (`PushPropRpc`); host gerçek objeye o
vuruşu uygular. Host'taki istemci araba kopyası objelere hiç değmez, böylece vuruş iki kez ya da eski konumdan sayılmaz.

### Yeni mini oyun eklemek
1. `GameMode`'dan türeyen bir sınıf yaz (`DisplayName`, `IsRoundOver`, `EndRound` zorunlu; `Status`,
   `DescribeForPlayer`, `OnRespawnRequested` isteğe bağlı). Kurallar host'ta çalışır; oyunculara etki için
   `NetworkPlayer.SetInWorld / Teleport / SetScore / SetBadge / SetModeValue / SetTeamColor` kullan.
2. `PrototypeBuilder.Playground` içinde `AddMode<YeniMod>(systems, spawnlar, ayarlar...)` ile ekle ve Car Party → Rebuild Everything From Scratch çalıştır.

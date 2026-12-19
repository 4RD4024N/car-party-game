# Car Party Game

Arabalarla oynanan, Steam üzerinden online çok oyunculu bir parti oyunu (en fazla 8 oyuncu, 23 mini oyun; boş yerleri
botlar doldurabilir).

## Teknik
- **Motor:** Unity 6000.3.10f1 (Unity 6.3 LTS)
- **Render:** Universal Render Pipeline (URP 17.3)
- **Ağ:** Netcode for GameObjects 2.13 + Steamworks.NET (Steam lobileri + Steam Networking Sockets P2P)
- **Steam App ID:** `480` (Spacewar, Valve'ın herkese açık test uygulaması) — kendi App ID alınınca `steam_appid.txt` ve `SteamBootstrap.AppId` güncellenmeli.
- **Girdi:** Input System 1.18
- **Arayüz:** UI Toolkit (kodla kurulur, `Assets/_Game/UI/CarParty.uss` ile stillenir)
- **Arabalar:** [Kenney Car Kit](https://kenney.nl/assets/car-kit) (CC0) — `Assets/_Game/Art/CarKit`; Blender'da
  modellenen gerçek arabalar — `Assets/_Game/Art/RealCars`
- **Arayüz fontu:** [Barlow](https://github.com/jpt/barlow) (Barlow ve Barlow Condensed, SIL OFL 1.1) — `Assets/_Game/UI/Fonts`
- **Emote simgeleri:** [Twemoji](https://github.com/jdecked/twemoji) (CC-BY 4.0, Twitter, Inc. ve katkıda bulunanlar) —
  `Assets/_Game/UI/Resources/Emotes`

## Görsel dil
Harita, model, materyal ve arayüz yapmadan önce [görsel kural setini](docs/ART_DIRECTION.md) oku. Yapay zekâ ajanları için giriş: [AGENTS.md](AGENTS.md).

Harita kurarken ya da yenilerken [harita yapma yolunu](docs/MAP_WORKFLOW.md) izle. Harita ya da pist zemini yaparken [zemin algılama kuralına](docs/SURFACES.md) uy.

## Araba ve modifiye parçası yapmak
Yol, kurallar, bütçe ve görülmüş hatalar **car-workshop** skill'indedir: [.claude/skills/car-workshop/SKILL.md](.claude/skills/car-workshop/SKILL.md),
parçalar için [modifiye.md](.claude/skills/car-workshop/references/modifiye.md). `.claude` gizli klasördür: Finder'da **Cmd+Shift+.**, Windows'ta
"gizli öğeler" ile görünür. Claude Code ve Codex onu depo klasöründe açılan **yeni** oturumda kendiliğinden bulur (`/car-workshop`).

## Kurulum
1. Git LFS kurulu olmalı: `git lfs install`
2. Repoyu klonla: `git clone https://github.com/4RD4024N/car-party-game.git`
3. Unity Hub → **Add project from disk** → klonlanan klasörü seç (Unity 6000.3.10f1).
4. **Steam açık ve giriş yapılmış olmalı** (Steam odaları için).
5. **Car Party → Get Ready To Play** (Playground'u açar, bakımı yapar) ve Play'e bas.

Oyun açılırken ~3,5 sn'lik bir intro oynar (`UI/IntroSequence`): arabalar Grand Prix'nin start düzlüğünde kameranın
önünden geçer, logo belirir; herhangi bir tuş geçer. Testlerde ve `-batchmode`'da oynamaz.

**Playground** ana sahnedir: açılınca direkt sürersin (rampalar, devrilen kasalar, slalom dubaları, park halindeki arabalar).
**Esc** ile ana menü açılır: **Antrenman**, **Online Oyna** (oda kur, odalar listesi, kodla katıl, yerel test),
**Serbest Sürüş**, **Garaj** (araba modeli ve renk), **Ayarlar** (ses, devir sınırı sesi, tam ekran) ve **Çıkış**.
Odaya girince (kuran da katılan da) herkes **Parti Meydanı** lobisine gelir (Playground'un güneyi, z ≈ −600):
meydan ve CAR PARTY tabelası, havuz (atlama rampalı), köprülü 8 şeklinde mini pist, rampa parkı (kase, quarter-pipe),
toplu mini saha ve mini sumo halkası. Maç bitince de buraya dönülür; host mini oyunları seçip maçı başlatır.

`Assets/_Game/Scenes/Arenas/SumoArena.unity` sadece Sumo platformundan oluşan, menüsü hep açık olan sade arenadır
(Sumo ve Taç Kapma).

**Build:** Car Party → **Build Windows** (`Builds/Windows/CarParty.exe`, `steam_appid.txt` yanına kopyalanır).

## Kamera ve izleyici modu
**C**: Takip → Uzak takip → Kaput → Arena kameraları arasında geçiş. Mouse’u hareket ettirerek oynarken veya izlerken doğrudan etrafa bak; 1,5 saniye hareket ettirmezsen kamera yumuşakça öne döner. Oyun sırasında imleç kilitlenir; menü açılınca veya pencere odağını kaybedince serbest kalır. Arena kamerası yaşayan arabaları birlikte gösterir.

Takip, uzak takip ve kaput kamerasında ileri hız arttıkça FOV yavaşça 60° → 68° genişler (36 km/h’den sonra başlar, 234 km/h’de maksimum); yavaşlarken daralır. Takip kameraları dönüş ve ivmeye yumuşak gecikmeyle tepki verir; gaz/ivme kamerayı en fazla 0,65 m geriye iter; fren ve geri vites 0,3 m öne çeker. Yüksek hızda mikro titreşim, ani frende ve çarpmada yönlü sarsıntı uygulanır; kaput modunda sarsıntı daha hafiftir. Arena kamerası sabit FOV kullanır.

Minigamede elenince otomatik olarak yaşayan bir oyuncuyu (botlar dahil) izlersin. **Q/E** önceki/sonraki oyuncuya geçer; izlenen oyuncu elenir veya ayrılırsa kamera başka birine geçer. Kimse kalmazsa son görüntü korunur. Yeniden doğunca veya yeni tur başlayınca kamera kendi arabana döner. Menü açıkken kamera kontrolleri durur.

## Mini oyunlar
Host oda panelindeki **MİNİ OYUNLAR** listesinden maça girecek modları açıp kapatır. Her tur açık modlardan biri
oynanır: hepsi karışık sırayla birer kez, sonra yeni bir karışık sıra (iki ya da daha çok mod açıkken aynı mod üst üste
gelmez). Turu kazanan **3**, ikinci **2**, üçüncü **1** puan alır (turun sonuncusu hiç almaz; takımlı modlarda kazanan takımın herkesi 3 alır, beraberlik puansızdır). İlk **12 puana** ulaşan şampiyon olur (oda ayarı: 3–30).

### Mutatörler
Oda ayarı **MUTATÖR TURLARI** (Kapalı / Ara sıra / Her tur) açıksa tura bir değişiklik gelir (aynısı üst üste gelmez; finalde, Drift Kralı'nda ve Dyno'da hiç gelmez). Mod kartına sarı bir levha olarak çakılır, 3-2-1 boyunca sayının altında büyük afişte kalır, tur boyunca da sürenin altında küçük bir etiket olarak durur. **Herkes aynı araba**, **Drift fiziği**, **Sınırsız boost**, **Ay yerçekimi** (yerçekimi %40), **Buz pisti** (lastik tutuşu %45), **Turbo motor** (güç 1,5 kat, son hız ~1,3 kat), **Ters direksiyon** (sadece oyuncularda, botlarda değil), **Çarpışan arabalar** (araba araba çarpışmaları lastik top gibi seker: vurulan, çarpanın hızından fazlasıyla fırlar).

### Tur arası oylama ve intikam
Oda ayarı **TUR ARASI OYLAMA** (Kapalı / Sadece mod / Mod + intikam; varsayılan Mod + intikam). Tur sonunda 5 sn: herkes karışık listedeki sıradaki modlardan üçü arasından **1 / 2 / 3** (gamepad X / Y / B) ile oy verir, herkes oy verince erken kapanır; beraberlikte kura. Maçta en geride olan oyuncu mod yerine üç mutatörden birini seçer ve o mutatör sıradaki tura gelir (**MUTATÖR TURLARI** kapalı olsa da; finalde gelmez, Drift Kralı ve Dyno'da mutatör alan ilk tura kalır). Botlar da oy verir. Tek mod açıkken ya da final öncesinde mod oylaması yoktur.

### Elenenlerin drone'u
Oda ayarı **ELENENLERİN DRONE'U** (varsayılan açık). Sumo, Bomba, Derby, Çöken Zemin, Sayı Kapmaca ve Tron'da elenen oyuncu ve finali izleyenler turun üstünde drone uçurur. Drone izlenen arabayla birlikte gider: **Q/E** (gamepad LB/RB) hedef seç, **F / sol tık** (gamepad X) bırak; halka kendiliğinden arabanın 1,1 sn sonra olacağı yere kayar, **WASD** yalnızca nişanı kaydırır, mouse kamerayı çevirir (takip edilecek araba yoksa serbest uçuş). Yerdeki halka düşeceği yeri gösterir, 1,1 sn sonra iner, drone başına 6 sn'de bir. Sumo, Derby, Sayı Kapmaca ve Tron'da lastik (çarptığı arabaları savurur), Bomba'da yağ (9 sn yerde kalır, üstünden geçeni döndürür), Çöken Zemin'de çatlatma (artı şeklinde 5 hücre 1 sn'de çöker). Drone'un vurduğu araba 6 sn içinde elenirse drone'u uçuran +1 maç puanı alır (turda en fazla 1; takımlı turlarda ve finalde puan yok). Elenen botlar da uçar.

### Lidere taç
Maçta puanda tek başına önde olan oyuncunun arabasının üstünde tur boyunca taç döner (Kral Arabası'nda ve finalde yok). Sumo, Bomba, Derby, Çöken Zemin, Sayı Kapmaca ve Tron'da lideri 6 sn içinde son çarpan araba, lider elenirse +1 maç puanı alır (turda bir kez; takımlı turlarda ve finalde yok). Akışta "lideri düşürdü" yazar.

### XP bahsi
Aynı modlarda elenen ya da finali izleyen oyuncu, izlediği arabaya kendi XP'sini yatırır: **X** (gamepad B) miktarı değiştirir (25 / 50 / 100 / 250 / 500), **V** (gamepad A) yatırır (turda bir kez, en az iki araba oyundayken). Yalnız bu seviyede kazanılmış XP yatırılabilir, bahis kaybedilse de seviye düşmez ve açılan bir şey kilitlenmez. Oran, oyunda kalan arabaların geçmişinden çıkar (`GameManager.Bets.cs`): tur galibiyet oranı (ağırlık 0,7) ve maç galibiyet oranı (0,3), az oynamış oyuncuda yeni gelen ortalamasına çekilir, her seviye %1 ekler; hedefin payı ne kadar küçükse oran o kadar yüksek (x1,2–x12, %10 pay kesilir). Takımlı turda oran takımın payından hesaplanır, erken bahiste rakip çok olduğu için oran yüksektir. Bilen yatırdığı × (oran − 1) XP kazanır, bilemeyen yatırdığını kaybeder; kimsenin kazanmadığı turda kimse kaybetmez. Her oyuncunun kaydı kendi bilgisayarından odaya gönderilir (`NetworkPlayer.Record`), botların kaydı boştur.

### Kurallar ve rekorlar
**Tab** basılı tutulunca maç tablosunun altında turun modu, kuralların tamamı, varsa rolün (polis, kırmızı takım, bomba sende...) ve özel tuşlar görünür. Drift, Dyno, Yarış (her pistte en iyi tur) ve Park Ustası'nda rekor tutulur; mod kartında kendi rekorun ve Steam arkadaşların arasındaki en iyi skor yazar. Rekorlar Steam leaderboard'larına yüklenir (`Networking/SteamLeaderboards.cs`, Valve barındırır, ücretsiz); kendi App ID'miz gelene kadar (480'de) kapalı.

### Seviye ve kilitler
Her oynanan tur, kazanılan puan, biten maç, şampiyonluk, ünvan ve yeni rekor XP verir (`Players/Progression`, bu bilgisayarda saklanır; botlara karşı oynanan maçlar da sayılır). Seviyeler garajda araba ve boya açar: Spor Sedan (2), Mercedes W124 (3), siyah/beyaz boya (4), L300 (5), Charger (6), Delta Integrale (8), Formula (10), Fütüristik (12), Countach (15), altın boya (20). Kilitli olanlar garajda görünür ama seçilemez. Maç sonunda bir podyum töreni oynar: önce kalabalık sahneye dizilir, 3. ve 2. sırayla basamağa iner, davul sesinin ardından şampiyon konfeti, havai fişek ve kupayla gelir (`UI/PodiumStage*.cs`). Sonuç paneli 8. saniyede gelir; XP çubuğu orada dolar ve açılanlar gösterilir. Editörde: **Car Party → Debug → Progression → Unlock Everything / Reset To Level 1**. Tur süresi moda göre 75 sn (Dyno) ile 5 dk (Sayı Kapmaca) arasındadır.

Takımlı modlarda takımlar oda ayarındaki boyutlara göre slotlara eşit yayılarak kurulur (aşağıdaki **Oyun ayarları**).

| Mod | Nerede | Kural |
|---|---|---|
| **Sumo** | Kuzey duvarının ötesindeki havada duran platform (her tur 6 adadan biri) | Rakiplerini platformdan it, ayakta kalan son araba turu alır. Oda ayarından **Takım Sumo** açılırsa Kırmızı–Mavi oynanır, son ayakta kalan takım kazanır. Tur boyunca zemin de oynar: yerden yükselen tümsekler ve ortada dönen bir çubuk; son 20 sn ani ölüm (rüzgar, kaya, tümsek, çubuk arka arkaya). |
| **Taç Kapma** | 4 harita: sirk, pasta, satranç parkı, deniz feneri (Playground'da Sumo platformu) | Halkada **tek başına** kal; 15 saniyeyi ilk dolduran (ya da süre bitince en çok kalan) kazanır. Düşen 1,5 sn sonra geri gelir. Haritalarda halka 20 sn'de bir başka noktaya taşınır; gideceği yer 3 sn önce yanıp sönen yeşil halkayla gösterilir (`KingOfTheHillMode.Ring.cs`). Biriken süre kalır. |
| **Futbol** | Güney duvarının ötesindeki duvarlı saha | KIRMIZI ve MAVİ takımlar (arabalar takım rengine boyanır). Bu turda arabalar daha çevik: daha hızlı döner ve kalkar (`CarHandling.Football`). Topu rakibin rengindeki kaleye sok; ilk gol turu kazandırır. Son 60 sn'de kale ağızları yavaşça daralır (%60'a kadar), son 45 sn'de ikinci top sahaya girer. Boost'lu bir çarpmayla hızlanan top alev alır: dokunduğu ilk rakip arabayı savurur. |
| **Yarış** | Her tur 3 pistten biri (aynısı üst üste gelmez), 1 tur, 4 dk: **Kartal Geçidi** (dağ, ~3,4 km, x ≈ −1500), **Anadolu Grand Prix** (~3,2 km, z ≈ 1400), **Ege Sahil Yolu** (~2,8 km, z ≈ −1500) | Kapılardan sırayla geç (sıradaki kapı sarı yanar; iki direğin arasından geçmek yeter). Takılırsan **Backspace** → son kapı. Botlar pistin orta çizgisini izler, 8 sn ilerleyemezse son kapıya döner. |
| **Bomba** | Playground'un ortası | Bomba kimdeyse ismi üstünde yazar; başka arabaya **yaklaşarak/çarparak** geçir. Fitil 28-38 sn; bombacının arabası daha çevik (daha çok yol tutuşu, keskin dönüş). Süre bitince bombacı patlar ve elenir, son kalan kazanır. 6+ oyuncuda iki bomba dolaşır. Bombacı **H** (korna) ile bombayı 14 m içinde, önündeki arabaya fırlatır (4 sn'de bir). |
| **Savaş Yarışı** | Yarışla aynı pistler (Blur tarzı) | Yolda sıra sıra güçlendirici kutuları var; içinden geçen alır (aynı anda bir tane, arabanın üstünde yazar). **F** ileri, **G** geri kullanır. Roket (düz), Güdümlü (öndekine kilitlenir), Taramalı (2,5 sn otomatik nişan), Mayın ve Yağ (arkaya bırakılır), Şok (etraftakileri savurur), Nitro (anlık hız + dolu boost), Kalkan (6 sn koruma), EMP (öndekinin sağ ve sol dönüşünü 4 sn yer değiştirir, klavyede de gamepad'de de; gaz ve fren aynı kalır). Kutuların ~%30'u **?** çıkar: içinden ne çıkacağı alınınca belli olur. Geride kalana güçlü güçlendirici çıkma şansı artar. Alınan kutu 8 sn sonra başka bir güçlendiriciyle geri gelir. Kurallar yarışla aynı: kapılardan geçip ilk bitiren kazanır. Botlar da toplar ve kullanır. |
| **Hırsız Polis** | Playground'un doğusundaki şehir (x ≈ 700) | Oyuncuların bir kısmı (oda ayarı; varsayılan yarısı, aşağı yuvarlanır) polis arabasında (lacivert, tepe lambası, siren), diğerleri hırsız; takımlar her tur döner. Herkes aynı anda çıkar (polis beklemesi yok); araçların üstünde isim yazmaz. Hırsızlar altın çantaları toplayıp (en fazla 3) sığınağa ya da yeşil kaçış noktalarına götürür; hırsız başına 3 çanta kasaya girerse hırsızlar kazanır. Polis hırsıza **en az 6 m/s ile vurursa** tutuklar (yanında durmak ya da sürtünmek saymaz): çantalar düşer, hırsız 6 sn sonra sığınaktan döner. Dereye, kanala ya da denize düşen araba en yakın sokağa geri konur. Hırsız başına 2 tutuklama ya da 3 dakika dolarsa polisler kazanır. Polisler her 10 sn'de bir, 3 sn boyunca arabalarının üstünde her hırsızı gösteren kırmızı bir ok ve mesafesini görür (NFS Underground 2 gibi). Backspace: en yakın sokağa (hırsız çantalarını kaybeder). Eşyalar korna tuşunda (**H** / LB): polis arkasına dikenli şerit bırakır (turda 2, her tutuklamada +1; üstünden geçen hırsız 5 sn topallar), hırsız boya bombası atar (turda 1, her kasaya giren çantada +1; 9 m içindeki polislerin kontrolleri 3 sn ters döner, radarları kapanır). |
| **Bayrak Kapma** | Gökyüzünde duvarlı arena (0, 300, 1000) | KIRMIZI ve MAVİ takımlar. Rakibin bayrağının üstünden geçerek kap, kendi bayrağın üssündeyken kendi üssüne getir. Taşıyana rakip **çarparsa** bayrak düşer; sahibi üstünden geçerse eve döner, 12 sn yerde kalırsa kendiliğinden döner. 3 bayrak ya da süre sonunda çok olan kazanır. Bayrağı taşıyan boost kullanamaz; takım arkadaşına dokunarak pas verir. |
| **Dyno** | Dyno atölyesi (0, 300, 400) | Arabalar yan yana merdanelerde, ortak kamera ve LED dev ekran. Ekrana sırayla **W A S D** gelir: doğru tuş devri ve gücü artırır (seri bonusu), her 5 doğru tuştan sonra gelen **SPACE** vites büyütür (6 vites). Yanlış tuş ya da geç kalmak bir hak götürür ve güç düşürür; 3 hata = **hararet**: anlık güç 0'a, vites 1'e iner, motor 2,2 sn soğur, sonra koşu sürer. Tuşlar gittikçe hızlanır. 75 sn sonunda en yüksek **rekor HP** kazanır. |
| **Labirent** | (−500, 300, −600) | Her tur yeni labirent, sisli, sabit yükseklikte tepeden kamera (C ile değişmez); duvarlar kameradan yüksek, yan koridor görünmez. Labirent 8 kapalı bölgeden oluşur: hepsi aynı labirentin döndürülmüş/aynalanmış kopyası, her birinin ortada kendi başlangıcı ve dışarıda kendi çıkışı var (8 çıkış). Her oyuncu kendi bölgesinde, kimse kimseyi takip edemez, tüm yollar eşit uzunlukta. İlk çıkan kazanır. Her oyuncu turda bir kez **H** (korna) ile önündeki iç duvarı kırabilir; kırık, herkesin kopyasında açılır. |
| **Akrobasi Yarışı** | Gökyüzü pistleri (x ≈ 1500/2400/3300, y 300) | GTA stunt yarışı / Fall Guys tarzı: duvar sürüşleri, takla atan döngüler, eğimli virajlar, spiral kule, boşluk üstünden atlamalar, dönen engeller. Her tur 3 haritadan biri. Pist yüzeyleri "manyetik": hızlıysan duvarda ve döngüde yapışırsın. Düşersen ya da Backspace: son kontrol noktası. İlk bitiren kazanır. |
| **Çöken Zemin** | (−500, 300, 400), oyuncu sayısına göre 13×13–25×25 hücre, hücre 8 m | Geçtiğin hücre 2 sn sonra çöker; aynı hücrede 3 sn beklemek de çökmeyi başlatır. 35. saniyeden itibaren her 8 sn'de bir dış halka 4 sn uyarı vererek çöker; ortada en az 5×5 alan kalır. Başlangıçlar oyunculara eşit dağıtılır. Zeminde kalan son araç kazanır; süre sonunda birden fazla kişi kalırsa veya herkes düşerse puansız beraberlik olur. Hücrelerin %8'i parlayan halkalı **fırlatıcı**: üstüne çıkan rastgele uzak bir sağlam hücreye atılır, fırlatıcı çöker. |
| **Sayı Kapmaca** | (−500, 300, −100), 10×10 hücre, hücre 5 m | Her 10 sn: 4,5 sn boyunca ekranda ve hücrelerde 1-2-3-4 rastgele yanıp söner; sonra bir sayı seçilir ve 4 sn gösterilir, hücrelerdeki sayılar sabitlenir; o sayı yazmayan hücreler 1,5 sn yanıp sönüp yok olur, üstündekiler düşer. Düşen hücreler bir sonraki seçimde geri gelir; seçilen sayıya sahip hücre sayısı her seferinde azalır (40 → 34 → ... → 2). Son kalan kazanır. |
| **Demolition Derby** | Duvarlı toprak çanak (−1200, 300, 1200) | Herkesin 100 canı var (arabanın üstünde ve HUD'da). Çarpılan araba, çarpanın hızı kadar can kaybeder (tek darbe en fazla 45); çarpan da darbenin dörtte birini yer. Burun kapıdan sağlamdır, duvarlar hasar vermez. Canı biten patlar ve elenir. Son ayakta kalan kazanır; süre bitince en çok canı kalan(lar) kazanır. 60. ve 105. saniyede çanağın ortasına tamir kiti düşer (15 sn kalır, her bölgeye +45). Burundan vuruş puanı 1,5 kat sayar. |
| **Kral Arabası** | Çitli, duvarlı avlu (−2400, 300, 1300) | KIRMIZI ve MAVİ takımların birer **kralı** var: taçlı araba, her tur başka biri. Krallar avlunun iki ucundaki kalelerinde başlar. Karşı takımın kralına dokunan araba turu takımına kazandırır; geri kalanlar kendi kralını korur, ötekini avlar. Süre bitince iki kral da serbestse kimse puan almaz. |
| **Mayın Tarlası** | Duvarlı uzun toprak şerit (−2800, 300, 0), 8×100 kare, kare 5 m | Karelerin ~%30'unun altında mayın var. Mayına basan geri ve yukarı fırlar, 1,2 sn stop eder; mayın harcanır, krateri herkese görünür. Güvenle geçilen kareler teker iziyle işaretlenir, arkadakiler öndekinin yolunu izler. Her zaman geçilebilir bir yol vardır. Bitişe ilk giren kazanır; ardından tur en fazla 20 sn daha sürer. Kimse bitiremezse en ileri giden kazanır. |
| **Gece Avı** | Sisli, lanetli köy (−1400, 300, 0) | Saklananlar köye dağılır; **yaratıklar** (oda ayarı; varsayılan her 4 oyuncuya 1) 12 sn sonra şapelden salınır ve dokundukları saklananı yakalar. Karanlıkta far olmadan uzak görülmez ama far yeri belli eder. Gaz, hız, boost ve korna ses çıkarır; yaratıklar ekranda gürültünün yakınında bir halka görür. **Alt** egzozu kapatır: neredeyse sessiz ama 40 km/s sınırı var ve süresi kısıtlı (oda ayarı; varsayılan 10 sn, 20 sn'de dolar). Süre bitince serbest kalan saklananlar, herkes yakalanırsa yaratıklar kazanır. İsimler görünmez. |
| **Park Ustası** | Büyük otopark (−1200, 300, 2400) | Her 30 sn'lik dönemde yaklaşık her iki oyuncuya bir boş park yeri yanar. Yerin içinde, düz ve 1 sn durarak ilk park eden yeri ve puanını alır; düz ve ortada park eden +1, geri geri park eden +1 daha alır. Kapılan yer diğerlerine kaybedilir: it, çal ya da sonrakine yarış. 4 sn arayla yeni yerler yanar; tur sonunda en çok puanı olan kazanır. |
| **Trafikte Saklambaç** | Gökyüzündeki büyük şehir (0, 300, −2000) | Prop hunt, ama herkes araba: kaçaklar aynı model ve renklerdeki onlarca bilgisayar arabasının arasına karışır, isimler görünmez. **Polisler** (oda ayarı; varsayılan her 3 oyuncuya 1) 15 sn sonra çıkar ve dokundukları kaçağı yakalar; masum bir arabaya çarpan polis 4 sn ceza yer. 10 km/s altında ya da aynı yerde 5 sn kalan kaçak, hareket edene kadar polislere duvarların arkasından görünür. Trafik yoğunluğu oda ayarıdır (az 36 / orta 60 / yoğun 90 araba). Süre bitince serbest kaçaklar, herkes yakalanırsa polisler kazanır. |
| **Boya Savaşı** | Gökyüzünde kenarlıklı kare zemin (−1400, 300, −1400), oyuncu sayısına göre 32×32–48×48 hücre, hücre 3 m | Her oyuncunun bu tura özel bir rengi var (araba da o renge boyanır). Geçtiğin yer senin rengine boyanır; başkasının boyasının üstünden geçerek onu kendi rengine çevirirsin. Havada boya sürülmez. 7 sn'de bir (en fazla 3) **boya bombası** çıkar: içinden geçen, çevresinde 5 hücrelik bir daireyi kendi rengine boyar. 2 dk sonunda en çok alanı boyayan kazanır. Düşen ya da Backspace: başlangıç yerine. |
| **Kırmızı Işık** | Duvarlı uzun şerit (−2600, 300, −1400), 8 şerit × 360 m | Bitişin üstünde dev bir trafik lambası, arkasında dönen bir "bekçi" var. **Yeşil**de (2–6 sn) bas gaza; **sarı** (1,5 sn) uyarır; **kırmızı**da (2,5–4,5 sn) kıpırdamak yasak: kırmızı başladıktan 0,4 sn sonra hâlâ hareket eden araba ışınla vurulur ve başa döner (1,4 sn bekler). Yol boyunca saman balyaları var. Bitişe ilk giren kazanır, diğerlerine 15 sn verilir; kimse bitiremezse en ileri giden kazanır. |
| **Drift Kralı** | Gökyüzünde asfalt park (−1400, 300, −2600), ~1,1 km'lik işaretli S pisti | Bu turda bütün arabalar **drift ayarında**: arkadan itişe yakın, kilitli diferansiyel, daha çok güç ve direksiyon açısı; el freniyle (ya da sert virajda) başlayan kayma gaz basılı kaldıkça sürer. Kayarken puan toplanır (hız × açı); kayma kesintisiz sürdükçe çarpan 2,5 sn'de bir artar (x5'e kadar), virajların dış kenarına boyalı 5 sarı dikdörtgen **2X bölge**de (Formula Drift'in clipping zone'ları gibi) puan iki katıdır. Bir an düzleşince kombo kaydedilir; çarparsan ya da tam dönersen kombo gider. Puan, arabayı süren makinede sayılır ve host'a bildirilir (host imkansız artışları keser). En çok puan kazanır. Kayan bir rakibin 8 m yakınında drift yaparken puan 1,5 kat (tandem). |
| **Tron** | Karanlık ızgaralı kare arena (−2600, 300, −2600), 180 × 180 m | Her araba arkasında kendi renginde bir **ışık duvarı** bırakır. Herhangi bir duvara (rakibinkine, kendi eski izine ya da arenanın kenarına) değen patlar ve elenir; izi de onunla gider. 5 m/s'nin altında 3 sn kalırsan ışığın söner (elenirsin). Son kalan kazanır; süre bitince ayakta kalanların hepsi puan alır. Çarpışmayı host, arabanın iki kare arasındaki yolundan hesaplar (duvarlarda collider yok). İzler 10 sn sonra söner. **H** (korna) ile 3 sn iz bırakmazsın ve küçük bir boost alırsın (12 sn'de bir). |
| **Kör Vale** | Gökyüzünde otopark (−3800, 300, 3800), 76 × 76 m, 108 park yeri | Sırayla herkes bir kez sürer. Sürücünün ekranı karanlıktır, yalnızca farlarının aydınlattığını görür; diğerleri otoparkı yukarıdan, sürücünün arkasından görür ve sesle yön verir. **H** (korna) park yerinden herkesin duyduğu bir bip çaldırır (2,5 sn'de bir). Hedef yeşil yer; içine, düz ve 1 sn durarak park edilir. Sürücü 3 puan alır, hızlıysa +1/+2, düzse +1, her çarpma −1 (en az 1); park edince yönlendirenlerin her biri +1. Tur başına 30 sn (7–8 kişide 25). Backspace ya da düşmek: turun başlangıcına. En çok puan kazanır. |
| **Araba Curling'i** | Gökyüzünde buz pisti (3600, 300, −4200), 46 m hızlanma şeridi + 80 m buz | Sırayla atış. Şeritte hızlan, sarı çizgide gaz ve fren kesilir, araba buzda kayar (bütün arabalar aynı sürtünmeyle; direksiyonla hafif kavis). Araba durduğu yerde kalır, sonraki atışlar onu yerinden edebilir. Uzak sarı çizgiyi geçemeyen, arka çizgiyi aşan ya da düşen dışarıda. Herkes atınca merkeze en yakın üç araba 3, 2, 1 puan alır. 6 kişiye kadar 2 el, fazlasında 1. Çizgide ~60 km/s evi bulur. |

### Oyun ayarları
Oda panelindeki **OYUN AYARLARI** (sadece host değiştirir, herkes görür): **boost gücü** (%50–200), **boost sonrası
bekleme** (0–20 sn; son kullanımdan sonra sayılır, kısa basışlarda da) ve **dolma hızı** (yavaş / orta / hızlı) her modda geçerlidir. Açık modlara göre ek ayarlar çıkar:
Hırsız Polis, Futbol, Kral Arabası, Bayrak Kapma, Takım Sumo, Gece Avı ve Trafikte Saklambaç için takım boyutları
(Otomatik ya da elle, ör. 7 kişide 3'e 4); Gece Avı'nda egzozun kapalı kalabilme süresi (3–30 sn) ve dolma süresi
(5–60 sn); Trafikte Saklambaç'ta trafik yoğunluğu.

Gökyüzündeki arenalar kodla kurulur (`Modes/Party`); Blender modelleri `Assets/_Game/Art/Resources/Party/<Anahtar>.fbx` olarak gelince
proje açıkken otomatik bakım onları düz şekillerin yerine takar (çarpışma kutuları aynı kalır; elle: **Car Party → Update
Playground From Models**).

## Antrenman ve botlar
Ana menü → **ANTRENMAN**: kimsenin katılamadığı yerel bir oda botsuz açılır. Yalnız rekoru olan modlar listelenir (Drift, Dyno, Yarış, Park Ustası; `GameMode.Practicable`), mutatör gelmez ve maç bitmez: turlar odadan çıkana kadar sürer, amaç kendi rekorunu kırmak.
Oda panelinde **+ Bot Ekle / − Bot Çıkar** (online odalarda da boş yerleri botlarla doldurur; dolu odaya gerçek oyuncu
gelince bir bot yer açar). Botlar host'ta sürülür (`BotDriver`): her mod bota hedef verir (`GameMode.GetBotGoal`),
sürücü oraya gider. Şehirde sokak işaretçilerinden kurulan yol grafiğiyle (`BotNavGraph`) binaların etrafından dolaşırlar.

Sürücünün her modda yaptıkları:
- **Kenar ve delik:** Gökyüzü arenalarında önündeki zemini yoklar; uçurum kenarı ya da çökmüş hücre görürse frenler ve
  zemin olan tarafa döner (önünde itilen bir araba varsa durmaz; atlama pistlerinde ve yarışlarda kapalı).
- **Araba sollama:** Yarış, akrobasi, mayın tarlası, park ve kırmızı ışıkta öndeki arabaların boş bıraktığı tarafa kayar.
- **Kurtulma:** Sıkışınca geri vites; 7 sn hiçbir yere varamazsa Backspace'e basar (mod nereye koyuyorsa).
- **Karakter:** Her botun kendi becerisi ve cesareti (`Aggression`) var: kimi temkinli, kimi gözü kara.
- **Kovalama:** Kovalayan botlar hedefin şimdiki yerine değil, gideceği yere sürer (`GameMode.Intercept`).

Modlara göre: sumo ve taç kapmada rakibe ortadan dışarı doğru vurur; futbolda en yakın top oynar, biri kaleyi
korur, diğerleri dönen topu bekler; bombacı kaçanın önünü keser, kaçanlar bombacının çizgisinden yana çekilir ve köşeye
sıkışmaz; hırsızlar polise yakın çanta ve sığınaktan kaçınır, çanta varken polis yaklaşırsa önce eve gider; bayrak
kapmada biri taşıyıcıyı kovalar, biri onun üssünü keser, biri bayrağı korur; derbide yaralı bot kaçar, diğerleri
burundan değil yandan vurmaya çalışır; kral arabasında muhafızlar krala yaklaşanı keser; gece avı ve trafikte
saklambaçta avcılar son ipucuna gider; park ustasında rakibin çok daha yakın olduğu yerden vazgeçer; sayı kapmacada
dolu kareyi seçmez; çöken zeminde sağlam karelerden rota çizer (uyarı veren ve çökmüş kareye girmez). Yeni modlarda:
boya savaşında en çok boyanacak yere ve yakın boya bombasına gider; kırmızı ışıkta yeşilde gazlar, sarıda (gözü
karalar daha geç) durur; drift kralında pistte el freniyle kayıp gazla driftte kalır; Tron'da önündeki yelpazeyi
yoklayıp en açık yöne döner, cesur olanlar rakibin önünü keser.

## Oda sistemi
| Özellik | Nasıl |
|---|---|
| Menü | Playground'da **Esc** ile açılır/kapanır. Odadayken Esc oda panelini gizler/gösterir, maçta duraklatma menüsünü açar. |
| Oda kurma | Menü → **Oda Kur** → ad + herkese açık/gizli seç. Host aynı zamanda oyuncudur. |
| Oda listesi | Menü → **Odalar** → herkese açık, dolu olmayan ve maçta olmayan odalar listelenir. |
| Kodla katılma | Her odanın 6 haneli kodu var (oda panelinde, **Kopyala** ile). Gizli odalara sadece kodla/davetle girilir. |
| Steam daveti | Odada **Davet Et** → Steam overlay. |
| Arkadaş listesinden katılma | Oyun açıkken Steam'de **Spacewar** oynuyor görünürsün. Odadayken arkadaşın Steam arkadaş listesinde sana sağ tıklayıp **Oyuna Katıl** diyebilir (maç sürerken kapalıdır). Arkadaşının da Car Party'yi açmış olması gerekir; kapalıysa Steam gerçek Spacewar'ı başlatır (App 480 kısıtı). |
| Araba / renk | Menü → **Garaj** veya oda panelinde **Arabanı Seç**: 15 model, 8 renk (+ Otomatik = slot rengi). Seçim kaydedilir. Her modelin kendi sürüşü ve motor sesi var (aşağıda). |
| Hazır / Başlat | Herkes **R** (veya gamepad Y) ile hazır olur, host **F1** / **Maçı Başlat** ile açar. |
| Oyuncu atma | Host oda panelinde **At** butonu. |
| Ayrılma | Oda panelinde **Odadan Ayrıl** veya maçta **Esc → Odadan Ayrıl**. Host ayrılırsa oda kapanır. |

Odaya katılma kuralları (host doğrular): oda dolu değil (en fazla 8, botlar dahil), oyun sürümü aynı, maç devam etmiyor.
Maç sırasında oda Steam'de "katılınamaz" olarak işaretlenir ve listeden düşer.

> App 480 tüm Steamworks geliştiricileriyle paylaşılır; bizim odalarımız `cp_game=carparty` ve sürüm etiketiyle filtrelenir.

## Arabalar
Normal sürüş ve drift kendi arcade gaz tepkisini kullanır. Motor ataleti yalnızca hazırlanmış kalkışta devreye girer. Gazda burun kalkar, frende dalar, virajda gövde dışa yatar; model farkları korunur. Tekerleklerin görsel dönüşü fizik modelindeki gerçek çevresel hızı izler. **Space + direksiyon** ile arka lastikler kayma eşiğini aşar; el frenini bırakınca tutuş 0,65 saniyede geri gelir. Kontra direksiyonla kaymayı toparlayabilirsin.

Fizik Muavin Sim'den gelir (`Cars/Physics`: kayma tabanlı lastikler, alt adımlı lastik çözücü, süspansiyon,
diferansiyel, ABS/ASR). Her model temel arabaya göre farklı sürülür ve farklı ses çıkarır
(`CarModelLibrary` → `tuning`; değerler `PrototypeBuilder.TuningFor`, **Car Party → Cars → Rebuild Cars** ile yazılır).

**Kalkış hazırlığı.** Drift dışındaki modlarda düşük hızda **W + S** (veya gaz + fren tetikleri) motoru kademeli devirlendirir;
fren aracı tutar. Gaz basılıyken freni bırakmak mevcut motor ataletini debriyajdan tahrikli tekerleklere aktarır.
Fazla bekleyip patinaja düşmek daha iyi kalkış garantisi değildir: lastik kayma eğrisini geçince tutuş azalır.
Gamepad gaz miktarı devri kontrol eder. Gazı önce bırakırsan basılı kalan fren aracı tutar; geri gitmek için
freni bırakıp yeniden bas. Havada kalkış hazırlığı yapılmaz; ışınlama, model/sahip değişimi ve giriş kilidi
hazırlanmış devri temizler. Boost, gaz–fren sırasında devreye girmez.

Hazırlanmış kalkış sırasında motor sesi `SimEngine` devrini, tekerlek dönüşü, lastik sesi ve duman `SimWheel` kayma/çevresel hızını izler.
Fren tutulurken titreşim gövdede kalır. Fren bırakılınca takip kamerası en fazla 16 cm yumuşakça geri çekilir. Kalkışta patinaj yapan arka lastikler, gaz tutulduğunda yan tutuşlarını en fazla 1,9 saniyede geri kazanır. Gazı kesmek bu süreyi sona erdirir. Arka lastikler yana kayarsa kamera kayma yönünün gerisinde kalır. Kaput ve sabit takipte tepki daha hafiftir. Kamera ayarlarındaki **Ekran sarsıntısı** bu hareketin şiddetini belirler. Sahip, devir ve dört tekerleğin ölçümlerini
20 Hz ile uzak oyunculara gönderir; uzak görünüm bu değerleri yumuşatır. Yeni zeminler için collider'a veya
üst nesnesine `TireSurface` eklenebilir: `grip=1` kuru yol, örneğin `0.3` kaygan yüzey. Bu değer aracın
lastik tutuşu ve turdaki buz mutatörüyle çarpılır; işaretlenmemiş zeminlerde çarpan 1'dir.
`SimCarProfile.engineInertia`, `launchPowerSpeed` ve `launchPrepareSpeed` kalkışın temel ayarlarıdır.
`LaunchPhysicsTests`, normal/hazırlanmış kalkışı dört modelde, kuru/kaygan zemini, erken pedal bırakmayı,
kontrollü devir–aşırı patinaj farkını ve NGO üzerinden serileştirilmiş uzak araç geri bildirimini kontrol eder.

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
| Serçe Mavi | Minicik, arkadan motorlu; hafif ve çevik, itilince uçar | Tiz, cızırtılı |
| Charger | Muscle car: düzlükte canavar, virajda yüzer, gazda lastik yakar (3 vites) | Derin V8 |
| Mercedes W124 | Arkadan itişli, ağır ve oturaklı sedan; itilince kıpırdamaz | Sıra altı |
| Niva | Küçük dört çeker arazi aracı: güçsüz ama inatçı, yüksek, kolay yatar | Dört silindir |
| Countach | Ortadan motorlu, arkadan itişli; çok hızlı, yere yapışık, gazda kuyruk kayar | Yüksek devirli yarış motoru |
| Delta Integrale | Dört çeker ralli hatchback; hafif, yapışkan, burnunu hemen kıvırır | Dört silindir |
| L300 | Yüksek tavanlı minibüs: ağır, arkadan itişli, yavaş döner, virajda yatar | Dizel |

Gece Avı'nın **Yaratık**'ı da kütüphanededir ama garajda seçilemez; o mod avcılara verir.

Ağır araba çarptığında daha sert iter, kendisi daha az savrulur.

Lastik sesi Muavin Sim'den (`Audio/TireSoundMixer`, `TireAudioSynth`): üç dikişsiz döngü (scrub → squeal → skid),
lastiğin tutuş sınırını ne kadar aştığına göre birbirine geçer; perde sürtünme hızıyla, ses yük ve kayan teker
sayısıyla değişir, tutuş birden kopunca kısa bir "cık" çalar. Arabayı süren makinede gerçek lastik değerleri,
diğer makinelerde görünen hareketten tahmin kullanılır. Sesler açılışta arka planda üretilir.

Basit otomatik şanzıman (`Cars/Gearbox.cs`): vites ve devir hızdan çıkar, motor sesi her viteste yükselip vites
atınca düşer. Geçiş süresi modele göre değişir: Formula 0,25 s · Spor Sedan 0,45 · Countach 0,5 · Hatchback ve Delta 0,55 ·
Sedan 0,7 · W124 0,75 · Serçe 0,8 · Charger 0,85 · SUV ve Niva 0,9 · Kamyonet 1,05 · L300 1,1 · Van 1,2;
Fütüristik tek vitesli elektriklidir.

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
| Korna · mod eşyası (bomba fırlatma, dikenli şerit / boya bombası, iz kesme, duvar kırma) | H | LB |
| Far | H | D-pad ↑ |
| Sol / sağ sinyal · Dörtlü | J / L · K | D-pad ← / → · D-pad ↓ |
| Egzozu kapat (Gece Avı, saklananlar) | Alt (basılı tut) | Sol çubuğa bas |
| Kamera değiştir · Etrafa bak | C · Mouse | — |
| İzlenen oyuncu (elenince) | Q / E | — |
| Oda sohbeti | Enter | — |
| Hazır | R | Y |
| Emote (HAHA / GG / ÖFF! / HAVA) | 1 / 2 / 3 / 4 | — |
| Tur arası oy | 1 / 2 / 3 | X / Y / B |
| Drone: uç · bırak · oyuncuya atla | WASD + Mouse · F veya sol tık · Q/E | Sol çubuk + sağ çubuk · X · — |
| Maçı başlat (host) | F1 | Start |

## Test etme
- **Steam ile:** İki farklı bilgisayar ve **iki farklı Steam hesabı** gerekir (aynı hesap kendi odasına katılamaz).
- **Steam olmadan (tek bilgisayar):** Window → Multiplayer → **Multiplayer Play Mode** ile sanal oyuncu aç.
  Ana editörde menü → **Yerel → Yerel Oda Aç**, sanal oyuncuda **Yerel Odaya Katıl** (127.0.0.1, port 7790).
- **PlayMode testleri:** Window → General → Test Runner → PlayMode → Run All (araba fiziği, oda akışı, Playground, her mini oyun).
- **Çarpışma laboratuvarı:** menü → **Car Party → Impact Lab**. Playground'u solo açar, haritanın üstüne malzeme başına bir hedef (koni, sandık, lastik, saman, bariyer, beton, cam, park arabası) dizer; seçili hedefe 5/10/15/25 m/s ile dik ya da 20° sürtünerek araba fırlatır ve son vuruşun hızını, eşdeğer hızını, kademesini ve malzemesini gösterir. `ImpactShots` (Explicit) her hedefe iki hızda vurup ekran görüntüsü alır (`Recordings/ImpactShots`).
- **İki süreçli duman testi:** Windows build'ini iki kez başlat:
  `CarParty.exe -batchmode -nographics -nosteam -smoketest host` ve aynısı `client` ile (`-smokemode football` ile futbol).
  Sürüş tepkisi, ışınlama, çarpışma, top vuruşu ve araba seçimi iki tarafta kontrol edilir; sonuç `[Smoke] PASS/FAIL` log satırları.

## Trailer
İki trailer (`Recordings/Trailer/trailer1_parti.mp4`, `trailer2_sinematik.mp4`, git'e girmez) üç adımda üretilir; ffmpeg ve
Python (numpy, scipy, Pillow) gerekir:
1. **Çekim:** `Tools/trailer/capture.sh [segment,...]` editörü batch modda açar ve `TrailerCapture` testini çalıştırır
   (explicit: Run All'da koşmaz). 8 bot (yerel oyuncu da bota çevrilir) modları sırayla oynar, kendi kamera rig'i
   (takip, önden, orbit, vinç, fly-by, teker, tepeden, yavaş çekim) her planı `Recordings/Trailer/raw` içine ayrı bir klip
   olarak yazar (`shots.jsonl`). `TRAILER_OUT` ile başka klasöre (ör. `raw2`) yeniden çekilir.
2. **Müzik:** `python Tools/trailer/music.py Recordings/Trailer/music` iki parçayı sıfırdan sentezler (sample yok).
3. **Kurgu:** `python Tools/trailer/edit.py party|cinematic [--preview]`; kesmeler, yazılar ve efektler
   `Tools/trailer/timelines.py` içinde müziğin vuruş ızgarasına göre durur (`raw2:` öneki yeniden çekilen klip).
   `Tools/trailer/sheet.sh` kliplerden kontak sayfası çıkarır.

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
    Core/GameManager            Host otoriteli maç döngüsü ve mod seçimi: Oda → Yükleme → Geri sayım → Tur → Tur sonu
                                → Şampiyon; harita sahnelerini (Scenes/Maps) NGO ile yükler/kaldırır
    Core/MapLinks               Harita sahnesi yüklenince Playground'daki modlara referanslarını bağlar
    Core/MatchRules             Host'un oda ayarları (takım boyutları, boost, egzoz, trafik)
    Modes/                      GameMode + Sumo, KingOfTheHill, Football, Race, Bomb, CombatRace, CopsAndRobbers
                                (kurallar host'ta)
    Modes/Party/                Bayrak kapma, Dyno, Labirent, Akrobasi yarışı, Çöken zemin, Sayı kapmaca, Derby,
                                Kral arabası, Mayın tarlası, Gece avı, Park ustası, Trafikte saklambaç, Boya savaşı,
                                Kırmızı ışık, Drift kralı (DriftRun: drift puanı), Tron; arenaları kodla (ArenaKit,
                                StuntTrack, TrafficCity), ortak ağ durumu PartyModeNet (hücreler, faz, Tron izi, efektler),
                                modeller PartyArt
    Cars/
      CarController             Raycast süspansiyonlu arcade fizik (sahibinin makinesinde simüle edilir); modun yol
                                tutuşu ayarı (CarHandling: Normal / Agile = bombacı / Drift = drift kralı)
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
   Arena kodla kuruluyorsa `BuildsMap`/`BuildMap`/`ClearMap` (her makinede), ortak durum için `PartyModeNet`
   (hücreler, faz, Tron izi, `Splash` efektleri); botlar için `GetBotGoal` (`Intercept`, `Aggression`, `BotGoal.Drifting/AvoidingCars`).
2. Kodla kurulan arenalı modu `PrototypeBuilder.Party` → `PartyModes` listesine ekle (tur süresiyle): editör açıkken
   otomatik bakım onu Playground'a kendiliğinden ekler; batch'te `-executeMethod CarParty.EditorTools.PrototypeBuilder.AddMissingPartyModes`.
   Sahneli modlar için `PrototypeBuilder.Playground` içinde `AddMode<YeniMod>(...)` ve Car Party → Rebuild Everything From Scratch.
3. Oda listesindeki ikon: `ArtSource/UI/mode_icons.py` içine bir çizim ekle → `Assets/_Game/UI/Resources/ModeIcons/<Sınıf>.png`.

# Car Party — Çarpışma, Hasar ve Efekt Görevleri

> Tasarım kaynağı: `docs/IMPACT_PLAN.md` (bölüm numaraları oraya atıftır).
> Dosya yolları aksi yazmadıkça `Assets/_Game/` altına göredir.
> Her görev tek bir agent'a verilebilecek şekilde yazıldı: amaç, dokunacağı dosyalar, bağımlılık, kabul ölçütü.
> Görev kimlikleri HUD görevleriyle karışmasın diye `C` ile başlar: CK çekirdek · CS ses · CF efekt · CD his (duyum) · CH hasar · CP prop · CM mod · CQ kalite.

## Tüm agent'lar için ortak kurallar

1. Önce `docs/IMPACT_PLAN.md` içindeki ilgili bölümü oku; plan ile görev çelişirse plan geçerlidir, çelişkiyi raporla.
2. **Çarpışma fiziğine dokunma.** `ShoveFrom`, `ApplyShove`, `ShareMomentum`, `PushProxy`, echo/ghost mantığı, `NetworkProp.ApplyPush` davranışı değişmez. Bu iş yalnızca sunum katmanıdır. Mevcut fizik testleri (`CarPhysicsTests`, `SimCarPhysicsTests`, `LaunchPhysicsTests`) aynen geçmelidir.
3. **Yalnızca görevinde yazan dosyalara dokun.** `Cars/CarController.cs`, `Players/NetworkPlayer.cs`, `Fx/CarFx.cs` ve `Audio/SoundBank.cs` ortak dosyalardır; bunlara yalnızca açıkça izin verilen görevler, belirtilen bölgede girer. Yeni kod `Scripts/Runtime/Impact/` altına yazılır.
4. **Her makinede aynı araba.** Araba üzerinde kalıcı iz bırakan her şey (ezik, çizik, kırık far) yalnızca `ImpactEvent` verisinden ve stok köşe konumlarından hesaplanır; `Random` yalnızca parçacık ve ses varyantı gibi geçici şeylerde kullanılır.
5. **Ağdan gelen her değer sınırlanır.** Yeni RPC alanları sonluluk ve aralık denetiminden geçer (mevcut `HitFxRpc` örneği); yalnızca araba sahibi ya da host gönderebilir.
6. **Bütçeye uy:** 16 çarpışma sesi, kare başına 3 patlama, araba başına 1 sürtünme yayıcısı; yeni `GameObject` üreten tek seferlik ses/efekt yok (havuz).
7. Sarsıntı, titreşim ve parlama mevcut "Ekran sarsıntısı" ayarına ve azaltılmış hareket ayarına bağlıdır.
8. Yeni kullanıcı metni (ayar adı vb.) `Loc.T(...)` anahtarıyla, TR ve EN tablosuna eklenir.
9. Bitirirken: PlayMode testleri geçer, çarpışma laboratuvarında (CK-04) ilgili durumun kısa videosu ya da ekran görüntüsü eklenir, README'nin etkilenen satırı güncellenir.

## Bağımlılık özeti

```
CK-00 ─→ CK-01 ─┬─→ CK-02 ─→ CK-03 ─┬─→ CS-02, CS-03, CS-04 ─→ CS-05
CS-01 ──────────┘                    ├─→ CF-01 ─→ CF-02, CF-03
CK-04 (CK-01'den sonra, herkes kullanır) ├─→ CD-01, CD-02
                                     ├─→ CH-01, CH-02 ─→ CH-03, CH-04, CH-05
                                     ├─→ CP-01 ─→ CP-02
                                     └─→ CM-01, CM-02
CQ-01: CK-01'den itibaren sürekli · CQ-02: CK-02'den sonra · CQ-03: en sonda
```

Aynı anda çalışabilecek dalgalar:

| Dalga | Paralel görevler | Not |
|---|---|---|
| 0 | CK-00, CS-01 | Faz 0. İkisi farklı dosyalarda; hemen yayınlanabilir |
| 1 | CK-01, sonra CK-02 ve CK-04 paralel, sonra CK-03 | CK-01 ve CK-03 ortak dosyalara girer: sırayla |
| 2 | CS-02, CS-03, CF-01, CD-01, CD-02, CH-01, CH-02, CP-01, CQ-01 | Dokuz iş birbirinden bağımsız dosyalarda |
| 3 | CS-04, CS-05, CF-02, CF-03, CH-03, CH-04, CH-05, CM-01, CQ-02 | CS-04 ve CF-02 aynı sürtünme durumunu kullanır: önce CF-02'nin durum kısmı |
| 4 | CP-02, CH-06, CM-02, CQ-03 | |

---

## Faz 0 · Hızlı düzeltme

### CK-00 · Hafif proplarda kaza muamelesini kapat + doğrulama
- **Amaç:** Plan Bölüm 1.3'ün 1, 3 ve 4. satırlarını yeni mimariyi beklemeden yumuşatmak; ayrıca planın "okunan dosyalarda yok" dediği şeyleri depo genelinde doğrulamak.
- **Dosyalar:** `Cars/CarController.cs` (yalnızca `Crash` metodu ve `minCrashSpeed`), `Fx/CarFx.cs` (`PlayHit`), `Players/NetworkPlayer.cs` (yalnızca `HitFxRpc` içindeki sarsıntı satırı).
- **İş:**
  1. `Crash` içinde çarpılan gövdenin kütlesinden eşdeğer hız hesapla (`v_eq = impact · √(μ / m_araba)`, sabit çevrede `v_eq = impact`; Plan Bölüm 3). `Bumped`'a giden `impact` bu değer olsun.
  2. Çevre eşiği `minCrashSpeed` 8 → 3 m/s (eşdeğer hız üzerinden). 4 m/s altı zaten ezik bırakmıyor.
  3. Hafif prop (eşdeğer hız eşik altında ama gerçek hız ≥ 3 m/s) için geçici çözüm: yalnızca `SoundBank.Tap`, düşük seste ve perdesi yükseltilmiş; kıvılcım, ezik, sarsıntı yok. (Kalıcı ses CS-02'de gelir.)
  4. Depo genelinde ara ve görev notuna yaz: gamepad titreşimi, sürtünme sesi/efekti, `OnCollisionEnter` kullanan başka bileşen, `SoundBank.Bump/Crunch` ödünç alan yerler, Rigidbody'li prop oluşturan tüm builder/mod dosyaları ve kütleleri, araba boyası materyallerinin shader'ı. Plandan farklı çıkan her şeyi `docs/IMPACT_PLAN.md` Bölüm 1.3 ve 9'da düzelt.
- **Bağımlılık:** yok.
- **Kabul:** Serbest sürüş alanında koniye 20 m/s ile vurunca gövdeli "küt" yok, ezik yok, sarsıntı yok; sandığa (25 kg) vurunca hafif ses; duvara 5 m/s ile toslayınca ses var; duvara 20 m/s bugünküyle aynı. Mevcut PlayMode testleri geçer. Doğrulama notu eklenmiş.
- **Durum (2026-11-13): uygulandı.**
  - `Crash`: `v_eq = CarController.EquivalentSpeed(speed, rb.mass, collision.rigidbody)` (kinematik/gövdesiz = tam hız). `minCrashSpeed` 3 (kod, `Car.prefab`, `Playground.unity`, `Map_Ground.unity`). Gerçek hız ≥ 3 ama `v_eq` < 3 → yalnızca yerelde `Tap` (ses 0,18–0,4, perde 1,4–1,6), `Bumped` tetiklenmez, ağa gitmez.
  - `CarFx.TouchImpact = 4`: altında `PlayHit` yalnızca ses çalar (kıvılcım/parlama yok); `CarFx.OnBumped` ve `NetworkPlayer.HitFxRpc` sarsıntısı da bu eşiğin altında yok. Ezik zaten 4'ten başlıyor.
  - Yan etkiler: araba-araba 3–4 m/s dokunuşları da artık kıvılcımsız/sarsıntısız; `PlayHitEverywhere(…, 2f)` (Derby saldırgan vurgusu, Parking cezası) artık yalnızca ses. Duvara 4,5–8 m/s vuruş artık `Bumped` tetikliyor: `DriftMode` kombosu (> 4,5) kaybolur, HUD kenar parlaması (≥ 7) yanar. 3 kg koni (20 m/s ≈ 1,2) artık drift kombosunu bozmuyor.
- **Doğrulama notu (depo geneli arama):**
  - Gamepad titreşimi: yok (`SetMotorSpeeds`, haptik çağrısı yok; "rumble" eşleşmeleri ses adları).
  - Sürtünme sesi/efekti: yok (`OnCollisionStay` yalnızca tavan sürtünmesi/sıçrama; `TireAudioSynth`'teki "scrape" lastik kayması).
  - `OnCollisionEnter/Stay` kullanan diğer bileşen: yalnızca `Networking/NetworkProp.cs` (host temas zamanı kaydı; ses/efekt yok).
  - `SoundBank.Bump/Crunch/Clank/Tap` ödünç alanlar: `ArenaHazards` (5), `CombatRaceNet` (5), `HillCakeShow` (2), `SpleefFloorView` (2), `SpleefOperaRig` (2), `BombMetroRig`, `HillChessMover`, `HillCircusRig`, `MazeTempleDoorRig`, `SumoPinballTable`, `ModeCard` (birer). Ayrıca `PlayHitEverywhere` çağıranlar: 14 dosya, 2–20 m/s (Plan 1.3 satır 12).
  - Rigidbody'li prop kütleleri ve boya shader'ı: Plan Bölüm 9 ve 12-5'e yazıldı.

### CS-01 · Ses havuzu ve sınırlayıcı
- **Amaç:** Plan Bölüm 1.3 satır 10 ve Bölüm 5 "Yığılma".
- **Dosyalar:** yeni `Scripts/Runtime/Audio/OneShotPool.cs`; `Audio/SoundBank.cs` (yalnızca `PlayAt`, `PlayBig`, `PlayImpact` gövdeleri; sınıf `partial` yapılır).
- **İş:** Önceden yaratılmış `AudioSource` havuzu (varsayılan 24; çarpışma sesleri için 16'lık alt sınır). Dolunca en sessiz/en uzak ses çalınır. `PlayImpact` için: aynı karede en çok 3 olay, aynı noktaya 4 m ve 0,15 sn içinde ikinci olay birleştirilir (yalnızca daha yüksek olan çalar). `PlayAt`'in dış imzası değişmez.
- **Bağımlılık:** yok.
- **Kabul:** 8 bot'lu Derby'de 60 sn boyunca tek seferlik ses için yeni `GameObject` oluşmuyor (profil görüntüsü); aynı anda 16'dan fazla çarpışma sesi çalmıyor; tek çarpışmanın sesi öncekiyle aynı.
- **Durum (2026-11-13): uygulandı.** `Audio/OneShotPool.cs`: ilk kullanımda `DontDestroyOnLoad` altında 24 `AudioSource` (`Size`), çarpışma için en çok 16 (`ImpactVoices`). Dolunca en az duyulan (ses × uzaklık düşüşü × kalan süre) ses yerini verir; yeni ses daha da kısıksa düşer. `PlayAt`/`PlayBig` imzası aynı, gövdeleri havuza gider (perde aralıkları ve 3D ayarları aynı). `PlayImpact`: kare başına 3 olay; 4 m ve 0,15 sn içindeki ikinci olay birleşir (yüksek olan kalır, alçak olanın katmanları durdurulur). `SoundBank` artık `partial`. Profil görüntüsü/Derby ölçümü henüz alınmadı.

---

## Faz 1 · Çekirdek

### CK-01 · `ImpactEvent` ve olay üretimi
- **Amaç:** Plan Bölüm 3: zincirin tek sayıdan zengin olaya geçmesi.
- **Dosyalar:** yeni `Scripts/Runtime/Impact/ImpactEvent.cs`, `ImpactSurface.cs` (enum, 8 malzeme), `ImpactTier.cs`; `Cars/CarController.cs` (`Crash`, araba-araba yolunda `ApplyShove` sonundaki `Bumped` çağrısı, yeni `Impacted` olayı); `Fx/CarFx.cs` (`PlayHit(in ImpactEvent)` aşırı yüklemesi; eski imza içeride yenisini çağırır); `Cars/CarDamage.cs` (`Hit(in ImpactEvent)` aşırı yüklemesi, davranış aynı).
- **İş:** Alanlar: `point`, `normal`, `speed`, `slide`, `weight`, `surface`, `other` (türü), `zone`, `otherColor` (araba ise boyası). `weight` ve kademe tek yerde hesaplanır (`ImpactEvent.Tier`, `EquivalentSpeed`). Araba-araba yolunda `surface = MetalCar`. `Bumped` geçiş boyunca tetiklenmeye devam eder ve `[Obsolete]` işaretlenmez (Derby ve ağ kullanıyor); yeni kod `Impacted`'ı dinler. Bu görevde `surface` çevre için sabit `Concrete` döner (çözümleme CK-02).
- **Bağımlılık:** CK-00.
- **Kabul:** Davranış CK-00 sonrasıyla aynı (ses, efekt, ezik); `ImpactEvent` alanları için birim testleri (kütle → `weight`, kademe sınırları, `zone` hesabı); çarpışma fizik testleri geçer.
- **Durum (2026-11-13): uygulandı.** `Impact/ImpactEvent.cs` (alanlar: `point`, `normal`, `speed`, `slide`, `equivalent` = v_eq, `surface`, `other`, `zone`, `otherColor`, ayrıca yalnızca yerel `otherCar`; `Weight` = v_eq / 30, `Tier`, `EquivalentSpeed`, `ZoneOf`, `SlideOf`, `Legacy`). `ImpactOther` ve `ImpactZone` enum'ları `ImpactSurface.cs` içinde. `CarController.Impacted` her vuruşta (araba-araba `ApplyShove`, `Crash`, hafif prop dokunuşu dahil) tetiklenir; `Bumped` aynen kalır ve hafif propta yine tetiklenmez. `CarController.EquivalentSpeed` kaldırıldı (tek yer `ImpactEvent`). `CarFx` artık `Impacted`'ı dinler; CK-00'daki hafif prop `Tap`'i `Crash`'ten `CarFx.PlayHit(in ImpactEvent)`'e taşındı (`other == Prop` ve v_eq < 3). Eski `PlayHit(point, impact)` ve `CarDamage.Hit(point, impact)` → `ImpactEvent.Legacy` (malzeme `MetalCar`, tür `Weapon`: bugünkü ses). Birim testleri: `Tests/PlayMode/ImpactEventTests.cs` (geçti). **Lab kontrolünde bulunan ve düzeltilen:** hızlı vuruşta PhysX'in temas normali çoğu zaman arabanın kendi yüzü çıkıyor (araba ilk adımda duvara gömülüyor); bu yüzden `slide` ~0 ve `zone` yanlış çıkıyordu. `ImpactEvent.SurfaceNormal` artık çarpılan collider'a ışın atıp gerçek yüzü buluyor (`normal`, `slide`, `zone` için; `speed` bugünküyle aynı). `ZoneOf` yatay normalde tavan/alt seçmiyor (alçak koni artık `Front`). Lab sonucu: duvar 5 → Hit, 20 → Wreck; duvar/bariyer 15 m/s 20° → slide 5,1; koni 10/20 m/s → Plastic/Prop, v_eq 0,3/0,9. **Açık:** 20 m/s'de araba bazen alçak koninin üstüne çıkıyor; normal yukarı baktığı için `Crash`'in eski "tekerlek üstüne iniş" filtresi vuruşu eliyor (ses yok). CS-03/CP-01'de ele alınmalı.

### CK-02 · Malzeme çözümleme ve etiket
- **Amaç:** Plan Bölüm 4.
- **Dosyalar:** yeni `Impact/ImpactSurfaceTag.cs`, `Impact/ImpactSurfaces.cs` (çözümleme + collider başına önbellek; `Fx/GroundSurface.cs` düzeniyle aynı), `Impact/ImpactSurfaceTable.cs` (ScriptableObject: malzeme başına ezik çarpanı, çizik rengi, duyulma mesafesi); `Editor/PrototypeBuilder.Props.cs` ve `Editor/PrototypeBuilder.Playground.cs` (koni, sandık, top, park arabası için etiket); `Cars/CarController.cs` (`Crash` içinde tek satır: `surface = ImpactSurfaces.Of(collision)`).
- **İş:** Sıra: etiket → araba/trafik → materyal adından tahmin → `Concrete`. Ad sözlüğü depodaki adlardan çıkarılır (cone, barrier, guardrail, steel, concrete, crate, pallet, wood, timber, tire/tyre, rubber, hay, glass, bush, tarp…). Önbellek sahne değişiminde sıfırlanır.
- **Bağımlılık:** CK-01.
- **Kabul:** Serbest sürüş alanında koni = Plastic, sandık = Wood, top = Rubber, park arabası = MetalCar, duvar = Concrete. Drift haritalarından birinde bariyer, konteyner, lastik, saman için doğru sonuç (test: bilinen 12 nesne adı → beklenen malzeme).
- **Durum (2026-11-13): uygulandı.** `Impact/ImpactSurfaceTag.cs`, `Impact/ImpactSurfaces.cs` (etiket → `CarController`/`TrafficCar` → collider adı, gövde adı, renderer materyal adları, fizik materyali → `Concrete`; collider başına önbellek, `sceneLoaded`'da sıfırlanır), `Impact/ImpactSurfaceTable.cs` (varsayılanlar kodda; `Resources/ImpactSurfaceTable` varsa o). Ad eşleşmesi kelime başından (token öneki): "Street_lamp" ağaç değil lamba. Etiketler `PrototypeBuilder.Props.cs` içindeki `DressCone/DressCrate/DressBall`'a eklendi (böylece **Car Party → Update Playground From Models** mevcut sahneyi de etiketler) ve Playground park arabalarına. Mevcut `Playground.unity` yeniden kurulmadı; koni/sandık şimdilik ad tahminiyle doğru sonuç verir. Test: `SurfaceGuess_KnowsTheRepoNames` (16 ad).

### CK-03 · Ağ yükü ve istemci prop olayı
- **Amaç:** Plan Bölüm 1.3 satır 5 ve Bölüm 10.
- **Dosyalar:** `Players/NetworkPlayer.cs` (`OnBumped`, `HitFxRpc`, `PlayHitEverywhere`, "Prop touches (clients)" bölümü), `Networking/NetworkProp.cs` (yalnızca çift ses önleme için son olay zamanı).
- **İş:** `HitFxRpc` yükü: + `normal` (2 bayt sıkıştırılmış ya da yarım hassasiyet), `slide`, `weight` (bayt), `surface` (bayt), hepsi sınır denetimli. `CarsCollided` çağrısı ve değerleri değişmez (Derby buna bağlı). İstemcide prop dokunuşu (`PushPropRpc` gönderildiği an) bir `ImpactEvent` üretir, yerelde hemen oynatır ve `HitFxRpc` ile yayınlar; host aynı prop + araba için 0,2 sn içinde ikinci olayı düşürür. `PlayHitEverywhere`'e isteğe bağlı `surface` parametresi (varsayılan bugünkü davranış).
- **Bağımlılık:** CK-01, CK-02.
- **Kabul:** İki makineli testte (host + istemci) istemci koniye vurunca iki makinede de tek bir plastik olayı; host vurunca aynısı; çift ses yok. Bozuk değerli RPC (NaN, `surface = 255`) yok sayılıyor (test). `CopsAndRobbersTests`, `PartyModeTests`, Derby testleri geçer.
- **Durum (2026-11-13): uygulandı.** `HitFxRpc` yükü: `impact` (float, artık v_eq olarak kesin) + `normal` (ushort, oktahedral), `slide` (bayt, 0,25 m/s), `speed` (bayt, gerçek kapanma hızı; hafif prop sesi için), `surface` (bayt), `kind` (bayt: `other` alt 4 bit + `zone` üst 4 bit). **Plandan sapma:** ayrı `weight` baytı yok; `weight` zaten gönderilen v_eq'den türetiliyor, onun yerine gerçek `speed` baytı eklendi. Doğrulama `ImpactEvent.TryFromNetwork` içinde (NaN/sonsuz, `surface > Glass`, bilinmeyen tür/bölge → olay düşer); `CarsCollided` çağrısı ve değerleri aynı. Sahip artık `Impacted`'ı yayınlar (hafif prop dokunuşları da herkese gider). İstemci prop dokunuşu (`closing ≥ 3`): yerelde hemen `PlayImpactHere`, sonra `PropHitRpc` (host'a) → `NetworkProp.NoteImpact` (araba sahibi başına 0,2 sn) → `PropHitFxRpc` (`SendTo.NotOwner`). `PlayHitEverywhere(point, impact, surface = MetalCar)`. İki makineli test yapılmadı.

### CK-04 · Çarpışma laboratuvarı
- **Amaç:** Bütün sonraki görevlerin ayar ve kabul zemini.
- **Dosyalar:** yeni `Editor/ImpactLab.cs` (menü: Car Party → Impact Lab; `Editor/EngineSoundLab.cs` örnek alınır), yeni `Scripts/Runtime/Dev/ImpactLabRig.cs`, yeni `Tests/PlayMode/ImpactShots.cs` (`FxShots.cs` düzeninde).
- **İş:** Sekiz malzemeden birer hedef (koni, sandık, lastik yığını, saman, bariyer, beton duvar, cam pano, park arabası) sıralı bir şerit. Düğmeler: seçili hedefe 5 / 10 / 15 / 25 m/s ile dik ve 20° sürtünerek araba fırlat; son olayın alanlarını ekrana yaz (`speed`, `v_eq`, `weight`, kademe, malzeme). Editörde ses setlerini tek tek dinleme paneli. `ImpactShots` her hedef × iki hız için ekran görüntüsü alır.
- **Bağımlılık:** CK-01 (malzeme sonuçları CK-02 gelince dolar).
- **Kabul:** Lab menüden açılıyor; her düğme tekrarlanabilir bir çarpışma üretiyor; olay alanları ekranda.
- **Durum (2026-11-13): uygulandı.** `Editor/ImpactLab.cs` (**Car Party → Impact Lab**: Play Mode dışındaysa Playground'u açıp solo başlatır ve şeridi kurar), `Dev/ImpactLabRig.cs` (haritanın üstünde, (0, 200, 2000)'de kendi zemini; 8 hedef; fırlatma vuruşa kadar hızı tutar; son olay ekranda ve pencerede), `Tests/PlayMode/ImpactShots.cs` (Explicit; 8 hedef × 8 ve 20 m/s, `Recordings/ImpactShots`). Dinleme paneli bugünkü katmanları (`Tap/Bump/Clank/Crunch/Glass` ve hafif prop tık'ı) çalar; CS-02 setleri gelince genişletilecek. Park arabası hedefi şimdilik `MetalCar` etiketli bir kutu (gerçek araba değil).

---

## Faz 2 · Ses, efekt, his (paralel)

### CS-02 · Malzeme ses setleri
- **Amaç:** Plan Bölüm 5: ses malzemeyi söyler. Kullanıcının asıl şikâyeti (koni "küüt").
- **Dosyalar:** yeni `Audio/SoundBank.Impacts.cs` (partial; yeni sentez örnekleri), yeni `Impact/ImpactSoundSet.cs` (malzeme × kademe → katmanlar; klip de sentez de kabul eder), yeni `Impact/ImpactAudio.cs` (`Play(in ImpactEvent)`), `Fx/CarFx.cs` (`PlayHit` içindeki `SoundBank.PlayImpact` çağrısı `ImpactAudio.Play` olur).
- **İş:** Yedi yeni aile: plastik (içi boş "tok"), tahta (tok vuruş + sertte çatırtı), beton (kuru, boğuk + çakıl), metal bariyer (çınlayan sac), lastik (yaylı "dup"), yumuşak (hışırtılı "puf"), cam (şangırtı; `Glass` iyileştirilir). Her aileden 3 varyant (farklı tohum), art arda aynısı çalmaz. Araba gövde katmanları (`Tap/Bump/Clank/Crunch`) yalnızca `v_eq`'ye göre eklenir; malzeme katmanının şiddeti `speed`'e göre. Perde prop kütlesine göre kayar. Duyulma mesafesi malzeme tablosundan.
- **Karar gerekir:** sentez mi kayıt mı (Plan Bölüm 12-1). Varsayılan: sentez; set klip atamasını da desteklesin.
- **Bağımlılık:** CK-03, CS-01.
- **Kabul:** Lab'da sekiz hedefin sesi gözü kapalı ayırt ediliyor (ekipten biri dinleyip onaylar); koni hiçbir hızda `Bump`/`Crunch` çalmıyor; araba-araba ve duvar-25 m/s öncekinden zayıf değil. Test: `ImpactAudio.Layers(event)` malzeme/kademe tablosuyla uyumlu.
- **Durum (2026-11-13): uygulandı.** `Audio/SoundBank.Impacts.cs` (9 sentez ailesi × 3 varyant: Plastic, Wood, WoodCrack, Concrete, Gravel, Metal, Rubber, Soft, Glass; sürtünme döngüleri; ortak sınırlayıcı `BeginImpact` buraya taşındı), `Impact/ImpactSoundSet.cs` (ScriptableObject, klip dizisi verilirse sentez yerine o), `Impact/ImpactAudio.cs` (`Play`, `Layers`, `MassPitch`). `OneShotPool.Play`'e `far` (duyulma mesafesi) eklendi. CK-00'ın geçici `Tap`'i kalktı. Testler: `ImpactAudioTests` (koni hiçbir hızda gövde sesi yok; duvar 25 eski katmanları aynı seviyede içeriyor; araba-araba ve silah aynen). Gözü kapalı ayırt etme dinlemesi yapılmadı.

### CS-03 · Prop'ların kendi sesi
- **Amaç:** Plan Bölüm 1.3 satır 9: devrilen sandık, yuvarlanan koni.
- **Dosyalar:** yeni `Impact/PropImpact.cs` (prop'a eklenen küçük bileşen), `Editor/PrototypeBuilder.Playground.cs`, `Editor/PrototypeBuilder.City.cs`, `Editor/PrototypeBuilder.Arenas.cs` (bileşeni ekleme).
- **İş:** Prop zemine/başka propa ≥ 2 m/s ile vurunca malzemesinin dokunuş/vuruş sesi (kütleye göre perde). Prop başına 0,25 sn bekleme, sahne genelinde saniyede en çok 6 prop sesi. Yalnızca yerel fizik teması olan makinede değil her makinede duyulması için: host'ta gerçek temas, istemcide proxy'nin hız değişiminden (ani yön/hız kırılması) türetilir; ağ mesajı yok.
- **Bağımlılık:** CK-02, CS-01, CS-02 (ses aileleri).
- **Kabul:** Sandık piramidine girince tahta takırtısı duyuluyor ve 16 ses sınırı aşılmıyor; duran prop ses çıkarmıyor; istemcide de duyuluyor.
- **Durum (2026-11-13): uygulandı.** `Impact/PropImpact.cs`; builder'larda ortak `AddBody` (Playground/City/Arenas üçü de bunu kullanıyor) bileşeni ekler; eski sahneler için `NetworkProp.OnNetworkSpawn` de ekler (araba olmayan prop'lara). İstemcide hız kırılması ≥ 2 m/s; yakında (3 m) araba varsa çalmaz (o arabanın vuruşu). Sandık piramidi ve istemci dinlemesi yapılmadı. **Risk:** istemcide proxy hız tahmini titrerse yanlış ses çıkabilir; iki makinede dinlenmeli.

### CF-01 · Malzeme parçacıkları
- **Amaç:** Plan Bölüm 7 ilk üç satır.
- **Dosyalar:** `Fx/FxBursts.cs` (yeni `Impact(in ImpactEvent, Color carPaint)`; eski imza kalır), gerekirse `Fx/FxLibrary.cs` ve `Editor/FxLibraryBuilder.cs` (kıymık/cam için mevcut `Debris` ve `Spark` görünümleri yeniden kullanılır; yeni doku gerekirse burada), `Fx/CarFx.cs` (`PlayHit` içindeki efekt çağrısı).
- **İş:** Malzeme başına görünüm (Plan Bölüm 4 "Parçacık" sütunu). Kıvılcım yalnızca metal ve az miktarda betonda. Parçacıklar normal etrafında koni, `slide` yönüne savrulur. Çarpma kademesi ve üstünde araba renginde boya pulu. Parlama ışığı yalnızca çarpma+ kademede. Kare başına 3 patlama sınırı; "Görüntü efektleri" düşükken sayılar yarıya iner.
- **Bağımlılık:** CK-03.
- **Kabul:** `ImpactShots` görüntülerinde koni/saman/tahta vuruşunda kıvılcım yok; metalde var; boya pulu arabanın renginde. Derby yığılmasında kare süresi öncekinden kötü değil (`PerfLog`).
- **Durum (2026-11-13): uygulandı.** `FxBursts.Impact(in ImpactEvent, Color carPaint, Vector3 along)` ve `FxBursts.Scrape`; mevcut `sparks/smoke/blobs/tintSparks` sistemleri (yeni sistem yok). Kıvılcım yalnızca metal ve (az) betonda, Hit kademesinden; boya pulu ve parlama Smash'ten; kare başına 3; "Görüntü efektleri: Kapalı" iken yarı sayı. `CarFx.PlayHit` yeni imzayı çağırır; silah/mod vuruşları eski görünüm. `ImpactShots` görüntüleri ve `PerfLog` ölçümü alınmadı.

### CF-02 · Sürtünme durumu ve kıvılcımı
- **Amaç:** Plan Bölüm 1.3 satır 6.
- **Dosyalar:** yeni `Impact/CarScrape.cs` (araba bileşeni: durum + yayıcı), `Cars/CarController.cs` (`OnCollisionStay` içinde `CarScrape`'e temas bildirimi: nokta, normal, teğet hız, malzeme; tek çağrı), `Players/NetworkPlayer.cs` (1 baytlık sürtünme durumu çoğaltma).
- **İş:** Sürtünme = temas sürerken teğet hız ≥ 3 m/s. Durum: açık/kapalı, malzeme, şiddet (3 kademe), temas bölgesi (sol/sağ/ön/arka/tavan). Sahibi hesaplar, 1 bayt çoğaltılır, her makine yayıcıyı yerelde sürer. Metalde kıvılcım şeridi, betonda toz, tavan üstü kaymada sürekli kıvılcım; plastik/yumuşakta yok. Sürtünme sırasında `CarDamage`'a düşük hızlı çizik darbeleri (saniyede en çok 4; CH-02 gelince görünür olur).
- **Bağımlılık:** CK-03.
- **Kabul:** Lab'da bariyere 20° ile yaslanıp gidince kesintisiz kıvılcım; ayrılınca 0,2 sn içinde kesiliyor; ikinci makinede aynı görünüyor; duran arabada tetiklenmiyor.
- **Durum (2026-11-13): uygulandı.** `Impact/CarScrape.cs`; `CarController.OnCollisionStay` başında tek çağrı (`Scrape.Report`); `NetworkPlayer.scrapeState` (bayt: seviye 2 bit, malzeme 3 bit, bölge 3 bit). Proxy'de kıvılcım konumu bölgenin yüz ortası. Çizik darbeleri `CarDamage.Hit`'e eşdeğer hız 1,5 ile gider (görünmez; CH-02) ve `Scratched` olayı. **Not:** proxy'de çizik noktası yaklaşık, CH-02'de makineler arası aynı sonuç için sahibinden gönderilmeli. Lab: bariyere 12 m/s 20° → slide 11,3, seviye 2, ayrılınca 0,1 sn'de kapandı. İkinci makine denenmedi. **Düzeltilen hata (d7613b7 sonrası):** sürtünme sesinin `AudioSource`'u arabanın kendi objesinde; `loop.transform.localPosition = Vector3.zero` arabayı her sürtünmede dünya merkezine ışınlıyordu (sonra düşüp spawn'a dönüyordu). Satır kaldırıldı; lobide duvara 25 m/s sürtünme ile doğrulandı. **İkinci sürüm (kullanıcı isteği: daha detaylı, hıza bağlı, daha iyi ses):** kademe yerine sürekli ısı (hız × bastırma); `FxBursts.Scrape` katmanları (sürüklenen kıvılcım, uzun iz kıvılcımı, parlayan çekirdek, kor, boya/metal pulu, malzeme tozu/kırıntısı), temas ışığı, duvarda boya izi; ses `StickSlip` sentezi ile iki bant + tık. Ayrıntı: `docs/IMPACT_AUDIO_TUNING.md`. Lab'ın sürtünme atışı artık "yaslanıp gitme": araba bariyere paralel, bastırarak 16 m boyunca sürülür (bariyer/duvar 16 m, aralık 20 m).

### CS-04 · Sürtünme sesi
- **Amaç:** CF-02 durumunun sesi.
- **Dosyalar:** `Audio/SoundBank.Impacts.cs` (döngü örnekleri: metal-beton, metal-metal, tavan), `Impact/CarScrape.cs` (ses kaynağı; CF-02 ile sıralı çalışılır), gerekirse `Audio/CarAudio.cs` (yalnızca ses seviyesi ayarı paylaşımı).
- **İş:** Araba başına tek döngü kaynağı; şiddet ve perde teğet hıza bağlı; 80 ms'de açılır, 150 ms'de kapanır (tıkırtı olmasın). İki araba yan yana sürtünce tek ses (yakın olan).
- **Bağımlılık:** CF-02.
- **Kabul:** Bariyer boyunca sürtünme sesi hızla birlikte değişiyor; ayrılınca temiz kesiliyor; 8 arabada en çok 4 sürtünme sesi aynı anda.
- **Durum (2026-11-13): uygulandı** (`CarScrape` içinde). Araba başına tek `AudioSource`, 80 ms açılış / 150 ms kapanış, en yakın 4 ses, araba-araba çiftinde tek ses. `CarAudio.cs`'e dokunulmadı (ses seviyesi `GameSettings.EffectsVolume`).

### CS-05 · Karışım ve ayar turu
- **Amaç:** Plan Bölüm 5 son satır + genel denge.
- **Dosyalar:** `Impact/ImpactAudio.cs`, `Audio/CarAudio.cs` (kısa kısılma kancası), `Impact/ImpactSurfaceTable` varlığı.
- **İş:** Kaza kademesinde yerel oyuncuda motor/lastik 0,25 sn hafif kısılır. Malzeme başına ses seviyeleri ve mesafeler lab'da dengelenir; Derby, Sumo ve Yarış'ta birer tur dinlenip not çıkarılır.
- **Bağımlılık:** CS-02, CS-03, CS-04.
- **Kabul:** Üç modda kayıt (video) + ayar tablosu `docs/` altında; kırpılma (clipping) yok.
- **Durum (2026-11-13): kod kısmı uygulandı, dinleme yapılmadı.** `CarAudio.Duck` / `DuckFactor` (motor ve lastik; kaza kademesinde yerel oyuncuda %35, 0,25 sn); çağrı `ImpactFeel` içinde (görev `ImpactAudio` diyor, izleyici bilgisi orada olduğu için `ImpactFeel`). Ayar tablosu: `docs/IMPACT_AUDIO_TUNING.md` (dinleme notları ve videolar eksik).

### CD-01 · Kamera hissi
- **Amaç:** Plan Bölüm 8 ilk iki satır + "vuruş anı".
- **Dosyalar:** yeni `Impact/ImpactFeel.cs`, `Cameras/CameraShake.cs` (yönlü darbe eklenebilir), `Cameras/CameraDynamics.cs` (FOV darbesi kancası), `Players/NetworkPlayer.cs` (`HitFxRpc` içindeki sarsıntı satırı `ImpactFeel`'e taşınır), `Fx/CarFx.cs` (offline sarsıntı satırı).
- **İş:** Sarsıntı `weight`'e bağlı; dokunuş kademesinde yok. Kaza kademesinde 80–120 ms FOV darbesi + hafif vinyet. Yalnızca olaya karışan yerel oyuncuda; izleyici kamerasında yarı şiddet. Ayar ve azaltılmış hareketle ölçeklenir.
- **Bağımlılık:** CK-03.
- **Kabul:** Koni sarsmıyor; duvar-25 m/s belirgin; "Ekran sarsıntısı: kapalı" iken hiçbir kamera etkisi yok; `CameraDynamicsTests` geçer.
- **Durum (2026-11-13): uygulandı.** `Impact/ImpactFeel.cs` (`Play`, `ViewerOf`, `Shake`); `DrivingCameraMotion.Pulse/PulseFov` (`CameraDynamics.cs`) ve `ChaseCamera`'da lense tek satır. Dokunuşta sarsıntı yok, kaza kademesinde 110 ms FOV darbesi; izleyicide yarı şiddet; "Ekran sarsıntısı: Kapalı" → sarsıntı ve FOV darbesi yok. **Yapılmadı:** vinyet (post-process hacmine dokunmak gerekiyor). Depoda ayrı bir "azaltılmış hareket" ayarı yok; yalnızca sarsıntı ayarına bağlı. `CameraDynamicsTests` geçti.

### CD-02 · Gamepad titreşimi
- **Amaç:** Plan Bölüm 8 üçüncü satır; HUD planı Bölüm 12'deki titreşim kancasıyla ortak servis.
- **Dosyalar:** yeni `Input/Rumble.cs` (servis: darbe kuyruğu, sürekli kanal, cihaz yoksa boş), `Impact/ImpactFeel.cs`, `Core/GameSettings.cs` (titreşim ayarı), `UI/GameUI.Settings.cs` (ayar satırı; HUD görevleriyle sıralı), dil tabloları.
- **İş:** Kademe başına darbe (düşük motor = ağırlık, yüksek motor = sürtünme sürekli kanalı). Duraklatmada, menüde ve odak kaybında sıfırlanır. Ayar: kapalı / hafif / tam.
- **Bağımlılık:** CK-03; sürtünme kanalı için CF-02.
- **Kabul:** Gamepad'le koni: çok hafif tık; duvar: güçlü kısa darbe; bariyere sürtme: sürekli ince titreşim; oyun duraklayınca titreşim kesiliyor.
- **Durum (2026-11-13): uygulandı.** `Input/Rumble.cs` (`Controls.Rumble`: `Add` darbe, `Hold` sürekli kanal; duraklatma, `CarInput.Blocked` (menü), odak kaybı, `AudioListener.pause` iken sessiz). Ayar `GraphicsOptions.Rumble` ("Gamepad titreşimi": Kapalı/Hafif/Tam), ayarlar sayfasında kamera satırlarının altında. **Sapma:** ayar `GameSettings` yerine `GraphicsOptions`'ta (sayfa satırı hazır geliyor); ayarlar sayfası henüz `Loc.T` kullanmadığı için metin sayfadaki diğerleri gibi Türkçe yazıldı. Gamepad'le denenmedi.

---

## Faz 3 · Görsel hasar (paralel)

### CH-01 · Eziğin enerji ve kayma yönüyle ayarı
- **Amaç:** Plan Bölüm 6.1.
- **Dosyalar:** `Cars/CarDamage.cs`.
- **İş:** Derinlik/yarıçap `v_eq` × malzeme ezik çarpanı. `slide / speed` oranı yüksekse ezik kayma yönünde uzatılır (elips düşüş), derinlik azaltılır. `Amount` artışı aynı ölçekle. Her makinede aynı sonuç (yalnızca olay verisi kullanılır).
- **Bağımlılık:** CK-03.
- **Kabul:** Koni/saman ezik bırakmıyor; yan sürtme kapı boyunca oluk bırakıyor; iki ayrı `CarDamage` örneğine aynı olay dizisi verilince köşe konumları birebir aynı (test).
- **Durum (2026-11-13): uygulandı.** `CarDamage.ShapeOf(in ImpactEvent, DentSettings)`: derinlik/yarıçap eşdeğer hız × `ImpactSurfaceTable.dentScale`; ezik çarpanı 0,2'nin altındaki malzemede (plastik 0,15, yumuşak 0,1) hiç ezik yok. Kayma oranı (`slide / (slide + speed)`) 0,3 → 0,9 arası ezik arabanın boyuna 1 → 3,5 kat uzar ve %50'ye kadar sığlaşır (kayma yönü olayda olmadığı için arabanın uzunlamasına ekseni kullanılır: makineler arası aynı). Deformasyon statik `Deform` / `Scratch` fonksiyonlarına ayrıldı. Testler: `CarDamageTests` (yumuşak malzemede ezik yok, sürtme oluğu boyuna uzun, aynı olay dizisi → birebir aynı köşe ve maske).
- **Kullanıcı geri bildirimi sonrası (2026-11-13):** ezik şekli eski haline döndü (yuvarlak, buruşuk; malzeme çarpanı ve kayma uzatması kaldırıldı; yalnızca ezik çarpanı < 0,2 olan plastik/yumuşak malzemede ezik yok kuralı kaldı). Çizik ölçeği ~%60 küçüldü (`0,08 + 0,018·v + 0,2·kayma`, yarıçap daha dar) ve shader'da astar/çıplak metal eşikleri yükseltildi: 25 m/s duvarda yalnızca çamurlukta ince çizik ve küçük astar lekeleri. Başka arabanın boyasının geçmesi kaldırıldı (malzeme izleri - koni turuncusu vb. - kaldı). Kayma yalnızca çiziği uzatır (`scratchStretch`).
- **Çok vuruşta düzleşme düzeltildi (2026-11-13):** köşelerin içeri gitme sınırı (42 cm) sabit ve sert olduğu için çok vurulan tampon/kaputun bütün köşeleri aynı derinlikte duruyor, parça düz ve sadece kaymış ("eski haline dönmüş") görünüyordu. Artık sınır köşe başına değişken (0,72 – 1,28 kat, köşenin kendi konumundan) ve sınıra yumuşak yaklaşılıyor (%60'tan sonra azalan etki); 64 ezik dolsa da gövde ezilmeye devam ediyor (yalnızca `DentAt` listesi durur). Test: `Battered_StaysCrumpled` (40 vuruşta orta bölge derinlik farkı > 10 cm). Az köşeli parçalar (Dodge'un krom tamponu gibi birkaç köşeli çubuklar) geometrileri yüzünden bükülemez, yalnızca itilir/eğilir.

### CH-02 · Çizik ve boya maskesi
- **Amaç:** Plan Bölüm 6.2: kullanıcının "çizilme yok" şikâyeti.
- **Dosyalar:** yeni `Shaders/CarPaintDamage.shader` (ya da mevcut boya shader'ına ek; CK-00 doğrulama notundaki shader'a göre), `Cars/CarDamage.cs` (köşe rengi yazımı, `Repair` içinde temizleme), `Cars/CarVisuals.cs` (boya materyalinin yeni shader'la kurulması: kütüphane paleti ve `CarPaint` yolu), `Editor/PrototypeBuilder.CarModels.cs` (gerekirse köşe rengi kanalının korunması).
- **İş:** Köşe rengi R = çizik, G = is/kir, B = boş (ileride). Hit sırasında ezikle aynı düşüşle yazılır; dokunuş kademesi yalnızca R yazar. Çizik rengi olayın malzemesinden (son baskın renk malzeme başına araba özelliği olarak tutulur; köşe başına renk tutulmaz). Shader: nesne-uzayı gürültüyle maske kırılır; düşük değerde ince çizik, yüksekte astar/çıplak metal + pürüzlülük artışı. Önce iki modelde pilot (bir palet arabası, bir gerçekçi model), sonra hepsi.
- **Bağımlılık:** CK-03, CK-00 doğrulama notu (shader bilgisi).
- **Kabul:** Lab'da bariyere sürtünce kapıda çizik bandı; koniye vurunca turuncu sürtme izi; duvara sert vuruşta ezik çevresinde boya kalkması; tur başında temiz araba; ikinci makinede aynı görünüm; palet ve gerçekçi modelde çalışıyor; hasarsız arabanın görüntüsü öncekinden farksız (ekran görüntüsü karşılaştırması).
- **Durum (2026-11-13): uygulandı.** Yeni `Resources/Shaders/CarPaintDamage.shader` ("CarParty/Car Paint Damage"; URP Lit görünümü + UV3 maskesi: x çizik, y is). Plandan sapma: köşe rengi yerine **UV3** kullanıldı (modellerin kendi köşe renkleriyle çakışmasın diye). Maske nesne-uzayı gürültüyle kırılır: az → ince açık çizik + çarpılanın rengi (`_ScratchColor`: araba ise onun boyası, değilse `ImpactSurfaceTable.scratchColor`), orta → gri astar, çok → çıplak metal (metalik, pürüzlü). `CarVisuals.DamagePaint` boya materyalini (palet ve gerçekçi `CarPaint` yolu, ikisi de URP Lit) bu shader'a kopyalar; `PaintMaterial` özelliği eklendi. Her vuruş çizer (dokunuş: yalnızca çizik), tur başında `Repair` maskeyi temizler, `RepairPaint` yalnızca boyayı. **Hasarsız görünüm karşılaştırması:** aynı karede Lit ve yeni shader: ortalama fark 0,05/255, 360 000 pikselin 28'inde en çok 9/255 (kenar yumuşatma). Lab: 25 m/s duvarda kaportada boya kalkması/astar/çıplak metal göründü; bariyer sürtünmesinde temas köşesinde çizik. **Sınır:** krom tampon, ızgara gibi boya olmayan materyaller çizilmez (Dodge'da koni izi ön tampona düştüğü için görünmedi). Makineler arası: maske olaydan türer, ama olay noktası dünya uzayında gönderildiği için proxy'nin anlık konumu kadar kayabilir (mevcut ezik yolu ile aynı sınır).
- **Bölgesel boya (2026-11-14):** çizik artık köşe maskesine değil vuruş listesine yazılıyor: `Cars/PaintMarks.cs` (en çok 24 nokta/çizgi; gövdenin ölçeksiz uzayında konum, itme yönü, sürtünme çizgisi, yarıçap 0,14 + 0,011·v m, şiddet). Shader (`_HitSpot/_HitAxis/_HitIn`, `_BodyWorldToLocal`) maskeyi piksel başına hesaplar: iz, modelin köşe sayısından bağımsız olarak vurulan yerde kalır; itme yönündeki mesafe %35 sayıldığı için ezilen panel izini korur. Aynı noktaya tekrar vuruş aynı kayıtta birikir, liste dolunca en soluk iz yerini verir. UV3 maskesi yalnızca is için kaldı. Diziler yüzünden bu shader SRP batcher'a girmez (araba başına birkaç çizim). Test: `PaintMarks_StayWhereTheCarWasHit`. Lab: bariyer sürtünmesi ön çamurlukta küçük bir yama bıraktı, kaputun geri kalanı temiz; önden vuruşun izi çoğunlukla boya olmayan ızgara/tampona düştü.

### CH-03 · Far, stop ve sinyal kırılması
- **Amaç:** Plan Bölüm 6.3 ilk üç madde: "farların kırılması".
- **Dosyalar:** `Cars/CarLights.cs` (`Working`, lamba durumu, kırık lens görünümü), `Cars/CarDamage.cs` (`LampBroken(Vector3 point)` olayı ya da `CarLights`'ın ezik sonrası denetimi), `Fx/FxBursts.cs` (cam kırığı patlaması), `Impact/ImpactAudio.cs` (cam sesi çağrısı).
- **İş:** Lamba durumu sağlam → titriyor → kırık; kırık kalıcı (onarıma kadar). Geçiş anında lambanın konumunda cam kırığı parçacığı + cam sesi + kısa kıvılcım. Kırık lens koyu/çatlak görünür, ışık konisi ve parlama söner. Eski "çok sert vuruşta her yerde cam sesi" katmanı kaldırılır. Durum her makinede aynı olaydan türediği için ayrıca çoğaltılmaz; geç katılan oyuncu için mevcut ezik eşleme yolu neyse aynı (yoksa notla).
- **Bağımlılık:** CH-01, CS-02, CF-01.
- **Kabul:** Lab'da önden 15 m/s duvar: iki far kırılıyor, cam sesi farın yerinden geliyor, gece haritasında yol aydınlanmıyor; arkadan vuruşta ön farlar sağlam, stop kırık; hafif vuruşta yalnızca titreme. `VehicleLightCalibrator` ile ayarlanmış modellerde görünüm bozulmuyor.
- **Durum (2026-11-13): uygulandı.** `CarLights`: kırık lamba kümesi (onarıma kadar kalıcı, `CarDamage.Repaired` ile temizlenir); kırılma anında `FxBursts.Impact` cam kırığı + `FxBursts.Scrape` kıvılcımı + lambanın yerinden cam sesi + lens çevresine is (`CarDamage.Soot`). Kırılma iki yoldan: lambadaki ezik ≥ 12 cm (eskisi gibi) ya da **eşdeğer hızı ≥ 13 m/s olan bir vuruşun lambaya 1,3 m'den yakın düşmesi** (`CarDamage.HitTaken` olayı; noktasal ezik modeli düz bir duvarın bütün önü ezmesini temsil edemiyordu). `SoundBank.ImpactLayers`'tan yerden bağımsız `Glass` katmanı kaldırıldı. Lab (Dodge, model 10): önden 15 m/s → iki far + iki ön sinyal kırık; arkadan 14,6 → ön farlar sağlam, iki stop kırık; 6 m/s → hiçbir lamba kırılmadı. Gece haritası ve `VehicleLightCalibrator` modelleri denenmedi. Geç katılan oyuncu: ezik/lamba durumu çoğaltılmıyor (eski ezik yolu gibi; not).
- **Assetsville (SK_veh) arabaları:** bunlar farları `CarLights` lamba objeleriyle değil kendi `ImportedLampTest` bileşeniyle yakıyor (iki far için tek lens yüzeyi + iki ışık); `CarLights` bu modellerde kendi lamba kodunu atladığı için kırılma hiç denetlenmiyordu. Artık bu modellerde dört lamba noktası (ışıkların konumu, yoksa lens uçları, yoksa gövde köşeleri) aynı kurallarla (ezik ≥ 12 cm ya da ≥ 13 m/s vuruş 1,3 m içinde) kırılır; `ImportedLampTest.SetWorking` kırık tarafın ışığını, iki taraf da kırıksa lensi söndürür. Lab (model 18 SK_veh_Muscle_01): önden 15 m/s → iki far kırık, ön lens sönük, stoplar sağlam.

### CH-04 · Cam çatlağı
- **Amaç:** Plan Bölüm 6.3 son madde.
- **Dosyalar:** `Cars/CarDamage.cs` (cam bölgelerine yakın ezik denetimi), `Cars/CarVisuals.cs` (cam materyali değişimi), yeni çatlak dokusu/materyali `Art/` altında.
- **İş:** Modelde cam materyali/düğümü tanınır (ad sözlüğü; bulunamazsa model atlanır ve listelenir). Yakınındaki toplam ezik eşiği geçince çatlak görünüm; kaza kademesinde tavan/cam bölgesine vuruşta cam kırığı parçacığı.
- **Bağımlılık:** CH-03.
- **Kabul:** Takla sonrası tavan üstü inişte ön cam çatlıyor; cam düğümü olmayan modellerin listesi görev notunda.
- **Durum (2026-11-13): uygulandı.** `CarDamage` camı materyal adından bulur (glass/window/windshield/windscreen; alt mesh sınırlarıyla). Çatlama: camın çevresindeki toplam ezik ≥ 14 cm ya da kaza kademesinde vuruşun camın kutusuna 2 m'den yakın olması; kaza kademesinde ayrıca cam kırığı + cam sesi. Görünüm: opak camda (çoğu modelin camı opak ve **UV'siz**) hasar shader'ı nesne uzayında hücresel çatlak çizer, vuruşa en yakın noktadan 0,9 m yarıçapla yayılır; UV'li şeffaf camda kodla üretilmiş çatlak dokusu; UV'siz şeffaf camda görünüm yok (sayılır ama çizilmez). Onarımda eski materyal geri gelir. Lab: Dodge'da önden 25 m/s → ön cam köşeden çatladı. **Cam düğümü/materyali olmayan modeller:** palet arabaları 0 sedan, 2 hatchback-sports, 3 race, 4 race-future, 5 suv, 6 truck, 7 van (camları renk paletinin içinde). Takla sonrası tavan üstü iniş denenmedi.

### CH-05 · Derby'de hasar görünümünün oyun hasarına bağlanması
- **Amaç:** Plan Bölüm 1.3 satır 13 ve 6.5.
- **Dosyalar:** `Cars/CarDamage.cs` (duman kaynağı için dış girdi), `Modes/Party/DerbyMode.cs` (yalnızca görsel bağlama; kurallar değişmez), gerekirse `Cars/CarController.cs` (`Wear` okuma, salt okunur).
- **İş:** Aşınma verisi varken duman/buhar ön bölge aşınmasından; ön bölge dolunca siyah duman + ara sıra alev; arka bölgede egzoz tarafı dumanı. Tamir kiti alınınca çizik/is de silinir ve kısa parlama efekti. Aşınma yokken (diğer modlar) bugünkü `Amount` kuralı.
- **Bağımlılık:** CH-02.
- **Kabul:** Derby'de motoru %80 aşınmış araba, eziği az olsa da dumanlı; duvara sürtüp ezilmiş ama aşınmasız araba dumansız. Derby testleri geçer.
- **Durum (2026-11-13): uygulandı, `DerbyMode.cs`'e dokunmadan.** `CarDamage` her makinede çoğaltılan `CarController.Wear`'ı okur: aşınma varken kaput dumanı ön bölgeden (≥ 0,35; 0,85 üstünde ara sıra alev, `FxBursts.Flame`), arka bölge ≥ 0,5 → arkada duman; aşınma yokken eski `Amount` kuralı. Tamir kiti: tur oynanırken üç ya da daha çok bölge aynı anda azalınca boya ve is temizlenir (`RepairPaint`), ezikler kalır, yeşil parlama. Lab: ezik yokken ön %90 aşınma → siyah kaput dumanı + alev, arka %60 → arka duman. Derby içinde oynanarak denenmedi.

### CH-06 · Sarkan ve kopan parçalar (isteğe bağlı)
- **Amaç:** Plan Bölüm 6.4. Karar 12-2'ye bağlı.
- **Dosyalar:** yeni `Cars/CarLooseParts.cs`, `Cars/CarModelLibrary.cs` (model başına parça düğüm adları), `Editor/PrototypeBuilder.CarModels.cs`.
- **İş:** Önce envanter: hangi modelde tampon/kaput/ayna/spoiler ayrı düğüm. Ayrı olanlarda: çarpma kademesinde o bölgedeki parça sarkar (yay-sönüm sallanması, fizik gövdesi yok), kazada kopar ve 6 sn'lik çarpışmasız enkaz olur. Durum olaydan türer; ağ yükü yok.
- **Bağımlılık:** CH-01; envanter sonucu.
- **Kabul:** En az üç modelde ön tampon sarkıp kopuyor; parçası ayrı olmayan modeller etkilenmiyor; tur başında parçalar yerinde.

---

## Faz 4 · Gösteri ve cila

### CP-01 · Harita ve prop etiketleme
- **Amaç:** Plan Bölüm 9: tahmine kalan nesnelerin azaltılması.
- **Dosyalar:** harita builder'ları ve arena dosyaları (`Editor/PrototypeBuilder.*.cs`, `Scripts/Runtime/Modes/**/*Arena*.cs`, `*Rig.cs`, `*Layout.cs`); mod başına ayrı agent'a bölünebilir (Drift, Derby, Sumo, Yarış, Futbol, Hırsız Polis, Park, diğerleri).
- **İş:** CQ-02 raporunda "tahmin: Concrete" ya da yanlış çıkan çarpışmalı nesnelere `ImpactSurfaceTag`. Ortak yardımcı (`ArenaKit`) üzerinden üretilenlerde etiket yardımcıya eklenir.
- **Bağımlılık:** CK-02, CQ-02.
- **Kabul:** CQ-02 raporunda her harita için yanlış/varsayılan malzeme oranı %5'in altında.

### CP-02 · Kırılabilir proplar
- **Amaç:** Plan Bölüm 7 "Kırılabilir prop". Karar 12-3'e bağlı (öneri: yalnızca efekt).
- **Dosyalar:** yeni `Impact/BreakableProp.cs`, `Networking/NetworkProp.cs` (host'ta kırılma kararı ve herkese olay), `Editor/PrototypeBuilder.City.cs`, `Editor/PrototypeBuilder.Playground.cs`.
- **İş:** Malzemesi tahta/cam/plastik olan seçili proplar eşik üstü vuruşta bir kez kırılır: host karar verir, herkes kırılma efektini (kıymık/cam + ses) oynatır, gövde ve collider kapanır, tur başında geri gelir. Top, koni ve park arabası kırılmaz.
- **Bağımlılık:** CS-02, CF-01, CP-01.
- **Kabul:** Sandık piramidine 20 m/s ile girince ön sıradaki sandıklar parçalanıyor, arkadakiler devriliyor; istemcide aynı sandıklar kırılıyor; yeni turda hepsi yerinde.

### CF-03 · Yerde enkaz izi
- **Amaç:** Plan Bölüm 7 son satır.
- **Dosyalar:** `Fx/FxBursts.cs` ya da yeni `Impact/ImpactLitter.cs`.
- **İş:** Kaza kademesinde temas noktasının altına kısa ömürlü (6 sn) cam/plastik kırıntısı serpintisi; çarpışmasız; sahne genelinde en çok 8 serpinti.
- **Bağımlılık:** CF-01.
- **Kabul:** Kafa kafaya kazadan sonra yerde serpinti görünüyor ve sönüyor; sınır aşılmıyor.

### CM-01 · Mod ve silah vuruşlarının taşınması
- **Amaç:** Plan Bölüm 1.3 satır 12.
- **Dosyalar:** `Modes/CombatRaceMode.cs`, `Modes/FootballMode.cs`, `Modes/CopsAndRobbersMode.cs`, `Modes/Party/ParkingMode.cs`, `Modes/Party/LabyrinthMode.cs`, `Modes/Party/DerbyMode.cs` (yalnızca `PlayHitEverywhere` çağrıları), `Modes/ArenaHazards.cs` (`SoundBank.Bump/Crunch/Clank` ödünçleri).
- **İş:** Her çağrıya uygun malzeme ve kademe: mermi = metal bariyer dokunuşu (ezik yok, küçük kıvılcım), roket/mayın = kendi patlaması + sarsıntı, tutuklama/park cezası = hafif metal. HUD görevleri bu dosyalarda çalışıyorsa çağrı satırları dışına çıkılmaz.
- **Bağımlılık:** CK-03, CS-02.
- **Kabul:** Savaş Yarışı'nda makineli tüfek isabeti tampon sesi çalmıyor ve arabayı ezmiyor; mod testleri geçer.

### CM-02 · Mod bazlı ayar
- **Amaç:** Modların ihtiyacına göre küçük farklar.
- **İş:** Derby ve Sumo: çarpışma sesleri ve sarsıntı tam; Park Ustası ve Trafikte Saklambaç: dokunuş kademesi belirgin (hafif temas oyunun parçası); Gece Avı: çarpışma sesleri gürültü göstergesiyle tutarlı; Kırmızı Işık: kırmızıda çarpışma sarsıntısı kısılmaz. Yalnızca `ImpactSurfaceTable` / mod başına çarpan; kural değişikliği yok.
- **Bağımlılık:** CS-05, CD-01.
- **Kabul:** Her mod için bir cümlelik not + ayar değeri `docs/` altında.

### CQ-01 · Testler (CK-01'den itibaren sürekli)
- **Dosyalar:** yeni `Tests/PlayMode/ImpactTests.cs`.
- **İş:** (a) kütle → `v_eq` → kademe tablosu; (b) malzeme çözümleme (ad sözlüğü, etiket önceliği); (c) koni: ezik yok, ağır ses katmanı yok; duvar 20 m/s: ezik + ezilme katmanı; (d) iki `CarDamage` örneği aynı olaylarla aynı köşe ve köşe rengi; (e) RPC sınır denetimleri; (f) ses havuzu sınırı; (g) far durumu: sağlam → titriyor → kırık, onarımda sıfırlanma.
- **Bağımlılık:** CK-01.

### CQ-02 · Malzeme denetim aracı
- **Dosyalar:** yeni `Editor/ImpactSurfaceAudit.cs`; `Tests/PlayMode/MapAuditPlaytest.cs`'e bir bölüm.
- **İş:** Her haritada çarpışmalı nesneleri gezer, çözümlenen malzemeyi ve nasıl bulunduğunu (etiket / araba / ad / varsayılan) listeler; harita başına özet ve CSV. Yanlış görünen adlar için sözlük önerisi.
- **Bağımlılık:** CK-02.

### CQ-03 · Performans ve son ayar
- **İş:** 8 bot'lu Derby yığılması ve sandık piramidi referans sahneleri; `PerfLog` ile önce/sonra kare süresi, GC, eşzamanlı ses, parçacık sayısı. Düşük grafik ayarında ve Steam Deck çözünürlüğünde kontrol. Aşan bütçeler için sınırlar sıkılır.
- **Bağımlılık:** hepsi.
- **Kabul:** Referans sahnelerde kare süresi iş öncesine göre en çok %5 kötü; çarpışma kaynaklı GC tahsisi yok.

---

## Görev özeti

| Kimlik | Görev | Faz | Bağımlılık | Paralel mi |
|---|---|---|---|---|
| CK-00 | Hafif prop düzeltmesi + doğrulama | 0 | — | Evet |
| CS-01 | Ses havuzu ve sınırlayıcı | 0 | — | Evet |
| CK-01 | `ImpactEvent` ve olay üretimi | 1 | CK-00 | Tek başına (ortak dosyalar) |
| CK-02 | Malzeme çözümleme ve etiket | 1 | CK-01 | Evet |
| CK-03 | Ağ yükü + istemci prop olayı | 1 | CK-01, CK-02 | Tek başına (`NetworkPlayer`) |
| CK-04 | Çarpışma laboratuvarı | 1 | CK-01 | Evet |
| CS-02 | Malzeme ses setleri | 2 | CK-03, CS-01 | Evet |
| CS-03 | Prop'ların kendi sesi | 2 | CK-02, CS-01, CS-02 | Evet |
| CS-04 | Sürtünme sesi | 2 | CF-02 | — |
| CS-05 | Karışım ve ayar turu | 2 | CS-02, CS-03, CS-04 | — |
| CF-01 | Malzeme parçacıkları | 2 | CK-03 | Evet |
| CF-02 | Sürtünme durumu ve kıvılcımı | 2 | CK-03 | Evet |
| CF-03 | Yerde enkaz izi | 4 | CF-01 | Evet |
| CD-01 | Kamera hissi | 2 | CK-03 | Evet |
| CD-02 | Gamepad titreşimi | 2 | CK-03 (sürtünme için CF-02) | Evet |
| CH-01 | Ezik: enerji ve kayma yönü | 3 | CK-03 | Evet |
| CH-02 | Çizik ve boya maskesi | 3 | CK-03, CK-00 notu | Evet |
| CH-03 | Far, stop, sinyal kırılması | 3 | CH-01, CS-02, CF-01 | Evet |
| CH-04 | Cam çatlağı | 3 | CH-03 | — |
| CH-05 | Derby hasar görünümü | 3 | CH-02 | Evet |
| CH-06 | Sarkan/kopan parçalar (isteğe bağlı) | 4 | CH-01, envanter | Evet |
| CP-01 | Harita ve prop etiketleme | 4 | CK-02, CQ-02 | Evet (mod başına) |
| CP-02 | Kırılabilir proplar | 4 | CS-02, CF-01, CP-01 | — |
| CM-01 | Mod/silah vuruşlarının taşınması | 4 | CK-03, CS-02 | Evet |
| CM-02 | Mod bazlı ayar | 4 | CS-05, CD-01 | — |
| CQ-01 | Testler | sürekli | CK-01 | Evet |
| CQ-02 | Malzeme denetim aracı | 3 | CK-02 | Evet |
| CQ-03 | Performans ve son ayar | 4 | hepsi | — |

**HUD işiyle çakışma:** HUD görevleri `Players/NetworkPlayer.cs`, `Modes/Party/DerbyMode.cs`, `UI/GameUI.Settings.cs` ve `Input/` altında etkin. CK-03, CH-05, CD-02 ve CM-01 bu dosyalara girerken o an açık HUD görevi (özellikle M-05 Derby, G-02 gamepad) varsa sırayla çalışılır.

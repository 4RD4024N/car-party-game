# Zemin algılama: mimari kural

Araba altındaki zemini tanır; tutuş, sürtünme, toz, iz, lastik sesi ve titreşim buna göre değişir. Harita, pist, zemin mesh'i ya
da yeni bir zemin türü ekleyen herkes (insan ya da ajan) bu dosyaya uyar.

**Kapsam:** yeni zeminler ve o an üzerinde çalışılan harita. Eski haritalar ad ve renk tahminiyle çalışmaya devam eder; istenmedikçe
taranmaz ve tag'lenmez. Bir haritada yanlış zemin fark edersen söyle, topluca düzeltmeye girişme.

**Tek cümle:** arabanın değdiği her zemin ne olduğunu kendisi söyler; tahmine bırakılmaz.

## Nasıl çalışır

`DriveSurfaces` tekerleğin değdiği collider için şu sırayla bakar, ilk bulduğunu kullanır:

| Sıra | Kaynak | Ne zaman |
|---|---|---|
| 1 | `DriveSurfaceTag` (nesnede ya da üstünde) | Collider baştan sona tek zemin |
| 2 | `IDriveSurfaceProvider` (collider'ın yanında) | Aynı collider'da noktaya göre değişen zemin |
| 3 | `MapGrounds` (mesh'in üçgenlerine işlenmiş zemin) | Bütün zemini tek mesh olan, paletle boyanmış modelli harita |
| 4 | Collider, üst nesne ya da materyal adındaki anahtar kelime | Yalnızca eski haritalar |
| 5 | Doku ya da renk tahmini (yeşil: çim, kahverengi: toprak) | Son çare; yalnızca görüntü ve ses, tutuş asfalt kalır |
| 6 | `fallback`: asfalt | Hiçbir şey bulunamadı |

Zemin türleri `Assets/_Game/Resources/DriveSurfaces` altındaki asset'lerdir (Asphalt, Kerb, Grass, Gravel, Sand, Dirt, Concrete,
Pitch, Wood, Metal, Stone, Snow, Ice, LakeIce, Chocolate, Honey), listesi `DriveSurfaceRegistry.asset`'tedir.

## Kurallar

1. **Yeni haritada 1, 2 ya da 3 kullanılır.** 4, 5 ve 6 yeni iş için geçerli yol değildir.
2. Zemin, türüne göre ayrı collider'lara bölünür ve her birine `DriveSurfaceTag.Set(nesne, yüzey)` verilir. Bölünemiyorsa
   (terrain, bantlı yol) provider yazılır. Örnekler: `TrackDriveSurfaceProvider` (pist bantları), `CombatTerrainSurfaces` (terrain).
3. Provider emin olmadığı noktada `null` döner, yanlış zemin uydurmaz.
4. Zemin kodda adla istenir: `DriveSurfaceRegistry.Instance.Find("Gravel")`. Sonuç `null` ise sessizce geçilmez, `Debug.LogError` yazılır.
5. Collider'lar çalışırken kuruluyor ya da değişiyorsa iş bitince `DriveSurfaces.Forget()` çağrılır. `DriveSurfaceTag.Set` bunu kendisi yapar.
6. Görüntü ile his aynı şeyi söyler: çim görünen yer çim, kerb görünen yer kerb gibi sürülür. Yüzeyin türü değişince (asfalt
   çime dönünce) zemin de kontrol edilir; renk ya da ton ayarı bunu gerektirmez.
7. Tutuşu bütün haritada eşit kalması gereken modda zemin silinmez; sahneye `DriveSurfaceScene` konur ve `physicsStrength` 0 yapılır.
   Ses, toz ve iz yine çalışır.

## Tek mesh'li modelli harita (MapGrounds)

Çim, yol ve kum aynı mesh'teyse materyal adı bütün haritayı tek zemin yapar (eski golf sahasında taş yol da çim gibi sürülüyordu).
Bu haritalarda hangi palet renginin hangi zemin olduğu `Scripts/Editor/MapGroundsBaker.cs` içindeki tabloya yazılır. Renklerin anlamı
modelin `ArtSource/Maps/_build` betiğindedir.

- `drives: true` ise tutuş da değişir. `false` ise yalnızca ses, toz ve iz değişir, tutuş asfalt kalır (mod dengesi).
- Tablo değişince **Car Party → Surfaces → Bake Map Grounds** çalıştırılır. Model yeniden içe aktarılınca kendisi çalışır.
- Tabloda olmayan renk konsola uyarı yazar ve asfalt sayılır.

## İstenen zemin yoksa

Önce gerçekten yeni bir tür mü, ona bak. Sesi, tozu, izi ya da tutuşu var olanlardan **belirgin biçimde farklı olacaksa** yenisi
oluşturulur, en yakına benzetilmez (çamur toprak değildir). Yalnızca rengi ya da dokusu farklıysa var olan tür kullanılır (krem beton da
`Concrete`, kırmızı asfalt da `Asphalt`'tır). Yeni tür için:

1. Zemini `DriveSurfaceRegistry.CreateDefault` içinde `Make("Mud", s => { ... })` ile tanımla. Ad İngilizce ve tek kelime olur.
2. Değerleri doldur: `grip` (asfalt 1, gevşek zemin yaklaşık 0,6), `rollingDrag`, toz ve iz rengi, `rollSound`, `landingSound`.
   Yalnızca ses ve görüntü değişecekse `grip` 1 ve `rollingDrag` 0 kalır.
   Yumuşak zeminse `sink` (m; çim 0,03, kum 0,06, kar 0,07) verilir, yoksa orada iz ezilmez. Sert zeminde kayarken çıkan kırıntı `chips`,
   parçanın biçimi `debris` (çim parçası, kar topağı, tahta kıymığı, buz kırığı, asfalt kırıntısı..).
3. `registry.surfaces.AddRange` listesine ekle. Sıra önemlidir: anahtar kelimesi daha özel olan önce gelir.
4. Unity'de **Car Party → Surfaces → Create Drive Surface Assets** çalıştır. Eksik asset'i oluşturur ve kayda ekler, var olan
   asset'lerin ayarına dokunmaz. Asset'i elle oluşturma; sonraki ince ayar inspector'dan yapılır.
5. Adını `DriveSurfaceRegistryTests` listesine ekle. Kod ile yeni asset'i aynı commit'te gönder.

## Ezilen zemin (GroundPress)

Lastik; çim, kum, toprak ve karda iz bırakır: `Fx/GroundPress.cs` kameranın çevresinde dolaşan bir iz dokusuna yazar, zeminin gölgelendiricisi
bunu okur. Mesh değişmez, fizik etkilenmez. İki şey gerekir:

- Zeminin `DriveSurface.sink` değeri 0'dan büyük.
- Malzemenin gölgelendiricisi `GroundPress.hlsl`'yi içerir ve ışıktan önce `GroundPress(p, n, albedo, smoothness, occlusion)` çağırır. Hazır
  olanlar: RaceGround/RaceLit, MapPainted, MapGround, SurfaceTriplanar, ParkSkiSnow, PitchGround, RaceGrass, MapGrass.

Ayarlar > Görüntü'den kapatılır ya da azaltılır (`GraphicsOptions.GroundRuts`). Editörde bakmak: `MapBench.Run ... -ruts`. Yükü ölçmek:
`MapGpuCost.Batch -scenes <harita> -press`. Gölgelendirici değişince `MapBench.Run -do CarParty.EditorTools.MapBench.Shaders` hepsini derletir.

## Asset sınıflarında önbellek

`ScriptableObject` içindeki önbelleğin "dolu" işareti (sayaç, bool) `[System.NonSerialized]` olur. Unity editörde derleme sonrası özel
sayıları korur ama `Dictionary`'yi korumaz. İşaret dolu, sözlük boş kalınca hiçbir zemin bulunamadı ve asfalt çim gibi sürüldü.

## Bitirmeden önce

Kullanıcı istemedikçe ajan oyunu başlatmaz ve PlayMode testi çalıştırmaz (bilgisayarın belleği yetmiyor); sürerek denenecekleri kullanıcıya yazar.

**Ajan, editörde:**

- [ ] **Car Party → Surfaces → Log Ground Of Selection** seçili nesnelerde beklenen zemini yazıyor mu?
- [ ] Yeni eklenen, arabanın değdiği collider'ların hepsinde tag ya da provider var mı?
- [ ] `DriveSurfaceRegistryTests` geçiyor mu? (EditMode)

**Kullanıcı, oyunda:**
- [ ] Yeni zemin türlerinin üstünden geçince ses, toz ve tutuş değişiyor mu?
- [ ] Asfalta dönünce normale geliyor mu?

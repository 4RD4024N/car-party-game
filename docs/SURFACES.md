# Zemin algılama: mimari kural

Araba altındaki zemini tanır; tutuş, sürtünme, toz, iz, lastik sesi ve titreşim buna göre değişir. Harita, pist, zemin mesh'i ya
da yeni bir zemin türü ekleyen herkes (insan ya da ajan) bu dosyaya uyar.

**Tek cümle:** arabanın değdiği her zemin ne olduğunu kendisi söyler; tahmine bırakılmaz.

## Nasıl çalışır

`DriveSurfaces` tekerleğin değdiği collider için şu sırayla bakar, ilk bulduğunu kullanır:

| Sıra | Kaynak | Ne zaman |
|---|---|---|
| 1 | `DriveSurfaceTag` (nesnede ya da üstünde) | Collider baştan sona tek zemin |
| 2 | `IDriveSurfaceProvider` (collider'ın yanında) | Aynı collider'da noktaya göre değişen zemin |
| 3 | Collider, üst nesne ya da materyal adındaki anahtar kelime | Yalnızca eski haritalar |
| 4 | Doku ya da renk tahmini (yeşil: çim, kahverengi: toprak) | Son çare; yalnızca görüntü ve ses, tutuş asfalt kalır |
| 5 | `fallback`: asfalt | Hiçbir şey bulunamadı |

Zemin türleri `Assets/_Game/Resources/DriveSurfaces` altındaki asset'lerdir (Asphalt, Kerb, Grass, Gravel, Sand, Dirt, Concrete,
Pitch, Wood, Metal, Stone, Snow, Ice), listesi `DriveSurfaceRegistry.asset`'tedir.

## Kurallar

1. **Yeni haritada 1 ya da 2 kullanılır.** 3, 4 ve 5 yeni iş için geçerli yol değildir.
2. Zemin, türüne göre ayrı collider'lara bölünür ve her birine `DriveSurfaceTag.Set(nesne, yüzey)` verilir. Bölünemiyorsa
   (terrain, bantlı yol) provider yazılır. Örnekler: `TrackDriveSurfaceProvider` (pist bantları), `CombatTerrainSurfaces` (terrain).
3. Provider emin olmadığı noktada `null` döner, yanlış zemin uydurmaz.
4. Zemin kodda adla istenir: `DriveSurfaceRegistry.Instance.Find("Gravel")`. Sonuç `null` ise sessizce geçilmez, `Debug.LogError` yazılır.
5. Collider'lar çalışırken kuruluyor ya da değişiyorsa iş bitince `DriveSurfaces.Forget()` çağrılır. `DriveSurfaceTag.Set` bunu kendisi yapar.
6. Görüntü ile his aynı şeyi söyler: çim görünen yer çim, kerb görünen yer kerb gibi sürülür. Materyal değişince zemin de kontrol edilir.
7. Tutuşu bütün haritada eşit kalması gereken modda zemin silinmez; sahneye `DriveSurfaceScene` konur ve `physicsStrength` 0 yapılır.
   Ses, toz ve iz yine çalışır.

## İstenen zemin yoksa

En yakın zemine benzetilmez, yenisi oluşturulur:

1. Zemini `DriveSurfaceRegistry.CreateDefault` içinde `Make("Mud", s => { ... })` ile tanımla. Ad İngilizce ve tek kelime olur.
2. Değerleri doldur: `grip` (asfalt 1, gevşek zemin yaklaşık 0,6), `rollingDrag`, toz ve iz rengi, `rollSound`, `landingSound`.
   Yalnızca ses ve görüntü değişecekse `grip` 1 ve `rollingDrag` 0 kalır.
3. `registry.surfaces.AddRange` listesine ekle. Sıra önemlidir: anahtar kelimesi daha özel olan önce gelir.
4. Unity'de **Car Party → Surfaces → Create Drive Surface Assets** çalıştır. Eksik asset'i oluşturur ve kayda ekler, var olan
   asset'lerin ayarına dokunmaz. Asset'i elle oluşturma; sonraki ince ayar inspector'dan yapılır.
5. Adını `DriveSurfaceRegistryTests` listesine ekle. Kod ile yeni asset'i aynı commit'te gönder.

## Asset sınıflarında önbellek

`ScriptableObject` içindeki önbelleğin "dolu" işareti (sayaç, bool) `[System.NonSerialized]` olur. Unity editörde derleme sonrası özel
sayıları korur ama `Dictionary`'yi korumaz. İşaret dolu, sözlük boş kalınca hiçbir zemin bulunamadı ve asfalt çim gibi sürüldü.

## Bitirmeden önce

- [ ] Haritadaki her zemin türünün üstünden bir kez geç: ses, toz ve tutuş değişiyor mu?
- [ ] **Car Party → Surfaces → Log Ground Of Selection** seçili nesnelerde beklenen zemini yazıyor mu?
- [ ] Asfalta dönünce normale geliyor mu?
- [ ] Yeni collider'ların hepsinde tag ya da provider var mı?
- [ ] `DriveSurfaceRegistryTests` geçiyor mu?

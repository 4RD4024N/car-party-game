# Parti haritaları üretici

Parti modlarının haritaları artık kodla kutu dizerek değil, tarifle yapılır: Blender betiği modeli ve listeyi üretir, Unity bundan hazır bir
prefab kurar, mod onu tek satırla sahneye koyar. Sumo haritalarıyla aynı parça dili (SumoKit) ve aynı malzemeler kullanılır.

```
ArtSource/Maps/_build/Party<Mod>.py      tarif (bir ya da birkaç harita), MAPS = {'id': fonksiyon}
        │  blender -b --factory-startup --python ArtSource/Maps/_build/PartyMaps.py -- <id>
        ▼
Assets/_Game/Art/Arenas/Party/<id>.fbx  +  ArtSource/Maps/PartyPlans/<id>.built.json
        │  Unity: bakım (PrototypeBuilder.Auto) ya da Car Party > Maps > Party > Update  (damga değişmişse kurar)
        ▼
Assets/_Game/Resources/PartyMaps/<id>.prefab
        │  PartyMap.Load("<id>", arenaRoot, merkez)
        ▼
mod: map.Points("start"), map.Moving("table"), map.HasFloor(yer)
```

## Tarif

`b` bir `PartyMaps.Party` nesnesidir. Ölçüler Unity metresidir: x sağ, y yukarı, z ileri; orta (0,0,0).

- `b.lay(floors, ramps)`: plan. Zemin `dict(poly=[(x,z)..] | circle=[x,z,r] | box=[x,z,w,d,yaw], y=0, holes=[..])`, rampa
  `dict(a=[x,z], b=[x,z], width=, y0=, y1=)`. Sonra `b.floors(lambda f: ('Concrete', 'Slab_8b8c86'), edge=, step=, skirt=, below=, patches=)`.
- Düz olmayan zemin: `b.land(height, malzeme, reach, near, name='FLOOR_Sand_smooth_ground')`. `paint`/`steep` ile yer yer başka malzeme.
- Şekiller: `b.box`, `b.cylinder`, `b.lathe`, `b.ball`, `b.solid`, `b.grid`, `b.sheet` (uv'li: akan şeyler), `b.wall`, `b.fence`, `b.gable`.
  `At(b, x, y, z, yaw)` kendi yönünde çizer. Hazır parçalar: `PartyKit.py` (parapet, lamp_mast, container, tyres, drum, stone, shut),
  `SumoTower.py` (beam, mast, boom, strip, house), `SumoPlaces.py` (loft, tube, panel, sea, dashes, hatch, tyre_marks, smooth, fbm).
- `b.point(ad, x, y, z, yaw)`: modun isteyeceği yer. `start` noktalarını üretici kendisi denetler (bir şeyin içinde mi, birbirine yakın mı).
- `b.roads()`: botların yol noktaları (`nav`), katı her şey çizildikten sonra.
- `b.hub(ad, x, y, z, yaw, axis, speed, body)`: oynayan parça. `HUB_<ad>_<parça>__<Malzeme>` adlı mesh'ler kendi orijininde çizilir.
- `b.prop(prefab, x, y, z, yaw, scale)` / `b.scatter(..)`: var olan prefab'lar (yol `Assets/_Game/` altında, uzantısız).
- `b.lamp(x, y, z, renk, güç, menzil)`: gerçek ışık; harita başına en çok altı yedi.
- `b.material(kind, yol)`: o kind'i projedeki bir malzemeyle giydirir (kendi gölgelendiricin için).
- `b.air = dict(style=, sun=[eğim, yön, 0], sunColour=, sunPower=, fog=, haze=, sky=, above=, side=, under=, reach=)`, `b.water_look = dict(..)`.
  `style` bir `SkyStyle` adıdır. `reach` bu ışığın geçerli olduğu yarıçaptır, haritanın en uzak köşesini kapsamalı.
- Bütün haritaya bir şey yapan parçalar sumodaki gibidir: `b.run` (tren), `b.jets`, `b.traffic`, `PLATE_`.

## Ad kuralı

`<ÖNEK>_<parça>__<Kind>_<rrggbb>[_ek]`. Aynı adlı her şey tek mesh olur: parça adını az tut.

| Önek | Ne olur |
| --- | --- |
| `FLOOR_<Yüzey>_` | görünür, collider'lı, zemini söyler (`Resources/DriveSurfaces` adı: Asphalt, Concrete, Grass, Sand, Dirt, Snow, Metal, Wood..) |
| `SOLID_` | görünür, collider'lı |
| `COL_` | yalnız collider |
| `DECO_` | yalnız görünür |
| `LOD_<ad>_<0..2>_` | yalnız görünür, üç uzaklık kademesi; her ad bir grup. `LOD_wide<n>_`: araba ve heykel boyu, daha uzağa kadar tam çizilir |
| `WATER_` | su (`b.water_look`) |
| `HUB_<ad>_` | oynayan parça; `HUB_<ad>_solid` iter |

Kind'ler `Map Painted` malzemesidir: Paint, Concrete, Brick, Wood, Metal, Corrugated, Fabric, Roof, Stone (moloz taş örgü), Plaster, Paver, Brushed,
Rust, Weave, Straw, Bark, Asphalt, Turf (çim), Earth, Sand, Gravel, Cliff, Strata, Snow, Slab, Screed, Deck, Plate, Basalt, Glass. Ayrıca `Glow_`,
`Void_` (sisin açmadığı karanlık), `Facade*` (pencereli cephe), `Flow_`, `Lava_`, `Fire_`. Ek: `runs` (yağmur izi), `wet`, `damp`, `hot`, `warm`,
`cap<rrggbb>` (üstünde ot/kar), `worn<rrggbb>` (altı çıkmış boya), `leaf` ve `dim` (kenar ışığı kısık: yaprak ve gece taşı beyazlamaz).

## Var olan haritanın modelini geliştirmek

- Oynanış yerinde kalsın diye katı şeyin eski biçimi `COL_<parça>__none` olarak çizilir, yeni model `DECO_` ya da `LOD_wide` olarak üstüne gelir
  (`PartyRedLight.py`: `warrior`, `wreck`, `column`). Yeni süs kendi rastgele sayısını kullanır (`RuinsKit.rng`); `b.random` sırası bozulursa
  yerleşim kayar. Bitince collider'ı ve `built.json` noktalarını eskisiyle karşılaştır.
- `RuinsKit.py`: taş döşeme (`courses`, `rings`), sütun ve saçaklık, mangal, servi, çit, çalı, sarmaşık, şelale, sarkıt, yelkenli, uzak ev.
  `b.bevel`, `b.round`, `b.crag`, `b.square` kenarları kırar, yuvarlatır; istemeyen tarifte verilmez.
- Döşeme deseni malzemenin detay haritasına bırakılmaz: Detay ayarı düşükse `Paver` düz renk görünür. Taşlar tek tek, iki üç tonda `Slab` çizilir.

## Bakmak ve denemek

- Editör açıkken: `SceneStills.TakeParty(id, klasör, etiket, "ad=x,y,z,tx,ty,tz,fov;..", false, 1280, detay)` arabalı kareleri alır, yükü
  döndürür, açık sahneyi geri getirir. Öncesi ve sonrası aynı noktalardan; `detay` 0.6 düşük, 2 yüksek.
- `bash Logs/u.sh <log adı> -executeMethod CarParty.EditorTools.ArenaStills.Capture -tag v1 -arenas "Bomb:0,Bomb:1"`: prefab'ı günceller, moda
  haritayı kurdurur, kareleri `ArtSource/Renders/arenas`'a, yükü konsola yazar. `-views "ad=x,y,z,tx,ty,tz,fov;.."` orta noktadan ölçülür.
- Yük bütçesi: araba kamerasından 200 çizim ve 150 bin üçgenin altı; gölgede 100 bin. Aynı malzemeyi aynı parçada topla, ağaçları seyrelt.
- Yazı modele konmaz, ışık konisi modellenmez, ince direk konmaz (`docs/ART_DIRECTION.md`). Mod haritayı kaldırınca `arenaRoot` silinir.

# Car Party — savaş yarışının yeni güçlendirme simgeleri (Blender MCP'ye tek prompt)

Car Party adlı Unity araba parti oyununun **savaş yarışı** modunda pistte dönen güçlendirme kutuları var. Kutunun içinde,
içinden çıkacak silahın küçük bir simgesi görünüyor. İlk 9 silahın simge modeli var. Sonradan eklenen **9 silahın
modeli yok**; oyun şimdilik onları kodla, birkaç temel şekilden kuruyor. Bu 9 simgeyi Blender'da, mevcut simgelerle aynı
dilde yap ve FBX olarak dışa aktar.

**Mevcut simgelere, kutuya, mermilere, montaj parçalarına ve koda dokunma.**

## Mevcut simgeleri önce incele

- **Kaynak kod:** `ArtSource/Weapons/_build/build_weapons.py`. İçinde `icon_rocket`, `icon_homing`, `icon_gun`,
  `icon_mine`, `icon_oil`, `icon_shock`, `icon_nitro`, `icon_shield`, `icon_emp` ve `icon_mystery` var.
  - Yardımcılar: `Ax`, `lathe`, `annulus`, `prism_poly`, `ext_poly`, `rocket_body`, ayrıca `arena_lib`'ten `MB`.
- **Sahne:** `ArtSource/Weapons/Weapons.blend`.
- **Ölçüler:** `ArtSource/Weapons/_build/weapons_info.json`. Örnekler:
  - Icon_Rocket 0.52 × 0.52 × 0.8 m,
  - Icon_Shield 0.72 × 0.2 × 0.78 m,
  - Icon_Emp 0.68 × 0.19 × 0.76 m.
- **Bağlam:** Kutu (`PickupBox`) 1.4 m'lik bir küp. Simge onun ortasına konuyor.
- **Kodla kurulan geçici simgeler:** `Assets/_Game/Scripts/Runtime/Modes/CombatRaceNet.cs` içindeki `BuiltIcon`. Fikir
  olarak onlara bakabilirsin ama kopyalama; amaç onlardan daha iyi, mevcut simgelerle uyumlu modeller.

Yeni simgeler bu dili sürdürsün:
- keskin, köşeli, low-poly,
- düz renkli (flat shaded),
- tek renk üstüne bir iki açık vurgu (beyaz ya da açık ton) ve koyu metal ayrıntı.

## Yapılacak simgeler

| Dosya (anahtar) | Silah (oyunda ne yapıyor) | Simge fikri | Ana renk |
|---|---|---|---|
| `Icon_Teleport` | Öndeki ya da arkadaki arabayla yer değiştirir. | Birbirinin yönüne giden iki kalın ok (⇄), yan yana iki yarım halka ok da olur. | `#33FFC7` |
| `Icon_Leader` | Yarışın liderine giden füze. | Taç (3 sivri uç, uçlarda küçük top, gövdesinde bir iki taş). Füze **çizme**: güdümlü roket simgesiyle karışır. | `#FFC726` |
| `Icon_Hook` | Öndeki arabaya kanca atıp ona doğru çekilir. | Halkalı sap, kıvrık uç ve tırnaklı (barbed) bir kanca; sapta kısa bir zincir halkası olabilir. | `#BFC7D9` |
| `Icon_Ghost` | Birkaç saniye arabaların içinden geçer, hiçbir şey değmez. | Çarşaf hayalet: yuvarlak tepe, dalgalı alt kenar, iki koyu göz (önde **ve** arkada). | `#C7E6FF` |
| `Icon_Smoke` | Arkaya duman bulutu bırakır. | 4–5 köşeli küreden oluşan bir bulut kümesi; alt tarafı biraz daha açık ton. | `#8C8C94` |
| `Icon_FakeBox` | Arkaya, "?" kutusu kılığında bir mayın bırakır. | Küçük bir kutu (kutunun mini hali) ve iki yüzünde kalın bir "!" işareti; ya da altından iki sivri diş çıkan bir "?" kutusu. Mystery simgesiyle karışmasın. | `#FF73B3` |
| `Icon_Jump` | Araba havaya sıçrar. | Rampa ya da yay üstünde yukarı bakan kalın bir ok. Nitro'nun alevli tüpüne benzemesin. | `#8CFF4D` |
| `Icon_BoostThief` | Öndeki ya da arkadaki arabanın boost'unu kendine çeker. | At nalı mıknatıs; kutup uçları beyaz, arasında küçük bir enerji kıvılcımı ya da şimşek. | `#FF8CF2` |
| `Icon_Mirror` | Birkaç saniye roketleri, EMP'yi ve hırsızlığı geri yollar. | Yuvarlak ya da oval el aynası: koyu altın çerçeve, açık mavi-beyaz cam ve camın üstünde çapraz bir parlama şeridi (önde **ve** arkada). | `#D9F2FF` |

Ana renkler oyundaki `Weapons.Color` değerleriyle aynı. Aynısını kullan. Vurgu ve ayrıntı için mevcut sabitler var:
`WHITE`, `METAL`, `GRAY`, `BLACK`, `LIGHT`. Gerekirse ana rengin bir açık tonunu ekle.

## Genel kurallar

- **Tek mesh:** Her simge tek mesh nesnesi olsun, `DECO_<Anahtar>` adıyla. Birim metre, Blender Z yukarı, ölçek 1,
  modifier'lar uygulanmış.
- **Boyut:** En uzun kenar **0.8 m'yi geçmesin** (mevcutlar 0.76–0.8). Sınır kutusunun merkezi orijinde olsun.
- **Yön:**
  - **Düz simgeler** (ok, ayna, mıknatıs, hayalet gibi bir yüzden okunanlar): EMP ve kalkan gibi **XZ düzleminde**
    dursun, kalınlık Y ekseninde (0.1–0.2 m). Yazı yönü Z yukarı olsun.
  - **Hacimli simgeler** (taç, bulut, kutu): Z'de dik dursun.
- **Her yönden okunsun.** Kutu Unity'de dikey eksen etrafında dönüyor, yani simgenin önü de arkası da görünüyor.
  - Düz simgelerin **iki yüzünde de** aynı çizim olsun: gözler, "!", parlama şeridi.
  - Bir ok yönü olan simgelerde (Teleport, Jump) arkadan bakınca ayna görüntüsü olması sorun değil.
- **Mevcut 9 simgeyle karışmasın.** Silüetten bile ayrılsın: roket, güdümlü roket, taramalı, mayın, yağ, şok halkası,
  nitro, kalkan, EMP ve "?" var.
- **Üçgen sayısı:** Simge başına 70–500 üçgen.
- **Renk ve malzeme:** Tek malzeme ve tek doku kullan: `Assets/_Game/Art/City/city_palette.png`.
  - Her yüzün UV'si paletin tek bir renk hücresine otursun. `arena_lib`'in `MB.face/box` ve `cell_of('#RRGGBB')`
    yardımcılarıyla çalış.
  - Paletin mevcut hücrelerini **değiştirme**; yeni renkler yalnızca boş hücrelere gider (`L.finish` bunu yapar).
    Eklenen yeni hücreleri raporda listele.
- **Kod ile kur, yeniden üretilebilir olsun:**
  - Yeni betik: `ArtSource/Weapons/_build/build_icons_new.py`. Yardımcıları `build_weapons`'tan import et; o dosya
    `__main__` korumalı, import edince bir şey kurmaz. `build_weapons.py`'yi **değiştirme**.
  - Kaynak dosyayı `ArtSource/Weapons/NewIcons.blend` olarak kaydet.
- **Dışa aktarım:** Her simge ayrı FBX olsun: `Assets/_Game/Art/Resources/Weapons/<Anahtar>.fbx`.
  - `build_weapons.py`'deki `export_one` ile birebir aynı ayarları kullan: `axis_forward='-Z', axis_up='Y',
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE',
    object_types={'MESH'}, add_leaf_bones=False, bake_anim=False`.
  - Dışa aktarırken nesneyi orijine al.
  - **.meta dosyası yazma.**

## Kontrol (bitirmeden önce)

1. **Okuma kontrolü:** Her FBX'i Blender'a geri import et.
   - Boyutu, sınır kutusu merkezini, üçgen sayısını ve UV'lerin hücre içinde kalıp kalmadığını ölç.
   - Sonucu `ArtSource/Weapons/_build/new_icons_info.json`'a yaz. Format `weapons_info.json`'daki gibi olsun.
2. **Önizleme:** Her simgeden bir render al: `ArtSource/Renders/icon_<Anahtar>.png`.
   - Önden, 45° yandan ve arkadan üç kare olsun.
   - Simge, `PickupBox` ölçüsünde yarı saydam bir kutunun içinde dursun; kutuyu ayrı bir kare olarak da göster.
   - Açık gri zemin, tek sert ışık.
3. **Ayırt edilebilirlik kontrolü:** 18 simgenin hepsini (9 eski, 9 yeni) yan yana küçük boyutta tek bir resimde göster:
   `ArtSource/Renders/icons_all.png`. Hiçbir iki simge silüetten karışmasın.
4. **Kısa özet yaz:**
   - hangi simgeler üretildi,
   - boyutları ve üçgen sayıları,
   - paletin yeni hücreleri,
   - tasarımda tablodan saptığın bir şey varsa nedeni.

## Yapma listesi

- Mevcut simgelere, `PickupBox`'a, mermilere, montaj parçalarına, `build_weapons.py`'ye, `Weapons.blend`'e, palette var
  olan hücrelere, sahnelere ve `.cs` dosyalarına dokunma.
- Yazı (harf, kelime) koyma. "!" ve "?" gibi tek işaretler geometri olarak olabilir.
- Gradient, doku boyama ya da ayrı malzeme kullanma; yalnızca palet hücreleri.

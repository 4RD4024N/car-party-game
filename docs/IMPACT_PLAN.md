# Car Party — Çarpışma, Hasar ve Efekt Planı

> Kapsam: arabanın arabaya, duvara/çevreye ve proplara çarpması; bunun sesi, parçacık efekti, görsel hasarı (ezik, çizik, far/cam), kamera ve gamepad hissi; online eşleme.
> Kapsam dışı: çarpışma **fiziği** (itme, momentum paylaşımı, proxy/echo mantığı) ve Derby'nin puan/hasar kuralları. Bunlar çalışıyor; bu plan yalnızca "çarpışma nasıl duyuluyor, görünüyor, hissediliyor" katmanını değiştirir.
> İlgili dosyalar: görevler `docs/IMPACT_TASKS.md`.
> Dayanak (okunan kod): `Cars/CarController.cs` (Crash, OnCollisionEnter, Shove), `Cars/CarDamage.cs`, `Cars/CarLights.cs`, `Cars/CarVisuals.cs`, `Fx/CarFx.cs`, `Fx/FxBursts.cs`, `Fx/FxLibrary.cs`, `Fx/GroundSurface.cs`, `Audio/SoundBank.cs`, `Cameras/CameraShake.cs`, `Cameras/CameraDynamics.cs`, `Networking/NetworkProp.cs`, `Players/NetworkPlayer.cs` (HitFxRpc, prop dokunuşları), `Modes/Party/DerbyMode.cs`, `Editor/PrototypeBuilder.Playground.cs / .Props.cs / .City.cs`.
> Sınır: inceleme kod okumasıyla yapıldı; oyun çalıştırılıp dinlenmedi. Depo genelinde arama yapılamadı (yaklaşık 60 dosya okundu); "yok" denen şeyler bu dosyalar için geçerlidir ve ilk görevde (CK-00) doğrulanır.

---

## 1. Mevcut durum: ne iyi, ne eksik

### 1.1 Bugün bir çarpışmada ne oluyor

```
CarController.OnCollisionEnter
 ├─ araba ↔ araba : ShoveFrom → ApplyShove → Bumped(other, impact)      eşik: 3 m/s
 └─ diğer her şey : Crash(collision)        → Bumped(null,  impact)      eşik: 8 m/s
                                                    │
        offline: CarFx.OnBumped      online: NetworkPlayer.HitFxRpc(point, impact, …) → herkes
                                                    │
                                   CarFx.PlayHit(point, impact)
                                    ├─ CarDamage.Hit(point, impact)     ezik (≥ 4 m/s)
                                    ├─ FxBursts.Impact(point, impact/20) turuncu kıvılcım + parlama + duman
                                    └─ SoundBank.PlayImpact(point, impact) Tap / Bump / Clank / Crunch / Glass
```

Bütün zincir tek bir sayıyla çalışıyor: **kapanma hızı (m/s)**. Neye çarpıldığı, kütlesi, malzemesi, çarpmanın açısı (dik mi, sürtünerek mi) hiçbir aşamada bilinmiyor.

### 1.2 Korunacaklar

- **Tek kanal, her makinede aynı sonuç.** Vuruş bir kez hesaplanıp (`point`, `impact`) herkese tekrar oynatılıyor; ezik yalnızca köşe konumlarından hesaplandığı için bütün oyuncular aynı arabayı görüyor. Yeni her şey bu kurala uyacak.
- **Ezik sistemi** sağlam: bölgesel, kırışıklı, tekerlekleri koruyor, skinned modellerde de çalışıyor, tur başında onarılıyor.
- **Katmanlı ses fikri** (hafif → sert → hurda) doğru; eksik olan malzeme boyutu.
- **Ezilen far söner / titrer** (`CarLights.Working`): mantık var, yalnızca "kırılma anı" ve kırık görüntüsü yok.
- Hasarlı motor dumanı, kamera sarsıntısı (ayar bağlı), kamera tekmesi (`CameraDynamics.Kick`).

### 1.3 Sorunlar (öncelik sırasıyla)

| # | Sorun | Kanıt | Etki |
|---|---|---|---|
| 1 | **Her şey "arabaya çarpmış" gibi ses veriyor.** Ses yalnızca hıza göre seçiliyor. | `SoundBank.ImpactLayers(impact)`; `Crash()` → `Bumped(null, impact)`. `Bump` örneği 75→40 Hz gövde + 44 Hz sub. | 3 kg'lık koniye 12 m/s ile vurunca tam gövdeli "küüt" + panel çınlaması + ezilme hışırtısı. Senin duyduğun şey bu. Saman balyası, lastik bariyer, tahta sandık, beton duvar: hepsi aynı ses. **CK-00 sonrası:** hafif propta yalnızca kısık, ince `Tap`; malzeme sesleri hâlâ yok (CS-02). |
| 2 | **Efekt de malzemeye kör.** Her vuruşta turuncu metal kıvılcımı + parlama. | `FxBursts.Impact(point, strength)` tek görünüm. | Koniden, samandan, tahtadan kıvılcım çıkıyor. |
| 3 | **Koni arabayı eziyor.** Ezik derinliği yalnızca hıza bağlı. | `CarDamage.Hit`: 4–24 m/s → 5–30 cm; karşı tarafın kütlesi yok. | Hafif propa hızlı vurmak, duvara vurmakla aynı eziği bırakıyor; kamera da sarsılıyor (`impact/25`). **CK-00 ile giderildi:** `Bumped`'a `v_eq` gider; < 4 m/s ezik, kıvılcım, sarsıntı yok. |
| 4 | **Çevre/prop vuruşlarında 8 m/s altı tamamen sessiz.** | `minCrashSpeed = 8`. `Tap` katmanı 9 m/s'de bitiyor. | Duvara yavaş toslama, park ederken sürtme, sandığı itme: ses yok, efekt yok. Hafif temasların "tık"ı hiç duyulmuyor. **CK-00:** eşik 3 m/s (`v_eq`); 3–4 m/s yalnızca ses. |
| 5 | **Online istemcide prop vuruşu sessiz ve efektsiz.** | İstemcinin arabası prop katmanını yok sayıyor (`LocalCarLayer` × `PropLayer`); dokunuş `PushPropRpc` ile host'a gidiyor, hiçbir `PlayHit` çağrısı yok. | Host koniye vurunca (yanlış da olsa) ses duyuyor, istemci hiçbir şey duymuyor. Aynı oyunda iki farklı deneyim. |
| 6 | **Sürtünme yok.** Yalnızca ilk temas anı var. | `OnCollisionStay` yalnızca tavan sürtünmesi ve sıçrama sınırı için; ses/kıvılcım üretmiyor. | Bariyere yaslanıp gitmek, tavan üstü kaymak, iki arabanın yan yana sürtmesi sessiz ve kıvılcımsız. Yarış oyunlarında "hasar hissi"nin yarısı bu. |
| 7 | **Görsel hasar yalnızca şekil.** Boya, çizik, kir, kırık cam yok. | `CarDamage` yalnızca köşeleri oynatıyor; `CarVisuals` boyayı palet dokusuyla veriyor, hasar girdisi yok. | Ezilmiş ama boyası pırıl pırıl araba. Hafif vuruşlar (eşik altı) hiç iz bırakmıyor. |
| 8 | **Far "kırılmıyor", sönüyor.** | `CarLights.Working`: ezik ≥ 12 cm → karanlık. Geçiş anında olay yok; cam sesi yalnızca ≥ ~16 m/s'de ve vuruşun yerinden bağımsız (`wreck > 0.4`). | Far sessizce kararıyor; arkadan sert vuruşta da "cam" sesi geliyor. |
| 9 | **Proplar kendi sesini çıkarmıyor.** | `NetworkProp` yalnızca itme/ağ; ses ve efekt yok. | Devrilen sandık piramidi, yuvarlanan koni, yere düşen top sessiz. |
| 10 | **Ses sistemi yığılıyor.** Her katman için yeni `GameObject` + `AudioSource`; havuz, ses sınırı, çift başına bekleme yok. Her sesin tek varyantı var (yalnızca ±%10 perde). | `SoundBank.PlayAt`. | 8 arabalı Derby yığılmasında aynı "küüt" üst üste biner, kırpılır; tekrar eden tek örnek yapay duyulur. **CS-01:** havuz (24 ses, 16 çarpışma), kare başına 3 olay, 4 m / 0,15 sn birleştirme; varyantlar hâlâ CS-02'de. |
| 11 | **Gamepad titreşimi ve "vuruş anı" vurgusu yok** (CK-00: depo genelinde doğrulandı, `SetMotorSpeeds`/haptik çağrısı yok). | `PadInput`, `CarFx`, kameralar. HUD planı Bölüm 12 titreşim kancasını zaten istiyor. | Sert kaza ile hafif temas elde aynı. |
| 12 | **Silah/mod vuruşları araba-çarpışma sesini ödünç alıyor.** | `PlayHitEverywhere(point, 2f…18f)`: mermi, roket, tutuklama, park cezası. | Makineli tüfek isabeti "tampon tık"ı çalıyor. Küçük ama aynı kökten. |
| 13 | **Derby'de görsel hasar ile oyun hasarı ayrı.** | Bölge aşınması (`SetWear`) sürüşü etkiliyor; duman `CarDamage.Amount`'tan (ezik toplamı) geliyor. | Motoru bitmiş araba dumansız, duvara sürten sağlam araba dumanlı olabiliyor. |

Kök neden tek: **çarpışma olayı yeterince bilgi taşımıyor.** 1, 2, 3, 5, 8, 12 aynı düzeltmeyle (zengin olay + malzeme) çözülür.

---

## 2. Tasarım ilkeleri

1. **Ses ve efekt, çarpılan şeyi söyler.** Gözünü kapatan oyuncu koniye mi, bariyere mi, arabaya mı vurduğunu anlamalı.
2. **Büyüklük = enerji, hız değil.** Hafif şeye hızlı vurmak küçük olaydır. Ezik, sarsıntı, titreşim ve "ağır" ses katmanları karşı tarafın kütlesiyle ölçeklenir.
3. **Her temasın bir karşılığı var, ama boyu kadar.** Sessiz temas olmaz; koniye de kaza muamelesi yapılmaz. Dört kademe: dokunuş, vuruş, çarpma, kaza.
4. **Hasar birikir ve okunur.** Araba turun hikâyesini taşır: önce çizik, sonra ezik, sonra kırık far, sonra duman. Hafif temas da iz bırakır (çizik), ama şekli bozmaz.
5. **Her makinede aynı araba.** Hasar görünümü yalnızca tekrar oynatılan olaydan ve köşe konumlarından türetilir; rastgelelik olay verisinden tohumlanır.
6. **Görsel hasar sürüşü etkilemez** (Derby'nin kendi kuralı hariç). Parti oyunu; ceza değil, gösteri.
7. **Bütçeli.** Aynı anda en çok N çarpışma sesi, kare başına sınırlı parçacık, yığılmada en yakın/yerel olay öncelikli.
8. **Abartı ayarı tek yerde.** Sarsıntı, titreşim ve parlama mevcut "Ekran sarsıntısı" / azaltılmış hareket ayarına bağlı kalır.

---

## 3. Çarpışma olayı (sistemin çekirdeği)

`PlayHit(point, impact)` yerine tek bir yapı dolaşır:

| Alan | Anlam | Kaynak |
|---|---|---|
| `point`, `normal` | Temas noktası ve arabaya dönük yön | Mevcut `Crash` / `ContactOf` |
| `speed` | Normal yöndeki kapanma hızı (m/s) | Bugünkü `impact` |
| `slide` | Teğet hız (m/s): sürtünerek mi, dik mi | `relativeVelocity`'nin normale dik bileşeni |
| `weight` | 0–1: olayın enerjisi | Aşağıdaki formül |
| `surface` | Çarpılan şeyin malzemesi (Bölüm 4) | Etiket ya da tahmin |
| `other` | Araba / sabit çevre / hareketli prop / trafik arabası | Çarpılan gövde |
| `zone` | Arabanın neresi: ön, arka, sol, sağ, tavan, alt | `point`'in araba uzayındaki yeri |

**Zemine iniş** (`Cars/LandingDamage.cs`): tekerlekleri üstüne inen araba, ne kadar sert olursa olsun, hasar almaz. En az 0,4 s havada kalıp
yere 25°'den fazla yatık ve en az 5 m/s ile değen araba, alçakta kalan ucundan (ön, arka, sol, sağ) göçer: hızın 25°'de %60'ı, 60°'de tamamı
sayılır, 60°'den sonrası duvar gibidir. Süren arabanın altındaki kaldırım, tümsek ve rampa dibi sayılmaz. Bu vuruş `Impacted` ile gider,
`Bumped` ile gitmez: modlar onu çarpışma saymaz.

**Ağırlık:** indirgenmiş kütle μ = m₁·m₂ / (m₁ + m₂) (sabit çevrede μ = m₁). Eşdeğer hız `v_eq = speed · √(μ / m₁)`. Koni (3 kg) için 20 m/s'lik vuruş ≈ 1,2 m/s'lik duvar vuruşuna denk gelir: ezik eşiğinin (4 m/s) altında, yani **ezik yok, sarsıntı yok, ağır ses yok**. Mevcut eşikler (`minImpact`, `fullImpact`, ses katman aralıkları) `v_eq` ile çalışmaya devam eder; hafif malzeme sesinin şiddeti ise gerçek `speed`'e bakar (koni hızlı vurulunca daha yüksek "tok" der, ama "küt" demez).

**Kademeler** (`v_eq`'ye göre; çevre eşiği 8 → ~1,5 m/s'ye iner):

| Kademe | v_eq | Ses | Efekt | Araba | His |
|---|---|---|---|---|---|
| Dokunuş | 1,5–4 | Malzemenin hafif sesi | Küçük toz / yok | Çizik | Yok |
| Vuruş | 4–9 | Malzeme sesi + hafif gövde | Malzeme parçacığı | Sığ ezik + çizik | Hafif titreşim |
| Çarpma | 9–16 | + panel, ezilme | + boya pulu, parlama | Derin ezik, far kırılabilir | Sarsıntı + titreşim |
| Kaza | 16+ | + cam, uzun kuyruk | + enkaz, duman | En derin ezik, cam çatlar | Güçlü sarsıntı, kısa ses kısılması |

**Ağ:** `HitFxRpc` yükü `normal` (sıkıştırılmış), `slide`, `weight`, `surface` (1 bayt) ile genişler. İstemcinin prop dokunuşu (bugün yalnızca `PushPropRpc`) aynı olayı yerelde hemen oynatır ve aynı RPC ile diğerlerine duyurur. Sürtünme (Bölüm 7) olay değil **durumdur**: araba başına 1 baytlık "sürtüyor + malzeme" bilgisi mevcut araç durumuyla çoğaltılır.

---

## 4. Malzeme sistemi

Sekiz malzeme yeter; her biri bir satır veri (ses seti, parçacık seti, ezik çarpanı, çizik rengi).

| Malzeme | Örnek | Ses karakteri | Parçacık | Ezik çarpanı | Çizik izi |
|---|---|---|---|---|---|
| **Metal (araba)** | Oyuncu, trafik, park hâlindeki araba | Bugünkü Tap/Bump/Clank/Crunch (korunur) | Kıvılcım + boya pulu (iki arabanın renginde) | 1,0 | Karşı arabanın boyası |
| **Metal (bariyer)** | Guardrail, konteyner, direk, kapı | Çınlayan sac, daha parlak, uzun kuyruk | Kıvılcım | 1,0 | Çıplak metal |
| **Beton / taş** | Duvar, bina, kaya, bordür | Kısa, kuru, boğuk vuruş + çakıl | Toz bulutu + taş kırıntısı | 1,0 | Gri/beyaz sürtme |
| **Tahta** | Sandık, çit, palet, tabela | Tok tahta vuruşu; sertte çatırtı | Kıymık (Debris, tahta rengi) | 0,6 | Açık kahve |
| **Plastik** | Koni, duba, varil, tabela direği | İçi boş "tok / pat"; hafif, kısa, perdesi yüksek | Küçük toz, kıvılcım yok | 0,15 | Turuncu sürtme izi |
| **Lastik** | Lastik bariyeri, tampon, top | Boğuk, yaylı "dup" | Yok / hafif toz | 0,3 | Siyah lastik izi |
| **Yumuşak** | Saman balyası, çalı, branda, kaktüs | "Fışt / puf", hışırtı | Saman / yaprak parçası | 0,1 | Yok |
| **Cam** | Vitrin, sera, far (kendi olayı) | Şangırtı | Cam kırığı (parlak, düşer) | 0,5 | Yok |

**Malzeme nereden bilinir** (sırayla):
1. Nesnede açık etiket: `ImpactSurfaceTag` (prop'lara ve özel harita parçalarına builder'lar koyar).
2. Çarpılan gövde bir `CarController` / `TrafficCar` ise Metal (araba).
3. Tahmin: çarpılan collider'ın materyal adından (`GroundSurface` ile aynı yöntem ve aynı önbellek düzeni). Depodaki adlar buna uygun: `Cone___safety_orange`, `Guardrail_Steel`, `Barrier___weathered_concrete`, `Crate_pine`, `Pallet___weathered_wood`, `Tire_rubber`, `Hay`, `Glass`…
4. Hiçbiri tutmazsa Beton (en nötr ses).

Tahmin bir kez yapılıp collider başına hatırlanır. Editörde "etiketsiz ve tahmini Beton'a düşen" nesneleri listeleyen bir denetim (CQ-02) haritaları zamanla temizler.

---

## 5. Ses

**Karar gerektirir (Bölüm 12):** yeni sesler bugünkü gibi kodla mı sentezlenecek, yoksa kayıt mı kullanılacak. Plan iki yolu da taşır: sesler bir `ImpactSoundSet` arkasında durur; içi sentez de olabilir, klip de.

| Konu | Bugün | Hedef |
|---|---|---|
| Seçim | Yalnızca hız | Malzeme × kademe; araba gövde katmanları `v_eq` ile, malzeme katmanı `speed` ile |
| Çeşit | Her sesten 1 örnek, ±%10 perde | Her sesten 3 varyant (farklı tohum), art arda aynısı çalmaz; perde prop kütlesine göre kayar (küçük nesne ince) |
| Koni | Bump + Clank (+ Crunch) | Yalnızca plastik "tok"; 12 m/s üstünde üstüne kısa lastik "tap" (tampon) |
| Hafif temas | Sessiz (< 8 m/s) | Dokunuş kademesi ~1,5 m/s'den başlar |
| Sürtünme | Yok | Döngü: metal-beton, metal-metal, tavan kayması; şiddeti `slide` ve baskıya bağlı |
| Prop'un kendisi | Sessiz | Devrilme/yere vurma/yuvarlanma: malzemesinin hafif sesi (prop-zemin, prop-prop), sıkı sınırlandırılmış |
| Far / cam | Yalnızca çok sert vuruşta, yerden bağımsız | Far gerçekten kırıldığı anda, farın konumunda |
| Yığılma | Sınırsız nesne | Havuzlu 16 çarpışma sesi; yerel oyuncunun olayı öncelikli; aynı çift için 0,15 sn bekleme; aynı karede en çok 3 olay |
| Uzaklık | Doğrusal 6–90 m | Hafif malzemeler daha kısa duyulur (koni 30 m), kaza kademesi uzağa gider |
| Karışım | Motor ve efekt üst üste | Kaza kademesinde yerel oyuncuda motor/lastik 0,25 sn hafif kısılır (vuruş öne çıkar) |

Silah/mod vuruşları (`PlayHitEverywhere`) kendi malzemesini söyler: mermi isabeti = Metal (bariyer) dokunuşu, roket = kendi patlama sesi + sarsıntı; araba çarpışma katmanları çalmaz.

---

## 6. Görsel hasar

Dört katman, hepsi aynı olaydan ve her makinede aynı şekilde türetilir.

### 6.1 Ezik (mevcut, ayarlanır)
- Derinlik ve yarıçap `v_eq` × malzeme çarpanı ile. Plastik/yumuşak proplar şekil bozmaz.
- `slide` yüksekse ezik noktasal değil, kayma yönünde uzun ve sığ olur (yan sürtme = kapı boyunca oluk).
- `RecalculateNormals` bütün mesh yerine yalnızca etkilenen parçada kalır (zaten parça bazlı); 64 ezik sınırı korunur.

### 6.2 Çizik ve boya (yeni)
- **Yöntem:** köşe rengi (vertex color) hasar maskesi + araba boyası için küçük bir shader eki. `CarDamage` her araba için mesh kopyasını zaten tutuyor; ezikle aynı döngüde, aynı düşüşle köşelere "çizik" (R) ve "is/kir" (G) değeri yazar.
- Shader maskeyi nesne-uzayı gürültüyle kırar (az köşeli modelde leke gibi durmasın): düşük değerde ince çizikler, yüksek değerde astar/çıplak metal, kenarlarında boya kalkması. İs kanalı motor dumanı çıkınca kaput çevresini karartır.
- Çizik rengi malzemeden gelir (Bölüm 4 son sütun): koni turuncu iz, lastik siyah iz, başka araba kendi boyasını bırakır.
- Dokunuş kademesi yalnızca çizik yazar; araba şekli bozulmadan yıpranır.
- Neden decal değil: hareketli ve deforme olan gövdede kayar, 8 arabada pahalı, makineler arası aynı görünüm garanti olmaz.
- **Risk:** iki boya yolu var (kütüphane paleti ve gerçekçi modellerin `CarPaint` materyali); shader eki ikisine de uygulanmalı. CH-02 önce iki modelde pilot yapar.

### 6.3 Far, stop ve cam (yeni)
- Far "kırıldı" durumu kalıcı olur (bugün her kare `DentAt`'ten yeniden hesaplanıyor; sonuç aynı kalır, ama geçiş anı yakalanır).
- Kırılma anında: farın konumunda cam kırığı parçacığı + cam sesi + kısa kıvılcım; lens materyali "kırık" görünüme geçer (koyu, çatlak), ışık konisi söner. Titreme evresi korunur.
- Stop lambaları ve sinyaller aynı kuralla.
- Ön/arka/yan camlar: yakınındaki ezik eşiği geçince "çatlak" görünüm (materyal değişimi); kaza kademesinde tavan/cam bölgesine vuruşta cam kırığı. Cam düşürme (şeffaf delik) yok; ilk sürümde yalnızca çatlak.

### 6.4 Sarkan / kopan parça (isteğe bağlı, Faz 4)
- Tampon, kaput, ayna gibi parçalar modelde ayrı düğümse: çarpma kademesinde sarkar (menteşe gibi sallanır), kazada kopar ve kısa ömürlü enkaz olur (çarpışmasız ya da yalnızca zeminle).
- Önce model envanteri gerekir (hangi arabada hangi parça ayrı). Ayrı değilse bu madde o model için atlanır; yerine genel "enkaz parçası" parçacığı kullanılır.

### 6.5 Durum göstergeleri
- Duman eşikleri kalır; Derby'de duman ve buhar **bölge aşınmasından** beslenir (motor bölgesi dolunca siyah duman + ara sıra alev, arka dolunca egzoz tarafında).
- Onarım: tur başı (mevcut), Derby tamir kiti (çizikleri de siler, kısa "parlama" efektiyle).

---

## 7. Parçacık ve çevre efektleri

| Olay | Bugün | Hedef |
|---|---|---|
| Vuruş patlaması | Tek görünüm: kıvılcım + parlama + duman | Malzemeye göre (Bölüm 4). Kıvılcım yalnızca metal ve (az) betonda. Parlama ışığı yalnızca çarpma kademesi ve üstü. |
| Yön | Rastgele yarım küre | Normal etrafında koni; `slide` varsa kayma yönüne savrulur |
| Boya pulu | Yok | Çarpma kademesinde arabanın kendi renginde küçük pullar |
| Sürtünme | Yok | Temas sürdükçe: metalde kıvılcım şeridi, betonda toz; tavan üstü kaymada sürekli kıvılcım. Araba başına 1 yayıcı, hıza bağlı |
| Prop tepkisi | Yalnızca fizik | Sandık: sert vuruşta tahta kıymığı; koni: yok (yalnızca ses); saman: saman bulutu; lastik yığını: toz |
| Kırılabilir prop | Yok (şehirdeki "breakable" nesneler yalnızca kütleli gövde) | Faz 4: sandık / çit / tabela bir kez kırılır: parçalara ayrılma efekti + gövde kaybolur (host karar verir, herkese olay) |
| Zemin izi | Yok | Kaza kademesinde yerde kısa ömürlü cam/enkaz serpintisi (çarpışmasız, 6 sn) |

Bütçe: mevcut ortak `FxBursts` sistemleri kullanılır (yeni sistem açılmaz, yalnızca görünüm eklenir); kare başına en çok 3 vuruş patlaması, toplam parçacık üst sınırı ayardaki "Görüntü efektleri" kademesine bağlı.

---

## 8. His: kamera, titreşim, vuruş anı

| Kanal | Bugün | Hedef |
|---|---|---|
| Kamera sarsıntısı | `impact / 25`, hıza bağlı | `weight`'e bağlı: koni sarsmaz, duvar sarsar. Yalnızca olaya karışan yerel oyuncuda (mevcut kural). |
| Kamera tekmesi | Hız değişiminden (mevcut) | Korunur; olayın `normal`'iyle yönlenir |
| Gamepad titreşimi | Yok | Kademe başına kısa darbe (düşük frekans = ağırlık, yüksek frekans = sürtünme). Ayar: kapalı / hafif / tam. HUD planı Bölüm 12'deki titreşim kancasıyla aynı servis. |
| Vuruş anı | Yok | Online oyunda zaman durdurulamaz; yerine kaza kademesinde 80–120 ms'lik FOV darbesi + hafif renk sapması/vinyet + ses kısılması. Azaltılmış hareket ayarında kapalı. |
| HUD | Derby'de hasar sayıları (mevcut) | Değişmez. Kaza kademesinde kişisel plakaya kısa "sarsılma" (HUD planı 3.4 ile uyumlu) isteğe bağlı. |

---

## 9. Çevre ve prop envanteri

Kod okumasında görülen ağlı fizik propları: koni (3 kg), sandık (25 kg), futbol topu (40 kg), park hâlindeki arabalar, şehir haritasındaki "breakable" nesneler (türe göre kütle, varsayılan 40 kg).

> **CK-00 doğrulaması (depo geneli):** Kinematik olmayan, kütleli prop yalnızca üç builder'da oluşuyor: `PrototypeBuilder.Playground.cs` (sandık 25, koni 3), `PrototypeBuilder.Arenas.cs` (futbol topu 40), `PrototypeBuilder.City.cs` (`BRK_*`: koni 4, çöp/bariyer/korkuluk 25, çit/sandık/parça 30, levha/posta kutusu 40, dubalı direk 50, bank/saksı 60, hidrant 70, küçük ağaç 80, lamba/telefon kulübesi 120, trafik lambası 150, bariyer kolu 20, gazete büfesi 50; varsayılan 40). Geri kalan ~25 `AddComponent<Rigidbody>` (mod/arena hareketli parçaları, `TrafficCar`, metro, menteşeler) kinematik: `Crash` için sabit duvar sayılır. Park arabaları `CarController` taşıdığı için araba-araba yolundan geçer. Oyuncu arabası kütlesi 800 kg (`Car.prefab`; gerçek modellerde `SimCarPhysics` profili). Bu kütlelerle 20 m/s: koni ≈ 1,2, sandık ≈ 3,5, top ≈ 4,4 m/s eşdeğer. Bunlara ek olarak haritalarda çok sayıda sabit dekor var (bariyer, konteyner, lastik, saman, çit, direk).

| Sınıf | Davranış | Bu planla |
|---|---|---|
| Hafif prop (< 10 kg): koni, duba | İtilir, savrulur | Plastik ses, ezik yok, turuncu sürtme izi, sarsıntı yok |
| Orta prop (10–200 kg): sandık, varil, top | İtilir | Kendi malzeme sesi, hafif ezik, prop'un kendi düşme/yuvarlanma sesi |
| Ağır prop (> 200 kg): park arabası | Duvar gibi + raporla itilir | Metal (araba): bugünkü ses doğru; park arabası da ezilir (CarDamage varsa) |
| Sabit çevre | Duvar | Malzemesine göre ses/efekt; sürtünme döngüsü |
| Trafik arabası | Mod kuralı | Metal (araba) |
| Mod tehlikeleri (`ArenaHazards`, mayın, çekiç) | Kendi sesleri | Kapsam dışı; yalnızca `Bump`/`Crunch` ödünçleri yeni setlere bağlanır |

Harita builder'ları (`PrototypeBuilder.*`, mod arena dosyaları) prop oluştururken `ImpactSurfaceTag` ekler; eski sahneler tahminle çalışır.

---

## 10. Online ve performans kuralları

- **Kim karar verir:** çarpışmayı hisseden makine (araba sahibi) olayı üretir, herkes aynı veriyle oynatır. Host yalnızca silah/mod vuruşlarında üretir. Gönderici ve değer sınırları (mevcut `HitFxRpc` korumaları) yeni alanlara da uygulanır: `weight` 0–1, `surface` geçerli enum, sonlu vektörler.
- **İstemci prop dokunuşu:** olay yerelde anında (gecikmesiz ses), diğerlerine RPC. Host aynı dokunuşu fiziksel olarak da görürse çift ses olmaması için prop başına 0,2 sn bekleme.
- **Belirlenimcilik:** ezik ve çizik yalnızca olay verisi + stok köşe konumlarından; parçacıklar yerel rastgele (görünüm, durum değil).
- **Sürtünme:** RPC yağmuru yok; araba durumunda 1 bayt (sürtüyor mu + malzeme), ses/efekt her makinede yerel üretilir.
- **Bütçeler:** 16 çarpışma sesi (havuz), kare başına 3 patlama, araba başına 1 sürtünme yayıcısı, ezik başına tek mesh yüklemesi. 8 arabalı Derby yığılması referans sahne; mevcut `PerfLog` ile önce/sonra ölçülür.
- **Geçiş:** eski `PlayHit(point, impact)` ve `PlayHitEverywhere(point, impact)` imzaları kalır, içeride varsayılan malzemeyle yeni olaya çevrilir; çağıran modlar tek tek taşınır.

### Kod tarafı için öneri (özet)

| Bugün | Öneri |
|---|---|
| `Bumped(CarController other, float impact)` | `Impacted(in ImpactEvent e)`; eski olay geçiş boyunca yanında tetiklenir |
| `CarController.Crash` (eşik 8, yalnızca hız) | `ImpactEvent` doldurur: malzeme, kütle, `slide`, `zone`; eşik `v_eq` ile |
| `SoundBank.ImpactLayers(impact)` | `ImpactAudio.Play(in ImpactEvent)` + `ImpactSoundSet` (malzeme × kademe), havuz ve sınırlayıcı |
| `FxBursts.Impact(point, strength)` | `FxBursts.Impact(in ImpactEvent)`; malzeme görünümleri |
| `CarDamage.Hit(point, impact)` | `CarDamage.Hit(in ImpactEvent)`: ezik + köşe rengi; `LampBroken` olayı |
| — | Yeni klasör `Scripts/Runtime/Impact/`: `ImpactEvent`, `ImpactSurface`, `ImpactSurfaceTag`, `ImpactSurfaces` (çözümleme + önbellek), `ImpactAudio`, `ImpactFeel`, `CarScrape`, `PropImpact` |

Yeni kod yeni dosyalara yazılır; `CarController.cs` (117 KB) ve `NetworkPlayer.cs` (62 KB) yalnızca çekirdek görevde ve ağ görevinde, dar bir alanda değişir.

---

## 11. Yol haritası

Görevlerin tamamı, bağımlılıkları ve agent'lara dağıtım düzeni `docs/IMPACT_TASKS.md` dosyasında. Özet:

| Faz | İçerik | Oyuncunun fark edeceği |
|---|---|---|
| **0 · Hızlı düzeltme** | Hafif proplarda ağır ses, ezik ve sarsıntının kapatılması (kütle ölçeği); çevre eşiğinin düşürülmesi; ses havuzu ve sınırlayıcı | "Koni küüt demiyor", yığılmada ses bozulmuyor |
| **1 · Çekirdek** | `ImpactEvent`, malzeme çözümleme ve etiket, ağ yükü, istemci prop olayı, çarpışma laboratuvarı sahnesi | İstemcide prop vuruşları duyulur |
| **2 · Ses, efekt, his** (paralel) | Malzeme ses setleri ve varyantlar, malzeme parçacıkları, sürtünme (ses + kıvılcım), prop'ların kendi sesi, kamera/titreşim | Her şey kendi sesiyle; bariyere sürtmek kıvılcım çıkarır |
| **3 · Görsel hasar** (paralel) | Çizik/boya shader'ı ve köşe maskesi, far/stop/cam kırılması, eziğin enerji ve kayma yönüyle ayarı, Derby duman bağlantısı | Çizilen, boyası kalkan, farı kırılan araba |
| **4 · Gösteri ve cila** | Sarkan/kopan parça, kırılabilir proplar, yerde enkaz, mod/silah vuruşlarının taşınması, harita etiketleme, performans ve ayar turu | Kazalar "an" olur |

Faz 0 tek başına şikâyetin büyük kısmını (koni sesi) giderir ve yarım günlük iştir; Faz 1'i beklemez.

---

## 12. Kararlar

**Öneri olarak verildi (itiraz yoksa geçerli)**

| Konu | Karar |
|---|---|
| Büyüklük ölçüsü | Hız değil, eşdeğer hız `v_eq` (indirgenmiş kütle) |
| Malzeme sayısı | 8 (Bölüm 4); etiket + materyal adından tahmin |
| Çizik yöntemi | Köşe rengi maskesi + boya shader eki; decal yok |
| Görsel hasar sürüşü etkiler mi | Hayır (Derby kuralı hariç) |
| Hafif propta ezik | Yok; yalnızca sürtme izi |
| Vuruş anı | Zaman durdurma yok; FOV darbesi + ses kısılması |

**Açık**

1. **Sesler sentez mi, kayıt mı?** Bugün bütün sesler kodla üretiliyor (`Assets/_Game/Audio` boş). Plastik "tok", tahta, cam gibi sesler sentezle kabul edilebilir yapılır ama kayıt kadar inandırıcı olmaz. Öneri: Faz 2'de sentezle başla (hızlı, lisans derdi yok), `ImpactSoundSet` klip de kabul etsin; en çok duyulan 4–5 ses (koni, bariyer, cam, sürtünme, ağır kaza) için sonra kayıt/satın alma kararı ver.
2. **Kopan parçalar** (6.4): model envanterine bağlı. Kaç arabada tampon/kaput ayrı düğüm? Çıkmazsa Faz 4'ten düşer.
3. **Kırılabilir proplar** (Bölüm 7): yalnızca efekt mi (gövde kaybolur), yoksa parçalar fizikli mi kalsın? Öneri: yalnızca efekt; ağ yükü yok.
4. **Çizikler tur içinde mi kalır, maç boyunca mı?** Bugün her tur başında onarım var. Öneri: aynı kalsın (her tur temiz araba), yalnızca lobi/serbest sürüşte kalıcı.
5. **Araba boyası shader'ı** (CK-00: kütüphane boyası `Materials/CarKit.mat` = URP/Lit; gerçek modellerin `CarPaint` materyali FBX içinden gelir ve `RealCarPostprocessor` yalnızca Lit parametrelerini ayarlar; ikisi de URP/Lit): çizik eki için boya materyallerinin hangi shader'ı kullandığı ve Shader Graph mı elle yazım mı tercih edildiği (depoda elle yazılmış `.shader` dosyaları var; öneri: aynı yol).

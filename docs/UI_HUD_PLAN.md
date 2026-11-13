# Car Party — UI & HUD Planı

> Kapsam: menüler, lobi, maç akışı ekranları ve 23 mini oyunun HUD'u.
> Referans çözünürlük 1920×1080 (ekran yüksekliğine göre ölçeklenir), UI Toolkit, `Assets/_Game/UI/CarParty.uss`.
> İlgili dosyalar: görevler `docs/UI_HUD_TASKS.md`; görsel mockup'lar "Car Party — HUD Mockup'ları" tasarım tuvalinde.
> Dayanak: README, `GameUI.cs`, `GameMode.cs`, `CarParty.uss` ve üç oyun içi ekran görüntüsü (ana menü, tek oyuncu lobisi, Savaş Yarışı).

---

## 1. Mevcut durum: ne iyi, ne eksik

**Korunacaklar**

- Görsel dil doğru seçilmiş: "motorsport yayını". Koyu cam plakalar, tek vurgu rengi (sarı `#FFC72C`), Barlow Condensed. Low-poly dünyanın üstünde temiz okunuyor; bunu değiştirmiyoruz, sistemleştiriyoruz.
- Akışın parçaları zaten var: mod kartı, 3-2-1, tur sonu gösterisi (`RoundShow`), oylama, podyum, XP çubuğu, maç akışı (`MatchFeed`).

**Sorunlar (öncelik sırasıyla)**

| # | Sorun | Kanıt | Etki |
|---|---|---|---|
| 1 | HUD modlara kör. Her mod bilgisini tek satır metinle veriyor (`Status`, `DescribeForPlayer`). | "Dinozor Vadisi · Önde: Vites (tur 1/1) · 262 sn · Silahlı: 1" ve "Sıra 4/4 · Tur 1/1 · Sıradaki: Kapı 2/9 · Takılırsan Backspace" | Oyuncu sürerken cümle okumak zorunda. Sıra, can, kombo gibi şeyler bakışla anlaşılmıyor. |
| 2 | Sol üst tablo **maç** puanını gösteriyor (0/12), **tur içi** durumu göstermiyor. | `RefreshScoreboard`: `p.Score/PointsToWin` | Tur boyunca tablo hiç değişmiyor; yarışta kim önde, derbide kimin canı az, tablodan okunmuyor. |
| 3 | Tablodaki çubuk rakiplerin **boost**'unu gösteriyor. | `fill.width = p.BoostNormalized` | Skor çubuğu sanılıyor (ekran görüntüsünde Vites'in turuncu çubuğu). Yanıltıcı ve düşük değerli bilgi. |
| 4 | Aynı bilgi iki yerde, bazısı hiç yok. | Kalan süre hem saatte (4:22) hem durum satırında (262 sn). Eşya yuvası yok; "Kutudan güçlendirici al" sol altta boş bir plaka. | Gürültü + eksik geri bildirim. |
| 5 | Lobi paneli ekranın ~%38'ini ve tüm yüksekliği kaplıyor; oyuncular, modlar ve ayarlar tek kaydırmada. | 2. görsel | Lobi "serbest sürüş alanı" hissini kaybediyor; 23 mod kartı kaydırmanın altında kalıyor. |
| 6 | Küçük metinlerde kontrast düşük. | Ana menü alt notu, lobi alt başlıkları, HUD ipucu satırı (19 px) | 1080p altı ekranlarda ve Steam Deck'te okunmaz. |
| 7 | Birim: hız "km/s" yazıyor. | 3. görsel | Kısaltma "kilometre/saniye" okunabiliyor. **Karar: `KM/H`.** |

---

## 2. Tasarım ilkeleri

1. **Bakışla oku, cümle okuma.** Sürüş sırasında her bilgi sayı + ikon + çubuktur. Cümle yalnızca mod kartında ve ipuçlarında olur.
2. **Sabit bölge, değişen içerik.** Her modda aynı bilgi aynı köşede durur (sıralama solda, saat üstte, hız sağ altta). Modlar bölgeleri doldurur, yerlerini değiştirmez. 23 mod, 23 ayrı HUD değil; 6 arketip + küçük özel parçalar.
3. **İki katman puan, asla karışmaz.** *Tur metriği* (sıra, can, puan, %) tur boyunca canlıdır. *Maç puanı* (3-2-1, hedef 12) tur içinde küçülür, tur sonunda sahneye çıkar.
4. **Sarı = "şimdi buna bak".** Sarı yalnızca yerel oyuncuyu, sıradaki hedefi ve etkileşimi işaretler (harita yönergesiyle aynı kural). Süsleme için kullanılmaz.
5. **Kimlik renkle + ikinci bir işaretle.** Oyuncu = slot rengi + slot numarası; takım = renk + şekil (Kırmızı ▲, Mavi ●). Renk körlüğünde de ayrışır.
6. **Parti hissi olayda, plakada değil.** Plakalar sakin ve düz kalır; coşku olay anlarında gelir (eleme, gol, kombo, +3): kısa punch, konfeti, ses. Mario Kart / Fall Guys / Pummel Party'nin ortak dersi bu.
7. **Bilgi gizliyse HUD da gizler.** İsimlerin görünmediği modlarda (Hırsız Polis, Gece Avı, Trafikte Saklambaç) HUD kimin nerede/ne durumda olduğunu sızdırmaz.

---

## 3. Görsel dil (sistem)

### 3.1 Renk rolleri
Mevcut USS değişkenleri korunur; eksik roller eklenir.

| Rol | Değer | Kullanım |
|---|---|---|
| `--accent` | `#FFC72C` | Yerel oyuncu, sıradaki hedef, birincil buton, etkin sekme |
| `--hud-plate` | `rgba(10,12,16,.78)` | Oyun üstü tüm plakalar |
| `--panel` | `rgba(12,14,19,.94)` | Menü panelleri |
| `--green` / `--red` | mevcut | Hazır / tehlike, eleme, süre bitiyor |
| `--team-red` **(yeni)** | `#E4424A` | Kırmızı takım (▲) |
| `--team-blue` **(yeni)** | `#3D8BFF` | Mavi takım (●) |
| `--teal` **(yeni)** | `#32A6A3` | Nötr bilgi çipi (mutatör dışı olay, ipucu); harita paletindeki petrol teal ile aynı |
| `--text` / `--muted` | mevcut | `--muted` en az `rgb(170,178,192)`'ye açılmalı (kontrast) |

Slot renkleri (8 oyuncu) tek bir yerde tanımlanır ve her yerde aynı kullanılır: tablo, isim etiketi, harita noktası, boya, Tron izi.

### 3.2 Tipografi ölçeği (1080p)

| Düzey | Font | Boyut | Örnek |
|---|---|---|---|
| Dev sayı | Condensed ExtraBold Italic | 260 | 3-2-1 |
| Büyük sayı | Condensed ExtraBold Italic | 92–120 | Hız, sıra "4", kombo |
| Başlık | Condensed ExtraBold Italic | 52 | Mod adı + saat |
| Etiket | Condensed Bold | 24–28 | Tablo satırı, çip, buton |
| Okuma | Barlow SemiBold | 22–24 | Açıklama, sohbet |
| Alt sınır | — | **20** | Bunun altına inilmez (şu an 19 px ve altı var) |

Oyun üstündeki her metin gölgeli ya da plakalı olur; çıplak metin yok.

### 3.3 Bileşen kiti

| Bileşen | Tanım |
|---|---|
| **Plaka** | Koyu cam, 4–6 px köşe, 3 px vurgu çizgisi (üstte: panel; altta: HUD başlığı; solda: satır). |
| **Satır** | Sol kenarda 4 px oyuncu rengi, slot numarası, isim, sağda değer. Yerel oyuncunun satırı sarı çerçeveli ve hafif büyük. |
| **Çip** | Küçük köşeli etiket: mutatör (sarı), olay (teal), uyarı (kırmızı). |
| **Yuva** | Kart: 88×88 kare (eşya/yetenek ikonu, adet, dolum halkası), altında tuş etiketi + eşyanın adı. Yalnızca ikon kullanılmaz. |
| **Çubuk** | Düz dolgu; dolunca kısa parlama (boost'taki davranış her çubuğa). |
| **Tuş etiketi** | Klavye tuşu ya da gamepad glifi; son kullanılan girdiye göre otomatik değişir. |
| **Yön oku** | Ekran kenarında, ekran dışındaki hedefi gösterir (top, bayrak, kral, halka, boş park yeri) + mesafe. |

### 3.4 Hareket ve ses
- Giriş: 120–180 ms kaydırma + opaklık. Sayı değişimi: %115 punch, 110 ms.
- Sıra değişimi: satırlar 200 ms'de yer değiştirir (ışınlanmaz).
- Son 10 sn: saat kırmızı + her saniye vuruş (mevcut davranış, korunur).
- Her HUD olayı tek bir kısa sesle eşleşir; aynı anda en fazla bir "büyük" merkez olayı gösterilir, diğerleri sıraya girer.

---

## 4. Ekran akışı

```
Intro → Başlık menüsü ─┬─ Tek Oyuncu ─┐
                       ├─ Online Oyna ┼→ LOBİ (Parti Meydanı) → Yükleme → Mod kartı → 3-2-1
                       ├─ Serbest Sürüş│                                              ↓
                       ├─ Garaj        │        ┌──────────────── TUR (mod HUD'u) ←───┘
                       ├─ İstatistikler│        ↓
                       ├─ Ayarlar      │   Tur sonu: afiş → tur sıralaması → puan dağıtımı → maç tablosu
                       └─ Çıkış        │        ↓
                                       │   Oylama (5 sn) → Yükleme → …
                                       └←  Şampiyon: podyum + sonuçlar + XP/kilit  (lobiye dönüş)
```

---

## 5. HUD anatomisi (tüm modlarda sabit)

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ [G] 4/8 ▲               [B] MOD ADI  4:22              [C] MAÇ ŞERİDİ  ● ● ● │
│     KAPI 3/9                hedef satırı (ikon+sayı)       mutatör çipi      │
│ [A] TUR KULESİ              olay çipleri                   [D] OLAY AKIŞI    │
│  1 ▌Vites      0:00                                         Vites → Turbo 💥 │
│  2 ▌Turbo     +1.2                                                           │
│  3 ▌Drift Kral +3.8     [E] MERKEZ: sayı / büyük uyarı                       │
│  4 ▌SEN       +5.1                                                           │
│                                                                              │
│                         [F] ┌────┐ ┌────┐                [H] HIZ + BOOST      │
│                             │ 🚀 │ │ 💣 │                    128 KM/H         │
│                            [F] ROKET [G] MAYIN               ▬▬▬▬▬▬▬▬        │
│ [I] sohbet/emote            bağlamsal ipucu ({Reset}: …)                     │
└──────────────────────────────────────────────────────────────────────────────┘
```

| Bölge | İçerik | Kural |
|---|---|---|
| **A · Tur kulesi** (sol üst, 360 px; G'nin altında) | Oyuncular **tur metriğine** göre canlı sıralı. Her satırda slot rengi, isim, tek değer. | 4 oyuncuya kadar tam satır, 5–8'de kompakt. Elenen satır soluk + üstü çizili, en alta iner. Rakiplerin boost çubuğu kaldırılır. |
| **B · Başlık** (üst orta) | Mod adı + saat. Altında tek satır **hedef**: ikon + sayı (cümle değil). | Harita adı yalnızca ilk 4 sn görünür, sonra kaybolur. Süre burada bir kez yazılır. |
| **C · Maç şeridi** (sağ üst) | Maç puanı küçük: oyuncu başına renkli nokta + sayı; lider taçlı. Altında mutatör çipi. | Tur içinde sessiz. **Tab** basılı tutulunca tam maç tablosu açılır. Biri hedefe ≤3 puan kala "MAÇ PUANI" çipi. |
| **D · Olay akışı** (sağ, C'nin altı) | Eleme, gol, tutuklama, bayrak, drone vuruşu. İkon + iki isim. | En fazla 4 satır, 4 sn'de söner. Şu anki `MatchFeed` buraya taşınır. |
| **E · Merkez** | 3-2-1, modun büyük metni (`CenterText`), kısa uyarılar. | Ekranın %26 yüksekliği; yolun ufkunu kapatmaz. 1,2 sn'den uzun kalan tek şey Sayı Kapmaca'nın sayısı ve Dyno tuşları. |
| **F · Yuvalar** (alt orta, ipucunun üstünde) | Eşya ve mod yeteneği, her biri bir kart: kare (ikon, adet, bekleme halkası), altında tuş/glif + **adı**. | Sürüşte gözün olduğu yer. Asla yalnızca ikon yok: her yuvanın adı tablodan gelir (`HudSlot.NameKey`); resmi olmayan eşyada genel ikon + ad. Yuva yoksa bölge boş kalır; boş plaka çizilmez. |
| **G · Kişisel plaka** (sol üst, kulenin başında) | Yerel oyuncunun tek büyük değeri ("4/8") + bir alt satır ("KAPI 3/9") + ▲/▼. Kuledeki sarı çerçeveli satırla birlikte okunur. | Bağlamsal ipucu plakadan ayrıdır, alt ortada yuvaların altında durur. "Takılırsan Backspace" sürekli yazmaz; 3 sn hareketsiz ya da ters yöndeyken çıkar. |
| **H · Hız + boost** (sağ alt) | Mevcut speedo; birim `KM/H`. Egzoz çubuğu burada kalır. | Hızın anlamsız olduğu modlarda (Dyno) yerini modun göstergesi alır. |
| **I · Sohbet / emote** (sol alt, F'nin altı) | Maçta yalnızca yeni mesaj gelince 5 sn görünür. | Lobi dışında sürekli açık plaka yok. |

**Dünya içi katman** (`WorldLabels`, `NameTag`): isim etiketi + rozet (bomba, taç, bayrak, can çubuğu), hedef işaretleri, ekran dışı yön okları. İsim gizli modlarda kapalı.

**İzleyici / drone durumu:** G plakası "İZLİYORSUN · {isim}" + Q/E; drone'da F yuvası = bırakma (6 sn halka). Kule ve başlık aynı kalır.

---

## 6. HUD arketipleri

Her mod bir arketipe bağlanır; arketip A–H bölgelerinin varsayılan içeriğini belirler.

| Arketip | Kule (A) değeri | Kişisel plaka (G) | Ortak parçalar |
|---|---|---|---|
| **R · Yarış** | Sıra + lidere fark (sn ya da m) | Dev sıra "4/8" + kapı/kontrol noktası | **İlerleme şeridi** (B'nin altında START→BİTİŞ çizgisi, her oyuncu kendi renginde nokta, yerel oyuncu büyük ve sarı halkalı), ters yön uyarısı, bitirenlerin süresi. Pist mini haritası yok. |
| **E · Eleme** | Ayakta / elendi (eleme sırası) | "5 KALDI" | Eleme akışı, ani ölüm bandı, elenince izleyici/drone geçişi |
| **T · Takım skoru** | Takıma göre gruplu oyuncular | Rol + görev | B'de iki takım skoru (▲ 1 – 0 ●), hedef yön okları |
| **A · Asimetrik av** | Yalnızca kendi takımın; karşı taraf sayı olarak | Rol plakası (POLİS / HIRSIZ) | İki taraflı hedef sayaçları, "salınmaya X sn", isimler gizli |
| **P · Puan toplama** | Puan / süre / % | Büyük puan + son kazanım | Kazanım pop-up'ları (+1 DÜZ), lider değişimi çipi |
| **Ö · Özel** | Modun değeri | Modun kendi göstergesi | Tam özel orta bölge (Dyno) |

---

## 7. Mod mod HUD tablosu (23)

Tur sıralaması = turun sonunda 3-2-1 puanının dağıtıldığı ölçüt. "Yuva" F bölgesidir.

| # | Mod | Ark. | Kule değeri / sıralama | Kişisel plaka | Özel parçalar | Merkez uyarıları |
|---|---|---|---|---|---|---|
| 1 | **Sumo** | E | Ayakta → eleme sırası (son düşen üstte) | "5 KALDI" | Ani ölüm bandı (son 20 sn), kenara yakınken ekran kenarı uyarısı. Takım Sumo'da B'de ▲3 – 2● kalan sayıları | "ELENDİN", "ANİ ÖLÜM" |
| 2 | **Taç Kapma** | P | Halkada geçen süre (x,x / 15 sn) | Dairesel ilerleme 0→15 sn | Halka durumu çipi: BOŞ / SENDE / ÇEKİŞMELİ; halka yön oku | "HALKA SENDE", "ÇEKİŞME!" |
| 3 | **Futbol** | T | Takım gruplu | Rol yok; top mesafesi | B: ▲ 0 – 0 ● + "ALTIN GOL" (ilk gol bitirir). Top yön oku (2. top gelince iki ok). Olay çipleri: "KALELER DARALIYOR" (60 sn), "İKİNCİ TOP" (45 sn), alevli top ikonu | "GOL!" + atan isim |
| 4 | **Yarış** | R | Sıra + fark | Sıra + "KAPI 2/9" | İlerleme şeridi; sıradaki kapı yön oku; pist adı girişte | "TERS YÖN", "BİTİRDİN 2." |
| 5 | **Bomba** | E | Ayakta; bombacının satırında bomba ikonu nabız atar | "BOMBA SENDE" / "KAÇ" | **Fitil görünür, sayı yok:** B'nin altında yanarak kısalan fitil çubuğu (bomba ikonu + kıvılcım). Kısaldıkça kıvılcım ve tik sesi hızlanır, son çeyrekte çubuk kırmızıya döner. Aynı fitil bombacının üstündeki dünya içi rozetinde de küçük olarak durur. Yuva: fırlat (H, 4 sn halka, 14 m menzilde hedef varsa yanar). 6+ oyuncuda iki bomba ikonu | Bomba sana geçince kırmızı vinyet + punch |
| 6 | **Savaş Yarışı** | R | Sıra + fark; silahlı oyuncuda küçük ikon | Sıra + kapı | Yuva: güçlendirici (F ileri / G geri), "?" kutusu açılış animasyonu. Kalkan süresi halkası. Kilitlenme uyarısı (güdümlü geliyor). EMP'de tuş haritası plakası (4 sn) | "KİLİTLENDİ!", "EMP" |
| 7 | **Hırsız Polis** | A | Kendi takımın; hırsızda taşınan çanta 0–3 | Rol plakası + görev | B: 💰 kasadaki x/N · 🚔 tutuklama x/N (iki ilerleme, hangisi dolarsa o kazanır). Yuva: dikenli şerit / boya bombası (adet). Polis: radar sayacı (10 sn'de bir, 3 sn açık). Sığınak/kaçış yön oku | "TUTUKLANDIN · 6", "ÇANTA KASADA" |
| 8 | **Bayrak Kapma** | T | Takım gruplu; taşıyıcıda bayrak ikonu | Rol: "BAYRAK SENDE · boost kapalı" | B: ▲ 1 – 2 ● (3'e kadar, üç pip). İki bayrak durum ikonu: ÜSTE / TAŞINIYOR / YERDE (12 sn sayaç). Yön okları: rakip bayrak, kendi üssün | "BAYRAK ALINDI", "SAYI!" |
| 9 | **Dyno** | Ö | Rekor HP | Rekor HP + anlık HP | Orta: W-A-S-D tuş şeridi, SPACE vites istemi. Sağ alt (hız yerine): devir saati + vites 1–6. Hak: 3 ısı göstergesi; hararette 2,2 sn soğuma çubuğu. Seri sayacı | "VİTES!", "HARARET" |
| 10 | **Labirent** | R | Yalnızca durum: LABİRENTTE / ÇIKTI 1:02 (ilerleme gösterilmez, yol ipucu olur) | "ÇIKIŞI BUL" | Yuva: duvar kır (H, 1 hak). Speedo küçülür. Mini harita yok (tasarım gereği) | "{isim} ÇIKTI!" |
| 11 | **Akrobasi Yarışı** | R | Sıra + kontrol noktası | Sıra + "KN 4/11" | İlerleme şeridi; düşüş sayısı; son kontrol noktası kaydı çipi | "KONTROL NOKTASI", "DÜŞTÜN" |
| 12 | **Çöken Zemin** | E | Ayakta → eleme sırası | "5 KALDI" | Dış halka sayacı: "HALKA ÇÖKÜYOR · 4" (35. sn'den sonra her 8 sn). Sağ üstte küçük tepeden ızgara (sağlam/uyarı/çökmüş + oyuncu noktaları). Aynı hücrede bekleme uyarısı (3 sn halka) | "FIRLATILDIN" |
| 13 | **Sayı Kapmaca** | E | Ayakta → eleme sırası | Tur no + kalan güvenli hücre sayısı | Merkez: dev sayı. Faz çubuğu: KARIŞIYOR (4,5 sn) → SEÇİLDİ (4 sn) → ÇÖKÜYOR (1,5 sn) | Seçilen sayı sarı, punch + ses |
| 14 | **Demolition Derby** | E | **Can çubuğu** (100), cana göre sıralı | Büyük can + son hasar | Hasar sayıları (verilen sarı, alınan kırmızı), "BURUN x1,5" çipi. Tamir kiti sayacı ve yön oku (60. ve 105. sn, 15 sn kalır) | "TAMİR KİTİ DÜŞTÜ", "PATLADIN" |
| 15 | **Kral Arabası** | T | Takım gruplu; kralda taç | Rol: KRAL / MUHAFIZ | B: iki kral plakası (isim + SERBEST/TEHLİKEDE). Yön okları: kendi kralın (koru), rakip kral (avla) | "KRAL SENSİN", "KRAL DÜŞTÜ" |
| 16 | **Mayın Tarlası** | R | Mesafe (m) | Sıra + kalan mesafe | İlerleme şeridi (0–500 m); patlama sayısı; biri bitirince "20 sn" sayacı | "MAYIN!" (1,2 sn stop çubuğu) |
| 17 | **Gece Avı** | A | Kimlik gizli: yalnızca "SAKLANAN 4/6" | Rol + egzoz çubuğu (mevcut) | Salınma sayacı (12 sn). Saklanan: **kendi gürültü göstergesi** (gaz/boost/korna yükseltir), far açık ikonu. Yaratık: gürültü halkası (mevcut dünya içi) | "YAKALANDIN", "YARATIKLAR SALINDI" |
| 18 | **Park Ustası** | P | Puan | Puan + dönem sayacı (30 sn) | Park halkası (1 sn tutma). Kazanım pop-up: "+1 PARK", "+1 DÜZ", "+1 GERİ GERİ". Boş yer yön oku; "YER ÇALINDI" | "YENİ YERLER" |
| 19 | **Trafikte Saklambaç** | A | Kimlik gizli: "KAÇAK 3/5" | Rol plakası | Polis çıkış sayacı (15 sn). Kaçak: "GÖRÜNÜYORSUN" uyarısı (10 km/sa altı ya da 5 sn sabit; öncesinde dolan halka). Polis: masuma çarpma cezası (4 sn) | "YAKALANDIN", "YANLIŞ ARABA" |
| 20 | **Boya Savaşı** | P | Alan % | Büyük % + sıra | B'nin altında yığılmış yüzde şeridi (8 oyuncu rengi, tek çubuk). Boya bombası yön oku | "BOYA BOMBASI" |
| 21 | **Kırmızı Işık** | R | Mesafe (m) | Sıra + kalan mesafe | B'de trafik lambası kopyası (yeşil/sarı/kırmızı), ekran kenarı aynı renkte ince çerçeve. İlerleme şeridi; biri bitince 15 sn sayacı | "KIPIRDAMA", "YAKALANDIN" |
| 22 | **Drift Kralı** | P | Toplam puan | **Kombo plakası**: anlık puan × çarpan (x1–x5) + 2,5 sn çarpan halkası | Çipler: "2X BÖLGE", "TANDEM x1,5". Kombo kaydı: puan plakadan kuleye uçar; kayıp: plaka kırmızı sallanır | "KOMBO +4.250", "KOMBO GİTTİ" |
| 23 | **Tron** | E | Ayakta → eleme sırası | "5 KALDI" | Yuva: iz kes (H, 12 sn halka). Yavaşlık uyarısı (5 m/s altı, 3 sn halka). Sağ üstte küçük tepeden harita (izler, 10 sn'de söner) | "IŞIĞIN SÖNDÜ" |

---

## 8. Puan ve sıralama gösterimi

### 8.1 Tur içi
- **Kule** her zaman tur metriğine göre sıralıdır; yerel oyuncunun satırı sarı çerçevelidir.
- Sıralama değişince satır kayar, yerel oyuncu yer kazanınca/kaybedince G plakasında ▲/▼ kısa işareti çıkar.
- Maç puanı yalnızca C şeridinde, küçük. Tab = tam maç tablosu (isim, maç puanı, hedefe kalan, bu turdaki sıra).
- Takımlı turlarda kule iki gruba ayrılır (▲ Kırmızı / ● Mavi), aralarında ince ayraç.

### 8.2 Tur sonu sekansı (~9 sn, oylama öncesi)

| Adım | Süre | Ekran |
|---|---|---|
| 1. Afiş | 1,5 sn | "TUR BİTTİ" → kazanan(lar)ın adı, mod ikonu; berabere ise "BERABERE · PUAN YOK" |
| 2. Tur sıralaması | 2,5 sn | Satırlar sırayla düşer: sıra, isim, **modun metriği** (süre, can, puan, %) |
| 3. Puan dağıtımı | 2 sn | İlk üçe **+3 / +2 / +1** rozetleri; takımlı turda kazanan takımın herkesine +3; drone vuruşu ayrı "+1 DRONE" rozeti |
| 4. Maç tablosu | 2,5 sn | Rozetler maç çubuklarına uçar, çubuklar hedefe (12) doğru dolar, satırlar yeni sıraya kayar; lider taçlanır |
| 5. Başarılar | 1,5 sn (varsa) | `RoundFeats` ve yeni rekorlar tek satırlık kartlar |

Hedefe ≤3 puan kalan oyuncunun çubuğu sarı atar ve sonraki turun mod kartına "MAÇ PUANI: {isim}" çipi çakılır. Final turu ayrı bir afişle açılır.

### 8.3 Maç sonu
Podyum ortada (mevcut `PodiumStage`), sonuç paneli sağda: sıra, isim, maç puanı, kazanılan tur sayısı, ünvan. Altında XP çubuğu + açılan kilitler (mevcut). İki buton: **Lobiye Dön** (birincil), **Odadan Ayrıl**.

---

## 9. Menüler ve lobi

**Ana menü** — Düzen iyi; ince ayar:
- Alt satır "8 kişilik araba partisi · 23 mini oyun" ve Steam durumu en az 20 px ve `--text` rengine yakın. Steam kapalıyken uyarı teal çip olur, "ONLINE OYNA" satırında küçük kilit ikonu.
- Sağ altta oyuncu kartı: isim, seviye, XP çubuğu (ilerleme hissi ilk ekranda görünür).
- Seçili satırın sarı dolgusu kalır; hover'da yalnızca sol çizgi sarıya döner.

**Lobi (oda paneli)** — En çok kazanç burada:
- Panel 700 → **520 px**, üç sekme: **OYUNCULAR · MODLAR · AYARLAR**. Kaydırma yalnızca sekme içinde.
- Esc ile panel kapanınca yerine **mini lobi çubuğu** kalır (üstte): oda kodu, oyuncu sayısı 4/8, hazır sayısı, "R: Hazır", host için "F1: Başlat". Meydanda sürerken bilgi kaybolmaz.
- Oyuncu satırı: slot rengi + numara, isim, araba küçük görseli, rozetler (HOST / SEN / BOT / HAZIR). "Çıkar" butonu yalnızca hover/odakta görünür (kırmızı buton duvarı kalkar).
- **Modlar sekmesi:** 23 kart 4 sütun ızgara, kategori filtreleri arketiplerle aynı (Yarış · Eleme · Takım · Av · Puan). Kartta ikon, ad, süre, oyuncu tipi (herkes tek / takım). Açık kart renkli, kapalı kart gri + çizgili. Üstte "23/23 seçili", Hepsi / Hiçbiri / Rastgele 8.
- Birincil buton durumu net: herkes hazır değilken "2 OYUNCU BEKLENİYOR" (gri), hazırken sarı "MAÇI BAŞLAT".

**Garaj** — Araba ortada döner; solda model listesi (kilitlilerde seviye rozeti "SEVİYE 8"), sağda 4 istatistik (hız, ivme, tutuş, ağırlık; mevcut `stat-pip`) + karakter cümlesi; altta renk örnekleri.

**İstatistikler** — Üstte seviye/XP; altında mod başına kart: oynanan, kazanılan, rekor (`RecordName` / `RecordUnit`).

**Yükleme** — Mevcut "yükleme yarışı" kalır; altına modun tek cümlelik kuralı + bir tuş ipucu eklenir (kartı kaçıran için).

**Mod kartı** — Sıra: ikon + ad → tek cümle amaç → en fazla 3 tuş etiketi → mutatör levhası. 4 sn; herkes hazırsa atlanabilir.

**Duraklatma** — Devam · Ayarlar · Kontroller · Odadan Ayrıl. Online maçta oyun durmadığı için üstte "OYUN DEVAM EDİYOR" çipi.

---

## 10. Erişilebilirlik ve teknik kurallar

- **Güvenli alan:** HUD kenar boşluğu %3; ultrawide'da A/C/F/H bölgeleri 16:9 merkezli alana tutunur (ayar: HUD genişliği).
- **Ölçek:** Ayarlara HUD ölçeği %80–130. Steam Deck (1280×800) için alt sınır 20 px kuralı test edilir.
- **Renk körlüğü:** Slot numarası ve takım şekli her yerde; kırmızı/yeşil tek başına anlam taşımaz (Kırmızı Işık'ta lamba konumu + metin).
- **Girdi glifleri ve gamepad:** Bölüm 12.
- **Azaltılmış hareket:** Ekran sarsıntısı ayarı vinyet/punch efektlerini de kısar.
- **Performans:** Mevcut hash'le yeniden kurma düzeni sürer; kule satırları yeniden yaratılmaz, yalnızca sırası ve değeri güncellenir. Mod verisi 10 Hz, çubuklar her kare.
- **Yerelleştirme:** Bölüm 11.

### Kod tarafı için öneri (özet)
Şu an modlar HUD'a **metin** veriyor. Bunun yerine **yapılandırılmış veri** vermeli; `GameUI` arketipe göre çizer.

| Bugün | Öneri |
|---|---|
| `Status` (string) | `HudObjective`: ikon + sayaç(lar) + olay çipleri |
| `DescribeForPlayer` (string) | `HudPersonal`: büyük değer, alt satır, ▲/▼ |
| `p.Score` tablosu | `HudRank(player)`: sıra, değer metni, durum (ayakta/elendi/bitirdi), rozet |
| — | `HudArchetype`, `HudSlots` (ikon, tuş, adet, bekleme), `HudArrows` (hedef listesi) |

`GameUI.cs` (125 KB) içinden HUD ayrı dosyalara ayrılır: `HudTower`, `HudHeader`, `HudSlots`, `HudPersonal`, `HudArrows`, `RoundResults`. Eski string yolu geçiş boyunca yedek olarak kalır; modlar tek tek taşınır.

---

## 11. Lokalizasyon (çoklu dil)

Oyun çok dilli olacak. Kaynak dil Türkçe, ilk hedef İngilizce; yapı sonradan eklenecek dilleri (Almanca, İspanyolca, Rusça, Japonca, Çince vb.) kod değişmeden kaldırmalı. Bu, UI kararlarını şimdiden etkiliyor:

| Kural | Neden / nasıl |
|---|---|
| **Koda gömülü metin yok.** Her metin bir anahtardır: `Loc.T("hud.race.gate", n, toplam)`. | Şu an tüm metinler `GameUI.cs` ve mod sınıflarında Türkçe yazılı. |
| **Modlar ağ üzerinden metin göndermez, veri gönderir.** | `Status` / `ModeStatus` host'ta kurulup herkese gidiyor: İngilizce oynayan istemci host'un dilinde cümle görür. Yapılandırılmış HUD verisi (Bölüm 10) bunu da çözer; her makine kendi dilinde çizer. |
| **Cümle birleştirme yok.** Yer tutuculu tam cümle: `"{player} bombayı {target} oyuncusuna geçirdi"`. | Kelime sırası ve ekler dile göre değişir ("Vites'in", "Turbo'yu"). Olay akışında mümkünse **isim + ikon + isim**, ek gerektirmez. |
| **Sayı, süre ve birim kültüre göre biçimlenir.** | 4.250 / 4,250 · 1,2 sn / 1.2 s. Tek bir `Loc.Number/Time/Distance` yardımcı seti. |
| **Büyük harf metinler tabloda büyük yazılır,** çalışma anında `ToUpper` yapılmaz. | Türkçe i/İ, ı/I dönüşümü diğer dillerde bozulur. |
| **Plakalar metne göre genişler,** sabit genişlik yok; %35 uzamaya dayanır. Kısaltma (…) yalnızca oyuncu adında. | Almanca ve Rusça metinler uzundur. Bölge sınırları: başlık en çok 880 px, kişisel plaka 920 px, çip tek satır. |
| **Font zinciri:** Barlow (Latin) → yedek font (Kiril, CJK). | Barlow'un Kiril/CJK desteği sınırlı; hedef dil eklenmeden önce yedek font seçilir, italik "dev sayı" stili yalnızca rakamlarda garanti. |
| **Görsellerde metin yok.** Mod ikonları, yükleme görselleri, dünya içi tabelalar. | "CAR PARTY" logosu marka olarak sabit kalır. |
| **Sahte yerelleştirme modu** (her metin %35 uzatılmış ve aksanlı). | Taşan plaka ve anahtarsız metin erken yakalanır. |
| **Dil seçimi:** Ayarlar → Dil; ilk açılışta Steam diline göre. Değişince menü yeniden kurulmadan güncellenir. | — |

Çevrilecek içerik envanteri: menüler ve ayarlar; 23 mod adı, kural cümlesi ve mod kartı; mutatör adları; HUD etiketleri, merkez uyarıları, olay akışı; oda/hata mesajları; araba adları ve karakter cümleleri; emote kelimeleri; ünvan ve rekor adları; tuş ipuçları. **Çevrilmeyenler:** oyuncu adı, sohbet, oda adı, bot adları, logo.

---

## 12. Gamepad

Sürüş bağları hazır; eksik olan menüde gezinme ve HUD'un gamepad'le konuşması. İleride tam destek için bugünden uyulacak kurallar:

- **Her ekran odakla gezilir.** Açılışta varsayılan odak, belirgin odak çerçevesi (3 px sarı), D-pad / sol çubuk gezinme, **A** onay, **B** geri, **LB/RB** sekme, **Start** duraklat. Yalnızca fareyle ulaşılan hiçbir şey olmaz ("Çıkar" butonu odakta da görünür).
- **Tuş ipuçları metin değil, eylem kimliğidir.** `{Boost}`, `{Reset}` gibi; ekranda son kullanılan cihaza göre klavye tuşu ya da gamepad glifi çizilir (Xbox, PlayStation, Steam Deck setleri). Lokalizasyonla aynı bileşeni kullanır: çeviri metninde `{Boost}` yer tutucudur.
- **Metin girişi:** oda adı ve kodla katılma Steam ekran klavyesiyle. Maç içi sohbet gamepad'de yok; yerine emote/hızlı mesaj çarkı.
- **Titreşim:** HUD olayları (eleme, bomba geçti, gol, kombo kaydı) titreşim kancası taşır; şiddeti ayardan.
- **Steam Deck:** 1280×800'de 20 px alt sınır, glifler, ekran klavyesi; "Deck Verified" ölçütleri kabul testi olur.

**Bağ haritasında kapatılacak boşluklar** (bugün gamepad karşılığı yok ya da çakışıyor):

| Eylem | Klavye | Gamepad önerisi | Not |
|---|---|---|---|
| Kamera değiştir | C | Sağ çubuğa bas (R3) | Etrafa bak: sağ çubuk |
| İzlenen oyuncu / drone'da oyuncuya atla | Q / E | LB / RB (izleyiciyken) | Sürüşte LB/RB başka işte; yalnızca izleyici durumunda |
| Maç tablosu | Tab (basılı) | Select (basılı tut) | Select kısa basış "başa dön" olarak kalır; 0,3 sn'den uzun tutuş tabloyu açar ve başa döndürmez |
| Emote | 1–4 | D-pad ↑ basılı + sağ çubuk (çark) | Far D-pad ↑ kısa basış olarak kalır |
| Korna / mod eşyası ve güçlendirici geri | H / G | İkisi de LB | **Çakışma:** Savaş Yarışı'nda LB güçlendirici, korna kapalı; diğer modlarda LB korna/eşya |
| Güçlendirici ileri, drone bırak, oy 1 | F / F / 1 | X | Bağlama göre tek tuş; aynı anda geçerli olmadıkları için sorun yok |
| Sohbet | Enter | — | Emote çarkı |

Bu tablo öneridir; kesin harita ayrı bir görevde (G-02) oyun içinde denenerek kapanır.

---

## 13. Yol haritası

Görevlerin tamamı, bağımlılıkları ve agent'lara dağıtım düzeni `docs/UI_HUD_TASKS.md` dosyasında. Özet:

| Faz | İçerik |
|---|---|
| **0 · Temizlik** | Birim, kontrast, 20 px alt sınır, rakip boost çubuğu, tekrar eden süre, boş plaka |
| **1 · Temel** | `GameUI.cs` bölünmesi, lokalizasyon altyapısı, girdi glifi sistemi, yapılandırılmış HUD verisi, HUD iskeleti ve ortak bileşenler |
| **2 · Arketipler** | 23 modun HUD'u (9 paralel iş paketi) |
| **3 · Akış ekranları** | Tur sonu sekansı, maç sonu, sekmeli lobi, menü düzenlemeleri |
| **4 · Dil, gamepad, cila** | Eski metinlerin anahtara taşınması + İngilizce, gamepad gezinme ve bağ haritası, erişilebilirlik, Steam Deck, testler |

---

## 14. Kararlar

**Verildi**

| Konu | Karar |
|---|---|
| Yarışlarda konum gösterimi | Sıralama kulesi + ilerleme şeridi; pist mini haritası yok |
| Bomba fitili | Görünür, sayı göstermeyen fitil çubuğu |
| Hız birimi | `KM/H` |
| Çoklu dil | Olacak; Bölüm 11 kuralları bugünden geçerli |
| Gamepad | İleride tam destek; Bölüm 12 kuralları bugünden geçerli |

**Açık**

1. İngilizce dışındaki ilk diller hangileri? (Kiril/CJK varsa yedek font Faz 1'de seçilmeli.)
2. Gamepad bağ haritasındaki öneriler (Bölüm 12 tablosu), özellikle maç tablosu ve emote çarkı.
3. Lobi paneli 520 px'e inince oda ayarları tek sütuna sığıyor mu; prototipte bakılacak.

# Oyun içi arayüzü sadeleştirme planı

Durum: **sade HUD bütün modlarda açık, oyunda denenmesi bekleniyor** (28 Aralık 2026). Yapılmayanlar "İş sırası"nın altındadır. Yalnızca maç içini kapsar; menü, oda ve garaj `UI_SCREENS.md`'dedir.
`UI_HUD_PLAN.md`'nin şu iki kuralının yerini alır: "kule bütün oyuncuları gösterir" ve "her yuvanın adı hep yazar".

## Hedef
Sürerken cümle okunmaz. Oyuncu yola bakarken **ne olduğunu, ne taraftan geldiğini ve ne kadar kaldığını** şekil, hareket, ışık ve sesten anlar.

## Bugün ne sorunlu
Koddan ve galeri karelerinden çıkarıldı.

1. **Aynı şey birkaç yerde yazıyor.**
   - Sıra: sol üstte "2/8" ve sıralama tablosunda.
   - Son tur: sarı "TUR 3/3", altında "SON TUR", ortada "SON TUR!".
   - Ters yön: ortada başlık, altında cümle, en altta bir cümle daha.
   - Bomba: ortada yazı, sol üstte yazı, altta ipucu, üstte fitil, ekran kenarında kızarma.
   - Turun amacı: yükleme ekranı, mod kartı, geri sayımın üstü ve ilk 14 saniyede alt bant.
2. **Sürekli duran ama nadiren gereken bilgi var.** Kamera, etrafa bakma, ifade ve tablo tuşları maç boyunca altta yazıyor. Mod adı, sekiz
   oyuncunun maç puanı ve sekiz satırlık tablo da hep duruyor.
3. **Tehlike yazıyla anlatılıyor.** "KİLİTLENDİ / ARKADAN · 64 m" okunana kadar füze geliyor; yazı yolun önünü de kapatıyor.
4. **Göz yoldan uzağa gidiyor.** Boş nitronun 10 saniyelik beklemesi yalnızca sağ alt köşede, sayıyla.
5. **Eşya kartları kalabalık.** Her kartta resim, ad, "SEÇİLİ / YEDEK", iki tuş ve yön yazısı; altında bir de açıklama cümlesi.
6. **HUD'un 467 ayrı metni var.** Çoğu mod aynı durumu kendi cümlesiyle anlatıyor.

## Başka oyunlar nasıl çözüyor
| Oyun / kaynak | Çözüm | Bizde karşılığı |
|---|---|---|
| Mario Kart World, 1.6.0 güncellemesi | Arkadan kabuk gelince en fazla iki uyarı | Uyarı sayısı sınırlı, yalnızca seni ilgilendiren gösterilir |
| F1 24 | Arkadaki yakın arabayı gösteren oklar | Tehdit, geldiği yönde bir işaret olur |
| Split/Second | Sıra, tur ve güç göstergesi arabanın arka tamponunda; hız göstergesi yok | Nitro bilgisi arabanın yanına taşınır |
| Rocket League | Takım arkadaşının boost'u ismin yanında, çünkü sürekli duran liste dikkat dağıtıyor | Bilgi ait olduğu arabanın üstünde durur |
| "Perceiving without looking" (Game Developer) | Göz ucuyla yazı okunmaz; parlaklık, hareket ve büyük şekil seçilir. Yeni oyuncu yine de önce öğrenmeli | Aşağıdaki kuralların dayanağı |

Kaynaklar: [Nintendo](https://en-americas-support.nintendo.com/app/answers/detail/a_id/68580/~/how-to-update-mario-kart-world),
[EA, F1 24](https://www.ea.com/able/resources/f1-24),
[Kotaku, Split/Second](https://kotaku.com/things-we-dont-need-to-see-such-as-our-speed-5458994),
[Rocket League](https://www.rocketleague.com/news/teammate-boost-indicators-and-rarity-name-changes-coming-to-rocket-league),
[Game Developer, göz ucu](https://gamedeveloper.com/design/perceiving-without-looking-designing-huds-for-peripheral-vision).
Nintendo ile son yazının sayfası okundu; ötekiler arama özetinden alındı.

## Kurallar
1. **Bir bilgi, bir yer.** Yeni gösterge eklenince eskisi kalkar.
2. **Değişince görünür.** Sabit kalan yalnızca sıra, süre, hız ve nitrodur; gerisi değişince gelir, birkaç saniyede gider.
3. **Tehlike yönüyle gelir.** Yazı değil, geldiği taraftaki işaret; yaklaştıkça büyür ve hızlanır.
4. **Süre şekildir.** Bekleme halka ya da çubukla dolar. Sayı yalnızca son 3 saniyede ve tur saatinde yazar.
5. **Ortada tek şey olur,** en çok bir saniye, en çok iki kelime. Yol kapanmaz.
6. **Öğret, sonra sus.** Bir uyarının kısa yazısı oyuncuya ilk üç seferde görünür, sonra yalnızca işareti kalır. Ayarlar > Oyun > Kısa ipuçları ile hep açık ya da kapalı da olabilir.
7. **Hiçbir şey yalnızca sese ya da renge kalmaz.** Şekil ve hareket hep vardır; sesi kapalı ve renk körü oyuncu da anlar.

## Üç ortak parça
Modların çoğu kendi cümlesi yerine bunları kullanır.

### 1. Tehdit işareti
Ekranın ortasına değil, **arabanın çevresine** çizilen, tehlikenin yönünü gösteren kalın bir yay ve küçük resmi.
- Füze arkadan geliyorsa arabanın altında, yandan geliyorsa o yanda belirir.
- Uzakta ince ve yavaş; yaklaştıkça kalın, parlak ve hızlı. Bip sesi ve gamepad titreşimi aynı ritimde. Metre yazmaz.
- Bip sesi füzenin geldiği yönden duyulur (bugün yönsüz çalıyor).
- Elinde kalkan, ayna ya da hayalet varsa cümle yerine **eşyanın kartı ve tuşu yanıp söner**.
- Lider füzesi aynı işaretin mavisi ve ayrı sesidir.
- Aynı anda en fazla iki işaret görünür: en yakın ikisi.
- Aynı parça: bombacı, lav, yaratık, polis, çöken halka, yakındaki rakip.

### 2. Nitro yayı
Arabanın arkasında, yola yakın ince bir yay. **Yalnızca nitro kullanılırken ve dolarken** görünür.
- Kullanırken mavi yay kısalır.
- Boşalınca gri olur; 10 saniyelik beklemede çevresi yavaşça tamamlanır. Dolum başlayınca maviye döner.
- Dolunca bir kez parlar, egzoz hafifçe patlar, ses gelir ve yay kaybolur.
- Boşken nitroya basılırsa kısa boş "tık" sesi gelir, yay bir kez titrer.
- "9 sn sonra dolar" yazısı kalkar. Köşedeki tüp küçülür ya da kalkar: ikisi örnekte yan yana denenip seçilir.
- İçeriden kamerada yay ekranın alt ortasında durur.

### 3. İş halkası
Bir yerde beklemek ya da bir işi doldurmak gerektiğinde halka **yapılan yerin ya da arabanın üstünde** dolar: park etme, çanta yükleme,
görev, yakalama, tepede kalma. Yüzde ve "yükleniyor" yazısı kalkar.

## Ortak ekranın yeni hali
| Bugün | Öneri |
|---|---|
| Sıra "2/8", altında "KAPI 7/9" | Yalnızca büyük sıra. Kapıyı yoldaki işaret gösterir |
| 8 satırlık tablo | Yarış ve puan modlarında **üç tam satır**: öndeki, sen, arkadaki; ötekiler kendi sırasında biraz **küçük kart**. Yarışta her satırda önündeki arabaya fark yazar, birincide "ARALIK" (`HudTower.Intervals`); puan modlarında herkesin puanı. Sıra 0,3 saniye değişik kalınca geçen satır yeşil ▲, geçilen kırmızı ▼ olur, 2 saniye sürer (`PlaceWatch`). Öteki modlarda oyuncu renginde kareler |
| Mod adı ve saat | Mod adı ilk 4 saniye, sonra yalnızca saat. Son 10 saniyede büyür |
| Tur 3/3 + SON TUR + SON TUR! | Tur sayacı; son tura girerken bir kez büyüyüp yerine döner, sesi vardır |
| Sekiz oyuncunun maç puanı | Tur sonunda ve Tab'da. Tur içinde yalnızca biri şampiyonluğa yakınsa küçük bir taç |
| Sürpriz kural etiketi | Başta bir kez adıyla, sonra yalnızca simgesi |
| Tur süresi, son, en iyi, iki fark | Süre kalır. Çizgiyi geçince son ve en iyi tur 3 saniye görünür. Tur bir şeyi geçtiyse saatin altında **mor işaret** çıkar (`LapRecords`): pist rekorun, yarışın en hızlı turu ya da bu yarıştaki en iyi turun. İlk tur tek başına rekor sayılmaz. Önündeki ve arkandaki zaten tabloda |
| Olay akışı, 4 satır | 2 satır; yalnızca senin karıştığın olaylar ve elenenler |
| Eşya kartları | Büyük resim ve tuşu; yedek onun yanında küçük. Ad, alınca bir saniye. Boş yuva çizilmez. "SEÇİLİ / YEDEK" kalkar |
| Eşyanın açıklama cümlesi | Her eşya için ilk üç alışta, sonra yok |
| Eldekini silme (Q basılı) | Kart kızarır, resim küçülür, halka kapanır (`HudSlot.Discard`). "SİLİNİYOR" ve "iki yer dolu" ipucu ilk üç seferde |
| Alttaki kamera ve tablo tuşları | Maçta yok. Duraklatma menüsünde ve ilk maçta |
| Turun amacı dört yerde | Yükleme ekranı anlatır, mod kartı tek satırla hatırlatır. Geri sayımdaki yazı ve alt bant kalkar |
| "TERS YÖN" ve iki cümle | Ortada dönüş oku. 3 saniye sürerse altında yalnızca geri dönme tuşu |
| "KAPIYI KAÇIRDIN" ve cümle | Kapının yönünü gösteren büyük ok ve dönme tuşu |

## Mod mod
Ortak değişiklikler yinelenmedi. Her satır, kalkacak yazının yerine ne geleceğini söyler.

| Mod | Kalkan / azalan | Yerine |
|---|---|---|
| Yarış | Kapı sayısı, kapı ve ters yön cümleleri | Sıradaki kapı yolda belirgin, gerekirse kenarda tek ok |
| Savaş Yarışı | "KİLİTLENDİ", metre, "TARANIYORSUN", "YETİŞME DESTEĞİ" | Tehdit işareti; kurşunda ekran kenarında kısa kıvılcım. Destek sessizce çalışır |
| Savaş Yarışı, EMP | "SAĞ VE SOL YER DEĞİŞTİ" ve saniye | Ters dönmüş direksiyon okları, çevresinde azalan halka, morumsu parazit |
| Akrobasi Yarışı | "KONTROL NOKTASI KAYDEDİLDİ", düşüş sayısı | Kapı yeşile döner, ses. Düşüş sayısı tur sonunda |
| Mayın Tarlası | Kalan metre, patlama sayısı, radar cümlesi | Radar yeterli; ilk üç turda kısa açıklama |
| Kırmızı Işık | "KIPIRDAMA!", saniye, "yavaşla" | Lamba ve ekran kenarı aynı renkte; kırmızıda kalan süre lambanın çevresinde |
| Labirent | "ÇIKIŞI BUL", ipucu cümleleri | Yalnızca ok; çıkanlar simge sırasında işaretlenir |
| Drift Şovu | Ayrı duran çarpan, bölge ve tandem yazıları | Puan ve çarpan tek yerde, arabanın yanında; bölge yerde parlar |
| Sumo | "DÜŞÜRME 2", kalan sayısı | Kalanlar simge sırasında; ani ölümde saat kırmızı |
| Bomba | Dört ayrı yazı | Bomba arabanın üstünde, fitili orada kısalır; ekran kenarı ve ses hızlanır |
| Hurda Derbisi | Can yüzdesi, puan, "BURUN x1,5", "MOTOR ISINIYOR" | Arabanın hasarı ve dumanı; altta tek can çubuğu. Tamir kiti için ok |
| Çöken Zemin | "DIŞ HALKA ÇÖKÜYOR, içeri ilerle · 4 sn" ve benzerleri | Tehlikeli zemin titrer ve kızarır (var), tehdit işareti yönü gösterir |
| Doğru Kare | Üç ayrı cümle | Dev sayı kalır, süresi çevresindeki halka |
| Işık İzi | "YAVAŞLAMA! ışığın sönüyor · 2,4 sn", iz uzunluğu | Arabanın ve izin ışığı gerçekten söner, nabız atar |
| Yükselen Lav | "Lav 12 m altında", "LAV YÜKSELİYOR" | Alttan tehdit işareti, ekranın altında kızıl ışık |
| Halkayı Tut | "HALKAYA GİR", "ÇEKİŞME", iki uzun uyarı | Halkanın rengi: boş beyaz, sende senin rengin, çekişmede yanıp söner. Süre halkanın üstünde |
| Boya Savaşı | Rakip yüzdesi, "BOMBA YAĞMURU" cümlesi | Üstte tek pay çubuğu; bombalar yerde gölgeyle |
| Futbol | "MAVİ KALEYE AT" | İlk 5 saniyede kaleyi gösteren ok, sonra yalnızca top oku |
| Bayrak Kapma | İki bayrağın durum yazısı, görev cümlesi | Skorun yanında bayrak simgesi: evde, taşınıyor, yerde. Dünyada bir ok |
| Kral Arabası | "KRAL SERBEST / TEHLİKEDE", metreler | Kralın üstünde taç, rakip yaklaştıkça taç yanıp söner; tehdit işareti |
| Hırsız Polis | Görev cümlesi, "RADAR AÇIK, oklar gösteriyor" | Rol yalnızca başta. Yükleme ve yakalama iş halkasıyla. Hedefi harita ve ok gösterir |
| Gece Avı | "Çok gürültülüsün", "DURMA", "YERİN BELLİ OLDU" ve cümleleri | Arabadan yayılan ses halkası; görünür olunca ekran kenarında göz simgesi. Görev iş halkasıyla |
| Trafikte Saklambaç | "10 km/sa altına inme, 5 sn durma", geri sayım | Fark edilme göstergesi: göz simgesi dolar. Kural yükleme ekranında |
| Park Ustası | "Hizala", "PARK", "YENİ YERLER" | Yerin çizgileri renk değiştirir, iş halkası; boş yer sayısı kalkar |
| Kör Vale | Uzun yönlendirme cümleleri | Kör sürücüde kararan ekran ve bip; ötekilerde sürücünün üstünde ok ve korna tuşu |
| Araba Curling'i, Bowling'i | Atış, el, evde, hız ve cümleler | Bırakma çizgisi parlar; hız için hedef aralığı işaretli tek çubuk. Skor atış arasında |
| Güç Testi | "ERKEN / GEÇ VİTES", iki güç değeri | Devir saatinde yeşil vites aralığı; anlık güç dinamometre ekranında |

**İzlerken ve drone'da:** isim, bahis ve tuşlar iki satır cümle yerine tek çubukta; bahis yalnızca açıkken.

## Dikkat edilecekler
- **Gizlilik:** Gece Avı ve Trafikte Saklambaç'ta işaret kimin nerede olduğunu ele vermez; yalnızca oyuncunun bugün zaten öğrendiğini gösterir.
- **Görünürlük:** işaretler açık zeminde de okunmalı (kar, çöl, gün batımı): koyu dış çizgi ve parlak iç.
- **Yük:** yay ve işaret arayüz katmanında çizilir, sahneye ışık eklemez. Bellek sınırı nedeniyle önce ve sonra ölçülür.
- **Sarsıntı ayarı** titreme ve parlamaları da azaltır.
- **Yeni oyuncu:** yazı kalkmadan önce işaretin anlaşıldığı denenir; ilk üç kez kuralı bunun için var.

## İş sırası
1. **Örnek: Savaş Yarışı.** Tehdit işareti, nitro yayı, sade eşya kartı, üç satırlık tablo, saat ve son tur. Galeriye gerçek bir oyun
   karesi zemin olarak eklenir, HUD boş gri yerine yolun üstünde görülür. Kullanıcı oynar ve karar verir.
   **Yapıldı.** Karar bekleyen: köşedeki nitro tüpü kalsın mı, yay tek başına yetiyor mu.
2. **Ortak temizlik, bütün modlar.** Yinelenen yazılar, alt tuş satırı, maç puanı şeridi, olay akışı ve amaç yazıları. **Yapıldı.**
3. **Modların yazıları.** Yarış, eleme, takım, av ve puan modlarının fazla satırları ayıklandı. **Yapıldı.**
   Yeni işaretler: Bomba'da bombacının yönü, Kral Arabası'nda yaklaşan rakip, tırmanılan lavda arkadan gelen lav, Kırmızı Işık'ta
   kırmızının kalan süresi, Gece Avı'nda görev çubuğu. Eleme, takım, av modlarında ve Labirent'te tablo yerine renkli kareler (`HudPips`).
4. **Dünyadaki işaretler. Yapıldı, oyunda denenmedi.** Dolan halka (`HudSign`, modda `FillHudSigns`, çizen `HudSigns`) arabanın sağ üstünde
   ya da olayın yerinde durur: park ve vale beklemesi, çanta yükleme, yakalanma, Gece Avı görevi, dolan göz (Gece Avı, Trafik), Işık İzi'nde
   yavaşlama, Halkayı Tut'ta halkanın üstünde süre, Bomba'da bombanın çevresinde fitil. Gece Avı'nda ses dalgası `HudNoise`, Curling'de hız
   çubuğu `HudAimSpeed` ile verilir. Işık İzi'nde kendi izinin ışığı söner, Kral'da taç yanıp söner. İzleme ve drone tek satır (`WatchLine`).
   Güç Testi'nin yeşil vites aralığı main'den hazır geldi. **Bowling'e çubuk konmadı:** kodda "doğru hız" yok, uydurulmuş bir aralık yanıltır.
5. **Ayar ve temizlik. Yapıldı:** Ayarlar > Oyun > "Kısa ipuçları: ilk seferlerde / hep / kapalı" (`GameSettings.Hints`, `HudTeach.Words` okur). Hiçbir yerde kullanılmayan metinler silindi. `HudSay`'de `Never` olanlar durur: modlar onları hâlâ söyler, yalnızca ekrana yazılmazlar.

**Bir yazıyı kaldırmak ya da geri getirmek:** modlar bildikleri her şeyi vermeye devam eder; neyin yazılacağını tek dosya,
`Scripts/Runtime/UI/Hud/HudSay.cs` seçer. Her metnin anahtarı orada `Always` (hep), `WhileNew` (ilk üç karşılaşma) ya da `Never` (hiç) olur.
Listede olmayan sayı ve adlar hep, ortadaki büyük yazının altındaki cümle ilk üç seferde görünür. Büyük yazı 2 saniyede gider; oyuncunun
hemen bir şey yapması gereken yazılar `Always` işaretlidir ve durum bitene kadar kalır.
Dolan halkalar `FillHudSigns` ile, tehlikeler `FillHudThreats` ile, ters yön `HudTurnBack` ile verilir (`HudCarRing` çizer). Tablo yerine kareler: `HudPips`.
Bir modda eski HUD'a dönmek için `PlainHud => false`.

Her adım tek başına bitirilir: galeride 16:9 ve 4:3 kareleri, testler, sonra kullanıcının oyunda denemesi.

**Başarı ölçüsü:** Savaş Yarışı'nda sürerken ekranda sürekli duran yazı yalnızca sıra, saat, tur, hız ve kısa tablo olur; ortada iki kelimeden
uzun hiçbir şey çıkmaz; ilk kez oynayan biri füzenin nereden geldiğini ve nitronun ne zaman döneceğini sormadan söyler.

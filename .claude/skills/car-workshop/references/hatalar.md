# Görülen hatalar: belirti → neden → çözüm

Hepsi gerçekten oyunda ya da karşılaştırmada çıktı; her arabada tekrarlanabilir.

| Belirti | Neden | Çözüm |
|---|---|---|
| Çarpışmadan sonra gövde kare kare | Boyalı yüzlerde yüz başına ayrı UV; köşeler paylaşılmıyor, `RecalculateNormals` düz gölge veriyor | Boya UV'si tek nokta (0,0). `car_shots.py --dent` ile dene |
| Önizlemede ekose desen | Aynı UV, boya gölgelendiricisinde hasar maskesi sanılıyor | Aynı çözüm |
| Fren / sinyal yanınca üçgen üçgen | Yanan kabuk camdan farklı bölünmüş, cam deliyor | Kabuğu camla aynı ağdan üret (`glow()` + aynı `NET`) |
| Kabuk camla aynı ağdan ama yalnız Unity'de yırtık yırtık (Blender'da temiz) | Basamaklı ya da kıvrık lambanın dörtgenleri düz değil; içe aktarıcı kabuğu ve altındaki yüzeyi farklı köşegenden bölüyor | İkisini de üreticide üçgene böl (gen_saloon_80s.py `cut_quads`), payı 4,5 mm yap |
| Derzin bir bölümü oyun karesinde açık gri, Blender'da koyu | Derzin arkasını yalnız `body_inner_*` kapatıyor; o, parça kopana kadar çizilmez | Panellerden birine dudak ver (`skin_part(..., flange=.014, wall_mat="LampDark")`) |
| Geri vites lambası `car_shots.py` karesinde hiç yanmıyor | Betik `Reverse_*` düğümlerini bilerek gizler | Modelde hata arama; denetlemek için `car_shots.cs` içindeki o koşulu geçici kaldır, kareden sonra geri koy |
| Modelde var, yanmayan lamba | `LampRig`'de karşılığı yok | Kabuk ekle; yan sinyal `TurnSide_L/R`, ön sinyale katma |
| Cam köşesi eksik, direk kenarında camsız üçgen | Cam sabit aralıklı dik şeritlerle bölünmüş; şerit eğik kenarı kestirmeden geçiyor | `ladder(..., exact=True)`: dış çizginin her noktasında şerit biter (`skin.window` açık gelir) |
| Alev ya da duman borunun yanından, eski yerden çıkıyor | Parçada `ExhaustMouth` işareti yok ya da eksik | `cp.exhaust_mouth` / `pipes()`; `--mouths` ile bak |
| Oyunda bir yüz yok, içi ya da arkası görünüyor (kanat plakası, giriş ağzı) | Yüz ters bakıyor ya da içerideki parça kabuğu deliyor; oyun arka yüzü çizmez | `scripts/backfaces.py`: çevreden ışın atar, ters yüzleri malzeme ve yeriyle yazar. Yüzü aşan sayı deliktir |
| Petek düz siyah leke gibi | Delikler boyalı, arkada derinlik yok | `LampMesh` ile del, arkasına koyu boşluk ve radyatör koy |
| Delikli malzeme Unity'de dolu görünüyor | FBX, `RealCarPostprocessor` derlenmeden önce içe alınmış | FBX'i yeniden içe al (Reimport) |
| Derz ve fitil kesik kesik | 4 mm derz, 10 mm fitil bir pikselden ince | 7 mm derz, 15 mm fitil. Uzakta kalan kırıklık MSAA kapalıysa her arabada olur |
| Yansıma tekerlerin üstünde dalgalanıyor | Yuvanın üstündeki satırlar ayrı bir eğriyle kurulmuş | Yuvanın kenarından başlayıp komşu kesitin eğrisinden örnekle (porsche_992_shell.py `ring`) |
| İki ince şerit birbirinin içinden çıkıyor | Farklı bölünmüş ağlar kavisli yüzeyde 1-2 mm ayrılır | Aralarına en az 3 mm seviye farkı ver |
| Far camında ışıkların hayaleti | Dokuya çizilmiş halka, önündeki geometriyle açı değişince kayıyor | Işık kaynağını yalnız geometri yap, dokuda bırakma |
| Derzden gökyüzü görünüyor | İki açıklık yan yana, aralarında gövde yok (kapı camı / arka cam) | Arkasına koyu, kapalı oluk |
| Yan yana iki panelin (ön ve arka kapı, tampon ve bagaj kapağı, iki stop) arasından ışık sızıyor | Gövdenin flanşı yalnız gövdeye komşu derzde var; iki panel arasında arkası boş | Gövdeye, derzin 2-3 cm içinden geçen `LampDark` şerit (gen_golf_mk5.py: orta direk, `runs`) |
| Lambanın yuvarlak köşesinden gövdeye doğru ince koyu çizgi | Açıklık sınıra çok yakın; kavisli yüzeyde aradaki ince üçgen ters dönüyor | O kenarda payı 4 mm'den 10 mm'ye çıkar (`rounded`'a fonksiyon ver) |
| Lambanın köşesinde camsız siyah üçgen | `ladder` `exact` olmadan eğik kenarı kestiriyor | Lamba camında da `exact=True` |
| Stop düz hedef tahtası gibi, yanınca pembe | Resim tek ton; lamba kabuğu ekleyerek parlar, üst üste binen kabuklar beyaza kayar | Sönük ve yakın fotoğraftan oku: derin cam, krom halka, renk geçişi, dilim. Kabuklar çakışmasın, aralarında koyu yaka kalsın (gen_golf_mk5.py `tail_lamp`) |
| Far cam gibi, stop çıkartma gibi | Stop opak `Trim_Atlas` üstünde resim; yansıması da boyalı, kamerayla kaymıyor | Renkli gövdeyi 1,5 cm içeri al, önüne kendi saydam camını koy (`GlassTail`, ayrı nesne, adında Glass: çatlar), yanan kabuğu camın arkasına al. Farın mavimsi camı kırmızıyı sisli yapar |
| Cam takıldı ama hiç parlamıyor | İçe aktarıcı boya dışındaki her malzemede parlamayı ve yansımayı kapatır (`RealCarPostprocessor`) | Stop camının adı `GlassTail` ile başlasın: yalnız o parlar. Dik ve düz cam yere bakar, gökyüzünü tutmaz: dikey bombe ver (gen_s13_coupe.py). `car_shots.py --sun-behind` ile bak, normal karede stop hep gölgededir |
| Renksiz cam renkleri sis gibi solduruyor | Camın kendi rengi açık | Koyu renk, alfa 0,10: görünen yalnız parlaması olur |
| Stop yamuk, kenarı dalgalı | Dış çizgi ızgaranın eğik sütunlarından geliyor; iki parçalı lambada kusur iki kat görünür | Dış çizgiyi ayrı çiz (çeyrek elips + düz kenar + yuvarlak köşe), yuvaya `Seat.opening` ile oturt; küçük arabada lambayı tek parça yap (gen_golf_mk5.py) |
| Lambanın köşesinden dışarı ufak üçgen taşıyor | İki köşe yuvarlağı kenara sığmıyor, çizgi katlanıyor | İki yarıçapın kestiği boyların toplamı kenardan kısa olsun |
| Lamba köşesinde derzle açıklık arasında kılcal kama | Derz payı panelin köşesini kaydırıyor, açıklık şeridi eski köşede | `follow(parça, skin_part'ın döndürdüğü yerler)` |
| Lamba köşesinde, fitil boyunca delik | Yuvarlak köşeyi az şerit kesiyor; arkası boş | Köşeye fazladan şerit, arkaya `LampDark` taban |
| Derzin arkası eğik açıdan oyunda görünüyor, Blender'da koyu | Blender yüzün iki yanını da çizer, oyun yalnız önünü | Karede malzemelere `use_backface_culling`, fona macenta ver; derzin arkasına boydan boya `LampDark` şerit (gen_muscle_s197.py, `_rows`) |
| Izgaradaki yuvarlak lambanın camında siyah çentik | Petek kabuğu izleyip dönüyor, lamba dümdüz duruyor; iç yanda petek öne geçiyor | Lambanın önünü altındaki kabuğun **en öndeki** yerine göre koy (gen_muscle_s197.py, `_ys`) |
| Teker yuvası ya da derz açık gri | `Car Trim` gökyüzü parlaması (rim) yandan bakılan yüzeyi ağartıyor | `LampDark` malzemesi. Normalleri çevirmek çözmez, başka açıdan ağartır |
| Stop içe göçük | Panel eğrisi 5-8 mm çukur | Üstten görünüşte y(x)'i yazdır, tek yönde dönen eğri ver |
| Stop köşede yamuk | Lamba köşeyi 17 cm dönüyor, yukarıdan kıvrık okunuyor | Dönüşü 8-10 cm'de bitir |
| Kaput, kapı ya da tampon şişkin, oyuncak gibi | Yakından ya da geniş açıyla çekilmiş fotoğrafın perspektifi modele taşınmış | Ölçüyü ve bombeyi çizimden al, uzun mercekli fotoğrafla doğrula; `--flat` karesini çizimin üstüne koy |
| Silüet doğru ama tampon ya da arka yüz kaba, levha gibi | Yüzün kesiti düz geçilmiş; çıkıntı, oluk ve keskin hat yok | Kesite pay ekle (porsche_992_shell.py `FACE`), hattı `sharpen` ile keskinleştir |
| Egzoz ya da lamba kare bir deliğe sokulmuş gibi | Yuva düz kesilmiş kutu | Yüzeyden ağza inen kalıplı bir yaka kur (gen_porsche_992.py, `loops`) |
| Kaputta (ya da başka yüzde) iki yanda simetrik kabarıklık | Enine kesit önde kubbe, arkada çanak; dönüş yerinde tepe kalıyor. Eğri satırlarda orta ile kenar farklı y'de karşılaştırılmış | Yüksekliği plan üstünde tek alan olarak kur (`bonnet(x, y)`), sonra `cargrid.fair`; `zebra.py` ile bak |
| Tampon köşesi balon gibi, farın altından aşağı sırt iniyor | Üst kenarın içeri payı köşede de ortadaki kadar; iki yuvarlaklık köşede üst üste biniyor | Payı köşeye doğru azalt (yüz dikleşsin), bölgeyi `cargrid.fair` ile erit; ağzın üstünü dar omuz + düz yüz yap (porsche_992_shell.py `fair_nose`) |
| Tavan kubbe gibi | Gözle çizilmiş tavan kenarı | Çizimle üst üste koy, tavan kenarını yükselt, tavanı düzleştir |
| Tampon yapay, parçalar yapıştırılmış gibi | Ağzın içine bıçak, çubuk, kama konmuş; boyalı bant ayrı parça | Ağızları kabuktan kes, bant kabuk olsun, boyayı ağza `press()` ile yumuşak indir (gen_coupe_g22.py) |
| Mercek ya da stop bloğu yana, yukarı bakıyor | Yönü camın normalinden alınmış | Yönü sabitle: farda −Y, stopta +Y; gerekirse yuvayı derinleştir |
| Köşedeki stop ince dikmelere bölünmüş, arasından siyah görünüyor | Arkaya bakan yüz basamaklara bölünmüş | Tek dolu blok yap, dış yanı da aynı renkte olsun |
| Lambanın bazı yüzleri yok ya da benek benek | Yüzlerin köşe sırası ters, arka yüz çizilmiyor; ya da dar yerde kenar yumuşatması çizgiyi kesiyor | Sırayı çevir; dar orta bölümde yumuşatmayı kapat (`flowing(..., straight)`) |
| Yalnız `--dent` karesinde ağzın çevresinde köşeli gölge, kenarda beyaz noktalar | Ağzın çevresi panelle köşe paylaşmıyor: panel derz payı kadar içeri çekilmiş, ağız çekilmemiş; ya da ince üçgen katlanmış | Ağzın sınırını panelin `shrink` konumundan al, `one_sheet()` ile birleştir, eşlemede `tagged(..., flat=True)` (gen_coupe_g22.py) |
| Yansıma derzde kırılıyor | Panel kendi normalini kullanıyor | Normalleri bütün kabuktan al |
| Koyu, dokulu yüzey (et, çukur içi) oyunda gri ya da benek benek parlıyor | Atlasta `GLOSS` ya da düz kod verilmiş: gökyüzü parlaması eğik yüzü ağartıyor, alfa sınırı pikselli görünüyor | O karoya `caratlas.RUBBER` kodu ver (creature_atlas.py) |
| Topoloji karışık, yansıma dalgalı | Bitmiş modele sonradan derz / yama | Izgarayı baştan o çizgiyle kur |
| Tampon gerçeğine benzemiyor, kutu gibi duruyor | Resim okunmadan stok derz sınır kabul edilmiş; parçanın nerede bittiğine ve kesitine bakılmamış | modifiye.md "resmi oku" listesini yaz; gerçeği tekere uzanıyorsa `aero()` + `over_wing()` |
| Arka tamponun altı diş diş | Resimde olmadığı hâlde egzoz için alt kenardan çentik kesilmiş | Resimdeki gibi yap; alt kenar düzse egzoza yuvarlak köşeli pencere aç |
| Ağzın çerçevesi görünmüyor, ucundan arka plan ya da boya sızıyor | `Seat.ring` halkaları ters sırada: yüzler arkaya bakıyor | Halkalar dıştan içe, önden derine sıralanır: dış kenarın arkası, dış kenar, iç kenar, dip (gen_porsche_992_parts.py) |
| Kapı kopunca yerinde kapı biçiminde siyah levha kalıyor | `Panel("door", cavity=0.03)`: gövdede kapının koyu kopyası duruyor | `cavity=sk.Doorway()` ve `sk.open_sides(it)` (ARABA_MODELI_TEKNIK.md §13). Kareyi iki yandan, öteki kapı hem takılı hem sökük al |
| Kopunca iç parçalar havada | Demir ve radyatör gövdeye bağlı değil | Şasi ucu, braket, travers ekle |
| Kaput küçük görünüyor | Far üstündeki bant gövdede kalmış | Kaput ızgara ve farın üstüne kadar iner, yan derz farın üst kenarına tek çizgide gider |

## Betik tuzakları
- FBX dışa aktarma mesh'in eksenini çevirir, altındaki **boş nesneninkini çevirmez**: işaret Unity'de bambaşka yere düşer. `export_realcar.py` ve
  `cartuning.export` bunu telafi eder; FBX'i başka yoldan çıkarıyorsan sen de et. Yeni bir işaret türünün yerini Unity'de mutlaka ölç.
- Bir dosyayı betikle düzeltirken her değişikliğin gerçekten uygulandığını denetle (`assert count == 1`); komut zincirini hata olunca **durdur**.
  Yoksa eski modelin karesine bakıp yanlış sonuca varırsın.
- `cp.finish()` mesh'leri yeniden kurar; özel normaller **en son** verilir (`cargrid.finish` sırayı tutar).
- Üretim deterministiktir. Ortak modülü değiştirdiysen eski ve yeni çıktının köşe, yüz, normal ve UV'lerini karşılaştır; istemediğin araba
  değişmemiş olmalı.
- `Reshaped` içindeyken `skin.V` ve `skin.CN` değişir: onları önceden bir değişkene alma, her seferinde `skin.V` diye oku.
- `bpy.ops.file.pack_all()` sonrası `.blend` dokuyu içinde taşır; FBX taşımaz, PNG ayrıca kopyalanır.
- Unity'nin deneme amaçlı içe aktardığı FBX'i `RealCars` dışına koyarsan eksen düzeltmesi uygulanmaz, parçalar dağınık görünür.
- Aynı proje editörde açıkken ikinci Unity (`-batchmode`) açılamaz.

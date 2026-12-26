# Örnek: geniş çamurluklu 1999 Japon kupesi (`coupe-r34`)

Köşeli, gergin gövdeli, dört çeker iki kapılı. Buradaki sayılar bu arabanındır.

- Dosyalar: `coupe_r34_shell.py`, `gen_coupe_r34.py`
- Ölçü: dört görünüşlü çizim ve fotoğraflardan 4570 (tampondan tampona) x 1785 x 1356 mm, dingil arası 2665, iz 1480 / 1490;
  teker yarıçapı 0,327 m, genişliği 0,245 m
- Sonuç: 56.156 üçgen (2.374'ü bir parça kopana kadar gizli), 10 malzeme, tek 1024 doku

## Nasıl kuruldu
- Tek plan çizgisi + her sütunda yüksekliğe göre "ne kadar içeride" tablosu (`ROWZ`, `ROWA`). Çamurluklar (`wings`) ve teker önündeki oyuk
  (`scoop`) tabloya sonradan eklenir. Kaputun ön kenarı kesit değil uzayda bir çizgidir (`EDGE`), farın üst kenarı da odur.
- **Geniş çamurluk, gövde genişletilerek değil kapı içeri çekilerek okunur**: dingiller arası 3,4 cm içeride (`TUCK`), çamurluk 1785 mm'de
  kalır, kapıdan 6 cm taşar. Kapının arka bölümünde başlar, kemerin üstünde 79,5 cm'de düz bir kenarı vardır (`ZW`), üstü 4,5 cm'de içeri
  düşer (`fall`). Izgaranın bir satırı (`lt`) tam bu kenarda durur, iki yanındaki satırlar da ona yakındır; yoksa kenar yumuşak kalır.
- Stop paneli kendi eğrisidir (`PANEL`): ortada düz, köşede tek yuvarlak. Dört stop `polar()` ile kurulur: ortası 7 mm önde renkli gövde,
  üstünde renksiz bombeli cam. Dışta büyük (r 97 mm) kırmızı, içte küçük (r 73,5 mm) ortası turuncu.
- Farın reflektörü camı izler: her köşesinin derinliği cama ışın atılarak bulunur (`glass_y`). Düz konunca bir ucu yuvanın tabanına gömülüyordu.
- Arka kanat, egzoz ucu ve ızgara ayrı düğümdür. Geri vites lambası tektir (solda), sağdaki sis farıdır.
- Farın içi `LampDark`, camı koyu ve %10 saydamlıkta: olağan soluk mavi cam siyah yuvayı oyunda gri gösteriyor. Yanan yalnız iki ampul,
  reflektörün tamamı değil.
- Ön ağzın çevresinde 2,6 cm genişlikte, 3 cm içeri düşen boyalı çerçeve; altta 4 cm öne çıkan ayrı siyah bıçak.
- Jant kolları `waist` ile ortada inceltilir, `sweep` ile döner. Stok jant rengi modeldeki `Rim` malzemesidir.
- Jantın koyu yüzleri atlastaki `WheelDark` rengini kullanır: `RimShade` / `RimDark` gerekmez, bir malzeme azalır.

## Görülmüş hatalar
- İlk sürümde yan yüz neredeyse düzdü ve araba sıradan dar kupe gibi duruyordu. `fair` ağı çamurluğun kenarını da kapsayınca kenarı siliyor:
  ağ kenarda ikiye bölünür, kenar satırı sabit kalır.
- Stop köşesini `fair` ile düzeltmek büyük lambayı yumurtaya çevirdi; o köşedeki küçük zebra adaları bilerek kaldı.
- **Blender hatasız donuyordu**: `one_sheet` bir yüzün iki köşesini birleştirince aynı noktayı iki kez içeren yüz oluşuyor,
  `finish_root` sonsuz döngüye giriyor. `joined()` tekrar eden köşeleri atar.
- Teker üstünde satırlar sıkıştığı için yüzey dalgalanıyordu: `ring()` sonunda `fair`, yalnız x yönünde. Pay (`keep`) büyütülürse
  omuz yumuşuyor, kapı çizgisi de siliniyor.
- Yanan stop kabuğu ortadaki basamağın dik yüzünde gövdeye gömülüp siyah benek bırakıyordu: basamak kabukta biraz dışarıda biter.
- Camlar arasındaki direk ve kanadın üstü parlak siyah renkle (`Gloss`) gökyüzü yüzünden açık mavi görünüyordu; ikisi de `LampDark`.
  Blender karesinde fark edilmez, oyunun gölgelendiricisinde görülür.
- Jant kolu iki parçadan kurulunca birleşim yerinde boğum çıktı; tek parça ve uca doğru genişleyen kol.
- Kabinin arka duvarı tam genişlikte olunca teker yuvasının içine uzandı, lastiğin üstünde ince gri şerit göründü: yuvaların arasında dar kurulur.
- Alttaki egzoz borusu yandan krom marşpiyel gibi görünüyordu: yükseltildi, `Chassis` rengi.

## Bilerek farklı
Yazı, amblem, plaka yok; kaputta küçük hava girişi yok. Direksiyon oyundaki bütün arabalar gibi soldadır. Dört teker eşit. Jant kolları gerçeğinden
sade. Arka plaka yuvası dar olduğu için plaka küçültülür.

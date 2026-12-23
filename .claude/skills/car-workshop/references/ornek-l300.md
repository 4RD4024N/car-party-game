# Örnek: seksenlerin minibüsü (oyunda "Dolmuş", `mitsubishi-l300`)

Burunsuz, iki yanı sürgülü kapılı, yüksek tavanlı kutu gövde. Buradaki sayılar bu arabanındır.

- Dosyalar: `mitsubishi_l300_shell.py`, `gen_mitsubishi_l300.py`. Eski (`carskin.py`) modelin yerine geçti; dosya adı ve listedeki yeri aynı kaldı.
- Boyut: 4437 x 1686 x 1997 mm (fabrika 4435 x 1690 x 1995), dingil arası 2350, teker 0,320 m.
- Sonuç: 59.600 üçgen, 10 malzeme, tek 1024 doku. Bütçenin sınırında: parça eklenirse gövdeden kısılmalı.

## Ölçü: çizim yoksa fotoğraftan
Ücretsiz ölçülü çizim yoktu. Üç fotoğrafın kamerası birlikte çözüldü (iki üç karede görünen 62 nokta, en küçük kareler), ölçek dingil
arasından alındı. Fabrika ölçüsüyle karşılaştır: tavan 2,00 m çıktı. Genişlikte 1-3 cm sapma var, fabrika ölçüsüne çekildi.

## Nasıl kuruldu
- İki yama yeter: `ring` etekten yağmur oluğuna kadar (camlar da içinde), `roof` oluğun içindeki yükseltilmiş tavan.
- Her anahtar satırın kendi üst görünüşü vardır (`PLAN`): cam yatık, yan dik olduğu için tek hat ve içeri pay yetmez. Sütunlar burunda x'e,
  yanda y'ye, köşede yayın payına göre konur (`place`). Köşe yayı kapı sütununu geçerse `key_row` durur ve satırı yazar.
- Cam altındaki kapak `bonnet` panelidir. Far kutusunun paneli köşe lambasını da taşır: üstte sinyal, altta park lambası.
- Burunda ve kuyrukta satır yüksekliği x'in karesiyle değişir, yoksa ortada kırık olur.
- Bagaj kapağı ile arka tampon komşu iki paneldir, arada gövde yoktur: derzin arkasına gövdeden koyu bir L konur, yoksa gökyüzü görünür.
- Kabin tabanı (0,60) teker yuvasının tepesinden (0,70) alçaktır: taban, koltuk kasası ve eşik yuvada kesilir.
- Modifiye: `body-pickup`, fabrikanın açılır kapaklı kamyoneti (9.300 üçgen, yerine geçtiği van arkasından hafif). Gövde sürgülü kapının ön
  derzinden (`S0`) ayrılır; alçak tavan, camlı arka duvar, üç kapak (`rdoor_L`, `rdoor_R`, `boot`), kapağın altında yatay stop. Kasa zemini
  0,745 m: tekerin üstünde 10 cm pay var. Kapak oluğu 4 cm'den dar olursa oyuncu kamerasından benek benek görünür.
- Marka ve yazı yoktur; plaka boştur. Tek egzoz ağzı işaretlidir.
- Sürüş değerleri eski modelden kaldı; dingil arası 7 cm, teker 3 cm küçüldüğü için yeniden ölçülmedi.

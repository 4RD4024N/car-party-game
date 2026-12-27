# Örnek: çift kabinli Alman pikabı (`pickup-w470`)

Dört kapılı, açık kasalı, yuvarlak hatlı pikap. Buradaki sayılar bu arabanındır.

- Dosyalar: `pickup_w470_shell.py`, `gen_pickup_w470.py`.
- Boyut: 5356 x 1920 x 1814 mm (fabrika 5340 x 1920 x 1819), dingil arası 3150, teker 0,382 m (255/60 R18).
- Sonuç: 59.438 üçgen, 10 malzeme, tek 1024 doku. Bütçenin sınırında: parça eklenirse bir yerden kısılmalı.

## Ölçü
Ölçülü çizim yoktu. Beş fotoğrafın kamerası birlikte çözüldü, ölçek dingil arasından alındı; boy 5,33 m, yükseklik 1,80 m çıktı. Kasa
ölçüleri (1587 x 1560, tekerler arası 1215, yan duvar 475 mm) yayımlanmış değerlerdir.

## Nasıl kuruldu
- B direğinin kendi sütunu vardır (`PIL`): siyah şerit hücre sınırından geçmezse kenarı testere gibi olur.
- Ön tampon derzi davlumbaza bir sütun boyunca iner; davlumbaz yayı bu sütuna göre kaydırılır (`_arch_f`).
- Kasada davlumbaz kutusunun olduğu yerde ne taban ne yan duvar vardır (`BOX`): teker yuvasının astarı oraya kadar çıkar, kesilmezse
  tabandan görünür. Kutunun iç yüzü (0,596) astardan (0,600) içeridedir.
- Far çerçevesi ve burun altı tepsisi gövdede değil kendi panelindedir, yoksa tampon düşünce havada kalır.
- `carfit.Seat.ladder(exact=True)` birbirine 1,2 mm'den yakın köşeleri zincirleme atar: hafif eğik bir kenarda köşenin tamamı gider ve
  delik kalır. Stopun iç kenarı bu yüzden `upright()` ile dikleştirildi.
- `backfaces.py` üst üste duran iki yüzlü saçta (`recess(behind=...)`, teker yuvasının iç duvarı) yüzlerce BACK sayar. Işının hemen
  arkasında öne bakan yüz varsa delik değildir; bakmadan ne düzelt ne geç.
- Lastik düzdür, takozlu değildir: üçgen bütçesi. Oyunda `Terrain` lastiği verilmez.
- Yıldız, yazı ve model adı yoktur: ızgaranın ortasında boş koyu bir disk durur. Plaka boştur. Tek egzoz ağzı işaretlidir.

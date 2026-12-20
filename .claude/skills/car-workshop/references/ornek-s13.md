# Örnek: S13 kupe (oyunda "Yanlama", `s13-coupe`)

Hattın baştan sona yürütüldüğü ilk araba. Buradaki sayılar **bu arabanındır**; başka arabaya kural olarak taşınmaz.

- Dosyalar: `s13_shell.py`, `gen_s13_coupe.py`, `gen_s13_parts.py`
- Gerçek ölçü: 4470 x 1690 x 1290 mm, dingil arası 2475, iz 1465 / 1460
- Sonuç: 45.393 üçgen (2.177'si bir parça kopana kadar gizli), 11 malzeme (fazlası stop camı), tek 1024 doku, 81 ayrı çizim
- Far: üç mercekli ana birim + köşe lambası; stop: bagajda değil gövdede, üst köşesi bagaj kapağının; çamurlukta yan sinyal
- Stopun renkli bölmeleri 8,5 mm içeride (`BED`), aralarında kabartma siyah çıtalar, önünde bombeli renksiz cam (`GlassTail`); kırmızı cam turuncu ve
  beyazı bozardı
- Izgara sütunları: burun ortası 0, far / köşe lambası `FC`, ön tampon sonu `SE`, ön yuva `A0`-`A1`, kapı `DF`-`DR`, arka yuva `B0`-`B1`, arka
  tampon başı `SR`, bagaj yan derzi `RC`

## Yaparken verilen kararlar
- Kaput, ızgaranın ve farın üstüne kadar iner; yan derzi farın üst kenarına tek çizgide gider.
- Tavan kenarı camın bir el üstündedir, aradaki tavan neredeyse düzdür; ilk denemede kubbe gibi duruyordu.
- Stop paneli ayrı bir eğridir (`PANEL`), çünkü gövde hattından pay verilince 5-8 mm çukurlaşıyordu.
- Motor bölmesi gövde rengidir; kaza demiri şasi uçlarına ve brakete bağlıdır.

## Parçaları
`bumper_front-street`, `bumper_rear-street`, `bonnet-vented`, `lip-street`, `skirts-street`, `spoiler-none`, `spoiler-ducktail`, `spoiler-gt`,
`exhaust-twin`, `exhaust-cannon`.

| Tampon ölçüsü | Ön | Arka |
|---|---|---|
| Alt kenar yüksekliği | 16,8 cm | yanda 18,2, ortada 21,4 cm |
| Eteğin boyu (`flare`) | 4 cm | 2,6 cm |
| Çamurluktan pay (`proud`) | 10 mm | 6 mm |
| Petek | yan kanallarda, 16 mm içeride | köşe çıkışlarında, 13 mm içeride |
| Açıklık | geniş ağız ve intercooler | egzoz penceresi; plaka barın altındaki içeri çekik yüzde |

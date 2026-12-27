# Örnek: tek kabinli, krom burunlu 1970 kamyoneti (`pickup-c10`)

Düz yanlı kısa kasa, burnu baştan başa saran krom çerçeve, yuvarlak farlar, dik stoplar. Buradaki sayılar bu arabanındır.

- Dosyalar: `pickup_c10_shell.py`, `gen_pickup_c10.py`. Oyundaki adı Bozkır.
- Boyut: 4790 x 1970 x 1740 mm, dingil arası 2921, teker 0,348 m.
- Sonuç: 50.289 üçgen, 10 malzeme, tek 1024 doku.
- Ölçü: uzun kasanın ölçülü çizimi; dingil arası ve kasa kısa kasaya göre kısaltıldı. Derzler ve ayrıntılar fotoğraflardan.

## Nasıl kuruldu
- Dört yama (`ring`, `top`, `side`, `back`), `pickup-an120` ile aynı.
- Krom çerçeve `loop(d)` ve `framed()` ile kurulur: aynı çizgi içeri çekilir, her bant arabanın boyunca **dümdüz öne** çıkar.
- Kaputun kırığı tabloda değil, hesapla bulunur: `folds()` üst yüzeyin öne ve yana indiği yeri verir, üç satır ve üç sütun oraya dizilir (`FOLD` 13 mm).
  Izgara seyrekken kırık 12 cm'ye yayılıp sabun gibi duruyordu.
- Çamurluğun kabarık kenarı `lip()`; yukarıdaki iki satır kabartının bittiği yere denk gelir (`_RAD`, köşe sütunlarında `out_of`).
- Zemin tahta desenli, çelik çıtalıdır; teker kutularının dış yüzü yoktur, yoksa yuvanın içinden boyalı görünür.
- Fren diski yoktur (dönemine uygun, 10 malzemede kalır).

## Görülmüş hatalar
- Izgaranın altından arka plan göründü: burun öne eğik olduğundan yüzey normaline göre geri alınan arka plaka 16 mm yukarı kaydı. `sheet()` dümdüz geri alır.
- Çamurluk ağzında çentik: anahtar satırların arası `Mono` ile dolunca dönüş noktasında eğri düzleşir. Ara satırlar `place()` ile elipsin üstüne konur.
- Ağın ucu far kasasının yanından püskül gibi çıktı: ağ kasanın kenarında ve parlak çizginin arkasında biter.

Marka, yazı ve plaka yoktur; orta çubuktaki ve arka kapaktaki yazının yeri boştur. Tek egzoz ağzı işaretlidir.

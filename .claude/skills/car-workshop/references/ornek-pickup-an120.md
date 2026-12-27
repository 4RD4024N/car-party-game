# Örnek: dört kapılı, açık kasalı pikap (`pickup-an120`)

2020 makyajlı orta boy pikap: kalın parlak çerçeveli trapez ızgara, ince farlar, ayrı kasa, basamaklı arka tampon. Buradaki sayılar bu arabanındır.

- Dosyalar: `pickup_an120_shell.py`, `gen_pickup_an120.py`.
- Boyut: 5336 x 1861 (aynasız) x 1816 mm (fabrika 5325 x 1855 x 1815), dingil arası 3085, iz 1540/1550, teker 0,386 m.
- Sonuç: 54.650 üçgen, 10 malzeme, tek 1024 doku.
- Ölçü: fabrikanın teknik sayfası ve ölçülü dört görünüş (dimensions.com). Çizimin burun ve kuyruk payı sayfadan farklıydı; çizim sayfaya çekildi.

## Nasıl kuruldu
- Dört yama: `ring` (etekten kaput kenarına, kapı beline ve kasa ağzına), `top` (kaput, ön cam, tavan), `side` (yan camlar), `back` (kabinin arka duvarı).
- Kabin ile kasa arasındaki aralık ayrı sütundur (`CB`-`BF`), 4 cm derin koyu oluk olur. Arkasına kabinin ve kasanın kendi koyu duvarı konur.
- Kasa ayrı mesh'tir (`body_bed`): oluklu zemin, iç duvar, teker kutusu, ağız kapağı. Zemin (0,83) teker yuvasının tepesinden (0,94) alçaktır:
  zemin ve iç duvar teker kutusunun altında kesilir, yoksa yuvanın içinden görünür. Kutunun üstü yuvadan 4 cm yüksektir.
- Çamurluk çıkıntısı iki yerden gelir: `lip()` 27 mm dışarı iter, `WID` tekerlerin üstünde 13 mm içeri alınır; toplam genişlik değişmez.
- Izgara çerçevesinin eni kenarın yönüne göre değişir (`wide`). İçeri çekme `drawn_in` ile köşelerde yumuşatılır, yoksa köşe düğümlenir.
- Dar uçlu ağızlarda (alt ızgara, sis yuvası) tabanın arkasına `behind()` ile koyu bir yüzey konur.
- Arka tampon ızgaradan değil, kendi yolundan süpürülür (`path`, `SEC`); ortası 5,8 cm içeride düz siyahtır, plaka oraya oturur.

## Görülmüş hatalar
- Ön duvar ve ayak boşluğu teker yuvasının iç duvarıyla aynı x'teydi ya da onu deliyordu: yuvada gri pencere göründü. İkisi de içeride biter.
- Ön tamponun iç kaplaması çamurluk çıkıntısında dıştan taştı: tekere yakın iki sütunda kaplama atlanır (`skip_back`).
- Ezilme kutusu alt ızgaradan öne taştı; ağız derinleşirse arkasındaki parça da geri alınır.

Marka, yazı ve plaka yoktur. Üçüncü fren lambası yoktur: LampRig kapakla birlikte düşmez, ışık havada kalırdı. Tek egzoz ağzı işaretlidir.

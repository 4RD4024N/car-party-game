---
name: car-video
description: Fender Bender arabası için "yapım videosu" (Instagram reel) çekme. Blender penceresinde araba küpten başlayıp parça parça modellenir, pencere kaydedilir, hızlandırılır, başına ve sonuna oyundan sürüş, altına oyunun müziği konur. "Yapım videosu", "modelleme kaydı", "Blender kaydı", "07_kayit gibi", "arabanın yapılışını çek", "şu araba için de aynısından" denince kullan. Oyun içi tanıtım ya da korku reel'i için değildir.
---

# Yapım videosu

Çıktı: 1080×1920, yaklaşık 50 saniyelik, sesli bir reel. Örnek: `ArtSource/Instagram/seri_4/07_kayit`.
Modelleme gerçek zamanlı bir canlandırmadır: `scripts/modelle.py` bitmiş `.blend`'i okur (değiştirmez) ve onu açık bir Blender
penceresinde elle yapılıyormuş gibi yeniden kurar. Kendi yazdığı imleç, kamera ve araçlar ekranda görünür.

## Çekim

Proje kökünden, Bash ile:

```bash
S=.claude/skills/car-video/scripts/cek.sh
bash $S dene  coupe-r34 12     # hızlı deneme, 3 dakika
bash $S kayit coupe-r34 12     # asıl kayıt, 6-7 dakika: arka planda çalıştır
bash $S surus coupe-r34 12     # oyundan sürüş, 1-2 dakika
bash $S kurgu coupe-r34 12     # reel.mp4
```

- İkinci söz `ArtSource/RealCars` içindeki `.blend` adı, üçüncüsü `NetworkPlayer`'daki boya sırasıdır (önce `SlotColors` 0-7, sonra
  `PaintColors` 8-15). Kullanıcı renk söylemediyse doygun birini seç. Blender'da ve oyunda aynı renk çıkar.
- Her şey `CAR_VIDEO_OUT` klasörüne iner; verilmediyse `D:/cpg-film/out/yapim`, o da yoksa `~/Videos/car-video`. Beğenilen video `ArtSource/Instagram/<seri>/<no_ad>/reel.mp4` olarak kopyalanır;
  orada eskisi varsa önce yedeklenir.
- Kayıtla sürüşü aynı anda çalıştırma: kayıt takılır, kareler atlar.
- `SECONDS_OF_IT` (44) modelleme bölümünün süresidir; video bundan yaklaşık 8 saniye uzun çıkar. `MUSIC` ve `AT` başka parça ve
  başlangıç saniyesi verir.
- Sürüş, kullanıcının projesinde değil projenin bir kopyasında çekilir (`FILM`, varsayılan `D:/cpg-film/c`). Kopya eskiyse önce
  `robocopy` ile `/E /XO` kullanarak güncelle, `/MIR` kullanma. Araba kopyada yoksa sürüş "no car" hatası verip adları listeler.
- Kayıt sırasında Blender penceresi öteki pencerelerin arkasında durur. Kullanıcı bilgisayarı kullanabilir, pencereyi küçültmemelidir.

## Gerekenler

- Windows, Git Bash, Blender 5, `gfxcapture` içeren yeni bir tam ffmpeg, numpy kurulu Python. Eksik olanı betik kendisi söyler.
  Blender kendiliğinden bulunmazsa `BLENDER` değişkenine yolunu ver.
- `.blend` dosyaları LFS'tedir; araba açılmıyorsa `git lfs pull` yapılmamıştır.
- **Sürüşü çeken kod (`TrailerCapture*.cs`) repoda yoktur.** O bilgisayarda yoksa `surus` adımı bunu söyleyip geçer, video yalnızca
  modelleme ve müzikle kurgulanır. Bu bir hata değildir; kodu yeniden yazmaya kalkma, kullanıcıya videoda sürüş olmadığını söyle.

## Sıra

1. `dene`. Çıktıda `END ok` olmalı, `POPPED` olmamalı. `dene/tablo.png` dosyasına bak: her parça yapılırken kadrajda mı?
2. `kayit`, sonra `surus`. Kayıt bitince yine tabloya bak.
3. `kurgu`, sonra `reel_tablo.png`. `left out` satırı, malzeme görünümü açılırken arabanın kaybolduğu anı kendiliğinden keser.
   Yanlış yeri kestiyse kayıt klasöründeki `kes.txt` dosyasına `başlangıç bitiş` saniyelerini yaz ve kurguyu yinele.
4. Kullanıcıya videonun yolunu ver. Kurguyu değiştirmek yeni kayıt gerektirmez; `modelle.py` değişirse gerekir.

## Kullanıcının beğenmediği ve düzeltilenler

- **Hiçbir şey yoktan var olmaz.** Yeni parça en yakın yüzeyden çekilerek çıkar, sağdaki eş soldan aynalanır, referans resmi büyüyerek
  gelir. Hızlandırmadan sonra 3-4 kareden kısa kalan hareket "belirdi" gibi görünür: çok sayıda kısa yerine az sayıda uzun hareket yap.
- **Sonda araba sağa sola döndürülmez**, vitrin turu atılmaz. Biraz yaklaşma ve tek yönlü küçük bir bakış yeter.
- İmleç değişen şeyin üstünde durur. Malzeme, parçaya ve sonra panele tıklanarak verilir.
- Modelleme aşağı yukarı 7-8 kat hızlanır. Ufak düzeltmeler (tampon, kaput, çamurluk) ve son daha yavaş geçer.
- **Plakada ve tamponda yazı olmaz.** Boş metin vermek oyuncunun adını yazdırır; bu yüzden `BlankPlate` kullanılır.
- Araba kendi şeridinde düz gider. Kamera takip, yan ya da sabit açıdadır; vinç, yörünge, drone yoktur.
- Hazır şablon hareketli grafik, büyük yazı ve çıkartma geçişi konmaz.

## Yeni bir arabada sorun çıkarsa

- Sıra `modelle.py` içindeki `ORDER` listesinden gelir ve parça adının başına bakar. Listede olmayan parça sona, ayrıntılardan önceye
  düşer; yeri tuhafsa listeye ekle.
- Gereken en az parçalar: `body` ve dört `wheel-{front,back}-{left,right}`. Kaput, tampon, kaliper, spoyler yoksa o adım atlanır.
- Büyük paneller önce kaba kafesle kurulur (`GRID`), küçükler yakından gösterilir (`CLOSE`).
- Referans çizimleri `cizim/` klasöründe saklanır. Model değiştiyse o klasördeki resimleri sil, yeniden çizilir.
- Sürüşün kendisi `Assets/_Game/Tests/PlayMode/TrailerCapture.Series4.cs` içindeki `MakingDrive`'dır (`TRAILER_MAP` ile harita değişir;
  varsayılan `Map_Race_Plains`). Değiştirirsen `bash Tools/compile_check.sh` çalıştır.

## Açıklama yazısı

Tek kuru cümle, küçük harf, oyunu yapan kişinin ağzından; en fazla 3 etiket. Emoji ve "sizce nasıl olmuş?" kalıbı yok. Kayıt bir
canlandırma olduğu için "canlı modelledim" ya da "elle, tek seferde yaptım" denmez.

## Git

Bu klasör repodadır. Çekim kodu (`TrailerCapture*.cs`), `ArtSource/Instagram` ve çıkan videolar `.gitignore`'dadır, commit'e eklenmez.

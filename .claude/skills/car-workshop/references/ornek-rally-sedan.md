# Örnek: dört kapılı sedan (oyunda "Poyraz", `rally-sedan`)

Hattın ilk dört kapılı, ayrı bagajlı arabası. **Özgün tasarımdır**: tek bir gerçek arabanın kopyası değil. Buradaki sayılar bu arabanındır.

- Dosyalar: `rally_sedan_shell.py`, `gen_rally_sedan.py`, `gen_rally_sedan_parts.py`
- Boyut, sınıfının yayımlanmış ölçülerinden: 4415 x 1740 x 1440 mm, dingil arası 2540, iz 1490 / 1495; teker 225/45 R17 (0,317 m).
  Ön ve arka çıkıntı (905 / 970) seçilmiştir, kaynakta yoktu.
- Sonuç: 53.000 üçgen (1.993'i bir parça kopana kadar gizli), 11 malzeme (onu aşan `GlassTail`), tek 1024 doku
- Kütüphane adı `Poyraz` (yazı anahtarı `car.poyraz`)

## Nasıl kuruldu
- İskelet S13'ten (ayrı bagaj güvertesi), arka kapı sütunları (`BG QM GE DE`), orta direk ve kapı döngüsü golf-mk5'ten.
- Çamurluk şişmesi `lip()` içinde: 20 mm, yuva kenarından 17 cm'de biter.
- Kaput ve yanlar `faired` / `flanks` ile eritilir; S13 iskeletinde bu yoktu, far üstündeki köşe şişiyordu.
- Far tek birimdir, köşeyi döner. Yuva içeri eğik gittiği için iç ucu açık kalıyordu: arkasına far hücrelerinden ikinci bir koyu levha
  (`cdir * .076`). 60 mm'de levha yansıtıcıyı deliyordu.
- Kepçe (`scoop`) kaputla birlikte kopar; yüzeyi kaputa ışın atarak bulur.
- Ön ağzın boşluğu 62 mm: daha derini çarpışma demirine değiyor. Yüksek ağızda petek 4 sıraya bölünür, yoksa yüz doku karosuna sığmaz.
- Farda iki derin yuvarlak çanak, stopta siyah panel içinde iki küçük halka (`turned`). Halkanın yanan kabuğu kabartmayı izlemez, üstünden
  geçen düz bir halkadır: kabartmayı izleyince dik yamaçta tırtıklı görünüyordu.
- Omuz çizgisi kabuktaki `SHOULDER` satırıdır.
- **Stok hâli bilerek sadedir.** Perçinli çamurluk bandı, far üstü kaş, kapaklı ek far ve büyük ağızlı tampon denendi, kullanıcı beğenmedi.
  Tampon, etek, çamurluk ve tavan girişi modifiye parçası olarak gelecek.
- Tamponlar teker yuvasında biter (dik derz yok); yuvanın içe dönen kenarı da tamponla birlikte kopar (`LIP_F`, `LIP_R`).
- Stop halkaları lambanın düz yüzünde, arkadan bakınca gerçek daire olacak şekilde kurulur (`s_at`): köşeyi dönen halka ezik görünüyordu.
- Stokta spoyler yoktur; yüksek kanat `parts/spoiler-rally.fbx` parçasıdır.

# Örnek: roadster-90s (oyundaki adı Meltem)

Doksanların üstü açık, iki kişilik küçük arabası. `roadster_90s_shell.py`, `gen_roadster_90s.py`. 51,6 bin üçgen, 10 malzeme, tek 1024 doku.

## Sayılar
- Dingil arası 2265 (`AXF -1,1325`, `AXR 1,1325`), `WR ,289`, `ZC ,280`, `RA ,335`; iz yarıları ,705 ve ,714.
- Oyundaki yükseklik modeldeki z'den ,13 eksiktir (`CarPlate.Heights`).

## Tavansız arabada farklı olanlar
- Kabuk dört yamadır: çevre, kaput, ön cam ile çerçevesi, bagaj. Çevrenin son satırı kokpitin açık kenarıdır; tavan yaması yoktur.
- Yamaların birleştiği köşeleri `soften()` düzler; yamalar eklendikten ve keskin kenarlar verildikten sonra, `close`'dan önce çağrılır.
- Ön cam çerçevesi kendi node'udur (`body_windscreen_frame`), kalındır ve arkadan da görünür. Cam iki yüzlüdür: içeriden bakılan arabada tek yüz kaybolur.
- Kabin yukarıdan görülür: kapı kartı, koltuk, gösterge, konsol ve ön cam dibindeki raf eksiksiz olmalı. Rafla cam arasındaki
  açıklıktan gökyüzü göründü; raf camın dibine kadar uzatıldı.
- Katlanmış tente dolgulu tek yüzeydir, kenarı lastik fitildir; koltukların arkasını ve bagajın önünü kapatır.

## Bu arabada öğrenilenler
- Açılır far **kalkık** modellendi: kapak arka kenarında 45 derece döner, lamba altındaki siyah yüzde durur. Açı azsa lambanın halkası kapağı deler.
- Bagajın alt derzi gibi yatay bir derzin arkasına koyu bir şerit gerekir; flanş yetmez, yukarıdan bakınca içeri görünür.
- Çok kavisli camda `cp.wiper` kolu dik kalır ya da hiç çıkmaz. Silecek camın dibini izleyen noktalardan kurulur (`on_glass`).
- Kumaş ve deri atlasta düz bırakılırsa oyunda gökyüzünü yansıtıp gri ve parlak durur (Blender karesinde görünmez). `KIND` ve karonun alfası `RUBBER` verilir.
- Yan yana yanan çubuk ve halka uzaktan "10" gibi okundu; kırmızı alan halkanın çevresine oyularak tek lamba yapıldı.
- Elle çizilen lamba ve ağız kenarları için `carfit.py`: `soft`, `oval`, `dense`, `drawn`.

## Bilerek farklı
- Yazı ve amblem yok. Farlar hep açık durur, kapanmaz. Tente kapanmaz. Ağızda petek yok; gerçeğindeki gibi boş, arkasında radyatör.

## Modifiye takımları (`gen_roadster_90s_parts.py`, 20 parça)
- **Sokak:** `lip-street`, `skirts-street`, `spoiler-ducktail`, `headlamps-sleepy`, `bonnet-vented`, `exhaust-cannon`. **Pist:** `lip-circuit` (kanatçıklı),
  `skirts-circuit`, `fenders-circuit`, `spoiler-gt`, `bumper_rear-diffuser`, `bonnet-carbon`, `mirrors-dark`, `exhaust-twin`, `roof-rollbar`.
  **Klasik:** `roof-hardtop`, `roof-speedster`, `headlamps-flush`, `grille-chrome`, `spoiler-rack`.
- Sert tavan `top_at(y, v)` kesitlerinden kurulur: kapı penceresi kesitin nerede bittiğini söyleyen `cut(y)` ile açılır, ilk satır ön cam çerçevesine
  `head_delta` ile bağlanır. Tente ve hörgüç gibi `body_soft_top`'un yerine geçer ya da onu kaldırır.
- Uykulu ve kalkık far aynı fonksiyondur: `popup(açı, lambanın yüksekliği)`. Kapak az açılınca lamba yuvanın ön kenarının arkasında kalmalı.
- Farı kapatan parçada ışığı burun lambasının iç ucu verir: `Headlight` kabuğu sinyal kabuğunun 2 mm önündedir.
- Bu kabukta `shell.outline` yoktur, `Kit.blade` ve `Kit.skirts` çalışmaz; tamponun dibini `foot(sütun, yükseklik, dışarı)` verir.

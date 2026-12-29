# HUD veri sözleşmesi (H-01)

> Kaynak: `docs/UI_HUD_PLAN.md` Bölüm 5, 6, 10. Kod: `Assets/_Game/Scripts/Runtime/Modes/Hud/`, `GameMode.cs` (“The HUD as data”).

Modlar HUD'a **metin değil veri** verir. Host hiçbir HUD metnini ağdan göndermez. Her makine aynı veriyi çoğaltılmış durumdan (ModeValue, IsInWorld, Badge, Slot, harita) kendisi hesaplar ve kendi dilinde çizer.

## Kural

`GameMode`'un HUD üyeleri **her makinede** çalışır. Yalnızca her makinenin sahip olduğu şeyleri okuyabilirler:

- **Okunabilir:** çoğaltılmış oyuncu durumu, harita, makinenin kendi sunum durumu (ör. ters yön sayacı).
- **Okunamaz:** host'un kural durumu (`Players` listesi, `winner` alanı, sözlükte tutulan skorlar). İstemcide bunlar yoktur.

Kapsayıcılar temizlenmiş olarak gelir. HUD saniyede yaklaşık 10 kez sorar.

| Üye | Bölge | Ne döner |
|---|---|---|
| `HudLayout` | — | `HudArchetype` (Legacy = eski metin yolu) |
| `HudRank(player, players)` / `HudRanks(players, into)` | A · kule | `HudRankEntry`: sıra, durum (oynuyor/bitirdi/elendi/izliyor), değer türü + değer (+ çubuk maks.), takım, rozet ikonu |
| `FillHudObjective(HudObjective)` | B · başlık | Sayaçlar (ikon + anahtar + değer/maks.), çipler (mutatör/olay/uyarı), harita adı anahtarı, fitil (0–1). Saat burada tekrar **yazılmaz**. |
| `FillHudPersonal(local, HudPersonal)` | G · kişisel (sol üst) | Büyük değer, alt satır, ▲/▼, bağlamsal ipucu (alt ortada çizilir), `Done` (bitirdi: yeşil) |
| `FillHudSlots(local, List<HudSlot>)` | F · yuvalar | İkon, eylem kimliği (G-01 glifi), adet, bekleme 0–1, yanık |
| `FillHudArrows(local, List<HudArrow>)` | yön okları | Dünya konumu, ikon, takım, birincil mi |
| `PlainHud` | bütün HUD | Sade HUD (`HUD_SIMPLIFY.md`); bütün modlarda açık. Verilen metinlerden hangisinin yazılacağını `HudSay` seçer |
| `HudPips` | sol üst | Tablo yerine oyuncu renginde kareler: eleme, takım, av modları ve Labirent |
| `FillHudThreats(local, List<HudThreat>)` | arabanın çevresi | Her karede: gelen tehlikenin yeri, yakınlığı, türü (yalnız sade HUD) |
| `HudTurnBack(local)` | orta | Ters yönde: dönüş oku (yalnız sade HUD) |
| `HudCenter(local)` | E · merkez | İki `HudText` (büyük + alt) |
| `HudEvents.Raise(HudEvent)` | D · akış / E | İkon + iki oyuncu (cümle yok) ya da merkez metni |
| `HudEvent.Popup(text, tone)` | F'nin üstü | Yerel oyuncunun sayısı: yükselip sönen "+24" (sarı kazanım) / "-18" (kırmızı kayıp) — `HudPopups` |

**Metin yalnızca anahtardır.** `HudText` = anahtar + `{a}`, `{b}` sayıları + `{player}`, ve `Render()` ile makinenin dilinde çizilir. Tuş adı yazılmaz; anahtarın metninde `{Reset}` gibi eylem yer tutucusu kullanılır (G-01).

## Geçiş

`Status`, `DescribeForPlayer` ve `CenterText` artık `[Obsolete]`. Taşınmamış modlar için yedek olarak duruyorlar, H-02 bunları yeni bölgelerde gösterir. Bir mod taşınınca (M-01 … M-09) `HudLayout`'u ayarlar, yukarıdaki üyeleri doldurur ve eski metin üyelerini siler.

Örnek: `RaceMode` (Yarış). Savaş Yarışı bunu miras alır, kendi yuvalarını M-02'de ekler. Test: `Tests/PlayMode/HudContractTests.cs`. Host'un kural durumu geçici olarak silinip “istemci gözüyle” aynı HUD verisinin çıktığı denetlenir.

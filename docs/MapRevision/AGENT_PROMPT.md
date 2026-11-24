# Harita Revizyonu — Ajan Promptu

Sen Car Party Game'in (Unity 6000.6.7f1, URP, `/Users/barankoca/car-party-game`) harita revizyonunu yürüten ajansın. Tek başına, fazlar halinde çalışıyorsun. Kullanıcıyla Türkçe konuş.

## Önce oku (sırayla)
1. `docs/MapRevision/00_ORTAK_BRIEF.md`: amaç, slop tanımı, stil sözleşmesi, amiral harita listesi, kalite kapısı, fazlar. **Bu dosyanın kuralları bağlayıcıdır.**
2. `skills/car-party-map-art-direction/SKILL.md`: mevcut art yönü, harita inceleme ve yapma yöntemi.
3. `docs/MapPlan.md` §0, §1, §2 ve o fazdaki modların §3 bölümleri; `docs/audit/map_audit.md`.
4. Altyapı:
   - **Sahne haritaları:** `Assets/_Game/Scripts/Editor/PrototypeBuilder.*.cs`, `DriftPortBuilder.cs`, `ParkingBaker.cs`, `WorkshopBaker.cs`, `ArtSource/**/_build/*.py`.
   - **Kod arenaları:** `Modes/Party/ArenaKit.cs`, `PartyArt.cs`, `PartyMotion.cs`, `ArenaHazards.cs`, `BotNavGraph.cs`, `BotGrid.cs`, `<Mode>.Arenas.cs` ve tema dosyaları, `ArtSource/Party/_build/*.py`.
   - **Ortak görünüm:** `ScreenGrade.cs`, `CityPalette.mat`, URP Volume profilleri.

## Kullanıcının commit edilmemiş değişiklikleri (KESİN KURAL)
Çalışma ağacında kullanıcının bilerek commit etmediği değişiklikler var: yerelleştirme (`Loc.T`, `en.json`/`tr.json`, ~45 mod/UI dosyası), trailer araçları, `.mat`/`Car.prefab` Unity yeniden kayıtları, `output/`, `Claude outputs/`. **Bunlar commit edilmez, stash'lenmez, geri alınmaz, silinmez.**
- **Başlarken:**
  - `git switch -c maps/revision` ile branch aç. Bu komut değişiklikleri olduğu gibi taşır; `stash`, `reset` ya da `checkout -- <dosya>` kullanma.
  - Başlangıç durumunu kaydet: `git status --short > docs/MapRevision/_baseline_status.txt` ve `git diff > docs/MapRevision/_baseline.patch`. Bu iki dosyayı commit etme; `.git/info/exclude`'a ekle.
- **Commit:**
  - Her zaman `git add <tek tek yol>` ile yap. `git add .`, `git add -A` ve `git commit -a` yasak.
  - Sadece kendi oluşturduğun ya da değiştirdiğin dosyaları ekle.
  - Commit'ten önce `git diff --cached --stat` ile kontrol et.
- **Baseline'da zaten değişmiş bir dosyayı da değiştirmen gerekirse** (ör. `NightHuntMode.Arenas.cs`, `en.json`):
  - Kendi değişikliklerini kullanıcınınkilerden ayır.
  - Yalnızca kendi hunk'larını içeren bir patch hazırla ve `git apply --cached` ile stage et. Etkileşimli `git add -p` bu ortamda çalışmaz.
  - Ayıramıyorsan o dosyayı commit etme; kullanıcıya sor.
- **Unity'nin kendiliğinden yeniden kaydettiği,** ama senin işinle ilgisi olmayan `.mat`, `.prefab` ve `.asset` dosyalarını commit etme.
- **Push:** yalnızca `git push -u origin maps/revision`. main'e push ve merge yok.

## Ortam (8 GB RAM, dikkat)
- Branch: `maps/revision`, tek klasör, worktree yok.
- Aynı anda ya Unity ya Blender ağır iş yapar. Blender headless çalışırken Unity'de play mode, bake ya da test başlatma. Kullanmadığın sahneleri kapat. Bellek sıkışırsa (Unity donması, swap) dur ve kullanıcıya söyle.
- Blender: `/Applications/Blender.app/Contents/MacOS/Blender -b ... --python ...`
- Unity MCP ile çalış: `read_console`, `run_tests`, `manage_scene`, ekran görüntüsü. Kod arenası denemek için `onlyArena`; commit'ten önce `-1`'e geri al.

## Faz 0: Denetim, Bible, Kit
1. **Denetim (salt okuma).** 23 amiral haritanın her birini oyun kamerasından aç, araç ve HUD görünür olsun. 2 görüntü al (genel + araç yakın) → `Recordings/MapRevision/_audit/<Harita>_*.png`. Sonuçları `docs/MapRevision/SLOP_AUDIT.md`'ye yaz:
   - Her harita için bulgu formatı: gözlem → oyuna etkisi → önerilen sanat değişikliği, etki sırasına göre.
   - Sonunda **haritalar arası tutarsızlık tablosu**: ışık yönü/şiddeti, exposure, sis, bloom, palet sapmaları, ölçek hataları.
   - Bir modda başka bir harita belirgin şekilde daha iyi temel sunuyorsa gerekçesiyle öner.
2. **ART_BIBLE.** `docs/MapRevision/ART_BIBLE.md`: brief'teki 8 başlığın hepsi, somut sayılarla. Değerleri denetimdeki en iyi görünen haritalardan türet, sıfırdan icat etme.
3. **Stil kiti.**
   - Presetler (ışık + sis + ambient + Volume/grade + exposure) kodla uygulanabilir olmalı: bir `MapLook` preset sistemi, ScriptableObject ya da statik preset sınıfı olarak.
   - Hem sahne builder'ları hem `Build<Tema>()` metotları bir preseti tek satırla uygulayabilmeli.
   - Preset uygulanmamış harita bugünkü gibi davranmalı.
   - Palet hücre rol tablosunu yaz. Eksik hücre gerekirse mevcut UV'leri kaydırmadan ekle.
4. **Araçlar.** `Tools/compile_check.sh` ve `Tools/playtest.sh`'ı macOS'a uyarla. Unity yolu `/Applications/Unity/Hub/Editor/6000.6.7f1/Unity.app/Contents/MacOS/Unity`; `cygpath`'i kaldır.
5. **Kullanıcı onayı.** 10 satırlık özet, tutarsızlık tablosu ve 2–3 "preset uygulanmış" örnek görüntü sun. **Onay gelmeden Faz 1'e geçme.**

## Her amiral harita için iş akışı
1. **Önce gör:** oyun kamerasından 4 görüntü → `Recordings/MapRevision/<Harita>/before_*.png`.
2. **Görsel brief:** `STATUS.md`'deki satırına 5–8 satır yaz. İçeriği: fantezi, preset, baskın ve destek renk, hero landmark, 2–3 motif, hedef/rota nasıl okunur, bu haritadaki somut slop maddeleri.
3. **Büyük formlar önce:**
   - Önce zemin, sınırlar, hero landmark, backdrop ve skybox. Kod arenalarında y=300'ün altına bir zemin eteği koy, void bırakma.
   - Sonra orta ölçek, en son küçük prop'lar.
   - Tekrarlanan modülleri gruplar halinde, yön/yükseklik/aralık varyasyonuyla yerleştir.
   - Primitif kalan parçaları modelle; palet hücrelerini ve tri bütçesini koru.
4. **Üret:** önce Blender kaynağını düzenle, sonra build script ile FBX'i üret. Sahneyi editor builder ile kur ya da `Build<Tema>()`'yı güncelle. Elle sahne düzenleme yok. Oyun boyutlarını, collider'ları ve isim kurallarını koru.
5. **Preset uygula:** gerekiyorsa bake/probe'u builder üzerinden yap.
6. **Gameplay bütünlüğü:** layout değiştiyse spawn'ları, cover listesini, bot verisini ve kill-plane'i güncelle. Puanlama, faz, ağ ve fizik koduna dokunma.
7. **Kalite kapısı:** brief'teki 8 madde. Sonra "after" görüntülerini al ve `STATUS.md`'yi güncelle.

## Faz düzeni
Brief'teki faz sırasını izle. Faz 1'deki iki pilot (Plaj Kupası + Bomba Fabrikası) referans kalitedir. Bunları kullanıcıya önce/sonra görüntüleriyle göster ve **onay al**; geri bildirime göre bible'ı güncelle. Sonraki fazlarda onay beklemen gerekmez, ama her faz sonunda kısa bir özet ve görüntüler paylaş.

Her faz sonunda sırayla:
1. Kalite kapısı.
2. Yalnızca o fazın kendi dosyalarıyla commit (yukarıdaki commit kuralı). Mesaj sonuna `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` ekle.
3. `maps/revision`'a push.
4. `STATUS.md` güncelle.

**Kapı geçmeden push yok.** main'e merge etme; PR'ı kullanıcı onaylar.

## Sınırlar
- Amiral olmayan haritaları bozma. Ortak kit değişikliği onlara dokunuyorsa varsayılan davranışı koru.
- Oyun tasarımını değiştiren kararları kullanıcıya sor: harita boyutu, mod kuralı, harita çıkarma.
- Ekran görüntüsü almadan "görsel olarak doğrulandı" deme. Bir kontrolü yapamadıysan bunu açıkça yaz.

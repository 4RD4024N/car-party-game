# Harita Revizyonu — Durum

Durumlar: `audit / brief / blockout / art / polish / done`. Her faz sonunda güncellenir.

| # | Mod | Amiral harita | Durum | Işık preseti | Son commit | Notlar / görsel brief |
|---|---|---|---|---|---|---|
| 1 | Futbol | Plaj Kupası | brief | Day | | pilot |
| 2 | Sumo | Yüzen Pazar | brief | Day | | |
| 3 | Taç Kapma | Sirk Çadırı | brief | Interior | | |
| 4 | Yarış | Anadolu Grand Prix | brief | Day | | |
| 5 | Savaş Yarışı | Askeri Poligon | brief | Day | | |
| 6 | Drift Kralı | Liman | brief | Day | | |
| 7 | Hırsız Polis | Kapadokya | brief | GoldenHour | | |
| 8 | Park Ustası | AVM Otoparkı | brief | Interior | | |
| 9 | Dyno | Motorsport Atölyesi | brief | Interior | | |
| 10 | Bomba | Bomba Fabrikası | brief | Day | | pilot |
| 11 | Çöken Zemin | Cam Sera | brief | Day | | |
| 12 | Sayı Kapmaca | Yarışma Stüdyosu | brief | Interior | | |
| 13 | Kırmızı Işık | Lale Bahçeleri | brief | Day | | |
| 14 | Bayrak Kapma | Korsan Koyu | brief | Day | | |
| 15 | Demolition Derby | Gladyatör Kolezyumu | brief | Day | | |
| 16 | Kral Arabası | Turnuva Meydanı | brief | Day | | |
| 17 | Labirent | Mısır Tarlası | brief | Day | | |
| 18 | Mayın Tarlası | Savana | brief | GoldenHour | | |
| 19 | Boya Savaşı | Holi Festivali | brief | Day | | |
| 20 | Tron | Retrowave Gün Batımı | brief | Night (neon) | | |
| 21 | Gece Avı | Lanetli Köy | brief | Night | | |
| 22 | Trafikte Saklambaç | İstanbul Mahallesi | brief | GoldenHour | | |
| 23 | Akrobasi Yarışı | Saat Kulesi | brief | Day | | |

## Faz 0 (2026-11-24)
- Denetim: `SLOP_AUDIT.md` (görüntüler `Recordings/MapRevision/_audit`, kontak sayfaları `_sheets`; Recordings git'e girmez).
- Bible taslağı: `ART_BIBLE.md` v0.1 (kullanıcı onayı bekliyor).
- Dyno denetlenemedi (kendi kamerası); Faz 7'de.

## Ortak kit değişiklik günlüğü
- `Fx/MapLook.cs`: 4 preset (Day / GoldenHour / Night / Interior), `MapLookTweak`, preset gökyüzü ve grade'i.
- `Fx/DriftAtmosphere.cs`: `UsePreset(preset, tweak)`; preset açıkken gölge gücü ve gökyüzü de presetten gelir, harita gidince geri alınır. Preset kullanmayan harita değişmez.
- `Fx/ModeGrading.cs`: preset grade'i + mod grade'i (`ScreenGrade.Add`).
- `Fx/PartyAtmosphere.cs`: preset açıkken taban görünüm ortam ışığını ezmiyor.
- `Tests/PlayMode/MapAuditShots.cs`: amiral harita denetim ve önce/sonra görüntüleri (`MAPAUDIT_MODES`, `MAPAUDIT_LOOK`, `MAPAUDIT_TAG`).
- `Tools/compile_check.sh`, `Tools/playtest.sh`: macOS desteği.

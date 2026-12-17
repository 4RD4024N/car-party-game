# Steam başarımları ve istatistikleri

Oyun kendi App ID'sini alınca Steamworks'te bunlar tanımlanır. `SteamStats` (Scripts/Runtime/Networking) adları birebir
böyle gönderir; App ID 480 (Spacewar) iken hiçbir şey göndermez.

## Başarımlar

API adı `Achievements.cs` içindeki kimliğin büyük harfli hâlidir (`ACH_` + kimlik). Ad ve açıklama `Loc/*.json`
içindeki `ach.<kimlik>` ve `ach.<kimlik>.desc` anahtarlarından gelir.

| API adı | Seviye | Ad (tr) |
|---|---|---|
| `ACH_FIRST_ROUND` | Bronze | Isınma |
| `ACH_ROUND_WIN` | Bronze | Tabelada |
| `ACH_FIRST_MATCH` | Bronze | Sonuna kadar |
| `ACH_MATCH_WIN` | Bronze | Şampiyon |
| `ACH_LEVEL_5` | Bronze | Müdavim |
| `ACH_RECORD` | Bronze | Kişisel rekor |
| `ACH_TITLE` | Bronze | Unvanlı |
| `ACH_MODES_5` | Silver | Tadımlık |
| `ACH_ROUNDS_50` | Silver | Alışıyor |
| `ACH_ROUND_WINS_25` | Silver | Tur avcısı |
| `ACH_MATCHES_25` | Silver | Kombine bilet |
| `ACH_MATCH_WINS_10` | Silver | Yenmesi zor |
| `ACH_LEVEL_10` | Silver | Tanıdık sima |
| `ACH_RECORDS_BOTH` | Gold | İki tabela |
| `ACH_TITLES_10` | Gold | Unvan koleksiyoncusu |
| `ACH_MODE_WINS_5` | Gold | Her işin adamı |
| `ACH_ROUNDS_250` | Gold | Yüksek kilometre |
| `ACH_ONE_MODE_25` | Gold | Uzman |
| `ACH_MATCH_WINS_50` | Gold | Hanedan |
| `ACH_ROUND_WINS_100` | Gold | Yüzü devirdi |
| `ACH_LEVEL_25` | Gold | Emektar |
| `ACH_MODES_ALL` | Diamond | Görmediği kalmadı |
| `ACH_MODE_WINS_ALL` | Diamond | Eksik yok |
| `ACH_LEVEL_50` | Diamond | Zirve |

## İstatistikler

Hepsi INT, yalnızca artar (`Set By: Client`, `Increment Only`).

| API adı | Ne sayar |
|---|---|
| `rounds` | oynanan tur |
| `round_wins` | kazanılan tur |
| `matches` | oynanan maç |
| `match_wins` | kazanılan maç |
| `titles` | maç sonu ünvanı |
| `level` | oyuncu seviyesi |
| `panels_lost` | kendi arabasından düşen kaporta parçası |
| `wheels_lost` | kendi arabasından kopan teker |
| `decor_smashed` | kırdığı dekor |
| `distance_km` | sürdüğü yol, tam km |
| `top_speed` | gördüğü en yüksek hız, km/s (en az üç teker yerde) |
| `crashes` | sert çarpışma (8 m/s üstü) |
| `clean_landings` | temiz iniş |
| `daily_days` | günlük meydan okumayı bitirdiği gün |
| `daily_best_streak` | en uzun günlük seri |

## Liderlik tabloları

Elle tanımlamak gerekmez: oyun ilk skorda kendisi kurar (`SteamLeaderboards`, `FindOrCreateLeaderboard`). Steamworks'te
istemcinin tablo kurmasına izin verilmiş olmalı.

- `drift`, `dyno`, `park`: büyük olan önde.
- `race.<sahne>`: her pist için en iyi tur, milisaniye, küçük olan önde. Rekor turun hayaleti girişe UGC olarak eklenir;
  bunun için Steam Cloud açık olmalı (kota birkaç yüz KB yeter).
- `daily_<yyyymmdd>`: günün meydan okuması (`DailyChallenge`). Her gün yeni tablo açılır.

Garajdaki kupa rafı 24 yerlik ve dolu. Yeni bir başarım eklenecekse önce rafa yer açılmalı (`MenuGarage.Props.cs`).

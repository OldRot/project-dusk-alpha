# Asset Envanteri — Repo Dışı Ağır Dosyalar (13 Ara 2026)

## Kalıcı kural

**10 MB'dan büyük hiçbir dosya bu repoya girmez ve yüklenmez.** Bu kural
`Tools/Verify-Project.ps1` içinde kapı olarak uygulanır (tracked dosya >10 MB
ise doğrulama kırılır). Repodaki en büyük dosya bugün 6,54 MB'dir
(`Assets/Plugins/Mirror.BouncyCastle.Cryptography.dll`) — kural şu an sağlanıyor.

Ağır asset'ler repoya **alınmaz**; yalnızca bu envanterde listelenir ve yerel
diskte kalırlar. Git LFS kullanılmaz (DG-3 kapalı).

## Repo dışında tutulan ağaçlar

| Ağaç | Dosya | Toplam | Durum |
|---|---|---|---|
| `Assets/DuskNext/Resources/` | 100 | 118,5 MB | Repo dışı; şehir asset'leri (`DuskCityAssets`, gömülü mesh'li `.asset` dosyaları) ve üretilmiş sanat FBX'leri |
| `Assets/FPSWeaponPack/Models/` | 163 | 27,0 MB | Repo dışı (üçüncü taraf paket; paket kaynağından yeniden edinilebilir) |
| `Assets/FPSWeaponPack/Textures/` | 40 | 237,8 MB | Repo dışı (üçüncü taraf paket) |
| `Assets/Scenes/` (karantina) | 87 | 386,3 MB | Şablon/recovery sahne çöpü — proje dışına taşındı: `Temp/opencode/dusk-backups/scene-junk-quarantine-20261213/Scenes/` |
| `Library/`, `Builds/`, `Logs/`, `RecoveryArchive/` | — | GB'larca | Unity cache/çıktı/günlük — zaten `.gitignore`'da |

Not: `Assets/FPSWeaponPack/Scripts|Animation|Prefabs|Editor|Documentation`
(~1 MB) ve `Assets/DuskNext/Scenes|Prefabs` (~0,14 MB) repodadır; yalnızca
model/doku/resurs gövdeleri dışarıdadır. Temiz bir clone bu asset'ler olmadan
derlenir (kodlar tamam) fakat eksik görsel asset uyarıları verir — bilinçli tercih.

## 10 MB üzeri tekil dosyalar (yerel diskte)

### `Assets/DuskNext/Resources/DuskCityAssets/`

| Boyut | Dosya |
|---|---|
| 62,9 MB | `AbandonedBicycle.asset` |
| 25,1 MB | `DerelictCar.asset` |
| 25,1 MB | `AbandonedCar.asset` |

### `Assets/FPSWeaponPack/Textures/`

| Boyut | Dosya |
|---|---|
| 19,6 MB ×5 | `BlackOxide_Height.png`, `Glove_Height.png`, `Gunmetal_Height.png`, `Polymer_Height.png`, `Skin_Height.png` |
| 17,1 MB ×5 | `BlackOxide_ORM.png`, `Glove_ORM.png`, `Gunmetal_ORM.png`, `Polymer_ORM.png`, `Skin_ORM.png` |
| 14,1 MB | `Skin_BaseColor.png` |

### Karantina (proje dışında)

| Boyut | Dosya |
|---|---|
| 136,3 MB | `Scenes/Main/SampleScene/LightProbes.asset` |
| 82,2 MB | `Scenes/Tests/_Recovery/0.unity` |
| 82,2 MB | `Scenes/Main/SampleScene.unity` |

## Yeniden üretim notları

- `DuskNext/Scenes/DuskNext.unity` ve oyuncu prefab'ı `DuskNextSceneBuilder` tarafından üretilir (bkz. `Assets/Editor/BuildTools/`).
- Şehir asset'leri `.asset` gömülü mesh içerdiği için büyüktür; ileride parçalanırsa bile 10 MB kuralı geçerlidir (bölme işi Faz 6 kapsamında ayrıca planlanır).
- FPS paketi üçüncü taraftır; `Assets/FPSWeaponPack/Documentation/Provenance.md` kaynağı gösterir.

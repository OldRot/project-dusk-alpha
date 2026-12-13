# Project Dusk Alpha

Project Dusk Alpha, Unity tabanlı, host-authoritative LAN destekli bir hayatta kalma/survival shooter projesidir. Deterministik dünya üretimi, hayatta kalma kaynakları, crafting, FPS combat, zombi AI, kalıcılık ve performans bütçeleri aktif kaynak ağacında bulunur.

## Aktif kaynak ağacı

- `Assets/_Core` — paylaşılan tipler, RNG, event, persistence ve runtime sözleşmeleri
- `Assets/_Infrastructure` — Mirror protokolü, ağ doğrulama ve rendering altyapısı
- `Assets/Features` — oyun sistemleri: player, combat, crafting, weather, world ve zombies
- `Assets/Presentation` — runtime orkestrasyonu, HUD, menüler, atmosfer ve performans tanılaması
- `Assets/Editor` — build araçları, EditMode testleri ve PlayMode entegrasyon testleri

`Assets/DuskNext`, `Assets/Legacy`, `Assets/_Recovery`, `Assets/Scripts/Assembly-CSharp` ve üçüncü taraf asset ağaçları geri kazanım/üretim çıktısı olarak değerlendirilir; yeni oyun davranışı için kaynak değiştirici olarak kullanılmaz.

## Teknoloji

- Unity `6000.6.11f1`
- Universal Render Pipeline `17.6.0`
- Mirror networking (proje içindeki assembly'ler)
- TextMeshPro `5.0.0`
- AI Navigation `2.0.17`

## Temel çalışma kuralları

1. Host, değişken oyun durumunun tek otoritesidir.
2. İstemciler yalnızca niyet ve artan sequence değeri gönderir; hasar, envanter, vitals veya konum iddiası gönderemez.
3. Oyun simülasyonu, AI kararları, crafting ve combat deterministiktir; authoritative yollarda `UnityEngine.Random` kullanılmaz.
4. Kayıtlar atomik yazılır, `.bak` kopyası tutulur ve şema sürümü doğrulanır.
5. Yeni davranış için önce deterministik EditMode testi, gerekiyorsa ardından PlayMode entegrasyon testi yazılır.

## Doğrulama

Unity `6000.6.11f1` kuruluysa:

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe'
$project = 'C:\Users\balta\.cline\data\workspaces\chat\project-dusk-alpha'

& $unity -batchmode -nographics -projectPath $project `
  -runTests -testPlatform EditMode `
  -testResults "$project\Tools\VerificationReports\editmode.xml" `
  -logFile "$project\Tools\VerificationReports\editmode.log"

& $unity -batchmode -nographics -projectPath $project `
  -runTests -testPlatform PlayMode `
  -testResults "$project\Tools\VerificationReports\playmode.xml" `
  -logFile "$project\Tools\VerificationReports\playmode.log"
```

`runTests` komutlarına `-quit` eklemeyin; Unity test runner'ın erken kapanmasına yol açabilir.

## Planlar ve kanıt

- Aktif AAA yükseltme planı: `plan/upgrade-project-dusk-aaa-v1.md`
- Tamamlanmış kapsam planı: `plan/upgrade-project-dusk-comprehensive-v1.md`
- Test/build/startup kanıtları: `Tools/VerificationReports/`
- Windows çıktısı: `Builds/DuskNext-Realism/DuskNext-Realism.exe`

## Yardımcı projeler

Proje kökü ayrıca `nine-tailed-fox-archive` (web arşivi), `nine-tailed-fox-portfolio` ve `GodotPort` içerir. Bunlar Unity oyununun kaynak-of-truth ağacı değildir ve Unity değişikliklerinin doğrulama kapısına dahil edilmez. (Bu yan projeler ve ağır asset ağaçları `.gitignore` ile repo dışında tutulur; bkz. Faz 0 baseline notu.)

## Branch modeli (Faz 0)

- `main`: yalnızca doğrulama kapılarından (derleme + EditMode + PlayMode) geçmiş durumları tutar.
- Kısa ömürlü feature branch'leri `feature/<konu>` adıyla açılır; Unity batch koşuları aynı anda tek branch üzerinde yapılır.
- İlk baseline etiketi: `v0.1-baseline` (13 Ara 2026, kod commit'i `ab44cac`) — yalnızca aktif kaynak ağacı (~11 MB, Mirror DLL'leri dahil, LFS'siz); ağır asset'ler (`DuskNext/Resources`, FPS paketi modelleri/dokuları, `Scenes` çöp verisi) LFS/harici kararına kadar repo dışındadır.

## Yol haritası

Bu repo aynı zamanda geliştirme yol haritasını barındırır:

- Güncel yol haritası (v2): [`docs/ROADMAP.md`](docs/ROADMAP.md) — Faz 0 tamamlandı (yerel commit + merge), DG-1 push kararı verildi ve kod bu repoya birleştirildi; sıradaki: Faz 1 determinizm.
- Tamamlanmış planlar: [`plans/completed/`](plans/completed/) (kapsam + AAA paketleri, 12 Ara 2026)
- Not: DLL'ler Git LFS yerine düz git nesnesi olarak tutulur (`.gitattributes` içindeki Faz 0 notuna bakın); LFS yalnızca ~50 MB üzeri tek dosyalarda yeniden değerlendirilir.
- GitHub'a push ve büyük asset aktarımı her zaman ayrıca sorulur (roadmap DG kapıları).
- **10 MB kuralı (kalıcı):** 10 MB'dan büyük hiçbir dosya repoya giremez/yüklenemez; ağır asset'ler repo dışında kalır ve yalnızca [`docs/ASSET-INVENTORY.md`](docs/ASSET-INVENTORY.md) envanterinde listelenir. Kural `Tools/Verify-Project.ps1` size-gate ile denetlenir.

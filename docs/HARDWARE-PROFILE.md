# Donanım Profili (geçici — P5-003 ölçümü bekliyor, 13 Ara 2026)

> ⚠️ Bu belge **ölçülmemiş** geçici bir profildir. Bütçe eşikleri kodda sabittir
> (121 chunk / 16 materyal / 2048 prop / 64 AI / 32 ses / 64 combat-sn / 12 HUD-sn);
> aşağıdaki değerler kalibrasyon ölçümüyle değiştirilecektir.

## Bilinen tek ölçüm noktası: geliştirme makinesi

| Özellik | Değer | Kaynak |
|---|---|---|
| İşletim sistemi | Windows 11 Pro x64 | Unity derleme günlüğü (8 Ara 2026) |
| RAM | 16.071 MB fiziksel | aynı günlük |
| Unity | 6000.6.11f1 | proje sabiti |
| Startup süresi | 9,85 sn (kabul koşusu) | comprehensive plan kanıtı: %100 yükleme, 9/9 playable, 121/121 chunk, 0 runtime error |

CPU/GPU modeli günlüklerde kayıtlı değildir — tahmin edilmez, ölçüm aşamasında eklenecektir.

## Ölçüm protokolü (P5-003 yapılınca izlenecek)

1. Temiz başlatma: açılış → `ready` süresi (startup smoke çıktısı).
2. Chunk streaming süresi: 121 live chunk dolma süresi (günlük/diagnostics).
3. Temsilci sahnede ortalama FPS + 1 sn'lik `DuskPerformanceSample` bütçe sonuçları.
4. Aynı ölçüm minimum profili temsil eden makinede tekrarlanır; eşikler sapmaya göre revize edilir.

## Geçici hedef (doğrulanmadı)

- Minimum: 16 GB RAM, URP'yi 1080p'de taşıyabilen orta sınıf GPU, SSD.
- Bu satır, ölçüm yapılana kadar **taahhüt değildir**.

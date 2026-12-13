# Project Dusk Alpha — Geliştirme Yol Haritası

> **Kapsam notu:** Bu repo yalnızca geliştirme aşamalarını ve yol haritasını içerir.
> Unity proje dosyaları, kaynak kod, asset'ler ve build çıktıları **bu repoda yer almaz**.

Project Dusk Alpha, Unity `6000.6.11f1` + URP `17.6.0` üzerinde geliştirilen,
Mirror tabanlı **host-authoritative LAN destekli survival shooter** projesidir.
Bu repo; tamamlanmış fazların kaydını, güncel durumu ve ileriye dönük detaylı
yol haritasını tek yerden takip etmek için tutulur.

Son güncelleme: **13 Aralık 2026** · Yol haritası **v2** (proje denetimiyle yeniden tasarlandı)

## İçindekiler

| Doküman | İçerik |
|---|---|
| [docs/ROADMAP.md](docs/ROADMAP.md) | Detaylı, ileriye dönük yol haritası (fazlar, görevler, kabul kriterleri, riskler) |
| [plans/completed/upgrade-project-dusk-comprehensive-v1.md](plans/completed/upgrade-project-dusk-comprehensive-v1.md) | Tamamlanmış kapsam paketi (20 görev, 12 Ara 2026) |
| [plans/completed/upgrade-project-dusk-aaa-v1.md](plans/completed/upgrade-project-dusk-aaa-v1.md) | Tamamlanmış AAA yükseltme paketi (30 görev, 12 Ara 2026) |

## Güncel durum özeti (12 Ara 2026 kanıtı)

| Kapı | Sonuç |
|---|---|
| EditMode testleri | 101/101 passed, 0 failed |
| PlayMode testleri | 31/31 passed, 0 failed |
| Windows build | Başarılı (`DuskNext-Realism.exe`) |
| Startup smoke | `passed=True`, yükleme %100, playable `9/9`, live ring `121/121`, `runtimeErrors=0` |
| Derleme hijyeni | 0 `error CS`, 0 `warning CS` |
| Asset bütünlüğü | 253 `.meta` incelendi, 0 duplicate GUID, 0 missing `.meta` |

## Temel mimari kararlar (özet)

1. **Host otoritedir.** Değişken oyun durumunun tek otoritesi host'tur.
2. **İstemci yalnızca niyet gönderir.** Hasar, envanter, vitals veya konum iddiası istemciden güvenle kabul edilmez; yalnızca artan sequence değeri ile intent kabul edilir.
3. **Determinizm.** Simulasyon, AI kararları, crafting ve combat aynı seed ile aynı sonucu üretir; authoritative yollarda `UnityEngine.Random` kullanılmaz.
4. **Atomik kalıcılık.** Kayıtlar atomik yazılır, `.bak` kurtarma kopyası tutulur, şema sürümü doğrulanır.
5. **Test disiplini.** Yeni davranış için önce deterministik EditMode testi, gerekiyorsa PlayMode entegrasyon testi.

## Yol haritası fazları (özet)

| Faz | Başlık | Durum | Öncelik |
|---|---|---|---|
| 0 | Repo temeli: ~2 MB aktif kodun ilk commit'i (push ayrı onayla) | ✅ Yerel tamam (commit `156da66d`, tag `v0.1-baseline`); push DG-1 bekliyor | P0 |
| 1 | Determinizm migrasyonunun tamamlanması (9 dosyada 38 `UnityEngine.Random`) | ⬜ Bekliyor | P0 |
| 2 | Sahne/asset stratejisi (386 MB sahne çöpü + 119 MB / 266 MB asset kararları) | ⬜ Bekliyor | P1 |
| 3 | Entegrasyon borcu: Vehicles/Building bağlansın mı, arşivlensin mi? | ⬜ Bekliyor | P1 |
| 4 | Runtime orkestrasyonun fırsatçı bölünmesi (`DuskNextRuntime`, 2.090 satır) | ⬜ Bekliyor | P2 |
| 5 | Doğrulama derinleştirme (fiziksel LAN soak + tek komutluk hat + donanım kalibrasyonu) | ⬜ Bekliyor | P1-P2 |
| 6 | İçerik genişletme (önceki kapılar geçince) | ⬜ Bekliyor | P2 |
| 7 | Release engineering (imzalama, kurulum, dağıtım) | ⬜ Bekliyor | P3 |

> Boyut kuralı: GB'lık/toplu indirme-yükleme gereken her adım (push, LFS, büyük asset) **kullanıcı onayına** tabidir (ROADMAP §2, DG-1..DG-4).

Detaylar: [docs/ROADMAP.md](docs/ROADMAP.md)

## Tamamlanmış fazlar

- **Kapsam paketi (12 Ara 2026, 20/20 görev):** 8 hava rejimi, host-only F8 admin,
  host-authoritative LAN durumu, replay/sequence/rate-limit doğrulaması, atomik
  persistence, deterministik dünya üretimi, `9/9` playable + `121/121` chunk streaming.
- **AAA paketi (12 Ara 2026, 30/30 görev):** Stamina/fatigue, survival ihtiyaç
  aşamaları, atomik tarif tabanlı crafting, server-authoritative hitscan combat,
  zombie perception (hysteresis + reaction delay), genişletilmiş HUD, terrain/ışık/
  malzeme yükseltmeleri, ölçülebilir performans bütçeleri.

## Nasıl güncellenir?

1. Faz durumu değiştikçe `docs/ROADMAP.md` içindeki görev tablolarını güncelle.
2. Faz kapandığında plan dosyasını `plans/completed/` altına taşı ve README özet tablosunu işle.
3. Test/build kanıtı değiştiğinde yalnızca özet sayıları buraya işle; ham log/XML dosyalarını bu repoya koyma.

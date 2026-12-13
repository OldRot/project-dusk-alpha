# Project Dusk Alpha — Detaylı Geliştirme Yol Haritası

**Sürüm:** 1.0 · **Tarih:** 13 Aralık 2026 · **Durum:** Faz 0 bekliyor
**Teknoloji sabiti:** Unity `6000.6.11f1`, URP `17.6.0`, TextMeshPro `5.0.0`, AI Navigation `2.0.17`, iç Mirror assembly'leri

Bu doküman ileriye dönük yol haritasıdır. Tamamlanmış kapsam ve AAA paketlerinin
görev bazlı kayıtları [`plans/completed/`](../plans/completed/) altında tutulur.

---

## 0. Mevcut durum (12 Aralık 2026 kanıtı)

| Alan | Durum |
|---|---|
| EditMode | 101/101 passed |
| PlayMode | 31/31 passed |
| Windows build | Başarılı, `Builds/DuskNext-Realism/` üretildi |
| Startup smoke | %100 yükleme, `9/9` playable, `121/121` live chunk, 0 runtime error |
| Hava sistemi | 8 `WeatherKind`, tek otorite `WeatherSimulation`, host-only F8 admin |
| Ağ | Host-authoritative; replay/sequence/payload/rate-limit doğrulaması aktif |
| Persistence | Atomik yazım, `.bak` kurtarma, şema normalizasyonu |

### Bilinen açık noktalar (bu yol haritasının kaynağı)

1. Standart bir baseline commit yoktur; working tree çok geniş staged/untracked durumda.
2. Bazı authoritative-adjacent sistemlerde `UnityEngine.Random` kullanımı sürüyor (loot, zombie spawn/raid, rain, anomaly, durability).
3. Build girişi kodda net (`DuskNextSceneBuilder` üretilmiş `Assets/DuskNext/Scenes/DuskNext.unity` sahnesini kullanır) ancak `EditorBuildSettings` içinde üç sahne etkin (üretilmiş sahne + `Scenes/Main` kopyası + şablon `SampleScene`) ve iki `DuskNext.unity` kopyası çakışıyor; tek kaynak netleştirilmeli.
4. `DuskNextRuntime.cs` (~117 KB) tek god-class halinde; orkestrasyon sorumlulukları bölünmedi.
5. LAN otoritesi loopback/deterministik seam testleriyle doğrulandı; fiziksel çok-makine soak testi yapılmadı.
6. Performans bütçeleri deterministik sayaçlarla tanımlı; gerçek donanımda kalibrasyon yapılmadı.
7. Dağıtım Windows development build düzeyinde; imzalama/kurulum/prodüksiyon sertifikasyonu yok.

---

## Faz 0 — Repo ve kaynak ağacı kurtarma (P0)

**Hedef:** Tek bir yanlış komutla kaybolamayacak, ilk commit'li ve temiz bir baseline.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P0-001 | Aktif kaynak ağacını netleştir (`Assets/_Core`, `_Infrastructure`, `Features`, `Presentation`, `Editor`); legacy/recovery/üçüncü taraf ağaçları kaynak-of-truth dışına al | Liste dokümante; ağaç dışında değişiklik yapılmaz | S |
| P0-002 | Staged eski anlık görüntüyü (silinmiş legacy dosyalar, `RecoveryArchive`) index'ten ayıkla; silmeden, yalnızca index düzenlemesiyle | `git status` yalnızca gerçek değişiklikleri gösterir | M |
| P0-003 | Kökteki yan projeleri (web arşivi, Godot portu, backup klasörleri) bu repodan ayır veya `.gitignore`'a al | Ana repo yalnızca Unity oyunu + doküman içerir | S |
| P0-004 | `.gitignore` gözden geçirmesi: `Library/`, `Temp/`, `Logs/`, `Builds/`, `UserSettings/`, `InitTestScene*` | `Library` (3.6 GB) ve türevler repoya girmez | S |
| P0-005 | İlk baseline commit + tag (`v0.1-baseline`) | Temiz working tree; `git log` ilk kaydı gösterir | S |
| P0-006 | Branch modeli: `main` (doğrulanmış) + kısa ömürlü feature branch'leri | Koruma kuralı dokümante | S |

**Risk:** Kötü bir `reset`/`clean` tüm geçmişi silebilir → önce tam yedek, index işlemleri yedekten sonra.
**Bağımlılık:** Yok. Diğer tüm fazlar repo düzeninin ardından daha güvenli ilerler.

---

## Faz 1 — Determinizm migrasyonunun tamamlanması (P0)

**Hedef:** Kural 3'ün ("authoritative yollarda `UnityEngine.Random` yok") tüm sisteme yayılması.
Bugün altyapı hazır (`DuskRandom`, `combatRandom`) ve zombie AI/attack tarafı geçmiş durumda; kalanlar tasfiye edilecek.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P1-001 | Envanter: `LootContainer`, `ConsumablePickup` içindeki `UnityEngine.Random` kullanımlarını seed'li akışa taşı | Aynı seed → aynı loot sırası; test kanıtı | M |
| P1-002 | `ZombieManager` spawn/raid kararlarını (spawn konumu, raid olasılığı, dalga sayısı) deterministik akışa taşı | Aynı gün/seed → aynı raid profili | M |
| P1-003 | `RainManager`, `AnomalyManager`, `PlayerDurability` random kararlarını kapsama al | Save/load sonrası hava/anomali akışı kesintisiz aynı | M |
| P1-004 | Kozmetik kullanımları (örn. eşya düşürme açısı) sınıflandır: kozmetik serbest, authoritative yasak; kodda yorumla işaretle | Sınıflandırma listesi; grep taramasında ihlal 0 | S |
| P1-005 | Determinizm regresyon testi: "aynı seed + aynı girdiler → aynı sonuç (save/load arasında da)" | EditMode testi yeşil | M |
| P1-006 | CI/aday kapısına grep kapısı: authoritative dosyalarda `UnityEngine.Random` bulunursa kapı kırılır | Otomatik kontrol çalışır | S |

**Alt ilkeler:** Her alt sisteme kendi random akışı (loot ≠ spawn ≠ hava), akış durumu save şemasına dahil,
frame-rate bağımsız kararlar. Kozmetik efektlerde random serbesttir ama save'e giren hiçbir değer ondan türemez.

---

## Faz 2 — Sahne ve build ayarı sadeleştirme (P1)

**Hedef:** Tek giriş sahnesi, tek build girişi. Mevcut durum: `DuskNextSceneBuilder.ScenePath` üretilmiş `Assets/DuskNext/Scenes/DuskNext.unity` dosyasını build girişi yapar ve testler de bu sahneyi yükler; `EditorBuildSettings` ise üç sahneyi birden listeler. Sorun giriş sahnesinin belirsizliği değil, kopyaların ve ayarların çakışmasıdır.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P2-001 | `EditorBuildSettings`'i builder'ın gerçek girişiyle hizala: üretilmiş `DuskNext/Scenes/DuskNext.unity` tek giriş; `SampleScene` ve `Scenes/Main` kopyası build listesinden çıkar (kopyanın rolü netleştirilir: kaynak mı, arşiv mi) | BuildSettings == builder girişi; build yalnızca giriş sahnesini içerir | S |
| P2-002 | `Assets/InitTestScene*` ve test `_Recovery` sahneleri temizliği | Assets altında sahte sahne kalmaz | S |
| P2-003 | Sahne/prefab üretimini tek builder'a bağla (mevcut `DuskNextSceneBuilder` akışı) | Manuel sahne düzenlemesi gerekmez | M |
| P2-004 | PlayMode test sahnelerinin otomatik üretimi/temizliği | Test sonrası kirli sahne oluşmaz | S |

**Risk:** Sahne GUID/meta bütünlüğü — her değişiklik sonrası duplicate-GUID ve missing-meta taraması.

---

## Faz 3 — Runtime orkestrasyonun bölünmesi (P1)

**Hedef:** `DuskNextRuntime.cs` (~117 KB) god-class'ını sorumluluk bazlı modüllere bölmek;
davranış değişmeden, testler yeşil kalarak.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P3-001 | Sorumluluk envanteri çıkar: ağ dispatch, snapshot yayını, admin komutları, input intent işleme, performans sayaçları | Harita dokümante | S |
| P3-002 | Modül çıkarımı (stranglerfig): önce snapshot yayıcı, sonra admin guard, sonra intent işleyici | Her adımda 101/101 + 31/31 yeşil | L |
| P3-003 | HUD/menu katmanındaki büyük dosyaların (`DuskNextTitleScreen` ~54 KB) iç bölümlenmesi | Dosya başına < ~1500 satır hedefi | M |
| P3-004 | `PlayerInventory` (~49 KB) transaction sınırlarının netleştirilmesi | Atomiklik testleri yeşil | M |

**İlke:** Taşıma sırasında davranışsal değişiklik yok; her çıkarım ayrı commit + tam test koşusu.

---

## Faz 4 — Fiziksel çok-makine LAN soak testi (P1)

**Hedef:** Loopback ötesi gerçek ağ kanıtı. (Kapsam paketindeki RISK-001'in kapanışı.)

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P4-001 | Test matrisi: 2–4 makine, LAN + farklı alt ağ/fırevan senaryoları, host göçü yok (şu an kapsam dışı) | Senaryo listesi ve sonuç tablosu | M |
| P4-002 | Uzun oturum soak: 30–60 dk kesintisiz oyun, chunk streaming (`9/9`, `121/121`) ve snapshot tutarlılığı | Desync/raporlanan hata 0 veya triyajlı | M |
| P4-003 | Kötü istemci senaryoları: replay edilmiş paket, şişirilmiş payload, rate-limit aşımı | Host reddi + log kanıtı | M |
| P4-004 | Bağlantı kopma/yeniden bağlanma ve seed yeniden kurulum doğrulaması | State tutarlılığı kanıtlı | M |

---

## Faz 5 — Performans bütçesi kalibrasyonu (P2)

**Hedef:** Tanımlı bütçelerin (chunk/malzeme/prop/ses/AI/HUD) gerçek donanımda karşılıklarını ölçmek.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P5-001 | Hedef donanım profilleri tanımla (minimum/tavsiye edilen) | Profil tablosu | S |
| P5-002 | Başlangıç süresi, chunk streaming süresi, FPS sayaçları ile ölçüm koşuları | `ready` süresi ve ortalama FPS ölçülü | M |
| P5-003 | Bütçe eşiklerinin kalibrasyonu; deterministik uyarıların eşik değerleri | Aşımda uyarı, gameplay mutasyonu yok | M |
| P5-004 | GC tahsisi taraması (HUD refresh, snapshot yayını) | Per-frame tahsis raporu | M |

---

## Faz 6 — İçerik derinleştirme (P2)

**Hedef:** Onaylanmış sistemlerin üzerine içerik kalitesi; her yeni davranış test-first.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P6-001 | Araçlar (Vehicles): sürülebilir araç sisteminin authoritative entegrasyonu | Host-otoriter sürüş + snapshot senkronu | L |
| P6-002 | Building sistemleri: oyuncu inşasının persistence şemasına bağlanması | Save/load sonrası yapı bütünlüğü | L |
| P6-003 | Crafting genişletmesi: tarif çeşitliliği, istasyonlar | Atomik transaction testleri yeşil | M |
| P6-004 | Zombie varyantları ve dalga pacing dengesi | Perception/attack testleri yeşil | M |
| P6-005 | Ses sunumu: prosedürel seslerin kategori yönlendirmesi ve mix dengesi | Ses bütçesi içinde, ducking çalışır | M |

> Yan proje notu: web arşivi içerik katmanı (witness audio, genişletilmiş timeline,
> cross-ref sistemi, print stylesheet) ayrı bir iş koludur; Unity yol haritasından
> ayrı repo/doküman setiyle ilerler.

---

## Faz 7 — Release engineering (P3)

**Hedef:** Development build'den dağıtılabilir ürüne geçiş.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P7-001 | Sürüm numaralandırma ve changelog disiplini | SemVer şeması dokümante | S |
| P7-002 | Windows imzalama (code signing) ve kurulum paketi | İmzalı kurulum doğrulanır | M |
| P7-003 | Prodüksiyon sertifikasyon koşusu: tam test + build + startup + LAN soak kanıt paketi | Tek komutla üretilebilir kanıt seti | M |
| P7-004 | Hata raporlama: sürüm + log toplama akışı | Kullanıcı raporu tek dosyada anlamlı | S |

---

## Sürekli kapılar (her fazda)

- **Derleme:** 0 `error CS`, 0 `warning CS`.
- **Test:** EditMode + PlayMode tam koşu, 0 failed; startup smoke `passed=True`.
- **Asset bütünlüğü:** duplicate GUID 0, missing `.meta` 0.
- **Güvenlik taraması:** secret/API-token eşleşmesi 0; istemci mutasyon yolları kapalı.
- **Determinizm kapısı (Faz 1 sonrası):** authoritative dosyalarda `UnityEngine.Random` 0.

## Risk kaydı

| ID | Risk | Etki | Azaltma |
|---|---|---|---|
| R-01 | Kaynak ağacı yedeksiz kalırsa tek komutla kayıp | Kritik | Faz 0 önce; tam yedek; index'e dokunmadan önce kopya |
| R-02 | Random migrasyonu save uyumluluğunu bozar | Orta | Faz 1'de akış durumu şema sürümüyle; migration testi |
| R-03 | Protokol alan ekleme eski istemciyi bozar | Orta | Host/istemci aynı build şartı; iç versiyonlama |
| R-04 | Büyük sahne/prefab değişikliği GUID/meta bozar | Orta | Otomatik bütünlük taraması kapısı |
| R-05 | Runtime bölme sırasında davranış kayması | Orta | Stranglerfig + her adımda tam test |
| R-06 | Fiziksel LAN testinde NAT/firewall sürprizleri | Düşük | Kapsam LAN ile sınırlı; internet NAT'ı kapsam dışı |

## Varsayımlar

- A-01: Host, çok oyunculu simülasyon durumunun tek otoritesidir.
- A-02: Unity `6000.6.11f1` batchmode her zaman kullanılabilir.
- A-03: Aktif runtime doğrulama tek giriş sahnesinden yapılır (Faz 2 sonrası netleşir).
- A-04: Tek geliştirici modeli sürer; Unity batch koşuları çakışmasız sıraya girer.

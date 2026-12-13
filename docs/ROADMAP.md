# Project Dusk Alpha — Geliştirme Yol Haritası (v2, proje denetimiyle yeniden tasarlandı)

**Sürüm:** 2.0 · **Tarih:** 13 Aralık 2026 · **Önceki sürüm:** 1.0 (13 Ara 2026)
**Teknoloji sabiti:** Unity `6000.6.11f1`, URP `17.6.0`, TextMeshPro `5.0.0`, AI Navigation `2.0.17`, iç Mirror assembly'leri

> **v2 değişikliği:** Bu sürüm, v1'deki varsayımlar kodda tek tek doğrulanarak yeniden
> yazıldı. Tamamlanmış kapsam/AAA planları (`plans/completed/`) aynen korundu;
> v2 yalnızca **kalan işi** ve v1'deki iki hatalı çıkarımı düzeltir:
> (1) sahne girişi belirsiz değil, (2) Vehicles/Building "yok" değil, "entegre değil".

---

## 1. Doğrulanmış mevcut durum (13 Ara 2026 denetimi)

### 1.1 Gerçekten tamamlanmış olanlar (kodda doğrulandı)

| Alan | Kanıt |
|---|---|
| 8 hava rejimi + host-only F8 admin | `WeatherKind` enum (8 değer), `DuskAdminWorldMenu` F8 handler |
| Deterministik dünya + chunk streaming | PlayMode testleri `PlannedChunkCount == 121`, `ChunkCount == 121` assert eder |
| Atomik persistence | `DuskPersistence`: şema v3, `File.Replace` → `.bak`, bozuk şemada hata |
| Ağ doğrulama | `DuskNetworkRequestGuard`: replay sequence, payload limiti, rate limit (8 aksiyon/sn vb.) |
| Stamina/fatigue/movement | `DuskMovementRules`, `PlayerSimulation` |
| Deterministik combat | `DuskCombatBallistics`: shot-index seed'li `DuskRandom` |
| Zombie perception | `ZombiePerception`: hysteresis + .45 sn reaction delay + last-known position |
| HUD ihtiyaç göstergeleri | `DuskNextHud.Refresh` (açlık/susuzluk/sıcaklık/radyasyon/yorgunluk/moral) |
| Terrain/foliage wetness | `_Infrastructure/Rendering` shader'larında `_Wetness` |
| Performans bütçeleri (kod) | `DuskPerformanceBudget`: 121 chunk, 16 materyal, 2048 prop, 64 AI, 32 ses, 64 combat/sn, 12 HUD/sn |
| Test kanıtı | Kodda 119 EditMode + 31 PlayMode `[Test]`; 13 Ara koşusu 119/119 + 31/31 yeşil, Windows build + world/local harita çekimleri PASS |

### 1.2 Gerçekten eksik / yarım olanlar (kodda doğrulandı)

| # | Açık | Ölçülen gerçek |
|---|---|---|
| G1 | Versiyonlama temeli yok | 0 commit; index'te eski anlık görüntüden 21.325 kayıt; aktif kaynak ağacı untracked; yan projeler aynı kökte karışık |
| G2 | Determinizm migrasyonu yarım | **9 dosyada 38** `UnityEngine.Random` çağrısı: `ZombieManager` 11, `AnomalyManager` 7, `RainManager` 7, `LootContainer` 4, `ConsumablePickup` 3, `PlayerDurability` 2, `PlayerInventory` 2, `PuddleSystem` 1, `PlayerItemUse` 1. (Ballistics, ZombieAI/Attack, Perception geçmiş durumda.) |
| G3 | Sahne/asset karmaşası | Build girişi kodda net: `DuskNextSceneBuilder` üretilmiş `Assets/DuskNext/Scenes/DuskNext.unity` kullanır, testler de bunu yükler. Ama `EditorBuildSettings` 3 sahne listeler (üretilmiş sahne + `Scenes/Main` kopyası + şablon `SampleScene`) ve `Assets/Scenes` 386 MB şişkindir (SampleScene LightProbes 136 MB, Tests/_Recovery 82 MB — ikisi de şablon/artık veri). Gerçek asset yükü: `DuskNext/Resources` ~119 MB + `FPSWeaponPack` 266 MB (üçüncü taraf). |
| G4 | Runtime god-class | `DuskNextRuntime.cs` 2.090 satır, ~60 `Handle*` + ~37 `Apply*` metodu. Acil değil, bakım riski. |
| G5 | Entegrasyon borcu | **Vehicles** (`Vehicle.cs` 480 satır + `DuskDrivableVehicle`) ve **Building** (15 dosya: placer/remover/health/safe-zone) kodu var; Presentation/Core/Infrastructure'dan **sıfır referans**, persistence/protocol'de **sıfır iz**. Yani sistemler yazılmış ama authoritative runtime'a bağlı değil: ya entegre edilecek ya arşivlenecek. |
| G6 | Doğrulama derinliği | LAN otoritesi loopback/deterministik testlerle kanıtlı; fiziksel çok-makine soak **yok** (comprehensive plandaki RISK-001 hâlâ açık). Test kanıtı dağınık (60+ red/green XML); tek komutluk tekrar üretilebilir özet borcu sürüyor. |
| G7 | Performans kalibrasyonu | Bütçe eşikleri kodda var (bkz. 1.1); gerçek donanımda ölçüm ve minimum donanım profili **yok**. |
| G8 | Release engineering | İmzalama/kurulum/sürüm şeması **yok**; ürün Windows development build düzeyinde. |

### 1.3 Aktif kaynak ağacı (v2'de kesinleştirildi)

- **Source-of-truth:** `Assets/_Core`, `Assets/_Infrastructure`, `Assets/Features`, `Assets/Presentation`, `Assets/Editor` (~535 dosya, **~2 MB**)
- **Üretilmiş çıktı (kaynak değil):** `Assets/DuskNext/Scenes/DuskNext.unity`, prefab/malzeme üretimleri — builder yeniden üretir
- **Karar bekleyen asset'ler:** `Assets/DuskNext/Resources` (~119 MB), `Assets/FPSWeaponPack` (266 MB), `Assets/Scenes` çöp verisi (386 MB) → bkz. Faz 2 karar kapıları
- **Repo dışı:** `Library` (3,76 GB), `Builds`, `Logs`, `RecoveryArchive`, backup klasörleri, `nine-tailed-fox-*` (web), `GodotPort`

---

## 2. Karar kapıları (yüksek indirme/yükleme gereken her adım)

Kullanıcı kuralı: **GB'lık veya toplu indirme/yükleme gerektiren hiçbir adım onaysız yapılmaz.**

| Kapı | Gerektiren adım | Onay eşiği |
|---|---|---|
| DG-1 | GitHub'a ilk push (kod, ~2-5 MB) | Her zaman sor |
| DG-2 | Büyük asset'lerin repoya girmesi (`DuskNext/Resources`, FPS pack) | ✅ **Kapandı (13 Ara 2026):** 10 MB üzeri dosya asla girmez; asset'ler repo dışı, yalnızca `docs/ASSET-INVENTORY.md`'de listelenir |
| DG-3 | Git LFS kurulumu/aktivasyonu | ✅ **Kapandı:** LFS kullanılmayacak (10 MB kuralı + verify size-gate) |
| DG-4 | Proje deposunun `origin`inin bu roadmap-with-history reposuyla değiştirilmesi | Her zaman sor (geçmişler ayrı; birleştirme ayrıca planlanır) |

---

## 3. Fazlar (v2)

### Faz 0 — Repo temeli: kodun ilk commit'i (P0) ✅ Tamamlandı (13 Ara 2026)

**Hedef:** Aktif kaynak ağacını ilk kez commit'le güvenceye almak.

**Uygulama kaydı:** Index yedeği alındı; `.gitignore` Faz 0'a göre genişletildi (yan projeler, `Scenes` çöpü, ağır asset ağaçları, Tools/test çıktıları). Eski 21.325 kayıtlı staged anlık görüntü dosyalar silinmeden index'ten düşürüldü. Kod commit'i: `ab44cac` — 779 dosya, 11,47 MB (Mirror DLL'leri ~8 MB dahil; `BouncyCastle` 6,5 MB en büyük dosya). Tag: `v0.1-baseline`. **DG-1 kararı uygulandı (13 Ara 2026):** kod, bu roadmap reposuna unrelated-history merge ile birleştirildi ve push edildi; ayrıca standart Unity `.gitattributes` şablonundaki `*.dll → lfs` eşlemesi kaldırıldı (15 DLL düz git nesnesi; LFS kotası/billing yok, DG-3 açığa çıkmadı). Not: yerel çalışma kopyasının `.git` klasörü eski orphan nesneler yüzünden ~826 MB görünür; push yalnızca ulaşılabilir ~11 MB'ı gönderir. Sıradaki: Faz 1.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P0-001 | Index yedeği al (`.git/index` + staged listesi, repo dışı klasöre) | Geri yüklenebilir yedek kanıtı | S |
| P0-002 | `.gitignore` gözden geçirme: Library/Builds/Logs zaten var; yan projeler (`GodotPort`, `nine-tailed-fox-*`), `Assets/Scenes` çöpü ve karar-bekleyen asset ağaçları geçici olarak ignore | `git status` yalnızca gerçek kodu gösterir | S |
| P0-003 | Eski staged anlık görüntüyü dosyaları **silmeden** index'ten düşür, yalnızca aktif ağaç + Packages + ProjectSettings(konfig) + .gitignore/attributes + README'yi stage et | Stage edilen toplam ≲ 5 MB | S |
| P0-004 | İlk commit + tag `v0.1-baseline` | `git log` temeli gösterir; tree temiz | S |
| P0-005 | Branch modeli belgesi (main + kısa ömürlü feature branch) | README/programlama notu | S |

**DG-1:** Bu commit'in GitHub'a push'u ayrıca sorulur; önerilen, bu roadmap reposundan **ayrı** bir kod deposu mu, aynı depoya mı kök-commit dışı taşınacağı kararıyla birlikte.

### Faz 1 — Determinizm migrasyonunun tamamlanması (P0) ✅ Tamamlandı (13 Ara 2026)

**Hedef:** G2'deki 38 çağrının tasfiyesi; kural: authoritative kararda `UnityEngine.Random` yok, kozmetikte serbest.

**Uygulama kaydı:** `_Core`'a stabil `DuskStreamSeed` (FNV-1a + karıştırma) eklendi. P1-001: `LootContainer` (kimlik+gün+üretim sayacı) ve `ConsumablePickup` (kimlik+gün+amaç tuzu). P1-002: `ZombieManager` — raid zarları günün saf fonksiyonu, spawn/tür konum kararları sıralı akış. P1-003: `RainManager` (sıralı süre/aşama + gün başına saf asit zarı), `AnomalyManager` (gün başına tek akış, `ref` ile zarların taşınması), `PuddleSystem` (sıralı aday hücre akışı). P1-004 sınıflandırması: `PlayerDurability`, `PlayerInventory` (drop saçılma/dönüş) ve `PlayerItemUse.ApplySpread` authoritative-adjacent sayıldı ve sıralı akışlara taşındı — projede "kozmetik serbest" bırakılan `UnityEngine.Random` çağrısı kalmadı. P1-005: `DuskDeterminismLootTests` 8 determinizm testi (loot, raid, asit, anomali). P1-006: aynı dosyada grep kapısı testi — aktif kaynakta `UnityEngine.Random` çağrısı bulunursa koşu kırılır. **Doğrulama: EditMode 109/109, PlayMode 31/31 passed (13 Ara 2026).** Kalan `UnityEngine.Random` çağrısı: **0** (yalnızca bir doc-comment bahsi).

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P1-001 | Loot akışı: `LootContainer`, `ConsumablePickup` → seed'li alt akış | Aynı seed → aynı loot; EditMode testi | M |
| P1-002 | Spawn/raid akışı: `ZombieManager` (spawn konumu, raid olasılığı, dalga sayısı) | Aynı gün/seed → aynı raid profili | M |
| P1-003 | Hava/anomali akışı: `RainManager`, `AnomalyManager`, `PuddleSystem` | Save/load arasında akış kesintisiz | M |
| P1-004 | Durability/inventory kozmetik ayrımı: `PlayerDurability` (sonuç üretir → akışa), `PlayerInventory`/`PlayerItemUse` görsel saçılma (kozmetik, işaretle) | Sınıflandırma listesi + kod içi işaret | S |
| P1-005 | Regresyon testi: "aynı seed + girdiler → aynı sonuç (save/load sonrası da)" | EditMode yeşil | M |
| P1-006 | Grep kapısı: authoritative dosyalarda `UnityEngine.Random` varsa doğrulama kırılır | Otomatik kontrol | S |

**Sıralama notu:** Faz 0'dan **sonra** başlanır (değişikliklerin commit'lenebilir olması için).

### Faz 2 — Sahne ve asset stratejisi (P1, DG-2/DG-3 kapılı) 🚧 Kısmen tamam

**Hedef:** G3'teki çakışmayı ve asset kararını kapatmak. Upload gerektiren her alt adım kapılıdır.

**Durum (13 Ara 2026):** P2-001 tamam — `EditorBuildSettings` tek girişe (`Assets/DuskNext/Scenes/DuskNext.unity`, builder girişiyle aynı) indirildi. P2-002 tamam — `Assets/Scenes` (386 MB: şablon LightProbes 136 MB, `_Recovery` sahnesi 82 MB, kopya sahneler) proje dışına karantinaya taşındı (`Temp/opencode/dusk-backups/scene-junk-quarantine-20261213/`), projede `Assets/Scenes` artık yok. **P2-003 KARAR VERİLDİ (DG-2, 13 Ara 2026):** 10 MB'dan büyük dosya repoya asla girmeyecek/yüklenmeyecek (kalıcı kural); ağır asset ağaçları repo dışı kalır, yalnızca [`docs/ASSET-INVENTORY.md`](ASSET-INVENTORY.md) envanterinde listelenir. Git LFS kullanılmayacak (DG-3 kapalı). Kural `Tools/Verify-Project.ps1` size-gate ile uygulanır (bugün en büyük tracked dosya 6,54 MB). P2-004 (temiz clone provası) bu kararla "kodsuz asset'siz clone derleme provası" olarak Faz 6 öncesi yeniden tanımlanır.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P2-001 | `EditorBuildSettings`'i builder girişiyle hizala; `SampleScene` liste dışı | BuildSettings == builder girişi | S |
| P2-002 | Çöp veri temizliği kararı: `Assets/Scenes` altındaki LightProbes (136 MB), `Tests/_Recovery` (82 MB), kopya `Scenes/Main/DuskNext.unity` | Boyut raporu; silme onayı DG ile | S |
| P2-003 | **Karar:** `DuskNext/Resources` (~119 MB) ve `FPSWeaponPack` (266 MB) → Git LFS / repo dışı / unitypackage arşivi | Karar kaydı (DG-2, DG-3) | M |
| P2-004 | Temiz clone'da derleme + build provası (yeni makinede kabul testi) | Eksik asset listesi sıfır veya dokümante | M |

### Faz 3 — Entegrasyon borcu kararı: Vehicles ve Building (P1)

**Hedef:** G5'teki yazılmış ama bağlı olmayan iki sistemi bağlamak ya da bilinçli arşivlemek.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P3-001 | Spike: Vehicles/Building'in authoritative entegrasyon maliyetini çıkar (snapshot + persistence + yetki yüzeyi) | Karar notu: entegre / arşivle | M |

**Spike sonucu (13 Ara 2026) — karar: arşivleme YOK, tam entegrasyon Faz 6'ya ertelendi.** Bulgular: (1) İki paralel araç sistemi var — legacy ağ bağlantılı `Vehicle` (SyncVar yakıt/perl, `[Command(requiresAuthority=false)]` CmdEnter/Flip/Exit — yetki boşluğu, herhangi bir istemci adına araç komutu gönderebilir) ve spawn-city'ye ait yerel `DuskDrivableVehicle` (MonoBehaviour, ağsız). (2) Building/Vehicles legacy `SaveManager` ile kalıcı (barikat/araç kayıtları) ama `_Core` snapshot + ağ protokolünde sıfır temsilci; çift persistence dünyası var. (3) Her iki sistem de aktif Features kodundan referanslı (FuelStation, PlayerVehicleInteraction, spawn-city builder, InventoryUI placer) — arşivlemek derlemeyi ve akışları bozar. **Borç kaydı (Faz 6 işi):** tek araç sisteminde birleştirme, host-otoriter sürüş/yakıt (istek-guard deseninde), `_Core` snapshot'a barikat/araç şeması. Ara adım olarak `Vehicle` komutlarına mesafe/sahip doğrulaması Faz 6 öncesi küçük güvenlik işi olarak planlandı.

**Ara güvenlik düzeltmesi uygulandı (13 Ara 2026):** `Vehicle` invoker'larında gönderen-sahip eşleşmesi zorunlu (CmdEnter: istemci yalnızca kendi kimliğini oturtabilir + 6 m mesafe; CmdExit/CmdFlip: yalnızca mevcut sürücü) ve `UserCode_CmdEnter`'a savunma katmanı eklendi (koltuk boş + mesafe). Not: istemci tarafı sürüş fiziği hâlâ Faz 6 birleştirme borcudur.
| P3-002a | Entegre edilirse: Vehicles → host-otoriter sürüş, snapshot senkronu | PlayMode LAN testi yeşil | L |
| P3-002b | Entegre edilirse: Building → persistence şeması + placer/remover yetki kapısı | Save/load bütünlüğü + yetki testi | L |
| P3-002c | Arşivlenirse: dosyalar `Legacy` olarak işaretlenir, aktif ağaçtan çıkarılır | Derleme yeşil, referans 0 | S |

### Faz 4 — Runtime bölme (P2, fırsatçı)

**Hedef:** G4 god-class'ını büyük patlama olmadan, özellik işleriyle birlikte küçültmek.

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P4-001 | Sorumluluk haritası (dispatch / snapshot / admin / intent / diagnostics) | Harita dokümante | S |

**P4-001 tamam (13 Ara 2026):** [`docs/RUNTIME-MAP.md`](RUNTIME-MAP.md) — 9 küme, satır aralıkları ve stranglerfig çıkarma sırası (önce tanılama bloğu, sonra admin hava/zaman, sonra snapshot, en son dünya yükleme). P4-002 fırsatçı politika olarak sürüyor; bağımsız büyük refactor yapılmaz. **İlk çıkarma yapıldı (13 Ara 2026):** tanılama/screenshot/self-test bloğu (~320 satır) `DuskNextRuntime.Diagnostics.cs` partial dosyasına taşındı; ana dosya 2.250 → 1.930 satır; doğrulama 109/109 + 31/31 PASS.
| P4-002 | Her yeni özellik değişikliğinde ilgili Handle/Apply grubunu modüle taşı (stranglerfig) | Faz sonu `DuskNextRuntime` belirgin küçülmüş; testler yeşil | L (yayılmış) |

### Faz 5 — Doğrulama derinleştirme (P1-P2)

| ID | Görev | Kabul kriteri | Efor |
|---|---|---|---|
| P5-001 | Tek komutluk doğrulama hattı: derleme + EditMode + PlayMode + build + startup → tek özet dosyası | Eski red/green XML yığını yerine tarihli özetler | M |
| P5-002 | Fiziksel LAN soak: 2-4 makine, 30-60 dk, chunk/snapshot tutarlılığı, kötü istemci senaryoları (replay/payload/rate) | RISK-001 kapanır | M |
| P5-003 | Minimum donanım profili + gerçek ölçümle bütçe kalibrasyonu (G7) | Profil tablosu; presence'de eşik revizyonu | M |

**Durum (13 Ara 2026):** P5-001 tamam — `Tools/Verify-Project.ps1` (repoda izlenen tek Tools dosyası) EditMode+PlayMode'u koşup tek `summary-<stamp>.txt` üretir; doğrulandı: EditMode 109/109, PlayMode 31/31, overall PASS. P5-002 kısmen ilerledi (13 Ara 2026): güncel build ile **iki süreçli loopback soak PASS** — host (`--dusk-next-host`, port 17777) + istemci (`--dusk-next-client` 127.0.0.1) aynı makinede iki ayrı process olarak koştu; her ikisi de READY %100, playable 9/9, streaming 121/121 tamamladı, hostta bağlantı sayısı 2'ye ulaştı, iki logda da exception/hata yok. Fiziksel çok-makine + NAT/firewall senaryosu hâlâ bekliyor (RISK-001'in kalan kısmı). P5-003 bekliyor (gerçek donanım ölçümü gerekli; geliştirme makinesi: 16 GB RAM bilinen tek profil noktası, bütçe eşikleri kodda sabit) — geçici profil ve ölçüm protokolü [`docs/HARDWARE-PROFILE.md`](HARDWARE-PROFILE.md) içinde dokümante edildi.

### Faz 6 — İçerik genişletme (P2, kapılardan sonra)

Önceki fazların kapıları geçilince: crafting tarif çeşitliliği/istasyonlar, zombie varyant-pacing dengesi,
ses mix dengesi, yeni sistemler. Her yeni davranış test-first (EditMode → gerekiyorsa PlayMode).
Web arşivi içerik katmanı (witness audio/timeline/cross-ref) ayrı iş koludur, bu faza dahil değildir.

**Hazırlık (13 Ara 2026):** Vehicles/Building birleştirmesinin tasarım belgesi yazıldı: [`docs/FAZ6-VEHICLE-BUILDING-DESIGN.md`](FAZ6-VEHICLE-BUILDING-DESIGN.md) — kanonik sistem = ağ bağlantılı `Vehicle`; iş paketleri V-1..V-3 (araç), B-1..B-2 (building), P-1 (şema v4 migration). Uygulama bu sırayla yapılacak.

**Görsel kalite turu 1 (13 Ara 2026, referans görselle karşılaştırmalı):** Foliage shader ambient zemini ve doku çarpanı hafifletildi, yaprak/cephe renkleri aydınlatıldı, altın saat ufuk ve sis tonları sıcaklaştırıldı, güneş diski küçültüldü, fener viewmodel'ı gerçekçi boya normalize edildi (dev top görüntüsü giderildi), kamp ateşi alevleri küçültüldü, HUD satırlarına renkli elmas ikonlar eklendi, köy evi FBX'lerinin parçalı geometrisi yerine sağlam prosedürel binalar (çatı dahil, kutu winding düzeltmesiyle) devreye alındı, şehir çekim kamerası merkeze bakacak şekilde düzeltildi. Doğrulama: EditMode 109/109 + PlayMode 31/31 PASS; spawn/şehir çekimleriyle görsel karşılaştırma yapıldı. **Kalan görsel borç:** menü canlı sahne arka planı (şu an prosedürel dégradé), köy FBX'lerinin onarımı, yol çizgi sürekliliği, gündüz açılışının referans parlaklığı.

**Görsel kalite turu 2 (13 Ara 2026):** Taç (canopy) üçgen winding'i düzeltildi (ters normalden simsiyah taç üstleri), yaprak renkleri aydınlatıldı, onaylı geniş yapraklı ağaç yerine prosedürel taçlar devreye alındı, kutu winding düzeltmesi + çatılı prosedürel binalar (ayrı pencereler, bazıları yanık) ile şehir artık sağlam bloklardan oluşuyor, fener viewmodel'ı primitif gövdeye çevrildi, kamp ateşi alevleri küçültüldü, menü arka planı mor-turuncu alacakaranlık dégradé'sine çevrildi (doku PNG olarak doğrulandı), HUD satırlarına renkli elmas ikonlar eklendi, pozlama +0.35 EV. Spawn/şehir çekimleriyle karşılaştırıldı; doğrulama 109/109 + 31/31 PASS. Referans kalitesine henüz ulaşılmadı — kalan borç yukarıdaki gibidir.

**Görsel kalite turları 3–10 (13 Ara 2026):** Altın saat açılışı ve aydınlatma dengesi; menüde canlı, açık havalı 17:00 dünya arka planı; lit pencereler, kepenkler, baca ve çatı detayları; sokağa taş duvar, elektrik direği ve sarkan kablo; daha yoğun çam ormanı, çalı/ot örtüsü, sıcak sis ve güneş huzmeleri; kapı cephede konumlandırma ve sundurma; Blender ile genel Türk köy evi, ahır ve atölye spawn bölgesine yerleştirildi. Her turda EditMode 109/109 + PlayMode 31/31 PASS ve görsel çekim karşılaştırması yapıldı.

**Görsel kalite turu 11 (13 Ara 2026):** Terrain çözünürlüğü 48'e çıkarıldı; yükseklik örneği tek ızgarada önbelleklenip komşu chunk sınırlarında ortak normal ve eğim türevleri kullanıldı. Kaldırılan tekil üçgen çatı yerine kalın, kapalı iki panel ve kapalı saçak uçları geldi; şehir dokusu 2–4 katlı, sıcak sıvalı, çatılı ve bazıları balkonlu Anadolu kent dokusuna indirildi. Yol boyası araziye uyacak biçimde bölündü, orta çizgi ve iki kenar çizgisi eklendi. Su, silindir duvarı yerine yüzey diski ve şeffaf URP ayarıyla yenilendi. Dünya/bölge haritası gerçek 4000 m yarıçap, gerçek biyom/yol/patika maskeleri, eğim gölgelemesi, kontur, kent ve kamp işaretleriyle yeniden yazıldı; kare viewport, Türkçe yazı tipi ve güvenli alan eklendi. Harita (`M`) ile envanter (`Tab`/`I`) ortak `DuskOverlayState` üzerinden karşılıklı dışlanıyor; açık overlay sırasında hareket/survival kısayolları ve HUD duraklatılıyor, ilaç `K` tuşuna taşındı. Spawn çekim kamerası açıkça aşağı eğimlenerek gökyüzü yerine arazi kadrajı garanti ediyor. **Doğrulama:** EditMode 119/119 + PlayMode 31/31 PASS; Windows build PASS; dünya ve bölge haritası çekimleri görsel olarak incelendi. Kalan görsel borç: suyun kıyı/derinlik davranışı, gerçek PBR kaya ve yaprak malzemeleri, bitki LOD/çarpışma, yansıma fallback'i, uzak ufuk ve Blender köy geometrisinin tam onarımı.

### Faz 7 — Release engineering (P3)

Sürüm şeması + changelog, Windows imzalama, kurulum paketi, prodüksiyon kanıt paketi, hata raporu akışı.
(DG kapıları: sertifika/indirme gerektiren her adım ayrıca sorulur.)

---

## 4. Sürekli kapılar (her fazda)

- Derleme: 0 `error CS`, 0 `warning CS`
- Test: EditMode + PlayMode tam koşu 0 failed; startup smoke `passed=True`
- Asset bütünlüğü: duplicate GUID 0, missing `.meta` 0
- Determinizm (Faz 1 sonrası): authoritative dosyalarda `UnityEngine.Random` 0
- Gizlilik: secret/API-token eşleşmesi 0
- **Boyut kapısı:** tek commit ≲ 10 MB veya tek dosya < 100 MB değilse işi durdur ve DG sor

## 5. Riskler

| ID | Risk | Azaltma |
|---|---|---|
| R-01 | Index/clean hatasıyla kod kaybı | Faz 0 P0-001 yedeği; dosya silmeden index işlemi |
| R-02 | Random migrasyonu save uyumu bozar | Akış durumu şemada; migration testi (P1-005) |
| R-03 | Protokol değişikliği eski istemciyi bozar | Aynı-build şartı; iç versiyonlama |
| R-04 | 100 MB+ tek dosya GitHub push reddi | Faz 2 kararları (DG-2/DG-3); LightProbes zaten çöp |
| R-05 | Vehicles/Building entegrasyonu kapsam şişirir | P3-001 spike + entegre/arşiv kararı kapısı |
| R-06 | Runtime bölmede davranış kayması | Stranglerfig + adım başı tam test |

## 6. Varsayımlar

- A-01: Host tek otoritedir; istemci yalnızca intent + artan sequence gönderir.
- A-02: Unity `6000.6.11f1` batchmode her zaman kullanılabilir; tek geliştirici modeli sürer.
- A-03: Üretilmiş sahne (`DuskNext/Scenes/DuskNext.unity`) build girişidir; builder yeniden üretir.
- A-04: Büyük download/upload (DG-1..DG-4) her seferinde kullanıcı onayına tabidir.

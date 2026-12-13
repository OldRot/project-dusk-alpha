# Faz 6 Tasarımı — Vehicles & Building Birleştirmesi (13 Ara 2026)

Durum: **Tasarım belgesi** (uygulama Faz 6 iş paketleri olarak sırayla yapılır).
Bağlam: Faz 3 spike bulguları (çift araç sistemi, çift persistence dünyası, yetki boşlukları).
Ara güvenlik düzeltmesi (Vehicle Cmd sahip/mesafe doğrulaması) uygulandı; burada
kalan mimari birleştirme tasarlanır.

## 1. Mevcut durum (doğrulanmış)

| Sistem | Nerede | Ağ modeli | Kalıcılık |
|---|---|---|---|
| `Vehicle` (legacy) | `Features/Vehicles/Vehicle.cs` | NetworkBehaviour, SyncVar yakıt/perl, sürücü istemcide fizik | Legacy `SaveManager.VehicleSaveData` |
| `DuskDrivableVehicle` | `Features/Vehicles/DuskDrivableVehicle.cs` | MonoBehaviour, tamamen yerel (ağsız) | Yok |
| Spawn-city araçları | `World/DuskSpawnCityDetails.cs` | Her peer'da deterministik üretilen sahne nesneleri (`AddComponent<DuskDrivableVehicle>`) | Yok (üretimden yeniden doğar) |
| Building (barikat/slot) | `Features/Building/*` | Legacy placer akışları (`PlayerItemUse.placer`, `InventoryUI`) | Legacy `SaveManager.BarricadeSaveData` |

Sorunlar: (a) araçlar iki ayrı sistemde, (b) spawn-city araçları peer'lar arası
senkron değil (herkes kendi kopyasını sürer), (c) kalıcılık `_Core` snapshot
dışında legacy SaveManager'da, (d) protokolde building/vehicle aksiyonu yok.

## 2. Hedef mimari (karar)

**Kanonik sistem:** legacy ağ bağlantılı `Vehicle` (SyncVar + persistence hazır).
**Yerel sistem emekliye ayrılır:** `DuskDrivableVehicle` uyumluluk süresince kalır,
spawn-city üretimi `Vehicle` tabanlı etkileşimli araçlara geçer.

İki aşamalı yaklaşım (risk sırasına göre):

### Aşama 1 — Etkileşimli araçların ağa alınması (spawn-city)

- Spawn-city builder, "drivable" araçları deterministik çapa noktalarında üretmeye
  devam eder; ancak oyuncu-etkileşimli araçlar **host-spawned ağ nesnesi** olur:
  host, çapa indeksinden deterministik sırayla `Vehicle` prefab'ını
  `NetworkServer.Spawn` eder; istemciler aynı çapaları yerel olarak üretmez
  (üretim bayrağı: ağ modunda etkileşimli araçlar atlanır, dekoratif/hurda araçlar kalır).
- Sürüş otoritesi: Faz 3 düzeltmedeki sahip doğrulaması korunur; uzun vadede sürüş
  girdisi istek (intent) olarak host'a gider, fizik host'ta koşar — bu aşamanın
  kapsamında **değil**, ayrı iş paketi (bkz. §4-3).
- Kabul: iki istemci aynı araca binemez; istemci başka kimlik adına CmdEnter
  gönderemez (mevcut test desenine PlayMode otorite testi eklenir).

### Aşama 2 — Building otoriter yerleştirme

- `BarricadePlacer` akışı yerel inşadan host-otoriter isteğe taşınır: istemci
  yalnızca niyet gönderir (mevcut request-guard deseninde yeni aksiyon türleri);
  host envanter/malzeme/mesafe doğrular, barikatı spawn eder.
- Protokol: `DuskSurvivalActionKind`'a ekleme = aynı-build şartı (bilinen kabul
  edilmiş kısıt), sürüm içi uyumluluk korunur.

### Aşama 3 — Kalıcılık birleştirmesi (şema v4)

- `_Core` snapshot şemasına **eklemeli** (backward-compatible) alanlar:
  araç kayıtları (çapa kimliği/durum/yakıt) ve barikat kayıtları (tip/konum/rotasyon/sağlık).
- Legacy `SaveManager` kayıtları varsa ilk yüklemede v4'e taşınır (tek yönlü migration),
  sonra legacy yol emekliye ayrılır.
- Şema sürümü: CurrentSchemaVersion 3 → 4, MinimumSupported 1 korunur; eski kayıtlar
  yeni alanlar boş/default ile açılır.

## 3. İş paketleri (sırayla)

| # | Paket | Kabul testi |
|---|---|---|
| V-1 | Spawn-city'de ağ modunda yerel drivable üretimini atla + host Vehicle spawn kaydı (çapa indeksi haritası) | PlayMode: host+istemci aynı araç sayısını görür |
| V-2 | `DuskDrivableVehicle`'ı uyumluluk katmanına indir (yerel sürüş API'si aynı kalır, içten Vehicle'a köprü) veya kaldır | Derleme yeşil, spawn-city testleri yeşil |
| V-3 | Sürüş girdisini host-otoriter yap (intent-only) | İstemci fizik enjeksiyonu reddi testi |
| B-1 | Building aksiyon türleri + host doğrulama (malzeme/mesafe/yetki) | PlayMode: malzemesiz yerleştirme reddi |
| B-2 | Barikat spawn/despawn senkronu (mevcut snapshot deseninde) | İki istemci aynı barikatı görür |
| P-1 | Şema v4 + legacy migration | EditMode: v3 kayıt → v4 yükleme testi; v4 roundtrip |

## 4. Riskler

- **Çift nesne riski (V-1):** aynı çapa hem yerel üretimde hem host spawn'da belirirse
  görsel çoğalma olur → üretim bayrağı ve çapa indeksi testi şart.
- **Şema uyumu (P-1):** eklemeli alanlar zorunlu; eski istemci yeni host ile konuşmaz
  (kabul edilmiş aynı-build kısıtı).
- **Fizik otoritesi (V-3):** en riskli parça; legacy `Vehicle` istemci fiziğiyle
  host-otoriter modele geçişte araç hissi değişebilir — ayrı doğrulama koşusu gerekir.

## 5. Kapsam dışı

- Yeni araç türleri / bina parçaları (içerik genişlemesi, Faz 6'nın diğer işleri).
- Hurda/dekor araçlar (determinsitik üretimde kalır, ağ nesnesi olmaz).

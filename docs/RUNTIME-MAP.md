# DuskNextRuntime Sorumluluk Haritası (Faz 4 / P4-001, 13 Ara 2026)

Dosya: `Assets/Presentation/Runtime/DuskNextRuntime.cs` — 2.250 satır, ~108 metot.
**Güncelleme (13 Ara 2026):** Küme 7'nin tanılama bloğu (screenshot/self-test, ~320 satır) `DuskNextRuntime.Diagnostics.cs` dosyasına `partial class` olarak taşındı; ana dosya 1.930 satıra indi. Doğrulama: EditMode 109/109 + PlayMode 31/31 PASS.
**Güncelleme 2 (13 Ara 2026):** Küme 9 (admin hava/zaman, ~206 satır) `DuskNextRuntime.Admin.cs` partial dosyasına taşındı; ana dosya 1.724 satır. Doğrulama PASS (109/109 + 31/31). Kalan büyük kümeler: 6 (snapshot/otoriter işleme) ve 4 (dünya yükleme) — bunlar yalnızca özellik işleriyle birlikte çıkarılacak.
**Güncelleme 3 (13 Ara 2026):** Küme 6'nın snapshot uygulama/capture alt bloğu (ApplyWorld/Player/Inventory/Threat mesajları + envanter capture, ~154 satır) `DuskNextRuntime.Snapshots.cs` partial dosyasına taşındı; ana dosya 1.570 satır. Doğrulama PASS.
Bu belge büyük patlama refactor'ü için değil; fırsatçı (stranglerfig) çıkarmaların
sırasını belirlemek için tutulur. Taşıma sırasında davranış değişmez; her adımda
tam EditMode+PlayMode koşusu yeşil kalır.

## Kümeler (satır aralıklarıyla)

| # | Küme | Satırlar | İçerik | Çıkarma adayı |
|---|---|---|---|---|
| 1 | Bootstrap + görsel kalite + boot ekranı | 113–330 | `Awake/Start/OnDestroy`, legacy temizliği, `EnsureVisualQuality`, boot loading handler'ları, komut satırı argümanları | Düşük öncelik (bir kerelik açılış kodu) |
| 2 | Ağ oturumu başlangıcı | 331–429 | `StartHost/StartClient/StartOffline` yolları, bağlantı onay shim'i, transport adresi | Orta |
| 3 | `IDuskGameplayRuntime` yüzeyi | 430–471 (+ dağınık) | `Consume`, `RestoreHealth`, `WorldSeed`, `GroundHeight`, `Save` köprüleri | Arayüz ince; olduğu gibi kalır |
| 4 | Dünya yükleme + çevrimdışı oyuncu | 472–895 | `LoadWorldRoutine`, legacy dünya/özellik temizliği, oyuncu görseli üretimi, `InitializeLocalPlayer`, ana `Update` | Yüksek (en büyük tek blok) |
| 5 | Otorite tick + yayın | 896–975 | `TickAuthority`, `BroadcastState`, handler kaydı | Küme 6 ile birlikte |
| 6 | **Sunucu otoriter işleme** | 976–1628 | Handler'lar (`HandleServer*`), silah/survival/hareket işleme, snapshot al/uygula/gönder (envanter, tehdit, oyuncu, kamp ateşi), `RebuildWorldForSeed` | **İlk çıkarma hedefi** (sorumluluk en yoğun bölge) |
| 7 | Uzak oyuncu tick + tanılama | 1629–1955 | `TickRemotePlayers`, ekran görüntüsü yakalama (5 metot), `StartupSelfTest`, diagnostics logları | ✅ Tanılama kısmı `DuskNextRuntime.Diagnostics.cs`'ye taşındı (partial); `TickRemotePlayers` ana dosyada kaldı |
| 8 | Kalıcılık geri yükleme | 1968–2037 | `RestorePersistedState`, `CreateSnapshot`, `Save/Load` | Küme 6 ile birlikte snapshot modülü |
| 9 | Admin hava/zaman | 2038–2250 | `SetAdminFreezeTime/TimeOfDay/Weather`, override temizleme, weather cycle ilerletme | Bağımsız aday: `DuskAdminWeatherController` |

## Önerilen çıkarma sırası (stranglerfig)

1. **Tanılama bloğu (küme 7'nin ekran görüntüsü/self-test kısmı)** — üretim davranışına
   en az dokunan, geliştirme amaçlı kod; ayrı sınıfa taşımak riski en düşük başlangıçtır.
2. **Admin hava/zaman (küme 9)** — alanları kendi içinde tutarlı; `WeatherSimulation`
   ve saat referanslarıyla taşınabilir.
3. **Snapshot gönder/al (kümeler 6+8)** — yalnızca ilgili işler sırasında, parça parça.
4. **Dünya yükleme rutini (küme 4)** — en son; `LoadWorldRoutine` yan etkileri çoktur.

## Kural

Bu dosyaya dokunan her Faz 6 özelliği, dokunduğu kümenin çıkarımını da yapar.
Bağımsız büyük refactor yapılmaz.

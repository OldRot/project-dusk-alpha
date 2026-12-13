# Unity MCP Bağlantı Rehberi — Project Dusk Alpha

Bu projede **Funplay MCP for Unity** (`com.gamebooom.unity.mcp`) **kuruldu ve çalışıyor durumda**. MCP (Model Context Protocol) üzerinden Cline, Cursor, Claude Code gibi AI asistanları doğrudan Unity Editörü'nü kontrol edebilir: scene yönetimi, script üretimi, input simülasyonu, play mode otomizasyonu, ekran görüntüsü/video kaydı ve performans analizi.

> **Durum:** ✅ Aktif · Sunucu `http://127.0.0.1:20066` · 38 araç (`core` profili) · Cline'a kayıtlı

## 1. Kurulan Bileşenler

| Bileşen | Değer |
|---|---|
| Paket | `com.gamebooom.unity.mcp` v0.7.10 (MIT) |
| Kaynak | OpenUPM registry — `https://package.openupm.com` (scope `com.gamebooom`) |
| Unity sürümü | 6000.6.11f1 (paket gereksinimi: 2022.3+) |
| MCP portu | **20066** (projeye özel türetilmiş, sabitlenmiş) |
| Project ID | `3e9c9892d3181947b63e83a9af347298a1d3037ebb9b4c7ecc1f530178de2923` |
| Endpoint | `http://127.0.0.1:20066/mcp/project/3e9c9892d3181947b63e83a9af347298a1d3037ebb9b4c7ecc1f530178de2923/` |

## 2. Dosyalar

| Dosya | Rolü |
|---|---|
| `Packages/manifest.json` | OpenUPM scoped registry + paket bağımlılığı |
| `Packages/packages-lock.json` | Çözümlenmiş paket kaydı (`source: registry`) |
| `UserSettings/FunplayMcpSettings.json` | Sunucu ayarları: `enabled: true`, port 20066, araç profili |
| `MCP_SETUP.md` | Bu rehber |

## 3. Sunucu Ayarları

`UserSettings/FunplayMcpSettings.json` içinde sunucu **açık** ve port **sabitlenmiş**:

```json
{
    "settingsVersion": 1,
    "enabled": true,
    "port": 20066,
    "portConfigured": true,
    "toolExportProfile": "core",
    "pluginDebugLoggingEnabled": true
}
```

- `enabled: true` → Unity her açılışta MCP sunucusunu **otomatik** başlatır (elle menüye gerek yok).
- `portConfigured: true` → Port 20066'ya sabitlenir; aksi halde proje yolundan türetilir.
- `toolExportProfile: "core"` → 38 seçilmiş araç. `"full"` → 185 aracın tamamı.

## 4. Cline Yapılandırması (Tamamlandı)

Cline MCP ayar dosyası:
`C:\Users\balta\AppData\Roaming\Code\User\globalStorage\saoudrizwan.claude-dev\settings\cline_mcp_settings.json`

Eklenen giriş:

```json
"unity-mcp": {
  "type": "streamableHttp",
  "url": "http://127.0.0.1:20066/mcp/project/3e9c9892d3181947b63e83a9af347298a1d3037ebb9b4c7ecc1f530178de2923/",
  "disabled": false,
  "autoApprove": []
}
```

Cline bu ayarı yüklemek için **VS Code'u yeniden başlatmanız** (veya Cline panelinde sunucuyu yenileyin) gerekebilir.

### Elle yapılandırma (alternatif)

Unity içinde **Funplay → MCP Server** penceresini açın; **Server Port** alanına `20066` yazıp **Pin Current Port**'a basın. Penceredeki tek-tık istemci yapılandırması Claude Code / Cursor / VS Code için desteklenir; Cline için yukarıdaki JSON'u elle eklemek gerekir.

## 5. Doğrulama Komutları

Sunucunun çalıştığını doğrulamak için:

```powershell
# Port dinliyor mu?
Get-NetTCPConnection -State Listen -LocalPort 20066

# Araç listesi (38 araç dönmeli)
$id = '3e9c9892d3181947b63e83a9af347298a1d3037ebb9b4c7ecc1f530178de2923'
$body = '{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}'
Set-Content "$env:TEMP\t.json" $body -Encoding utf8 -NoNewline
curl.exe -N -s --max-time 25 -X POST `
  -H "Content-Type: application/json" `
  -H "Accept: application/json, text/event-stream" `
  --data-binary "@$env:TEMP\t.json" `
  "http://127.0.0.1:20066/mcp/project/$id/"
```

## 6. Önemli Davranışlar ve Sınırlar

**Port düşmesi (fallback):** Domain reload sonrası 20066 hâlâ tutuluyorsa sunucu geçici olarak **20067**'ye kayar. Bu durumda Cline'daki kayıt eski portu gösterir ve istekler boş döner. **Çözüm:** Unity'yi yeniden başlatın — temiz açılışta 20066'ya bağlanır.

```powershell
Get-Process Unity | Stop-Process
Start-Process 'C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe' `
  -ArgumentList '-projectPath','C:\Users\balta\.cline\data\workspaces\chat\project-dusk-alpha',`
                '-logFile','C:\Users\balta\.cline\data\workspaces\chat\project-dusk-alpha\Logs\Editor.log'
```

**Derleme sırasında çağrılar zaman aşar:** Unity `Compiling Scripts` durumundayken MCP istekleri ana thread'i bekler; 60 saniyelik bekleme bütçesi dolunca `RESPONSE_WAIT_CANCELLED` döner. Derleme bitince tekrar deneyin.

**Play Mode:** Bazı araçlar (video kaydı gibi) Play Mode ve açık Game View gerektirir.

**Editör-only:** Sunucu yalnızca Unity Editörü içinde çalışır; build çıktısına runtime kodu eklenmez.

## 7. Faydalı Araçlar (core profili - 38 adet)

`audit_ui` · `cancel_editor_operation` · `capture_game_view` · `capture_scene_view` · `create_project_ui` · `execute_menu_item` · `extract_recording_frames` · `find_game_objects` · `find_project_types` · `get_compilation_errors` · `get_component_properties` · `get_console_logs` · `get_editor_state` · `get_hierarchy` · `get_object_screen_bounds` · `get_prefab_stage` · `get_recording_frame` · `get_scene_info` · `get_selection` · `get_task` · `get_tool_capabilities` · `get_ui_defaults` · `get_visual_coordinates` · `inspect_ui_sprites` · `manage_*` · `read_*` · `record_game_view` · `run_tests` · `set_*` · `simulate_*` · `take_screenshot` · `validate_*`

Tam liste için: `tools/list` çağrısı veya `get_tool_capabilities` aracı.

## 8. Özel Araç Ekleme

C# attribute'larıyla kendi araçlarınızı tanımlayabilirsiniz:

```csharp
using System.ComponentModel;

[ToolProvider("MyTools")]
public static class MyCustomTools
{
    [Description("Düşmanları rastgele pozisyonlara spawn eder")]
    public static string SpawnEnemies(
        [ToolParam("Düşman sayısı", Required = true)] int count,
        [ToolParam("Prefap yolu (Assets içindeki)")] string prefabPath)
    {
        return $"Spawned {count} enemies";
    }
}
```

## 9. Kaynaklar

- Depo: https://github.com/FunplayAI/funplay-unity-mcp
- Paket: `com.gamebooom.unity.mcp` (OpenUPM)
- Unity AI Assistant dahili MCP relay'i ayrıca `http://127.0.0.1:9002` üzerinde çalışabilir (`/mcp/start-server`, `/mcp/stop-server`, `/mcp/server-status`, `/mcp/call-tool`)
- Lisans: MIT
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    /// <summary>Editor-only diagnostics for the TextMeshPro resources used by the front menu.</summary>
    public static class DuskFontDiagnostics
    {
        public static void DumpMenuTexts()
        {
            var host = new GameObject("Dusk Menu Diagnostics Host");
            try
            {
                DuskPresentation.Menus.DuskNextTitleScreen menu = host.AddComponent<DuskPresentation.Menus.DuskNextTitleScreen>();
                menu.Show();
                TMPro.TMP_Text[] texts = host.GetComponentsInChildren<TMPro.TMP_Text>(true);
                StringBuilder log = new StringBuilder();
                log.AppendLine("[MenuDump] TMP text count=" + texts.Length);
                for (int i = 0; i < texts.Length; i++)
                {
                    string path = texts[i].name;
                    Transform walker = texts[i].transform.parent;
                    while (walker != null && walker != host.transform) { path = walker.name + "/" + path; walker = walker.parent; }
                    log.AppendLine("[MenuDump] " + path + " => '" + texts[i].text + "'");
                }
                Debug.Log(log.ToString());
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        public static void RunBatch()
        {
            StringBuilder log = new StringBuilder();
            TMP_FontAsset settingsFont = TMP_Settings.defaultFontAsset;
            log.AppendLine("[FontDiag] TMP_Settings.defaultFontAsset=" + (settingsFont == null ? "<null>" : settingsFont.name));
            Report(log, settingsFont);

            TMP_FontAsset loaded = Resources.Load<TMP_FontAsset>("LiberationSans SDF");
            log.AppendLine("[FontDiag] Resources LiberationSans SDF=" + (loaded == null ? "<null>" : loaded.name));
            Report(log, loaded);

            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            log.AppendLine("[FontDiag] Builtin LegacyRuntime.ttf=" + (builtin == null ? "<null>" : builtin.name));
            if (builtin != null)
            {
                TMP_FontAsset dynamic = TMP_FontAsset.CreateFontAsset(builtin);
                log.AppendLine("[FontDiag] Dynamic asset created=" + (dynamic != null));
                if (dynamic != null)
                {
                    dynamic.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                    log.AppendLine("[FontDiag] Dynamic atlas texture=" + (dynamic.atlasTexture == null ? "<null>" : dynamic.atlasTexture.name));
                    log.AppendLine("[FontDiag] Dynamic material shader=" + (dynamic.material == null || dynamic.material.shader == null ? "<null>" : dynamic.material.shader.name)
                        + " supported=" + (dynamic.material != null && dynamic.material.shader != null && dynamic.material.shader.isSupported));
                    Object.DestroyImmediate(dynamic);
                }
            }

            Font source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/LiberationSans.ttf");
            log.AppendLine("[FontDiag] Source LiberationSans.ttf=" + (source == null ? "<null>" : source.name));
            if (source != null)
            {
                TMP_FontAsset dynamicSource = TMP_FontAsset.CreateFontAsset(source);
                log.AppendLine("[FontDiag] Dynamic from source created=" + (dynamicSource != null));
                if (dynamicSource != null)
                {
                    dynamicSource.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                    foreach (char c in "ADUSKİĞŞ")
                    {
                        dynamicSource.TryAddCharacters(c.ToString());
                        log.AppendLine("[FontDiag] dynamic char '" + c + "' has=" + dynamicSource.HasCharacter(c));
                    }
                    Object.DestroyImmediate(dynamicSource);
                }
            }

            Debug.Log(log.ToString());
        }

        private static void Report(StringBuilder log, TMP_FontAsset font)
        {
            if (font == null) return;
            log.AppendLine("[FontDiag] " + font.name
                + " atlas=" + (font.atlasTexture == null ? "<null>" : font.atlasTexture.name)
                + " mode=" + font.atlasPopulationMode
                + " material=" + (font.material == null ? "<null>" : font.material.name)
                + " shader=" + (font.material == null || font.material.shader == null ? "<null>" : font.material.shader.name)
                + " shaderSupported=" + (font.material != null && font.material.shader != null && font.material.shader.isSupported));

            string probe = "ADUSKİĞŞ";
            foreach (char c in probe)
            {
                bool has = font.HasCharacter(c);
                log.AppendLine("[FontDiag] char '" + c + "' has=" + has);
            }
        }
    }
}



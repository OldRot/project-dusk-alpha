using Debug = UnityEngine.Debug;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace DuskEditor.Debug
{
    /// <summary>
    /// Rebinds recovered managed-DLL MonoScript references to matching source
    /// scripts shipped by the Unity 6000.6 packages.
    /// </summary>
    public static class DuskRecoveryScriptReferenceRepair
    {
        private const string LegacyMapPath = "RecoveryArchive/legacy-monoscript-map.tsv";
        private const string ReportPath = "RecoveryArchive/script-reference-repair-report.txt";
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private sealed class LegacyType
        {
            public string LegacyGuid;
            public long LocalId;
            public string FullName;
            public string Assembly;
        }

        public static void Repair()
        {
            List<LegacyType> legacyTypes = ReadLegacyTypes();
            Dictionary<string, MonoScript> currentScripts = FindCurrentScripts();
            Dictionary<string, string> replacements = new Dictionary<string, string>();
            HashSet<string> unmapped = new HashSet<string>();

            foreach (LegacyType legacy in legacyTypes)
            {
                if (currentScripts.TryGetValue(legacy.FullName, out MonoScript current))
                {
                    string path = AssetDatabase.GetAssetPath(current);
                    string newGuid = AssetDatabase.AssetPathToGUID(path);
                    if (!string.IsNullOrEmpty(newGuid))
                    {
                        replacements[$"{legacy.LegacyGuid}:{legacy.LocalId}"] = newGuid;
                        continue;
                    }
                }

                unmapped.Add(legacy.FullName);
            }

            int removedDebugUiAssets = RemoveObsoleteDebugUiAssets();
            int rewritten = RewriteAssetReferences(replacements);
            int remainingLegacyReferences = CountRemainingLegacyReferences(legacyTypes);

            List<string> report = new List<string>
            {
                $"legacy_types={legacyTypes.Count}",
                $"current_scripts={currentScripts.Count}",
                $"mapped_types={replacements.Count}",
                $"removed_debug_ui_assets={removedDebugUiAssets}",
                $"rewritten_references={rewritten}",
                $"remaining_legacy_references={remainingLegacyReferences}",
                "unmapped_types=" + string.Join(", ", unmapped.OrderBy(value => value))
            };

            foreach (LegacyType legacy in legacyTypes.OrderBy(value => value.FullName))
            {
                string key = $"{legacy.LegacyGuid}:{legacy.LocalId}";
                report.Add(replacements.TryGetValue(key, out string newGuid)
                    ? $"mapped {legacy.FullName} | {legacy.Assembly} | {key} -> {newGuid}"
                    : $"unmapped {legacy.FullName} | {legacy.Assembly} | {key}");
            }

            WriteReport(report);
            AssetDatabase.Refresh();
            UnityEngine.Debug.Log("[Dusk Recovery Repair] " + string.Join(" | ",
                report.Take(7)));
        }

        private static List<LegacyType> ReadLegacyTypes()
        {
            string path = Path.Combine(ProjectRoot, LegacyMapPath);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Legacy MonoScript map not found.", path);
            }

            List<LegacyType> result = new List<LegacyType>();
            string[] lines = File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                string[] columns = lines[i].Split('\t');
                if (columns.Length < 5) continue;
                if (!long.TryParse(columns[1], out long localId)) continue;

                result.Add(new LegacyType
                {
                    LegacyGuid = columns[0].Trim(),
                    LocalId = localId,
                    Assembly = columns[3].Trim(),
                    FullName = columns[4].Trim()
                });
            }
            return result;
        }

        private static Dictionary<string, MonoScript> FindCurrentScripts()
        {
            Dictionary<string, MonoScript> result = new Dictionary<string, MonoScript>();
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script == null) continue;
                Type type = script.GetClass();
                string fullName = type != null ? type.FullName : script.name;
                if (!string.IsNullOrEmpty(fullName) && !result.ContainsKey(fullName))
                {
                    result.Add(fullName, script);
                }
            }
            return result;
        }

        private static int RemoveObsoleteDebugUiAssets()
        {
            string[] roots =
            {
                Path.Combine(ProjectRoot, "Assets", "GameObject"),
                Path.Combine(ProjectRoot, "Assets", "Resources")
            };
            int removed = 0;
            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string file in Directory.GetFiles(root, "DebugUI*.prefab", SearchOption.TopDirectoryOnly))
                {
                    File.Delete(file);
                    File.Delete(file + ".meta");
                    removed++;
                }
            }
            return removed;
        }

        private static int RewriteAssetReferences(Dictionary<string, string> replacements)
        {
            int count = 0;
            foreach (string assetGuid in AssetDatabase.FindAssets(string.Empty, new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(assetGuid);
                if (string.IsNullOrEmpty(path)) continue;
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension != ".unity" && extension != ".prefab" && extension != ".asset"
                    && extension != ".controller") continue;

                string text = File.ReadAllText(path);
                int localCount = 0;
                string updated = Regex.Replace(text,
                    @"m_Script:\s*\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}",
                    match =>
                    {
                        string key = match.Groups[2].Value + ":" + match.Groups[1].Value;
                        if (!replacements.TryGetValue(key, out string newGuid)) return match.Value;
                        localCount++;
                        return $"m_Script: {{fileID: 11500000, guid: {newGuid}, type: 3}}";
                    });

                if (localCount > 0)
                {
                    File.WriteAllText(path, updated);
                    count += localCount;
                }
            }
            return count;
        }

        private static int CountRemainingLegacyReferences(List<LegacyType> legacyTypes)
        {
            HashSet<string> legacyGuids = new HashSet<string>(legacyTypes.Select(value => value.LegacyGuid));
            int count = 0;
            foreach (string assetGuid in AssetDatabase.FindAssets(string.Empty, new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(assetGuid);
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension != ".unity" && extension != ".prefab" && extension != ".asset"
                    && extension != ".controller") continue;

                string text = File.ReadAllText(path);
                foreach (Match match in Regex.Matches(text,
                    @"m_Script:\s*\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}"))
                {
                    if (legacyGuids.Contains(match.Groups[2].Value)) count++;
                }
            }
            return count;
        }

        private static void WriteReport(IEnumerable<string> report)
        {
            string path = Path.Combine(ProjectRoot, ReportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(path, report);
        }
    }
}



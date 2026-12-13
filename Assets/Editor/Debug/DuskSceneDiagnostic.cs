using Debug = UnityEngine.Debug;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DuskEditor.Debug
{
    public static class DuskSceneDiagnostic
    {
        public static void Run()
        {
            const string scenePath = "Assets/Scenes/SampleScene.unity";
            Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var report = new StringBuilder();
            report.AppendLine("scene=" + scene.path + " rootCount=" + scene.GetRootGameObjects().Length);

            var roots = scene.GetRootGameObjects();
            var missing = new List<string>();
            var texts = new List<string>();
            var canvases = new List<string>();
            foreach (var root in roots)
            {
                foreach (var go in root.GetComponentsInChildren<Transform>(true))
                {
                    int missingCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go.gameObject);
                    if (missingCount > 0)
                    {
                        missing.Add(GetPath(go) + " missing=" + missingCount
                            + " active=" + go.gameObject.activeInHierarchy);
                    }
                }

                foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (!text.gameObject.activeInHierarchy) continue;
                    var rect = text.rectTransform;
                    Vector3 world = rect.position;
                    texts.Add(string.Format(CultureInfoInvariant,
                        "path={0} name={1} text={2} active={3} world=({4:F1},{5:F1},{6:F1}) anchored=({7:F1},{8:F1}) size=({9:F1},{10:F1})",
                        GetPath(text.transform), text.name, Sanitize(text.text), text.gameObject.activeInHierarchy,
                        world.x, world.y, world.z, rect.anchoredPosition.x, rect.anchoredPosition.y,
                        rect.rect.width, rect.rect.height));
                }

                foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (!canvas.gameObject.activeInHierarchy) continue;
                    canvases.Add(string.Format(CultureInfoInvariant,
                        "path={0} name={1} mode={2} sorting={3} enabled={4}",
                        GetPath(canvas.transform), canvas.name, canvas.renderMode, canvas.sortingOrder,
                        canvas.enabled));
                }
            }

            report.AppendLine("missingCount=" + missing.Count);
            foreach (string value in missing) report.AppendLine("MISSING " + value);
            report.AppendLine("activeTextCount=" + texts.Count);
            foreach (string value in texts) report.AppendLine("TEXT " + value);
            report.AppendLine("activeCanvasCount=" + canvases.Count);
            foreach (string value in canvases) report.AppendLine("CANVAS " + value);

            string reportPath = Path.Combine(Application.dataPath, "..", "Logs", "dusk-scene-diagnostic.txt");
            File.WriteAllText(reportPath, report.ToString(), Encoding.UTF8);
            UnityEngine.Debug.Log("[Dusk Scene Diagnostic] " + reportPath);
        }

        private static string GetPath(Transform transform)
        {
            var names = new Stack<string>();
            while (transform != null)
            {
                names.Push(transform.name);
                transform = transform.parent;
            }
            return string.Join("/", names);
        }

        private static string Sanitize(string value)
        {
            return (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
        }

        private static string CultureInfoInvariant => string.Empty;
    }
}




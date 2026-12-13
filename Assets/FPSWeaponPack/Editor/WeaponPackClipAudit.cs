using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FPSWeaponPack.Editor
{
    public static class WeaponPackClipAudit
    {
        public static void Run()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/FPSWeaponPack/Models" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                int clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Count();
                Debug.Log($"WEAPON_PACK_CLIP_AUDIT {path} {clips}");
            }
            Debug.Log("WEAPON_PACK_CLIP_AUDIT_COMPLETE");
        }
    }
}

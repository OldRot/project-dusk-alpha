using System.Collections;
using UnityEngine;

namespace DuskPresentation.Settings
{
    /// <summary>Minimal deferred-validation host used by the graphics settings panel.</summary>
    internal static class DuskDeferredRoutineHost
    {
        internal static void RunAfterFrame(IEnumerator routine)
        {
            if (routine == null) return;
            GameObject runnerObject = new GameObject("Dusk Graphics Deferred Validation");
            Object.DontDestroyOnLoad(runnerObject);
            runnerObject.AddComponent<DuskDeferredRoutineRunner>().Run(routine);
        }

        private sealed class DuskDeferredRoutineRunner : MonoBehaviour
        {
            private IEnumerator routine;

            internal void Run(IEnumerator value)
            {
                routine = value;
                StartCoroutine(Execute());
            }

            private IEnumerator Execute()
            {
                yield return routine;
                Destroy(gameObject);
            }
        }
    }

    /// <summary>Keeps the active URP asset in the project-wide SDR presentation range.</summary>
    internal static class DuskHdrBrightness
    {
        internal static bool DisableHdr()
        {
            UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset asset =
                DuskGraphicsSettings.ActiveUrpAsset;
            if (asset == null) return false;
            asset.supportsHDR = false;
            return !asset.supportsHDR;
        }
    }
}


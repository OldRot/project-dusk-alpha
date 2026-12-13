using System.Collections.Generic;
using DuskCore.Runtime;
using DuskFeatures.World;
using DuskInfrastructure.Runtime;
using DuskPresentation.Menus;
using Mirror;
using UnityEngine;

namespace DuskPresentation
{
    /// <summary>
    /// Samples deterministic runtime counters once per second and reports budget
    /// violations without changing gameplay state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DuskPerformanceDiagnostics : MonoBehaviour
    {
        public DuskNextRuntime runtime;
        public float sampleIntervalSeconds = 1f;
        public DuskPerformanceSample LastSample { get; private set; }
        public DuskPerformanceBudgetResult LastResult { get; private set; }
        public int SampleCount { get; private set; }
        public int WarningCount { get; private set; }

        private readonly HashSet<string> activeViolations = new HashSet<string>();
        private float nextSampleTime;
        private uint previousCombatRequestCount;
        private int previousHudRefreshCount;
        private float previousSampleTime;
        private bool hasPreviousCounters;

        private void Awake()
        {
            nextSampleTime = Time.unscaledTime + Mathf.Max(.1f, sampleIntervalSeconds);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextSampleTime) return;
            nextSampleTime = Time.unscaledTime + Mathf.Max(.1f, sampleIntervalSeconds);
            CaptureNow();
        }

        /// <summary>Captures one sample immediately for tests and diagnostics tools.</summary>
        public DuskPerformanceBudgetResult CaptureNow()
        {
            if (runtime == null) runtime = FindAnyObjectByType<DuskNextRuntime>();
            DuskWorldRenderer renderer = runtime != null ? runtime.CurrentWorldRenderer : null;
            int streamedChunks = renderer != null ? renderer.StreamedChunkCount : 0;
            int activeMaterials = renderer != null ? renderer.GeneratedMaterialCount : 0;
            int propRenderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude,
                FindObjectsSortMode.None).Length;
            int activeAiAgents = 0;
            if (runtime != null && (!NetworkClient.active || NetworkServer.active))
            {
                ZombieAI[] agents = FindObjectsByType<ZombieAI>(FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);
                for (int i = 0; i < agents.Length; i++)
                    if (agents[i].isActiveAndEnabled) activeAiAgents++;
            }

            int audioVoices = 0;
            AudioSource[] sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            for (int i = 0; i < sources.Length; i++)
                if (sources[i].isPlaying) audioVoices++;

            uint absoluteCombatRequests = runtime != null ? runtime.CombatRequestCount : 0u;
            int absoluteHudRefreshes = 0;
            DuskNextHud hud = FindAnyObjectByType<DuskNextHud>();
            if (hud != null) absoluteHudRefreshes = hud.RefreshCount;
            float now = Time.unscaledTime;
            float sampleWindow = hasPreviousCounters ? Mathf.Max(0f, now - previousSampleTime) : 0f;
            int combatRequests = 0;
            int hudRefreshes = 0;
            if (hasPreviousCounters && sampleWindow > 0f)
            {
                long combatDelta = unchecked((long)absoluteCombatRequests - previousCombatRequestCount);
                long hudDelta = (long)absoluteHudRefreshes - previousHudRefreshCount;
                combatRequests = DuskPerformanceBudget.CalculatePerSecondRate(combatDelta, sampleWindow);
                hudRefreshes = DuskPerformanceBudget.CalculatePerSecondRate(hudDelta, sampleWindow);
            }
            previousCombatRequestCount = absoluteCombatRequests;
            previousHudRefreshCount = absoluteHudRefreshes;
            previousSampleTime = now;
            hasPreviousCounters = true;

            LastSample = new DuskPerformanceSample(streamedChunks, activeMaterials, propRenderers,
                activeAiAgents, audioVoices, combatRequests, hudRefreshes, sampleWindow);
            LastResult = DuskPerformanceBudget.Evaluate(LastSample);
            SampleCount++;

            if (!LastResult.IsWithinBudget)
            {
                if (activeViolations.Add(LastResult.ViolationCode))
                {
                    WarningCount++;
                    Debug.LogWarning("[DuskNext Performance] Budget exceeded: " + LastResult.ViolationCode +
                        " sample=" + LastSample.StreamedChunks + "/" + LastSample.ActiveMaterials + "/" +
                        LastSample.PropRenderers + "/" + LastSample.ActiveAiAgents + "/" +
                        LastSample.AudioVoices + "/" + LastSample.CombatRequests + "/" +
                        LastSample.HudRefreshes);
                }
            }
            else
            {
                activeViolations.Clear();
            }
            return LastResult;
        }
    }
}

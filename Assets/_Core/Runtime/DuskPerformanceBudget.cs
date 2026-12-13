using System;

namespace DuskCore.Runtime
{
    /// <summary>One deterministic runtime performance sample.</summary>
    public readonly struct DuskPerformanceSample
    {
        public int StreamedChunks { get; }
        public int ActiveMaterials { get; }
        public int PropRenderers { get; }
        public int ActiveAiAgents { get; }
        public int AudioVoices { get; }
        public int CombatRequests { get; }
        public int HudRefreshes { get; }
        public float SampleWindowSeconds { get; }

        public DuskPerformanceSample(int streamedChunks, int activeMaterials, int propRenderers,
            int activeAiAgents, int audioVoices, int combatRequests, int hudRefreshes,
            float sampleWindowSeconds = 1f)
        {
            StreamedChunks = streamedChunks;
            ActiveMaterials = activeMaterials;
            PropRenderers = propRenderers;
            ActiveAiAgents = activeAiAgents;
            AudioVoices = audioVoices;
            CombatRequests = combatRequests;
            HudRefreshes = hudRefreshes;
            SampleWindowSeconds = float.IsNaN(sampleWindowSeconds) || float.IsInfinity(sampleWindowSeconds)
                ? 0f : System.Math.Max(0f, sampleWindowSeconds);
        }
    }

    /// <summary>Immutable result of evaluating one sample against the project budgets.</summary>
    public readonly struct DuskPerformanceBudgetResult
    {
        public bool ChunksWithinBudget { get; }
        public bool MaterialsWithinBudget { get; }
        public bool PropsWithinBudget { get; }
        public bool AiWithinBudget { get; }
        public bool AudioWithinBudget { get; }
        public bool CombatWithinBudget { get; }
        public bool HudWithinBudget { get; }
        public bool IsWithinBudget => ChunksWithinBudget && MaterialsWithinBudget &&
            PropsWithinBudget && AiWithinBudget && AudioWithinBudget && CombatWithinBudget &&
            HudWithinBudget;
        public string ViolationCode { get; }

        public DuskPerformanceBudgetResult(bool chunksWithinBudget, bool materialsWithinBudget,
            bool propsWithinBudget, bool aiWithinBudget, bool audioWithinBudget,
            bool combatWithinBudget, bool hudWithinBudget, string violationCode)
        {
            ChunksWithinBudget = chunksWithinBudget;
            MaterialsWithinBudget = materialsWithinBudget;
            PropsWithinBudget = propsWithinBudget;
            AiWithinBudget = aiWithinBudget;
            AudioWithinBudget = audioWithinBudget;
            CombatWithinBudget = combatWithinBudget;
            HudWithinBudget = hudWithinBudget;
            ViolationCode = violationCode ?? string.Empty;
        }
    }

    /// <summary>Deterministic world, AI, audio, combat, and HUD performance limits.</summary>
    public static class DuskPerformanceBudget
    {
        public const int MaximumStreamedChunks = 121;
        public const int MaximumActiveMaterials = 16;
        public const int MaximumPropRenderers = 2048;
        public const int MaximumActiveAiAgents = 64;
        public const int MaximumAudioVoices = 32;
        public const int MaximumCombatRequestsPerSecond = 64;
        public const int MaximumHudRefreshesPerSecond = 12;

        /// <summary>
        /// Converts an absolute counter delta into a conservative per-second rate.
        /// Invalid windows and negative deltas are sanitized to zero; overflow is
        /// clamped so a bad counter can never wrap into a healthy-looking value.
        /// </summary>
        public static int CalculatePerSecondRate(long delta, float elapsedSeconds)
        {
            if (delta <= 0L || elapsedSeconds <= 0f || float.IsNaN(elapsedSeconds) ||
                float.IsInfinity(elapsedSeconds)) return 0;
            double rate = delta / (double)elapsedSeconds;
            if (rate >= int.MaxValue) return int.MaxValue;
            return (int)System.Math.Ceiling(rate);
        }

        public static DuskPerformanceBudgetResult Evaluate(DuskPerformanceSample sample)
        {
            bool chunks = sample.StreamedChunks >= 0 && sample.StreamedChunks <= MaximumStreamedChunks;
            bool materials = sample.ActiveMaterials >= 0 && sample.ActiveMaterials <= MaximumActiveMaterials;
            bool props = sample.PropRenderers >= 0 && sample.PropRenderers <= MaximumPropRenderers;
            bool ai = sample.ActiveAiAgents >= 0 && sample.ActiveAiAgents <= MaximumActiveAiAgents;
            bool audio = sample.AudioVoices >= 0 && sample.AudioVoices <= MaximumAudioVoices;
            bool combat = sample.CombatRequests >= 0 && sample.CombatRequests <= MaximumCombatRequestsPerSecond;
            bool hud = sample.HudRefreshes >= 0 && sample.HudRefreshes <= MaximumHudRefreshesPerSecond;

            string code = string.Empty;
            if (!chunks) code = "chunks";
            else if (!materials) code = "materials";
            else if (!props) code = "props";
            else if (!ai) code = "ai";
            else if (!audio) code = "audio";
            else if (!combat) code = "combat";
            else if (!hud) code = "hud";
            return new DuskPerformanceBudgetResult(chunks, materials, props, ai, audio, combat, hud, code);
        }
    }
}

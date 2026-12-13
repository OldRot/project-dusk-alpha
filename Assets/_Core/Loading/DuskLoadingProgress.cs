using System;

namespace DuskCore.Loading
{
    /// <summary>
    /// Step-counted loading progress. The percentage depends only on how many
    /// deterministic work steps are finished, never on elapsed time, so the same
    /// world always shows the same percentage at the same step.
    /// </summary>
    public sealed class DuskLoadingProgress
    {
        public string Phase { get; private set; } = string.Empty;
        public int TotalSteps { get; private set; }
        public int CompletedSteps { get; private set; }
        public bool IsComplete => TotalSteps > 0 && CompletedSteps >= TotalSteps;

        /// <summary>Floored, so it reads 100 only once every step is done.</summary>
        public int Percent => TotalSteps <= 0 ? 0 : CompletedSteps * 100 / TotalSteps;

        /// <summary>Clears the run. Afterwards there is no known step count and the percentage is 0.</summary>
        public void Reset()
        {
            Phase = string.Empty;
            TotalSteps = 0;
            CompletedSteps = 0;
        }

        /// <summary>Sets the phase label. Returns true when it changed.</summary>
        public bool SetPhase(string phase)
        {
            string value = phase ?? string.Empty;
            if (Phase == value) return false;
            Phase = value;
            return true;
        }

        /// <summary>Reports finished and known steps. Returns true when either count changed.</summary>
        public bool Set(int completedSteps, int totalSteps)
        {
            int completed = System.Math.Clamp(completedSteps, 0, System.Math.Max(0, totalSteps));
            int total = System.Math.Max(0, totalSteps);
            if (completed == CompletedSteps && total == TotalSteps) return false;
            CompletedSteps = completed;
            TotalSteps = total;
            return true;
        }

        /// <summary>Marks every known step as done. Returns true when that changed the state.</summary>
        public bool Complete()
        {
            if (IsComplete) return false;
            CompletedSteps = TotalSteps;
            return true;
        }
    }
}

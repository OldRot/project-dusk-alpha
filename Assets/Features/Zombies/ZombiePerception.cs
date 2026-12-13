using UnityEngine;

namespace DuskFeatures
{
    public enum ZombieAwarenessState
    {
        Unaware = 0,
        Suspicious = 1,
        Searching = 2,
        Engaged = 3
    }

    /// <summary>
    /// Fixed-rate perception scheduler. Sensor updates are evaluated at 10 Hz and
    /// remain independent from the AI decision cadence.
    /// </summary>
    public sealed class ZombiePerceptionClock
    {
        public const float IntervalSeconds = .1f;
        public const int MaximumUpdatesPerAdvance = 5;

        private float accumulator;

        public float AccumulatedSeconds => accumulator;

        public int Advance(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return 0;
            accumulator += Mathf.Clamp(deltaTime, 0f, .5f);

            int updates = 0;
            while (accumulator >= IntervalSeconds && updates < MaximumUpdatesPerAdvance)
            {
                accumulator -= IntervalSeconds;
                updates++;
            }

            // Drop excess backlog after a long stall instead of creating a burst of
            // stale observations when the server resumes.
            if (updates == MaximumUpdatesPerAdvance && accumulator >= IntervalSeconds)
                accumulator %= IntervalSeconds;
            return updates;
        }

        public void Reset()
        {
            accumulator = 0f;
        }
    }

    public readonly struct ZombiePerceptionObservation
    {
        public bool Visible { get; }
        public bool Audible { get; }
        public float Distance { get; }
        public Vector3 LastKnownPosition { get; }
        public bool HasLastKnownPosition { get; }

        public ZombiePerceptionObservation(bool visible, bool audible, float distance,
            Vector3 lastKnownPosition, bool hasLastKnownPosition)
        {
            Visible = visible;
            Audible = audible;
            Distance = Mathf.Max(0f, distance);
            LastKnownPosition = lastKnownPosition;
            HasLastKnownPosition = hasLastKnownPosition;
        }
    }

    /// <summary>Deterministic awareness, reaction delay, hysteresis, and last-known-position state.</summary>
    public sealed class ZombiePerceptionState
    {
        public const float EngageThreshold = .45f;
        public const float ReleaseThreshold = .18f;
        public const float SuspiciousThreshold = .20f;
        public const float ReactionDelaySeconds = .45f;
        public const float SearchMemorySeconds = 6f;

        public float Awareness { get; private set; }
        public float ReactionRemaining { get; private set; }
        public float SearchMemoryRemaining { get; private set; }
        private bool reactionStarted;
        public Vector3 LastKnownPosition { get; private set; }
        public bool HasLastKnownPosition { get; private set; }
        public ZombieAwarenessState State { get; private set; } = ZombieAwarenessState.Unaware;

        public ZombieAwarenessState Evaluate(ZombiePerceptionObservation observation, float deltaTime)
        {
            float dt = Mathf.Clamp(deltaTime, 0f, 1f);
            if (observation.Visible)
            {
                SearchMemoryRemaining = SearchMemorySeconds;
                Awareness = Mathf.Clamp01(Awareness + dt * .78f);
                if (State == ZombieAwarenessState.Engaged)
                {
                    ReactionRemaining = 0f;
                    reactionStarted = false;
                }
                else
                {
                    if (!reactionStarted)
                    {
                        reactionStarted = true;
                        ReactionRemaining = ReactionDelaySeconds;
                    }
                    ReactionRemaining = Mathf.Max(0f, ReactionRemaining - dt);
                }
            }
            else if (observation.Audible)
            {
                SearchMemoryRemaining = SearchMemorySeconds;
                Awareness = Mathf.Clamp01(Awareness + dt * .34f);
                if (State == ZombieAwarenessState.Engaged)
                {
                    ReactionRemaining = 0f;
                    reactionStarted = false;
                }
                else
                {
                    if (!reactionStarted)
                    {
                        reactionStarted = true;
                        ReactionRemaining = ReactionDelaySeconds * .7f;
                    }
                    ReactionRemaining = Mathf.Max(0f, ReactionRemaining - dt);
                }
            }
            else
            {
                Awareness = Mathf.Clamp01(Awareness - dt * .16f);
                ReactionRemaining = Mathf.Max(0f, ReactionRemaining - dt);
                SearchMemoryRemaining = Mathf.Max(0f, SearchMemoryRemaining - dt);
                if (ReactionRemaining <= 0f) reactionStarted = false;
                if (SearchMemoryRemaining <= 0f) HasLastKnownPosition = false;
            }

            if (observation.Visible || observation.Audible)
            {
                LastKnownPosition = observation.LastKnownPosition;
                HasLastKnownPosition = true;
            }

            if (State == ZombieAwarenessState.Engaged)
            {
                if (Awareness < ReleaseThreshold)
                {
                    // Search memory is measured from the last observed or heard
                    // target, not from the moment hysteresis releases the target.
                    // Resetting it here would keep a lost objective alive forever.
                    State = ZombieAwarenessState.Searching;
                }
            }
            else if (Awareness >= EngageThreshold && ReactionRemaining <= 0f)
            {
                State = ZombieAwarenessState.Engaged;
            }
            else if (State == ZombieAwarenessState.Searching)
            {
                // A lost target remains a bounded search objective even after its
                // awareness score decays through the release hysteresis band.
                // The objective expires when its original memory window closes.
                if (!HasLastKnownPosition || SearchMemoryRemaining <= 0f)
                    State = ZombieAwarenessState.Unaware;
            }
            else if (Awareness >= SuspiciousThreshold)
            {
                State = ZombieAwarenessState.Searching;
            }
            else
            {
                State = ZombieAwarenessState.Unaware;
            }

            if (State == ZombieAwarenessState.Unaware)
            {
                HasLastKnownPosition = false;
                SearchMemoryRemaining = 0f;
            }
            return State;
        }

        public void ForceSearch(Vector3 position)
        {
            LastKnownPosition = position;
            HasLastKnownPosition = true;
            SearchMemoryRemaining = SearchMemorySeconds;
            if (State != ZombieAwarenessState.Engaged) State = ZombieAwarenessState.Searching;
        }
    }
}

using System;
using System.Collections.Generic;
using DuskCore.Types;

namespace DuskInfrastructure.Networking
{
    public enum DuskNetworkRequestDecision
    {
        Accepted,
        InvalidAction,
        InvalidSequence,
        InvalidPayload,
        RateLimited
    }

    /// <summary>
    /// Per-connection validation for untrusted Mirror messages. It rejects replayed
    /// sequences, malformed movement payloads and action floods before any game
    /// state is changed.
    /// </summary>
    public sealed class DuskNetworkRequestGuard
    {
        public const int MaximumActionsPerWindow = 8;
        public const int MaximumInputsPerWindow = 180;
        public const int MaximumWeaponRequestsPerWindow = 15;
        public const float RequestWindowSeconds = 1f;
        public const float MaximumMovementMagnitude = 1.05f;
        public const float MaximumAbsoluteYaw = 100000f;

        private sealed class ConnectionState
        {
            public uint LastActionSequence;
            public uint LastInputSequence;
            public uint LastWeaponSequence;
            public readonly Queue<float> ActionTimes = new Queue<float>();
            public readonly Queue<float> InputTimes = new Queue<float>();
            public readonly Queue<float> WeaponTimes = new Queue<float>();
        }

        private readonly Dictionary<uint, ConnectionState> connections = new Dictionary<uint, ConnectionState>();

        public DuskNetworkRequestDecision TryAcceptAction(uint connectionId, uint sequence, int actionKind, float now)
        {
            if (!IsFinite(now)) return DuskNetworkRequestDecision.InvalidPayload;
            if (!Enum.IsDefined(typeof(DuskSurvivalActionKind), actionKind))
                return DuskNetworkRequestDecision.InvalidAction;

            ConnectionState state = GetOrCreate(connectionId);
            if (!TryAcceptSequence(ref state.LastActionSequence, sequence))
                return DuskNetworkRequestDecision.InvalidSequence;
            if (!TryConsumeRate(state.ActionTimes, now, MaximumActionsPerWindow))
                return DuskNetworkRequestDecision.RateLimited;
            return DuskNetworkRequestDecision.Accepted;
        }

        public DuskNetworkRequestDecision TryAcceptInput(uint connectionId, DuskInputMessage input, float now)
        {
            if (!IsFinite(now) || !IsValidInput(input))
                return DuskNetworkRequestDecision.InvalidPayload;

            ConnectionState state = GetOrCreate(connectionId);
            if (!TryAcceptSequence(ref state.LastInputSequence, input.Sequence))
                return DuskNetworkRequestDecision.InvalidSequence;
            if (!TryConsumeRate(state.InputTimes, now, MaximumInputsPerWindow))
                return DuskNetworkRequestDecision.RateLimited;
            return DuskNetworkRequestDecision.Accepted;
        }

        public DuskNetworkRequestDecision TryAcceptWeapon(uint connectionId, uint sequence, int commandKind, float now)
        {
            if (!IsFinite(now)) return DuskNetworkRequestDecision.InvalidPayload;
            if (commandKind != 1 && commandKind != 2) return DuskNetworkRequestDecision.InvalidAction;
            ConnectionState state = GetOrCreate(connectionId);
            if (!TryAcceptSequence(ref state.LastWeaponSequence, sequence))
                return DuskNetworkRequestDecision.InvalidSequence;
            if (!TryConsumeRate(state.WeaponTimes, now, MaximumWeaponRequestsPerWindow))
                return DuskNetworkRequestDecision.RateLimited;
            return DuskNetworkRequestDecision.Accepted;
        }

        public void RemoveConnection(uint connectionId) => connections.Remove(connectionId);

        public void Reset() => connections.Clear();

        private ConnectionState GetOrCreate(uint connectionId)
        {
            if (!connections.TryGetValue(connectionId, out ConnectionState state))
            {
                state = new ConnectionState();
                connections.Add(connectionId, state);
            }
            return state;
        }

        private static bool TryAcceptSequence(ref uint lastSequence, uint sequence)
        {
            if (sequence == 0 || sequence <= lastSequence) return false;
            lastSequence = sequence;
            return true;
        }

        private static bool TryConsumeRate(Queue<float> timestamps, float now, int maximum)
        {
            float cutoff = now - RequestWindowSeconds;
            while (timestamps.Count > 0 && timestamps.Peek() <= cutoff) timestamps.Dequeue();
            if (timestamps.Count >= maximum) return false;
            timestamps.Enqueue(now);
            return true;
        }

        private static bool IsValidInput(DuskInputMessage input)
        {
            if (!IsFinite(input.MoveX) || !IsFinite(input.MoveZ) || !IsFinite(input.Sprint) || !IsFinite(input.Yaw))
                return false;
            if (input.Sprint < 0f || input.Sprint > 1f) return false;
            if (Math.Abs(input.Yaw) > MaximumAbsoluteYaw) return false;
            double magnitude = Math.Sqrt((double)input.MoveX * input.MoveX + (double)input.MoveZ * input.MoveZ);
            return magnitude <= MaximumMovementMagnitude;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

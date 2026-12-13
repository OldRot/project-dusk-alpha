using System;
using DuskCore.Math;

namespace DuskCore.Events
{
    public enum DuskEventType
    {
        WeatherChanged,
        DayStarted,
        ResourceHarvested,
        ItemCrafted,
        StructureBuilt,
        ThreatChanged,
        PlayerDied,
        AnomalyStarted,
        AnomalyEnded,
        Notice
    }

    public readonly struct DuskEvent
    {
        public readonly DuskEventType Type;
        public readonly string Key;
        public readonly float Value;
        public readonly Vector2Like Position;

        public DuskEvent(DuskEventType type, string key = "", float value = 0f, Vector2Like position = default)
        {
            Type = type; Key = key ?? string.Empty; Value = value; Position = position;
        }
    }

    public sealed class DuskEventQueue
    {
        private readonly System.Collections.Generic.Queue<DuskEvent> events = new System.Collections.Generic.Queue<DuskEvent>();
        public int Count => events.Count;
        public void Publish(DuskEvent value) => events.Enqueue(value);
        public bool TryDequeue(out DuskEvent value) => events.TryDequeue(out value);
        public void Clear() => events.Clear();
    }
}

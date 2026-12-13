using System;
using Mirror;
using DuskCore.Types;
using DuskCore.Events;
using UnityEngine;

namespace DuskInfrastructure.Networking
{
    [Serializable]
    public struct DuskInputMessage : NetworkMessage
    {
        public float MoveX;
        public float MoveZ;
        public float Sprint;
        public float Yaw;
        public uint Sequence;
    }

    [Serializable]
    public struct DuskPlayerStateMessage : NetworkMessage
    {
        public uint ConnectionId;
        public float Health;
        public float Hunger;
        public float Thirst;
        public float Stamina;
        public float Fatigue;
        public float Temperature;
        public float Radiation;
        public float Morale;
    }

    [Serializable]
    public struct DuskWorldStateMessage : NetworkMessage
    {
        public uint Seed;
        public int Day;
        public float Minute;
        public int WeatherKind;
        public float Temperature;
        public float Humidity;
        public float Pressure;
        public float Wind;
        public float WindDirection;
        public float Cloudiness;
        public float Precipitation;
        public float Visibility;
        public float Wetness;
        public float Radiation;
    }

    /// <summary>Client request. It deliberately carries no mutable state.</summary>
    [Serializable]
    public struct DuskSurvivalActionMessage : NetworkMessage
    {
        public int Kind;
        public uint Sequence;
    }

    /// <summary>Client weapon intent. It contains no damage, hit, ammunition, or position claim.</summary>
    [Serializable]
    public struct DuskWeaponRequestMessage : NetworkMessage
    {
        public int Kind;
        public uint Sequence;
        public float AimYaw;
        public float AimPitch;
        public bool IsAiming;
    }

    /// <summary>Host-authoritative weapon state and shot result for the owning client.</summary>
    [Serializable]
    public struct DuskWeaponResultMessage : NetworkMessage
    {
        public uint Sequence;
        public bool Accepted;
        public bool Hit;
        public int Magazine;
        public int Reserve;
        public float Damage;
        public float ReloadRemaining;
    }

    /// <summary>Host-authoritative inventory snapshot for one player.</summary>
    [Serializable]
    public struct DuskInventoryStateMessage : NetworkMessage
    {
        public DuskInventoryEntry[] Entries;
    }

    /// <summary>Session-global campfire snapshot sent by the host.</summary>
    [Serializable]
    public struct DuskCampfireStateMessage : NetworkMessage
    {
        public DuskCampfireState[] Campfires;
    }

    /// <summary>Host-authoritative threat context for the local HUD.</summary>
    [Serializable]
    public struct DuskThreatStateMessage : NetworkMessage
    {
        public int Engaged;
        public int Searching;
    }

    public static class DuskNextNetworkProtocol
    {
        // Mirror's reliable channel is 0. Channel 1 is unreliable and must not
        // be used for authoritative inventory, vitals, or survival requests.
        public const int ReliableChannel = Channels.Reliable;
        public const int MaximumInventoryEntries = 32;
        public const int MaximumCampfires = 32;
        public const int MaximumThreatCount = 64;
        public const int MaximumInventoryAmount = 9999;
        private static bool serializersRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSerializers()
        {
            EnsureRegistered();
        }

        public static void EnsureRegistered()
        {
            if (serializersRegistered) return;
            serializersRegistered = true;
            Writer<DuskInputMessage>.write = (writer, value) =>
            {
                writer.WriteFloat(value.MoveX); writer.WriteFloat(value.MoveZ); writer.WriteFloat(value.Sprint);
                writer.WriteFloat(value.Yaw); writer.WriteUInt(value.Sequence);
            };
            Reader<DuskInputMessage>.read = reader => new DuskInputMessage
            {
                MoveX = reader.ReadFloat(), MoveZ = reader.ReadFloat(), Sprint = reader.ReadFloat(),
                Yaw = reader.ReadFloat(), Sequence = reader.ReadUInt()
            };
            Writer<DuskPlayerStateMessage>.write = (writer, value) =>
            {
                if (!IsValidPlayerState(value))
                    throw new FormatException("Invalid player vitals state");
                writer.WriteUInt(value.ConnectionId); writer.WriteFloat(value.Health); writer.WriteFloat(value.Hunger);
                writer.WriteFloat(value.Thirst); writer.WriteFloat(value.Stamina); writer.WriteFloat(value.Fatigue); writer.WriteFloat(value.Temperature);
                writer.WriteFloat(value.Radiation); writer.WriteFloat(value.Morale);
            };
            Reader<DuskPlayerStateMessage>.read = reader =>
            {
                var message = new DuskPlayerStateMessage
                {
                    ConnectionId = reader.ReadUInt(), Health = reader.ReadFloat(), Hunger = reader.ReadFloat(),
                    Thirst = reader.ReadFloat(), Stamina = reader.ReadFloat(), Fatigue = reader.ReadFloat(), Temperature = reader.ReadFloat(),
                    Radiation = reader.ReadFloat(), Morale = reader.ReadFloat()
                };
                if (!IsValidPlayerState(message))
                    throw new FormatException("Invalid player vitals state");
                return message;
            };
            Writer<DuskWorldStateMessage>.write = (writer, value) => WriteWorld(writer, value);
            Reader<DuskWorldStateMessage>.read = reader => ReadWorld(reader);
            Writer<DuskSurvivalActionMessage>.write = (writer, value) =>
            {
                writer.WriteInt(value.Kind);
                writer.WriteUInt(value.Sequence);
            };
            Reader<DuskSurvivalActionMessage>.read = reader => new DuskSurvivalActionMessage
            {
                Kind = reader.ReadInt(),
                Sequence = reader.ReadUInt()
            };
            Writer<DuskWeaponRequestMessage>.write = (writer, value) =>
            {
                writer.WriteInt(value.Kind);
                writer.WriteUInt(value.Sequence);
                writer.WriteFloat(value.AimYaw);
                writer.WriteFloat(value.AimPitch);
                writer.WriteBool(value.IsAiming);
            };
            Reader<DuskWeaponRequestMessage>.read = reader => new DuskWeaponRequestMessage
            {
                Kind = reader.ReadInt(),
                Sequence = reader.ReadUInt(),
                AimYaw = reader.ReadFloat(),
                AimPitch = reader.ReadFloat(),
                IsAiming = reader.ReadBool()
            };
            Writer<DuskWeaponResultMessage>.write = (writer, value) =>
            {
                if (!IsValidWeaponResult(value))
                    throw new FormatException("Invalid weapon result");
                writer.WriteUInt(value.Sequence);
                writer.WriteBool(value.Accepted);
                writer.WriteBool(value.Hit);
                writer.WriteInt(value.Magazine);
                writer.WriteInt(value.Reserve);
                writer.WriteFloat(value.Damage);
                writer.WriteFloat(value.ReloadRemaining);
            };
            Reader<DuskWeaponResultMessage>.read = reader =>
            {
                var message = new DuskWeaponResultMessage
                {
                    Sequence = reader.ReadUInt(),
                    Accepted = reader.ReadBool(),
                    Hit = reader.ReadBool(),
                    Magazine = reader.ReadInt(),
                    Reserve = reader.ReadInt(),
                    Damage = reader.ReadFloat(),
                    ReloadRemaining = reader.ReadFloat()
                };
                if (!IsValidWeaponResult(message))
                    throw new FormatException("Invalid weapon result");
                return message;
            };
            Writer<DuskInventoryStateMessage>.write = (writer, value) =>
            {
                DuskInventoryEntry[] entries = value.Entries ?? Array.Empty<DuskInventoryEntry>();
                int count = Math.Min(entries.Length, MaximumInventoryEntries);
                writer.WriteInt(count);
                for (int i = 0; i < count; i++)
                {
                    writer.WriteInt((int)entries[i].Kind);
                    writer.WriteInt(entries[i].Amount);
                }
            };
            Reader<DuskInventoryStateMessage>.read = reader =>
            {
                int count = reader.ReadInt();
                if (count < 0 || count > MaximumInventoryEntries)
                    throw new FormatException("Invalid inventory entry count: " + count);
                var entries = new DuskInventoryEntry[count];
                for (int i = 0; i < count; i++)
                {
                    var kind = (ResourceKind)reader.ReadInt();
                    int amount = reader.ReadInt();
                    if (!Enum.IsDefined(typeof(ResourceKind), kind))
                        throw new FormatException("Invalid resource kind: " + (int)kind);
                    if (amount < 0 || amount > MaximumInventoryAmount)
                        throw new FormatException("Invalid resource amount: " + amount);
                    entries[i] = new DuskInventoryEntry
                    {
                        Kind = kind,
                        Amount = amount
                    };
                }
                return new DuskInventoryStateMessage { Entries = entries };
            };
            Writer<DuskCampfireStateMessage>.write = (writer, value) =>
            {
                DuskCampfireState[] campfires = value.Campfires ?? Array.Empty<DuskCampfireState>();
                int count = Math.Min(campfires.Length, MaximumCampfires);
                writer.WriteInt(count);
                for (int i = 0; i < count; i++)
                {
                    writer.WriteFloat(campfires[i].X);
                    writer.WriteFloat(campfires[i].Y);
                    writer.WriteFloat(campfires[i].Z);
                    writer.WriteFloat(campfires[i].FuelSeconds);
                }
            };
            Reader<DuskCampfireStateMessage>.read = reader =>
            {
                int count = reader.ReadInt();
                if (count < 0 || count > MaximumCampfires)
                    throw new FormatException("Invalid campfire count: " + count);
                var campfires = new DuskCampfireState[count];
                for (int i = 0; i < count; i++)
                {
                    var campfire = new DuskCampfireState
                    {
                        X = reader.ReadFloat(),
                        Y = reader.ReadFloat(),
                        Z = reader.ReadFloat(),
                        FuelSeconds = reader.ReadFloat()
                    };
                    if (!IsFinite(campfire.X) || !IsFinite(campfire.Y) || !IsFinite(campfire.Z) ||
                        !IsFinite(campfire.FuelSeconds))
                        throw new FormatException("Invalid campfire state at index " + i);
                    campfires[i] = campfire;
                }
                return new DuskCampfireStateMessage { Campfires = campfires };
            };
            Writer<DuskThreatStateMessage>.write = (writer, value) =>
            {
                writer.WriteInt(value.Engaged);
                writer.WriteInt(value.Searching);
            };
            Reader<DuskThreatStateMessage>.read = reader => new DuskThreatStateMessage
            {
                Engaged = reader.ReadInt(),
                Searching = reader.ReadInt()
            };
        }

        public static void WriteWorld(NetworkWriter writer, DuskWorldStateMessage value)
        {
            writer.WriteUInt(value.Seed); writer.WriteInt(value.Day); writer.WriteFloat(value.Minute); writer.WriteInt(value.WeatherKind);
            writer.WriteFloat(value.Temperature); writer.WriteFloat(value.Humidity); writer.WriteFloat(value.Pressure); writer.WriteFloat(value.Wind);
            writer.WriteFloat(value.WindDirection); writer.WriteFloat(value.Cloudiness); writer.WriteFloat(value.Precipitation);
            writer.WriteFloat(value.Visibility); writer.WriteFloat(value.Wetness); writer.WriteFloat(value.Radiation);
        }

        public static bool IsValidWeaponResult(DuskWeaponResultMessage message)
        {
            if (message.Sequence == 0u || !IsFinite(message.Damage) || !IsFinite(message.ReloadRemaining))
                return false;
            if (message.Magazine < 0 || message.Magazine > DuskWeaponContract.MagazineCapacity ||
                message.Reserve < 0 || message.Reserve > DuskWeaponContract.MaximumReserveAmmunition)
                return false;
            if (message.Damage < 0f || message.Damage > DuskWeaponContract.MaximumDamage ||
                message.ReloadRemaining < 0f || message.ReloadRemaining > DuskWeaponContract.MaximumReloadSeconds)
                return false;
            return !message.Hit || message.Accepted;
        }

        public static bool IsValidPlayerState(DuskPlayerStateMessage message)
        {
            if (!IsFinite(message.Health) || !IsFinite(message.Hunger) || !IsFinite(message.Thirst) ||
                !IsFinite(message.Stamina) || !IsFinite(message.Fatigue) || !IsFinite(message.Temperature) ||
                !IsFinite(message.Radiation) || !IsFinite(message.Morale)) return false;
            return message.Health >= 0f && message.Health <= 100f &&
                message.Hunger >= 0f && message.Hunger <= 100f &&
                message.Thirst >= 0f && message.Thirst <= 100f &&
                message.Stamina >= 0f && message.Stamina <= 100f &&
                message.Fatigue >= 0f && message.Fatigue <= 100f &&
                message.Temperature >= 20f && message.Temperature <= 50f &&
                message.Radiation >= 0f && message.Radiation <= 100f &&
                message.Morale >= 0f && message.Morale <= 100f;
        }

        public static DuskWorldStateMessage ReadWorld(NetworkReader reader) => new DuskWorldStateMessage
        {
            Seed = reader.ReadUInt(), Day = reader.ReadInt(), Minute = reader.ReadFloat(), WeatherKind = reader.ReadInt(),
            Temperature = reader.ReadFloat(), Humidity = reader.ReadFloat(), Pressure = reader.ReadFloat(), Wind = reader.ReadFloat(),
            WindDirection = reader.ReadFloat(), Cloudiness = reader.ReadFloat(), Precipitation = reader.ReadFloat(),
            Visibility = reader.ReadFloat(), Wetness = reader.ReadFloat(), Radiation = reader.ReadFloat()
        };

        private static bool IsFinite(float value)
            => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}


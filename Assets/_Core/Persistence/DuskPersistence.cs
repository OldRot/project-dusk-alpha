using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DuskCore.Types;
using UnityEngine;

namespace DuskCore.Persistence
{
    /// <summary>
    /// Crash-tolerant JSON persistence for the world snapshot.
    /// The primary file is replaced atomically and the previous known-good file is
    /// retained as a recovery copy. Loading always tries the backup when the
    /// primary file is missing or damaged.
    /// </summary>
    public static class DuskPersistence
    {
        public const int CurrentSchemaVersion = 3;
        public const int MinimumSupportedSchemaVersion = 1;
        public const int MaximumInventoryEntries = 32;
        public const int MaximumCampfires = 32;
        public const float MaximumCampfireFuelSeconds = 600f;

        public static string SavePath => Path.Combine(Application.persistentDataPath, "dusk-next", "world.json");

        public static bool TrySave(DuskWorldSnapshot snapshot, out string error)
        {
            error = string.Empty;
            string temporary = SavePath + ".tmp";
            try
            {
                snapshot.SchemaVersion = CurrentSchemaVersion;
                snapshot.LastSaveUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string directory = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

                string payload = JsonUtility.ToJson(snapshot, true);
                WriteAtomically(SavePath, temporary, payload);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                TryDelete(temporary);
                Debug.LogError("[DuskNext] Save failed: " + error);
                return false;
            }
        }

        public static bool TryLoad(out DuskWorldSnapshot snapshot, out string error)
        {
            error = string.Empty;
            snapshot = default;
            var failures = new List<string>();
            string[] candidates = { SavePath, SavePath + ".bak" };

            for (int i = 0; i < candidates.Length; i++)
            {
                string path = candidates[i];
                if (!File.Exists(path)) continue;
                try
                {
                    string payload = File.ReadAllText(path);
                    if (string.IsNullOrWhiteSpace(payload))
                    {
                        failures.Add(Path.GetFileName(path) + ": boş dosya");
                        continue;
                    }

                    DuskWorldSnapshot loaded = JsonUtility.FromJson<DuskWorldSnapshot>(payload);
                    if (loaded.SchemaVersion > CurrentSchemaVersion)
                    {
                        error = "Kayıt sürümü bu build'den yeni.";
                        return false;
                    }
                    if (loaded.SchemaVersion < MinimumSupportedSchemaVersion)
                    {
                        throw new InvalidDataException("Geçersiz veya desteklenmeyen kayıt şeması: " + loaded.SchemaVersion);
                    }

                    snapshot = Normalize(loaded);
                    return true;
                }
                catch (Exception exception)
                {
                    failures.Add(Path.GetFileName(path) + ": " + exception.Message);
                }
            }

            error = failures.Count == 0
                ? "Kayıt bulunamadı."
                : "Kayıt okunamadı. " + string.Join(" | ", failures);
            return false;
        }

        private static void WriteAtomically(string destination, string temporary, string payload)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (!File.Exists(destination))
            {
                File.Move(temporary, destination);
                return;
            }

            string backup = destination + ".bak";
            try
            {
                if (File.Exists(backup)) File.Delete(backup);
                File.Replace(temporary, destination, backup);
            }
            catch (PlatformNotSupportedException)
            {
                ReplaceWithRecoverableCopy(destination, temporary, backup);
            }
            catch (IOException)
            {
                ReplaceWithRecoverableCopy(destination, temporary, backup);
            }
        }

        private static void ReplaceWithRecoverableCopy(string destination, string temporary, string backup)
        {
            // File.Replace is not available on every Unity target. Keep the old
            // primary as a backup before the final move so a failed move still
            // leaves a loadable recovery file.
            File.Copy(destination, backup, true);
            try
            {
                File.Delete(destination);
                File.Move(temporary, destination);
            }
            catch
            {
                if (!File.Exists(destination) && File.Exists(backup)) File.Copy(backup, destination, true);
                throw;
            }
        }

        private static DuskWorldSnapshot Normalize(DuskWorldSnapshot snapshot)
        {
            snapshot.SchemaVersion = CurrentSchemaVersion;
            snapshot.LastSaveUnixSeconds = System.Math.Max(0L, snapshot.LastSaveUnixSeconds);
            snapshot.Clock = NormalizeClock(snapshot.Clock);
            snapshot.Weather = NormalizeWeather(snapshot.Weather);
            snapshot.Inventory = NormalizeInventory(snapshot.Inventory);
            snapshot.Campfires = NormalizeCampfires(snapshot.Campfires);
            return snapshot;
        }

        private static DuskGameClock NormalizeClock(DuskGameClock clock)
        {
            clock.Day = System.Math.Max(1, clock.Day);
            clock.MinuteOfDay = IsFinite(clock.MinuteOfDay) ? Mathf.Repeat(clock.MinuteOfDay, 1440f) : 480f;
            clock.ElapsedSeconds = System.Math.Max(0L, clock.ElapsedSeconds);
            return clock;
        }

        private static WeatherState NormalizeWeather(WeatherState weather)
        {
            if (!Enum.IsDefined(typeof(WeatherKind), weather.Kind)) weather.Kind = WeatherKind.Clear;
            weather.TemperatureC = Mathf.Clamp(Finite(weather.TemperatureC, 12f), -80f, 65f);
            weather.Humidity = Mathf.Clamp01(Finite(weather.Humidity, .45f));
            weather.PressureHpa = Mathf.Clamp(Finite(weather.PressureHpa, 1013f), 800f, 1200f);
            weather.WindMps = Mathf.Clamp(Finite(weather.WindMps, 3f), 0f, 80f);
            weather.WindDirection = Mathf.Repeat(Finite(weather.WindDirection, 0f), 360f);
            weather.Cloudiness = Mathf.Clamp01(Finite(weather.Cloudiness, .2f));
            weather.Precipitation = Mathf.Clamp01(Finite(weather.Precipitation, 0f));
            weather.VisibilityMeters = Mathf.Clamp(Finite(weather.VisibilityMeters, 3000f), 20f, 5000f);
            weather.Wetness = Mathf.Clamp01(Finite(weather.Wetness, 0f));
            weather.Radiation = Mathf.Clamp01(Finite(weather.Radiation, 0f));
            weather.FrontProgress = Mathf.Clamp01(Finite(weather.FrontProgress, 0f));
            weather.LightningEnergy = Mathf.Clamp01(Finite(weather.LightningEnergy, 0f));
            return weather;
        }

        private static DuskInventoryEntry[] NormalizeInventory(DuskInventoryEntry[] entries)
        {
            if (entries == null) return null;
            var amounts = new Dictionary<ResourceKind, int>();
            int inspected = 0;
            for (int i = 0; i < entries.Length && inspected < MaximumInventoryEntries; i++)
            {
                DuskInventoryEntry entry = entries[i];
                if (!Enum.IsDefined(typeof(ResourceKind), entry.Kind)) continue;
                int amount = Mathf.Clamp(entry.Amount, 0, 9999);
                if (amount <= 0) continue;
                amounts[entry.Kind] = Mathf.Clamp(amounts.TryGetValue(entry.Kind, out int current) ? current + amount : amount, 0, 9999);
                inspected++;
            }

            var normalized = new List<DuskInventoryEntry>(amounts.Count);
            foreach (ResourceKind kind in Enum.GetValues(typeof(ResourceKind)))
                if (amounts.TryGetValue(kind, out int amount) && amount > 0)
                    normalized.Add(new DuskInventoryEntry { Kind = kind, Amount = amount });
            return normalized.ToArray();
        }

        private static DuskCampfireState[] NormalizeCampfires(DuskCampfireState[] states)
        {
            if (states == null) return null;
            var normalized = new List<DuskCampfireState>(System.Math.Min(states.Length, MaximumCampfires));
            for (int i = 0; i < states.Length && normalized.Count < MaximumCampfires; i++)
            {
                DuskCampfireState state = states[i];
                if (!IsFinite(state.X) || !IsFinite(state.Y) || !IsFinite(state.Z) ||
                    !IsFinite(state.FuelSeconds)) continue;
                state.FuelSeconds = Mathf.Clamp(state.FuelSeconds, 0f, MaximumCampfireFuelSeconds);
                normalized.Add(state);
            }
            return normalized.ToArray();
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static float Finite(float value, float fallback) => IsFinite(value) ? value : fallback;

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // A stale temporary file is harmless; the next save overwrites it.
            }
        }
    }
}

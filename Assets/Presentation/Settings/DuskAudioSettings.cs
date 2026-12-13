using System;
using System.Collections.Generic;
using UnityEngine;

namespace DuskPresentation.Settings
{
    /// <summary>
    /// Persistent audio preferences. The compiled game has no AudioMixer, so the
    /// master volume uses AudioListener and category volumes use AudioSource
    /// names (music/ambient/sfx) while preserving each source's base volume.
    /// </summary>
    public static class DuskAudioSettings
    {
        public const string MasterVolumeKey = "Dusk.Audio.MasterVolume";
        public const string MusicVolumeKey = "Dusk.Audio.MusicVolume";
        public const string SfxVolumeKey = "Dusk.Audio.SfxVolume";
        public const string AmbienceVolumeKey = "Dusk.Audio.AmbienceVolume";
        public const string MasterMutedKey = "Dusk.Audio.MasterMuted";
        public const string MusicMutedKey = "Dusk.Audio.MusicMuted";
        public const string SfxMutedKey = "Dusk.Audio.SfxMuted";
        public const string AmbienceMutedKey = "Dusk.Audio.AmbienceMuted";

        private static readonly Dictionary<int, float> SourceBaseVolumes = new Dictionary<int, float>();
        private static readonly Dictionary<int, bool> SourceBaseMutes = new Dictionary<int, bool>();
        private static readonly Dictionary<int, float> LastAppliedVolumes = new Dictionary<int, float>();

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
            set => SaveVolume(MasterVolumeKey, value);
        }

        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat(MusicVolumeKey, 1f);
            set => SaveVolume(MusicVolumeKey, value);
        }

        public static float SfxVolume
        {
            get => PlayerPrefs.GetFloat(SfxVolumeKey, 1f);
            set => SaveVolume(SfxVolumeKey, value);
        }

        public static float AmbienceVolume
        {
            get => PlayerPrefs.GetFloat(AmbienceVolumeKey, 1f);
            set => SaveVolume(AmbienceVolumeKey, value);
        }

        public static bool MasterMuted
        {
            get => PlayerPrefs.GetInt(MasterMutedKey, 0) != 0;
            set => SaveMute(MasterMutedKey, value);
        }

        public static bool MusicMuted
        {
            get => PlayerPrefs.GetInt(MusicMutedKey, 0) != 0;
            set => SaveMute(MusicMutedKey, value);
        }

        public static bool SfxMuted
        {
            get => PlayerPrefs.GetInt(SfxMutedKey, 0) != 0;
            set => SaveMute(SfxMutedKey, value);
        }

        public static bool AmbienceMuted
        {
            get => PlayerPrefs.GetInt(AmbienceMutedKey, 0) != 0;
            set => SaveMute(AmbienceMutedKey, value);
        }

        public static void ApplyStoredPreferences()
        {
            ApplyNow();
        }

        /// <summary>Applies the current preferences to all active audio objects.</summary>
        public static void ApplyNow()
        {
            AudioListener.volume = MasterMuted ? 0f : MasterVolume;
            AudioSource[] sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
            for (int i = 0; i < sources.Length; i++) ApplyNow(sources[i]);
        }

        /// <summary>
        /// Sets one source's unscaled base volume and applies category routing.
        /// Dynamic ambience uses this contract so changing weather intensity never
        /// bypasses or double-applies the persisted category multiplier.
        /// </summary>
        public static void ApplyNow(AudioSource source, float baseVolume)
        {
            if (source == null) return;
            float clamped = Mathf.Clamp01(baseVolume);
            source.volume = clamped;
            int id = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(source);
            SourceBaseVolumes[id] = clamped;
            if (!SourceBaseMutes.ContainsKey(id)) SourceBaseMutes[id] = source.mute;
            LastAppliedVolumes[id] = clamped;
            ApplyNow(source);
        }

        /// <summary>
        /// Applies category routing to one source without scanning the scene. This is
        /// used by continuously varying ambience so its weather level remains the
        /// source's base volume while the persisted category multiplier still applies.
        /// </summary>
        public static void ApplyNow(AudioSource source)
        {
            if (source == null) return;
            float masterVolume = MasterMuted ? 0f : MasterVolume;
            int id = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(source);
            if (!SourceBaseVolumes.ContainsKey(id))
            {
                SourceBaseVolumes[id] = source.volume;
                SourceBaseMutes[id] = source.mute;
                LastAppliedVolumes[id] = source.volume;
            }
            else
            {
                float lastApplied = LastAppliedVolumes[id];
                if (Mathf.Abs(source.volume - lastApplied) > 0.0001f)
                {
                    SourceBaseVolumes[id] = source.volume;
                    LastAppliedVolumes[id] = source.volume;
                }
            }

            AudioCategory category = Classify(source);
            float categoryVolume = category == AudioCategory.Music
                ? MusicVolume
                : category == AudioCategory.Ambience ? AmbienceVolume : SfxVolume;
            bool categoryMuted = category == AudioCategory.Music
                ? MusicMuted
                : category == AudioCategory.Ambience ? AmbienceMuted : SfxMuted;

            float listenerMultiplier = source.ignoreListenerVolume ? masterVolume : 1f;
            source.volume = SourceBaseVolumes[id] * Mathf.Clamp01(categoryVolume) * listenerMultiplier;
            LastAppliedVolumes[id] = source.volume;
            source.mute = SourceBaseMutes[id] || categoryMuted || (source.ignoreListenerVolume && MasterMuted);
        }

        private static AudioCategory Classify(AudioSource source)
        {
            string name = source.gameObject.name;
            if (source.clip != null) name += " " + source.clip.name;
            return ClassifyName(name);
        }

        /// <summary>Classifies a source or clip name using the stable category tokens.</summary>
        public static AudioCategory ClassifyName(string sourceName)
        {
            string name = (sourceName ?? string.Empty).ToLowerInvariant();
            if (ContainsAny(name, "music", "soundtrack", "bgm", "müzik", "muzik", "theme"))
                return AudioCategory.Music;
            if (ContainsAny(name, "ambient", "ambience", "atmos", "wind", "rain", "forest", "nature", "birds", "sea", "ocean"))
                return AudioCategory.Ambience;
            return AudioCategory.Sfx;
        }

        private static bool ContainsAny(string value, params string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (value.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static void SaveVolume(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            ApplyNow();
        }

        private static void SaveMute(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyNow();
        }

        public enum AudioCategory
        {
            Music,
            Sfx,
            Ambience
        }
    }
}


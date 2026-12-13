using UnityEngine;

namespace DuskPresentation.Settings
{
    /// <summary>Persistent gameplay and presentation preferences.</summary>
    public static class DuskGameSettings
    {
        public const string OpeningTimeKey = "Dusk.Game.OpeningTimeOfDay";
        public const string FieldOfViewKey = "Dusk.Game.FieldOfView";
        public const string HudVisibleKey = "Dusk.Game.HudVisible";
        public const float DefaultOpeningTimeOfDay = 0.30f;
        public const float MinimumOpeningTimeOfDay = 0.20f;
        public const float MaximumOpeningTimeOfDay = 0.30f;

        public static float OpeningTimeOfDay
        {
            get => Mathf.Clamp(
                PlayerPrefs.GetFloat(OpeningTimeKey, DefaultOpeningTimeOfDay),
                MinimumOpeningTimeOfDay,
                MaximumOpeningTimeOfDay);
            set
            {
                PlayerPrefs.SetFloat(
                    OpeningTimeKey,
                    Mathf.Clamp(value, MinimumOpeningTimeOfDay, MaximumOpeningTimeOfDay));
                PlayerPrefs.Save();
            }
        }

        public static float FieldOfView
        {
            get => PlayerPrefs.GetFloat(FieldOfViewKey, 75f);
            set
            {
                PlayerPrefs.SetFloat(FieldOfViewKey, Mathf.Clamp(value, 55f, 110f));
                PlayerPrefs.Save();
                ApplyFieldOfView();
            }
        }

        public static bool HudVisible
        {
            get => PlayerPrefs.GetInt(HudVisibleKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(HudVisibleKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static void ApplyStoredPreferences()
        {
            if (PlayerPrefs.HasKey(OpeningTimeKey))
            {
                float storedOpeningTime = PlayerPrefs.GetFloat(OpeningTimeKey, DefaultOpeningTimeOfDay);
                float safeOpeningTime = Mathf.Clamp(
                    storedOpeningTime,
                    MinimumOpeningTimeOfDay,
                    MaximumOpeningTimeOfDay);
                if (!Mathf.Approximately(storedOpeningTime, safeOpeningTime))
                {
                    PlayerPrefs.SetFloat(OpeningTimeKey, safeOpeningTime);
                    PlayerPrefs.Save();
                }
            }

            ApplyFieldOfView();
        }

        public static void ApplyFieldOfView()
        {
            float fieldOfView = FieldOfView;
            Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null) cameras[i].fieldOfView = fieldOfView;
            }
        }
    }
}


using UnityEngine;

namespace DuskPresentation.Settings
{
    /// <summary>Persistent mouse-look preferences used by the patched PlayerCamera.</summary>
    public static class DuskInputSettings
    {
        public const string HorizontalSensitivityKey = "Dusk.Input.HorizontalSensitivity";
        public const string VerticalSensitivityKey = "Dusk.Input.VerticalSensitivity";
        public const string InvertYKey = "Dusk.Input.InvertY";
        public const string SmoothingKey = "Dusk.Input.Smoothing";
        public const string LegacySensitivityKey = "Dusk.MouseSensitivity";

        private static float smoothedX;
        private static float smoothedY;

        public static float HorizontalSensitivity
        {
            get => PlayerPrefs.GetFloat(HorizontalSensitivityKey, PlayerPrefs.GetFloat(LegacySensitivityKey, 2f));
            set
            {
                PlayerPrefs.SetFloat(HorizontalSensitivityKey, Mathf.Clamp(value, 0.1f, 4f));
                PlayerPrefs.Save();
            }
        }

        public static float VerticalSensitivity
        {
            get => PlayerPrefs.GetFloat(VerticalSensitivityKey, 2f);
            set
            {
                PlayerPrefs.SetFloat(VerticalSensitivityKey, Mathf.Clamp(value, 0.1f, 4f));
                PlayerPrefs.Save();
            }
        }

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt(InvertYKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(InvertYKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static float Smoothing
        {
            get => PlayerPrefs.GetFloat(SmoothingKey, 0f);
            set
            {
                PlayerPrefs.SetFloat(SmoothingKey, Mathf.Clamp(value, 0f, 0.9f));
                PlayerPrefs.Save();
            }
        }

        public static void ApplyStoredPreferences()
        {
            ResetSmoothing();
            ApplyToPlayerCameras();
        }

        /// <summary>Applies the horizontal value to cameras that have not been IL patched.</summary>
        public static void ApplyToPlayerCameras()
        {
            Component[] components = UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Include);
            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null || component.GetType().Name != "PlayerCamera") continue;
                System.Reflection.FieldInfo field = component.GetType().GetField(
                    "mouseSensitivity",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic);
                if (field != null && field.FieldType == typeof(float))
                {
                    field.SetValue(component, HorizontalSensitivity);
                }
            }
        }

        /// <summary>Converts raw mouse axes into configured, smoothed look values.</summary>
        public static void GetLookDelta(float rawX, float rawY, out float lookX, out float lookY)
        {
            float targetX = rawX * HorizontalSensitivity;
            float targetY = rawY * VerticalSensitivity;
            if (InvertY) targetY = -targetY;

            float smoothing = Smoothing;
            if (smoothing <= 0f)
            {
                smoothedX = targetX;
                smoothedY = targetY;
            }
            else
            {
                float blend = 1f - smoothing;
                smoothedX = Mathf.Lerp(smoothedX, targetX, blend);
                smoothedY = Mathf.Lerp(smoothedY, targetY, blend);
            }

            lookX = smoothedX;
            lookY = smoothedY;
        }

        public static void ResetSmoothing()
        {
            smoothedX = 0f;
            smoothedY = 0f;
        }
    }
}


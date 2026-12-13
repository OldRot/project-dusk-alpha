using System;
using System.Reflection;
using UnityEngine;

namespace DuskFeatures.Player
{
    /// <summary>Frame-rate-independent, first-person-only camera. Mouse deltas are degrees per pixel.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskNextCameraController : MonoBehaviour
    {
        [SerializeField, Range(0.5f, 6f)] private float sensitivity = 2.4f;
        [SerializeField] private float fieldOfView = 65f;
        [SerializeField] private float minPitch = -68f;
        [SerializeField] private float maxPitch = 72f;

        private Camera viewCamera;
        private DuskFeatures.Player.DuskNextPlayerController player;
        private float pitch;
        private bool overlayWasOpen;
        private float baseFieldOfView;
        private bool subscribedToLoadingEvents;
        private float aimSensitivityScale = 1f;

        public bool IsSprinting { get; private set; }
        public float StaminaDrainPerSecond => IsSprinting ? 12f : 0f;
        public Camera Camera => viewCamera;
        public float ViewYaw => Mathf.Repeat(player != null ? player.transform.eulerAngles.y : 0f, 360f);
        public float ViewPitch => pitch;
        public float Sensitivity => sensitivity;
        public float MinPitch => minPitch;
        public float MaxPitch => maxPitch;
        /// <summary>Degrees of camera rotation per pixel of mouse movement.</summary>
        public float DegreesPerPixel => sensitivity * aimSensitivityScale;
        public string PerspectiveLabel => "1. ŞAHIS";

        private void Awake()
        {
            ResolvePlayer();
            Transform cameraTransform = transform.Find("Camera");
            if (cameraTransform == null)
            {
                var cameraObject = new GameObject("Camera");
                cameraTransform = cameraObject.transform;
                cameraTransform.SetParent(transform, false);
            }
            cameraTransform.localPosition = new Vector3(0f, 1.65f, 0f);
            cameraTransform.localRotation = Quaternion.identity;
            viewCamera = cameraTransform.GetComponent<Camera>();
            if (viewCamera == null) viewCamera = cameraTransform.gameObject.AddComponent<Camera>();
            viewCamera.tag = "MainCamera";
            viewCamera.nearClipPlane = .035f;
            viewCamera.farClipPlane = 850f;
            viewCamera.fieldOfView = fieldOfView;
            baseFieldOfView = fieldOfView;
            if (cameraTransform.GetComponent<AudioListener>() == null) cameraTransform.gameObject.AddComponent<AudioListener>();
            sensitivity = (float)(Type.GetType("DuskPresentation.Menus.DuskNextMainMenuPreferences, Presentation")?.GetMethod("LoadSensitivity")?.Invoke(null, null) ?? 2.4f);
            baseFieldOfView = (float)(Type.GetType("DuskPresentation.Menus.DuskNextMainMenuPreferences, Presentation")?.GetMethod("LoadFieldOfView")?.Invoke(null, null) ?? 65f);
            fieldOfView = baseFieldOfView;
            viewCamera.fieldOfView = baseFieldOfView;
            // Ensure cursor is locked for first-person look
            LockCursor();
            // Subscribe to runtime loading events to re-lock cursor when loading finishes.
            // Runtime.Instance may not be assigned yet if this Awake runs before DuskInfrastructure.Runtime.DuskNextRuntime.Awake;
            // LateUpdate retries the subscription on subsequent frames.
            SubscribeToRuntime();
        }

        private void Start()
        {
            // Fallback: ensure subscription even if Runtime.Instance was not ready in Awake.
            SubscribeToRuntime();
            LockCursor();
        }

        private void SubscribeToRuntime()
        {
            if (subscribedToLoadingEvents) return;
            object runtimeInstance = GetRuntimeInstance();
            if (runtimeInstance == null) return;

            EventInfo loadingFinished = runtimeInstance.GetType().GetEvent(
                "LoadingFinished", BindingFlags.Instance | BindingFlags.Public);
            if (loadingFinished == null) return;

            Action handler = (Action)Delegate.CreateDelegate(typeof(Action), this, nameof(OnLoadingFinished));
            loadingFinished.AddEventHandler(runtimeInstance, handler);
            subscribedToLoadingEvents = true;
        }

        private void OnEnable()
        {
            // Re-lock cursor when camera becomes enabled (e.g., after loading screen)
            LockCursor();
        }

        private void OnDestroy()
        {
            if (subscribedToLoadingEvents)
            {
                object runtimeInstance = GetRuntimeInstance();
                if (runtimeInstance != null)
                {
                    EventInfo loadingFinished = runtimeInstance.GetType().GetEvent(
                        "LoadingFinished", BindingFlags.Instance | BindingFlags.Public);
                    if (loadingFinished != null)
                    {
                        Action handler = (Action)Delegate.CreateDelegate(typeof(Action), this, nameof(OnLoadingFinished));
                        loadingFinished.RemoveEventHandler(runtimeInstance, handler);
                    }
                }
                subscribedToLoadingEvents = false;
            }
        }

        private void OnLoadingFinished()
        {
            // Loading screen closed - re-lock cursor for first-person look
            LockCursor();
        }

        private static object GetRuntimeInstance()
        {
            Type runtimeType = Type.GetType("DuskInfrastructure.Runtime.DuskNextRuntime, Presentation");
            if (runtimeType == null) return null;
            PropertyInfo instance = runtimeType.GetProperty(
                "Instance", BindingFlags.Static | BindingFlags.Public);
            return instance?.GetValue(null);
        }

        private static bool RuntimeIsLoading
        {
            get
            {
                Type runtimeType = Type.GetType("DuskInfrastructure.Runtime.DuskNextRuntime, Presentation");
                if (runtimeType == null) return false;
                PropertyInfo isLoading = runtimeType.GetProperty(
                    "IsLoading", BindingFlags.Static | BindingFlags.Public);
                return (bool)(isLoading?.GetValue(null) ?? false);
            }
        }

        private static bool IsOverlayOpen(string typeName)
        {
            Type t = Type.GetType(typeName);
            if (t == null) return false;
            UnityEngine.Object obj = UnityEngine.Object.FindAnyObjectByType(t);
            if (obj == null) return false;
            return t.GetProperty("IsOpen")?.GetValue(obj) as bool? ?? false;
        }

        private void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void LateUpdate()
        {
            // Retry subscription in case Runtime.Instance was not ready in Awake/Start.
            SubscribeToRuntime();

            if (!ResolvePlayer() || !player.LocalControl || !player.enabled) return;

            bool adminOpen = (bool)(Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false);
            bool inventoryOpen = IsOverlayOpen("DuskPresentation.Menus.DuskNextInventoryPanel, Presentation");
            bool mapOpen = IsOverlayOpen("DuskPresentation.Menus.DuskNextMapPanel, Presentation");
            bool overlayOpen = adminOpen || inventoryOpen || mapOpen;
            if (overlayOpen)
            {
                overlayWasOpen = true;
                if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                return;
            }

            // Restore the game cursor after an overlay closes. This transition
            // is handled before the Escape branch so the same key press cannot
            // immediately unlock the cursor again.
            if (overlayWasOpen)
            {
                overlayWasOpen = false;
                LockCursor();
                return;
            }

            // Escape toggles cursor lock
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
                Debug.Log($"[DuskNextCamera] ESC pressed - cursor lock: {Cursor.lockState}, visible: {Cursor.visible}");
            }

            // Left-click locks the cursor (Editor-friendly: click Game window to focus + lock)
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked && !RuntimeIsLoading)
            {
                LockCursor();
                Debug.Log($"[DuskNextCamera] Click-locked cursor");
            }

            // Apply mouse look while the cursor is locked. Application.isFocused is
            // deliberately not consulted: in the Editor it may be false even though
            // keyboard input and mouse deltas are still delivered to the game view.
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                float mouseX = Input.GetAxisRaw("Mouse X");
                float mouseY = Input.GetAxisRaw("Mouse Y");

                if (Mathf.Abs(mouseX) > 0.001f || Mathf.Abs(mouseY) > 0.001f)
                {
                    ApplyLook(mouseX, mouseY);
                }
                else
                {
                    // Log once per second when input appears dead, to help diagnose hardware/input settings.
                    if (Time.time - lastNoInputLog > 1f)
                    {
                        Debug.LogWarning($"[DuskNextCamera] Mouse input appears dead: rawX={mouseX:F4} rawY={mouseY:F4} lock={Cursor.lockState} focus={Application.isFocused} loading={RuntimeIsLoading}");
                        lastNoInputLog = Time.time;
                    }
                }
            }

            bool moving = Mathf.Abs(Input.GetAxisRaw("Horizontal")) + Mathf.Abs(Input.GetAxisRaw("Vertical")) > .1f;
            IsSprinting = moving && Input.GetKey(KeyCode.LeftShift);
            bool sprintFov = UnityEngine.PlayerPrefs.GetInt("DuskNext.Camera.SprintFov", 1) != 0 && UnityEngine.PlayerPrefs.GetInt("DuskNext.UI.ReducedMotion", 0) == 0;
            float targetFov = baseFieldOfView + (IsSprinting && sprintFov ? 4f : 0f);
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, targetFov, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        private float lastNoInputLog;

        private bool ResolvePlayer()
        {
            if (player == null) player = GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            return player != null;
        }

        public void SetAimSensitivityScale(float scale)
        {
            if (float.IsNaN(scale) || float.IsInfinity(scale)) return;
            aimSensitivityScale = Mathf.Clamp(scale, .35f, 1f);
        }

        public void ApplyLook(float mouseX, float mouseY)
        {
            ResolvePlayer();
            float degreesPerPixel = DegreesPerPixel;
            if (UnityEngine.PlayerPrefs.GetInt("DuskNext.Input.InvertY", 0) != 0) mouseY = -mouseY;
            float yaw = DuskLookMath.ApplyYawDelta(ViewYaw, mouseX, degreesPerPixel);
            pitch = DuskLookMath.ApplyPitchDelta(pitch, mouseY, degreesPerPixel, minPitch, maxPitch);
            if (player != null) player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (viewCamera != null) viewCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void SetViewAngles(float yaw, float viewPitch)
        {
            pitch = DuskLookMath.ApplyPitchDelta(0f, -viewPitch, 1f, minPitch, maxPitch);
            if (player != null) player.transform.rotation = Quaternion.Euler(0f, DuskLookMath.WrapYaw(yaw), 0f);
            if (viewCamera != null) viewCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    public static class DuskLookMath
    {
        public static float WrapYaw(float yaw) => Mathf.Repeat(yaw, 360f);
        public static float ApplyYawDelta(float yaw, float mouseX, float degreesPerPixel) => WrapYaw(yaw + mouseX * degreesPerPixel);
        public static float ApplyPitchDelta(float pitch, float mouseY, float degreesPerPixel, float minPitch, float maxPitch) =>
            Mathf.Clamp(pitch - mouseY * degreesPerPixel, minPitch, maxPitch);
    }
}





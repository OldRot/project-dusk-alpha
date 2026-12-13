using System;
using System.Reflection;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Runtime;
using DuskInfrastructure.Networking;
using Mirror;
using UnityEngine;

namespace DuskFeatures.Player
{
    /// <summary>Local prediction and server-validated movement adapter.</summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NetworkIdentity))]
    public sealed class DuskNextPlayerController : NetworkBehaviour
    {
        public float walkSpeed = 4.6f;
        public float sprintSpeed = 7.8f;
        public float acceleration = 26f;
        public float deceleration = 34f;
        public float airControl = 0.28f;
        public float gravity = -24f;
        public float jumpSpeed = 6.2f;
        private CharacterController controller;
        private NetworkIdentity identity;
        private DuskFeatures.Player.DuskNextCameraController viewController;
        private DuskFlashlight flashlight;
        private Vector3 velocity;
        private Vector3 serverPosition;
        private Quaternion serverRotation;
        private uint sequence;
        private float activity;
        private DuskInputMessage latestInput;
        private bool hasServerInput;
        private float serverMovementScale = 1f;
        private IDuskGameplayRuntime gameplayRuntime;

        public bool LocalControl => (!NetworkClient.active && !NetworkServer.active) ||
            (identity != null && identity.isLocalPlayer);
        public float Activity => activity;
        public float CurrentSpeed => new Vector2(velocity.x, velocity.z).magnitude;
        public float AuthoritativeSprint => hasServerInput ? latestInput.Sprint : 0f;
        public float AuthoritativeMovementScale => hasServerInput ? serverMovementScale : 1f;
        public DuskFlashlight Flashlight => flashlight;
        // Weapon removed - only flashlight remains

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            identity = GetComponent<NetworkIdentity>();
            viewController = GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            gameplayRuntime = FindGameplayRuntime();
            flashlight = DuskFlashlight.Attach(this);
            controller.radius = Mathf.Max(.25f, controller.radius);
            controller.center = new Vector3(0f, controller.height * .5f, 0f);
            controller.slopeLimit = 52f;
            controller.stepOffset = .32f;
            controller.skinWidth = .03f;
            serverPosition = transform.position;
            serverRotation = transform.rotation;
        }

        private void Start()
        {
            if (viewController == null) viewController = GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            if (gameplayRuntime == null) gameplayRuntime = FindGameplayRuntime();
        }

        public override void OnStartLocalPlayer()
        {
            serverPosition = transform.position; serverRotation = transform.rotation;
            // Weapon removed - only flashlight remains
            Transform camera = transform.Find("Camera");
            if (camera != null) camera.gameObject.SetActive(true);
        }

        private void Update()
        {
            // While the world streams behind the loading screen or any full-screen
            // overlay is open, pause movement and player hotkeys.
            if (!LocalControl || RuntimeIsLoading ||
                (bool)(Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false) ||
                IsGameplayOverlayOpen()) return;
            if (Input.GetKeyDown(KeyCode.L)) flashlight.Toggle();
            float x = Input.GetAxisRaw("Horizontal");
            float z = Input.GetAxisRaw("Vertical");
            float sprintIntent = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 1f : 0f;
            float jump = Input.GetKeyDown(KeyCode.Space) ? 1f : 0f;

            float viewYaw = viewController != null ? viewController.ViewYaw : transform.eulerAngles.y;
            Quaternion viewRotation = Quaternion.Euler(0f, viewYaw, 0f);
            Vector3 direction = viewRotation * new Vector3(x, 0f, z);
            direction = Vector3.ClampMagnitude(direction, 1f);

            // The body faces the look direction immediately. The camera is already the
            // authoritative yaw source, so copying Camera.main rotation causes lag/skating.
            transform.rotation = viewRotation;

            DuskPlayerState authoritativeState = GetAuthoritativePlayerState();
            bool moving = direction.sqrMagnitude > .001f;
            float sprint = DuskMovementRules.EffectiveSprint(authoritativeState, sprintIntent, moving);
            float movementScale = DuskMovementRules.SpeedMultiplier(authoritativeState);
            Vector3 desiredVelocity = direction * Mathf.Lerp(walkSpeed, sprintSpeed, sprint) * movementScale;
            Vector3 currentHorizontal = new Vector3(velocity.x, 0f, velocity.z);
            float rate = direction.sqrMagnitude > .001f ? acceleration : deceleration;
            if (!controller.isGrounded) rate *= airControl;
            Vector3 nextHorizontal = Vector3.MoveTowards(currentHorizontal, desiredVelocity, rate * Time.deltaTime);
            velocity.x = nextHorizontal.x;
            velocity.z = nextHorizontal.z;

            if (controller.isGrounded)
            {
                if (velocity.y < 0f) velocity.y = -2f;
                if (jump > .5f) velocity.y = jumpSpeed;
            }
            velocity.y += gravity * Time.deltaTime;
            controller.Move(velocity * Time.deltaTime);
            activity = direction.sqrMagnitude * Mathf.Lerp(.55f, 1f, sprint);
            if (NetworkClient.active && NetworkClient.connection != null && LocalControl)
            {
                sequence++;
                NetworkClient.connection.Send(new DuskInputMessage { MoveX = x, MoveZ = z, Sprint = sprintIntent, Yaw = viewYaw, Sequence = sequence }, DuskInfrastructure.Networking.DuskNextNetworkProtocol.ReliableChannel);
            }
        }

        private static bool IsGameplayOverlayOpen() => DuskCore.Runtime.DuskOverlayState.AnyGameplayOverlayOpen;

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

        [Server]
        public void ApplyInput(DuskInputMessage input)
        {
            ApplyInput(input, 1f);
        }

        public void ApplyInput(DuskInputMessage input, float movementScale)
        {
            if (!IsFinite(input.MoveX) || !IsFinite(input.MoveZ) || !IsFinite(input.Sprint) || !IsFinite(input.Yaw)) return;
            if (input.Sprint < 0f || input.Sprint > 1f) return;
            if (Mathf.Sqrt(input.MoveX * input.MoveX + input.MoveZ * input.MoveZ) > 1.05f) return;
            if (!IsFinite(movementScale)) return;
            if (!hasServerInput)
            {
                serverPosition = transform.position;
                serverRotation = transform.rotation;
            }
            latestInput = input;
            serverMovementScale = Mathf.Clamp(movementScale, .55f, 1f);
            hasServerInput = true;
        }

        private void FixedUpdate()
        {
            if (controller == null || !NetworkServer.active || !hasServerInput) return;
            if (identity != null && identity.isLocalPlayer) return;
            float speed = Mathf.Lerp(walkSpeed, sprintSpeed, Mathf.Clamp01(latestInput.Sprint)) * serverMovementScale;
            Quaternion inputRotation = Quaternion.Euler(0f, latestInput.Yaw, 0f);
            Vector3 direction = inputRotation * new Vector3(latestInput.MoveX, 0f, latestInput.MoveZ);
            direction = Vector3.ClampMagnitude(direction, 1f) * speed;
            float movementMagnitude = Mathf.Clamp01(new Vector2(latestInput.MoveX, latestInput.MoveZ).magnitude);
            activity = movementMagnitude * Mathf.Lerp(.55f, 1f, Mathf.Clamp01(latestInput.Sprint));
            serverPosition += direction * Time.fixedDeltaTime;
            serverPosition.x = Mathf.Clamp(serverPosition.x, -100000f, 100000f);
            serverPosition.z = Mathf.Clamp(serverPosition.z, -100000f, 100000f);
            serverPosition.y = Mathf.Max(serverPosition.y, DuskFeatures.Player.DuskNextWorldHeight.Evaluate(serverPosition.x, serverPosition.z) + 1.1f);
            serverRotation = inputRotation;
            transform.SetPositionAndRotation(serverPosition, serverRotation);
        }

        private static IDuskGameplayRuntime FindGameplayRuntime()
        {
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
                if (behaviours[i] is IDuskGameplayRuntime runtime) return runtime;
            return null;
        }

        private DuskPlayerState GetAuthoritativePlayerState()
        {
            if (gameplayRuntime == null) gameplayRuntime = FindGameplayRuntime();
            if (gameplayRuntime != null && gameplayRuntime.HasLocalPlayer) return gameplayRuntime.LocalPlayerState;
            return new DuskPlayerState { Stamina = 100f, Fatigue = 0f };
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public static class DuskNextWorldHeight
    {
        private static DuskFeatures.World.DuskWorldGenerator generator;
        public static void Ensure(uint seed) { if (generator == null || generator.Seed != seed) generator = new DuskFeatures.World.DuskWorldGenerator(seed); }
        public static float Evaluate(float x, float z)
        {
            Type runtimeType = Type.GetType("DuskInfrastructure.Runtime.DuskNextRuntime, Presentation");
            PropertyInfo activeSeed = runtimeType?.GetProperty(
                "ActiveSeed", BindingFlags.Static | BindingFlags.Public);
            Ensure((uint)(activeSeed?.GetValue(null) ?? 0u));
            return generator.Height(x, z);
        }
    }
}






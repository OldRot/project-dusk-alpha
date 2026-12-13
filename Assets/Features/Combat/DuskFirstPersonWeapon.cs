using System;
using FPSWeaponPack;
using DuskCore.Runtime;
using DuskCore.Types;
using DuskInfrastructure.Networking;
using Mirror;
using UnityEngine;

namespace DuskFeatures.Combat
{
    /// <summary>SCART rig, weapon feedback, and authority-safe fire/reload intent.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskFirstPersonWeapon : MonoBehaviour
    {
        public const int MagazineCapacity = DuskWeaponContract.MagazineCapacity;
        public const int InitialReserveAmmunition = 120;
        public const int MaximumReserveAmmunition = DuskWeaponContract.MaximumReserveAmmunition;
        private static readonly Vector3 HipPosition = new Vector3(.24f, -.25f, .43f);
        private static readonly Vector3 AimPosition = new Vector3(0f, -.145f, .34f);
        private DuskFeatures.Player.DuskNextPlayerController player;
        private DuskFeatures.Player.DuskNextCameraController viewController;
        private IDuskGameplayRuntime gameplayRuntime;
        private Transform pivot;
        private WeaponRigDriver driver;
        private WeaponRigMetadata metadata;
        private Animator animator;
        private AudioSource audioSource;
        private Light muzzleLight;
        private AudioClip fireClip;
        private AudioClip reloadClip;
        private AudioClip impactClip;
        private float nextShot;
        private float reloadEnds;
        private float flashEnds;
        private float recoil;
        private float authoritativeReloadRemaining;
        private uint requestSequence;
        private uint pendingFireSequence;
        private uint pendingReloadSequence;
        private uint lastAuthoritativeResultSequence;
        private bool hasPendingFire;
        private bool hasPendingReload;
        private int shotIndex;

        public int Ammunition { get; private set; } = MagazineCapacity;
        public int ReserveAmmunition { get; private set; } = InitialReserveAmmunition;
        public bool IsAiming { get; private set; }
        public bool IsReloading => Time.time < reloadEnds || authoritativeReloadRemaining > 0f;
        public bool IsReady => driver != null && metadata != null && animator != null && animator.runtimeAnimatorController != null;
        public WeaponRigMetadata Metadata => metadata;
        public Transform Rig => pivot;
        public int ShotIndex => shotIndex;
        public bool LastShotHit { get; private set; }
        public float LastDamage { get; private set; }
        public float HitMarkerUntil { get; private set; }
        public bool HasHitMarker => Time.unscaledTime < HitMarkerUntil;

        private void Awake()
        {
            player = GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            viewController = GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            gameplayRuntime = FindGameplayRuntime();
        }

        private void Start() => EnsureRig();

        private void Update()
        {
            EnsureRig();
            if (pivot == null || player == null || !player.LocalControl) return;
            if (muzzleLight != null && muzzleLight.enabled && Time.time >= flashEnds) muzzleLight.enabled = false;
            bool canControl = !(bool)(Type.GetType("DuskInfrastructure.Runtime.DuskNextRuntime, Presentation")?.GetProperty("IsLoading")?.GetValue(null) ?? false) &&
                !(bool)(Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false) &&
                Cursor.lockState == CursorLockMode.Locked;
            IsAiming = canControl && Input.GetMouseButton(1) && !IsReloading;
            driver?.SetAim(IsAiming ? 1 : 2);
            driver?.SetTrigger(canControl && Input.GetMouseButton(0));
            viewController?.SetAimSensitivityScale(IsAiming ? .62f : 1f);
            if (canControl && Input.GetKeyDown(KeyCode.R)) BeginReload();
            if (canControl && Input.GetMouseButton(0)) TryFire();
        }

        public void EnsureRig()
        {
            if (pivot != null || player == null || !player.LocalControl) return;
            Transform camera = transform.Find("Camera");
            GameObject prefab = Resources.Load<GameObject>("DuskNextWeapons/Hero_SCART_Pro");
            if (camera == null || prefab == null) return;
            var socket = new GameObject("Dusk SFX SCART Weapon");
            pivot = socket.transform;
            pivot.SetParent(camera, false);
            pivot.localPosition = HipPosition;
            pivot.localRotation = Quaternion.identity;
            GameObject model = Instantiate(prefab, pivot, false);
            model.name = "SCART Complete Rig";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            driver = model.GetComponent<WeaponRigDriver>();
            metadata = model.GetComponent<WeaponRigMetadata>();
            animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("DuskNextWeapons/Weapon_SCART");
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            driver?.SetAim(2);
            AttachHands(model.transform);
            audioSource = socket.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = .3f;
            fireClip = CreateLayeredFireClip("SCART Layered Fire", .34f);
            reloadClip = CreateNoiseClip("SCART Reload", .42f, false);
            impactClip = CreateImpactClip("SCART Confirmed Impact", .18f);
            var flash = new GameObject("SCART Muzzle Light");
            flash.transform.SetParent(camera, false);
            flash.transform.localPosition = new Vector3(.18f, -.12f, 1.15f);
            muzzleLight = flash.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(1f, .57f, .22f);
            muzzleLight.range = 5f;
            muzzleLight.intensity = 3.5f;
            muzzleLight.enabled = false;
        }

        private void AttachHands(Transform model)
        {
            AttachHand("DuskNextWeapons/HAND_Operator_R", "Right First Person Hand", model,
                metadata != null && metadata.rightGripTarget != null ? metadata.rightGripTarget.localPosition : new Vector3(-.105f, -.035f, -.045f));
            AttachHand("DuskNextWeapons/HAND_Operator_L", "Left First Person Hand", model,
                metadata != null && metadata.leftGripTarget != null ? metadata.leftGripTarget.localPosition : new Vector3(.205f, 0f, .055f));
        }

        private static void AttachHand(string resource, string name, Transform parent, Vector3 grip)
        {
            GameObject prefab = Resources.Load<GameObject>(resource);
            if (prefab == null) return;
            GameObject hand = Instantiate(prefab, parent, false);
            hand.name = name;
            hand.transform.localPosition = grip + new Vector3(-.035f, -.025f, -.015f);
            hand.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            hand.transform.localScale = Vector3.one;
        }

        private void LateUpdate()
        {
            if (!IsRemoteClient && IsReloading && reloadEnds > 0f && Time.time >= reloadEnds) CompleteReload();
            if (pivot == null) return;
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 8f);
            Vector3 target = IsAiming ? AimPosition : HipPosition;
            target += new Vector3(0f, recoil * .012f, -recoil * .055f);
            pivot.localPosition = Vector3.Lerp(pivot.localPosition, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
            pivot.localRotation = Quaternion.Slerp(pivot.localRotation, Quaternion.Euler(-recoil * 2.2f, 0f, 0f),
                1f - Mathf.Exp(-20f * Time.deltaTime));
        }

        public bool TryFire()
        {
            if (!IsReady || IsReloading || Time.time < nextShot || Ammunition <= 0) return false;
            if (IsRemoteClient)
            {
                if (NetworkClient.connection == null) return false;
                nextShot = Time.time + DuskCombatBallistics.FireIntervalSeconds;
                requestSequence++;
                pendingFireSequence = requestSequence;
                hasPendingFire = true;
                NetworkClient.connection.Send(new DuskWeaponRequestMessage
                {
                    Kind = (int)DuskWeaponCommandKind.Fire,
                    Sequence = requestSequence,
                    AimYaw = GetAimYaw(),
                    AimPitch = GetAimPitch(),
                    IsAiming = IsAiming
                }, DuskNextNetworkProtocol.ReliableChannel);
                ApplyPredictedFire();
                PlayFireFeedback();
                return true;
            }

            nextShot = Time.time + DuskCombatBallistics.FireIntervalSeconds;
            ApplyPredictedFire();
            ResolveAuthoritativeShot(GetAimYaw(), GetAimPitch(), IsAiming,
                player != null && player.CurrentSpeed > .5f, shotIndex - 1);
            PlayFireFeedback();
            return true;
        }

        /// <summary>
        /// Applies immediate local fire feedback and ammunition prediction. The
        /// host result remains authoritative and reconciles this prediction.
        /// </summary>
        public bool ApplyPredictedFire()
        {
            if (Ammunition <= 0) return false;
            Ammunition--;
            shotIndex++;
            LastShotHit = false;
            LastDamage = 0f;
            HitMarkerUntil = 0f;
            return true;
        }

        public bool BeginReload()
        {
            if (!IsReady || IsReloading || Ammunition >= MagazineCapacity || ReserveAmmunition <= 0) return false;
            if (IsRemoteClient)
            {
                if (NetworkClient.connection == null) return false;
                requestSequence++;
                pendingReloadSequence = requestSequence;
                hasPendingReload = true;
                NetworkClient.connection.Send(new DuskWeaponRequestMessage
                {
                    Kind = (int)DuskWeaponCommandKind.Reload,
                    Sequence = requestSequence,
                    AimYaw = GetAimYaw(),
                    AimPitch = GetAimPitch(),
                    IsAiming = IsAiming
                }, DuskNextNetworkProtocol.ReliableChannel);
                reloadEnds = Time.time + DuskCombatBallistics.ReloadDurationSeconds;
                driver?.Reload();
                if (audioSource != null && reloadClip != null) audioSource.PlayOneShot(reloadClip);
                return true;
            }
            reloadEnds = Time.time + DuskCombatBallistics.ReloadDurationSeconds;
            driver?.Reload();
            if (audioSource != null && reloadClip != null) audioSource.PlayOneShot(reloadClip);
            return true;
        }

        public void CompleteReload()
        {
            if (reloadEnds <= 0f || IsRemoteClient) return;
            int needed = MagazineCapacity - Ammunition;
            int loaded = Mathf.Min(needed, ReserveAmmunition);
            Ammunition += loaded;
            ReserveAmmunition -= loaded;
            reloadEnds = 0f;
            authoritativeReloadRemaining = 0f;
            driver?.CompleteReload();
        }

        public void ApplyAuthoritativeResult(DuskWeaponResultMessage result)
        {
            if (!DuskNextNetworkProtocol.IsValidWeaponResult(result)) return;
            if (result.Sequence < lastAuthoritativeResultSequence) return;
            lastAuthoritativeResultSequence = result.Sequence;

            bool isFireResult = hasPendingFire && result.Sequence == pendingFireSequence;
            bool isReloadResult = hasPendingReload && result.Sequence == pendingReloadSequence;
            if (isFireResult) hasPendingFire = false;
            if (isReloadResult) hasPendingReload = false;

            Ammunition = Mathf.Clamp(result.Magazine, 0, MagazineCapacity);
            ReserveAmmunition = Mathf.Clamp(result.Reserve, 0, MaximumReserveAmmunition);
            authoritativeReloadRemaining = Mathf.Max(0f, result.ReloadRemaining);
            if (authoritativeReloadRemaining > 0f)
            {
                reloadEnds = Time.time + authoritativeReloadRemaining;
            }
            else if (isReloadResult && !result.Accepted)
            {
                reloadEnds = 0f;
            }
            else if (result.Accepted && reloadEnds > 0f)
            {
                reloadEnds = 0f;
            }

            if (isFireResult || (result.Accepted && !result.Hit))
            {
                LastShotHit = result.Accepted && result.Hit;
                LastDamage = result.Accepted ? Mathf.Max(0f, result.Damage) : 0f;
                if (!LastShotHit) HitMarkerUntil = 0f;
            }
            if (result.Accepted && result.Hit)
            {
                LastShotHit = true;
                LastDamage = Mathf.Max(0f, result.Damage);
                HitMarkerUntil = Time.unscaledTime + .16f;
                if (audioSource != null && impactClip != null) audioSource.PlayOneShot(impactClip);
            }
        }

        public void ApplyAuthoritativeAmmo(int magazine, int reserve)
        {
            Ammunition = Mathf.Clamp(magazine, 0, MagazineCapacity);
            ReserveAmmunition = Mathf.Clamp(reserve, 0, MaximumReserveAmmunition);
        }

        private void ResolveAuthoritativeShot(float yaw, float pitch, bool aiming, bool moving, int shotIndex)
        {
            if (!DuskCombatBallistics.IsValidAim(yaw, pitch)) return;
            float fatigue = 0f;
            if (gameplayRuntime == null) gameplayRuntime = FindGameplayRuntime();
            if (gameplayRuntime != null && gameplayRuntime.HasLocalPlayer) fatigue = gameplayRuntime.LocalPlayerState.Fatigue;
            DuskShotSolution solution = DuskCombatBallistics.Solve(yaw, pitch, aiming, moving, fatigue, shotIndex);
            Transform camera = transform.Find("Camera");
            Vector3 origin = camera != null ? camera.position : transform.position + Vector3.up * 1.65f;
            if (!Physics.Raycast(origin, solution.Direction, out RaycastHit hit, DuskCombatBallistics.MaximumRangeMeters,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            ZombieHealth health = hit.collider.GetComponentInParent<ZombieHealth>();
            if (health == null) return;
            float damage = DuskCombatBallistics.BaseDamage;
            if (hit.collider.bounds.max.y - hit.point.y <= .35f) damage *= DuskCombatBallistics.HeadshotMultiplier;
            LastShotHit = true;
            LastDamage = damage;
            HitMarkerUntil = Time.unscaledTime + .16f;
            if (NetworkServer.active) health.TakeDamage(damage);
        }

        private void PlayFireFeedback()
        {
            recoil = 1f;
            driver?.Fire();
            if (audioSource != null && fireClip != null) audioSource.PlayOneShot(fireClip);
            if (muzzleLight != null)
            {
                muzzleLight.enabled = true;
                flashEnds = Time.time + .045f;
            }
        }

        private float GetAimYaw()
        {
            if (viewController != null) return viewController.ViewYaw;
            return player != null ? player.transform.eulerAngles.y : 0f;
        }

        private float GetAimPitch()
        {
            if (viewController != null) return viewController.ViewPitch;
            Camera camera = Camera.main;
            return camera != null ? camera.transform.localEulerAngles.x : 0f;
        }

        private static IDuskGameplayRuntime FindGameplayRuntime()
        {
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
                if (behaviours[i] is IDuskGameplayRuntime runtime) return runtime;
            return null;
        }

        private bool IsRemoteClient => NetworkClient.active && !NetworkServer.active;

        private static AudioClip CreateLayeredFireClip(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(duration * sampleRate);
            var samples = new float[count];
            uint seed = 7319;
            float low = 0f;
            float body = 0f;
            for (int i = 0; i < count; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float noise = (seed / 4294967295f) * 2f - 1f;
                low = Mathf.Lerp(low, noise, .22f);
                body = Mathf.Lerp(body, noise, .08f);
                float t = i / (float)sampleRate;
                float transient = noise * Mathf.Exp(-t * 72f) * .9f;
                float core = (noise * .35f + low * .9f) * Mathf.Exp(-t * 20f) * .72f;
                float tail = body * Mathf.Exp(-t * 7.5f) * .22f;
                samples[i] = Mathf.Clamp(transient + core + tail, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateImpactClip(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(duration * sampleRate);
            var samples = new float[count];
            uint seed = 19391;
            for (int i = 0; i < count; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float noise = (seed / 4294967295f) * 2f - 1f;
                float t = i / (float)sampleRate;
                samples[i] = noise * Mathf.Exp(-t * 38f) * .34f;
            }
            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateNoiseClip(string name, float duration, bool gunshot)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(duration * sampleRate);
            var samples = new float[count];
            uint seed = 7319;
            float low = 0f;
            for (int i = 0; i < count; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float noise = (seed / 4294967295f) * 2f - 1f;
                low = Mathf.Lerp(low, noise, gunshot ? .18f : .45f);
                float t = i / (float)sampleRate;
                float envelope = gunshot ? Mathf.Exp(-t * 29f) : (Mathf.Sin(t * 57f) > .82f ? .35f : 0f);
                samples[i] = (noise * .65f + low * .8f) * envelope;
            }
            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}

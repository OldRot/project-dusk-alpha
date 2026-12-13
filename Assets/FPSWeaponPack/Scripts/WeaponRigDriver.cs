using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace FPSWeaponPack
{
    /// <summary>Modular runtime driver for weapon state, optional rig and aim anchors.</summary>
    [RequireComponent(typeof(Animator))]
    public sealed class WeaponRigDriver : MonoBehaviour
    {
        [Header("Rig")]
        public TwoBoneIKConstraint rightHandIK;
        public TwoBoneIKConstraint leftHandIK;
        public MultiAimConstraint weaponAim;

        [Header("State (0=off, 1=ads, 2=hipfire)")]
        [Range(0, 2)] public int aimState = 2;
        public bool triggerHeld;
        public bool safetyOn;
        public bool magazineLocked;

        private Animator animator;

        public void Awake() => animator = GetComponent<Animator>();
        public void SetAim(int state)
        {
            aimState = Mathf.Clamp(state, 0, 2);
            if (animator != null) animator.SetBool("ADS", aimState == 1);
        }
        public void SetTrigger(bool held) => triggerHeld = held;
        public void SetSafety(bool enabled) => safetyOn = enabled;
        public void Fire()
        {
            if (animator != null) animator.SetTrigger("Fire");
        }
        public void Reload()
        {
            magazineLocked = false;
            if (animator != null) animator.SetTrigger("Reload");
        }
        public void CompleteReload() => magazineLocked = true;
    }
}

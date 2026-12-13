using UnityEngine;

namespace FPSWeaponPack
{
    /// <summary>Named weapon transforms used for avatar and gameplay binding.</summary>
    [DisallowMultipleComponent]
    public sealed class WeaponRigMetadata : MonoBehaviour
    {
        [Tooltip("Assign these in the avatar's Animator Rig or with runtime binding code.")]
        public Transform receiver, barrel, magazine, trigger, safety, stock, forwardAimTarget;
        public Transform rightGripTarget, leftGripTarget;

        public void Configure(Transform r, Transform b, Transform m, Transform t, Transform s, Transform st, Transform f, Transform rt, Transform lt)
        {
            receiver=r; barrel=b; magazine=m; trigger=t; safety=s; stock=st;
            forwardAimTarget=f; rightGripTarget=rt; leftGripTarget=lt;
        }
    }
}

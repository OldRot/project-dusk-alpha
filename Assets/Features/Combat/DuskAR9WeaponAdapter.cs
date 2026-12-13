using System;
using UnityEngine;

namespace DuskFeatures.Combat
{
    /// <summary>Maps the deterministic weapon flow to the AR9 Animator triggers.</summary>
    public sealed class DuskAR9WeaponAdapter : MonoBehaviour
    {
        public Animator animator;
        public DuskWeaponStateMachine StateMachine { get; } = new DuskWeaponStateMachine();
        public DuskWeaponState State => StateMachine.State;

        private void OnEnable()
        {
            StateMachine.Transition(DuskWeaponCommand.Equip);
            SetTrigger("Equip");
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            StateMachine.Tick(Time.deltaTime);
            if ((bool)(Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false) || Cursor.lockState != CursorLockMode.Locked) return;

            if (Input.GetKeyDown(KeyCode.R)) Trigger(DuskWeaponCommand.Reload, "Reload");
            if (Input.GetKeyDown(KeyCode.F)) Trigger(DuskWeaponCommand.Inspect, "Inspection");
            if (Input.GetMouseButtonDown(1)) Trigger(DuskWeaponCommand.Aim, "ADS");
            if (Input.GetMouseButtonDown(0)) Trigger(DuskWeaponCommand.Fire, "Fire", "FireRecoil");
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
                Trigger(DuskWeaponCommand.Sprint, "Sprint");
        }

        private void Trigger(DuskWeaponCommand command, params string[] triggerNames)
        {
            if (!StateMachine.Transition(command)) return;
            for (int i = 0; i < triggerNames.Length; i++) SetTrigger(triggerNames[i]);
        }

        private void SetTrigger(string triggerName)
        {
            if (animator == null || !HasTrigger(triggerName)) return;
            animator.SetTrigger(triggerName);
        }

        private bool HasTrigger(string triggerName)
        {
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
                if (parameters[i].type == AnimatorControllerParameterType.Trigger && parameters[i].name == triggerName)
                    return true;
            return false;
        }
    }
}



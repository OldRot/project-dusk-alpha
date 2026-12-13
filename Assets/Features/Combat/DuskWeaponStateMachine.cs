using System;
using UnityEngine;

namespace DuskFeatures.Combat
{
    public enum DuskWeaponState
    {
        Unequipped, Ready, Firing, Reloading, Aiming, Inspecting, Sprinting, Dropped
    }

    public enum DuskWeaponCommand
    {
        Equip, Fire, Reload, Aim, Inspect, Sprint, Drop
    }

    /// <summary>Deterministic weapon flow independent of the source Animator.</summary>
    public sealed class DuskWeaponStateMachine
    {
        public const float FireDuration = .12f;
        public const float ReloadDuration = 2.5f;
        public const float InspectionDuration = 1.5f;

        public DuskWeaponState State { get; private set; } = DuskWeaponState.Unequipped;
        public float StateTime { get; private set; }
        public event Action<DuskWeaponState, DuskWeaponState> StateChanged;

        public bool Transition(DuskWeaponCommand command)
        {
            DuskWeaponState previous = State;
            DuskWeaponState next = previous;
            switch (command)
            {
                case DuskWeaponCommand.Equip:
                    if (previous != DuskWeaponState.Unequipped && previous != DuskWeaponState.Dropped) return false;
                    next = DuskWeaponState.Ready;
                    break;
                case DuskWeaponCommand.Fire:
                    if (previous != DuskWeaponState.Ready && previous != DuskWeaponState.Aiming) return false;
                    next = DuskWeaponState.Firing;
                    break;
                case DuskWeaponCommand.Reload:
                    if (previous != DuskWeaponState.Ready && previous != DuskWeaponState.Aiming) return false;
                    next = DuskWeaponState.Reloading;
                    break;
                case DuskWeaponCommand.Aim:
                    if (previous != DuskWeaponState.Ready && previous != DuskWeaponState.Aiming) return false;
                    next = previous == DuskWeaponState.Aiming ? DuskWeaponState.Ready : DuskWeaponState.Aiming;
                    break;
                case DuskWeaponCommand.Inspect:
                    if (previous != DuskWeaponState.Ready) return false;
                    next = DuskWeaponState.Inspecting;
                    break;
                case DuskWeaponCommand.Sprint:
                    if (previous != DuskWeaponState.Ready && previous != DuskWeaponState.Sprinting) return false;
                    next = previous == DuskWeaponState.Sprinting ? DuskWeaponState.Ready : DuskWeaponState.Sprinting;
                    break;
                case DuskWeaponCommand.Drop:
                    if (previous == DuskWeaponState.Dropped) return false;
                    next = DuskWeaponState.Dropped;
                    break;
                default:
                    return false;
            }

            State = next;
            StateTime = 0f;
            StateChanged?.Invoke(previous, next);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) return;
            StateTime += deltaTime;
            if (State != DuskWeaponState.Firing && State != DuskWeaponState.Reloading && State != DuskWeaponState.Inspecting) return;
            float duration = State == DuskWeaponState.Firing ? FireDuration :
                State == DuskWeaponState.Reloading ? ReloadDuration : InspectionDuration;
            if (StateTime < duration) return;
            DuskWeaponState previous = State;
            State = DuskWeaponState.Ready;
            StateTime = 0f;
            StateChanged?.Invoke(previous, State);
        }
    }
}


# Animation Guide

## Rig
- Root: overall weapon transform.
- Receiver: primary body motion and aim.
- Barrel: recoil impulse and muzzle axis.
- Magazine: reload extraction/reinsertion.
- Trigger: trigger pull.
- Safety: selector rotation.
- Stock: support/fold animation extension point.

## Clips
Idle, Walk, Run, Crouch, Sprint, SprintToADS, SprintToStand, ADS, FireRecoil, Reload, Trigger, Safety, Equip, Unequip, Land, HitReact, Inspection.

## Unity parameters
The generated controller exposes `Fire` and `Reload` triggers plus an `ADS` bool. `WeaponRigDriver.SetAim()` updates ADS, `Fire()` triggers recoil and `Reload()` triggers the reload state. Additional locomotion parameters can be added to the generated controller without altering the source clips.

## IK
The primary path binds the player's existing avatar hands to the rifle grips with `TwoBoneIKConstraint`. The release prefab supplies both constraints, grip targets and a `MultiAimConstraint`, with the constraints disabled until avatar-compatible bones are assigned. The fallback hand meshes are deformable and contain wrist, forearm, thumb and finger chains; do not parent them to an avatar that already supplies hands.

## Playback
Fire recoil starts on the muzzle/frame line and decays within 0.35–0.5 s. Reload must expose magazine removal, replacement and locking without intersecting the trigger guard. ADS changes weapon alignment, not the avatar's arm proportions.

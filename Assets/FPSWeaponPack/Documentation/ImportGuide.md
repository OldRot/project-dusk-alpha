
## Expanded library import

1. Import `FPS_Weapon_Pack.unitypackage` into Unity `6000.6.11f1` with URP 17 and Animation Rigging 6.6.
2. Expanded FBX files are organized under `Assets/FPSWeaponPack/Models/{Weapons,Attachments,Buildings,Props,Characters,Hands,Vehicles}`. The 10 apocalyptic buildings are in `Models/Buildings/Apocalyptic`.
3. Prefabs are organized under the matching `Assets/FPSWeaponPack/Prefabs/{category}` folders; apocalyptic building prefabs are in `Prefabs/Buildings/Apocalyptic`.
4. Each expanded weapon prefab contains an `AnimatorController` under `Assets/FPSWeaponPack/Animation`, `RigBuilder`, `MultiAimConstraint`, two `TwoBoneIKConstraint` proxies, `WeaponRigDriver`, and `WeaponRigMetadata`.
5. Aim and hand IK constraints are disabled by default. Enable them only after assigning an avatar, matching the metadata transforms, and validating bone-space axes.
6. Character prefabs contain a humanoid rig with Idle, Walk and Run clips. Retarget the clips to the project avatar through the Animator/avatar setup; the original skeleton is a fallback.
7. Hand prefabs retain 17-bone deformable chains. Replace or rebind them to avatar-specific hand bones for production hand contact.
8. Buildings, props and vehicles are static modular visual prefabs. Add collision, navigation, LOD and gameplay controllers in the consuming project.
9. The 10 `BLD_APOC_*` building prefabs are enterable and include `ApocalypticBuildingMetadata`, `AI_Entrance_*` and `AI_InteriorBounds` markers, a local `NavMeshSurface`, static batching flags and structure MeshColliders. Call `NavMeshSurface.BuildNavMesh()` after placement, or bake the surface in the consuming project.
10. Materials use standard Principled inputs and are imported in prefabs. Existing project URP material conversion or custom shader assignment may be applied without changing mesh data.

The package does not claim third-party vehicle, firearm or architectural branding. All visible designs are original procedural shapes.

# Unity Import Guide

## Open
1. Open `C:\Users\balta\Desktop\FPS_Weapon_Pack\03_UnityProject` with Unity `6000.6.11f1`.
2. Allow Package Manager to resolve URP 17 and Animation Rigging 1.3.
3. Run `FPS Weapon Pack > Import Generated Assets` from the menu.
4. Run `FPS Weapon Pack > Build Release Assets` to generate the controller, prefabs, rig constraints, verification scene and distributable `.unitypackage`.
5. Add `Assets/FPSWeaponPack/Prefabs/Hero_SCART_Pro.prefab` to your gameplay scene.

## Import policy
- Models use Generic rig and baked animation.
- Scale: 1 Blender metre = 1 Unity metre.
- Texture maps: BaseColor sRGB; ORM, Normal and Height linear.
- ORM convention: R=AO, G=roughness, B=metallic.
- Maximum texture size: 4096.

## Rig integration
1. The release prefab already contains `RigBuilder`, a weapon `MultiAimConstraint`, two `TwoBoneIKConstraint` components and grip/aim metadata.
2. The IK constraints ship disabled because the final avatar hand bones are project-specific. Create avatar-compatible rigs or assign the supplied proxy chains, then replace the proxy root/mid/tip and target references.
3. Bind `RightGripTarget` and `LeftGripTarget` to the avatar's right- and left-hand sockets. Bind `ForwardAimTarget` to the aim/control direction.
4. Use a `ParentConstraint` or your gameplay socket to attach the weapon root. `WeaponRigDriver` exposes aim, fire, reload, trigger and safety state.
5. The fallback hands include exported Blender armatures with wrist, forearm, thumb and finger chains. Use them for close-up inspection or bind their bones to the avatar rig.

## Animator
`Weapon_SCART.controller` contains all 17 weapon states. Parameters are `Fire` and `Reload` triggers plus the `ADS` bool. `WeaponRigDriver.SetAim`, `Fire` and `Reload` drive these parameters.

## Verification scene
Run `FPS Weapon Pack > Create Verification Scene` to generate a lit scene with the carbine, camera, floor and a runtime rig driver.

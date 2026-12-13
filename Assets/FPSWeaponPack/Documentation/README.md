
## Expanded asset library (v1.1)

The package now includes **63 additional original procedural assets** in addition to the four hero-pack models (67 total FBX and GLB models):

- **10 rigged weapons** with dedicated 17-state controllers and Unity Animation Rigging setup
- **12 weapon attachments**: suppressors, muzzle devices, optics, laser, light, grips and mounts
- **16 buildings**: 6 modular shells plus 10 large enterable apocalyptic structures with AI/NavMesh metadata and collision
- **12 environment props**: crates, barrels, pallets, barriers, sandbags, tools, street lighting, container, antenna, generator and hydrant
- **3 riggable humanoid characters** with Idle/Walk/Run actions
- **4 deformable hand variants** with 17-bone chains
- **6 vehicle designs**: buggy, pickup, APC and truck variants

Every asset has independent FBX and GLB exports, a categorized Unity prefab, metre-scale dimensions and deterministic provenance. Expanded weapon prefabs include `RigBuilder`, `MultiAimConstraint`, two `TwoBoneIKConstraint` proxies, `WeaponRigDriver`, `WeaponRigMetadata`, grip/aim targets and a dedicated controller. The 10 apocalyptic building prefabs include `ApocalypticBuildingMetadata`, exported AI entrance/interior markers, a local `NavMeshSurface`, static batching flags and structure collision. Front, side and back previews for the new buildings are delivered under `05_QA/Apocalyptic_Building_Previews/` (and the user's Desktop `Apocalyptic_Buildings_Previews` folder). See `ImportGuide.md` for avatar/building integration and `TechnicalSpecification.md` for category details and scope.

The expanded library is a commercially usable hard-surface prototype library. Character hand contact and avatar retargeting remain project-specific integration steps; vehicles are visual assets without drivetrain/AI/networking systems.

# FPS Weapon Pack

Procedural, commercial-use-oriented first-person weapon asset package for Unity 6 URP.

## Included
- Original modern service carbine master model and rig.
- 17 animation actions.
- Four LOD levels.
- Five 4K PBR material families.
- Modular accessory set.
- Left/right anatomical hand fallback meshes.
- Unity 6 URP project, generated Animator Controller, four prefabs, rig constraints, verification scene and runtime driver scripts.
- Distributable `02_Exports/FPS_Weapon_Pack.unitypackage`.
- Technical, art-direction, animation, import, QA and provenance documentation.

## Rebuild
```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' --background --factory-startup --python 'C:\Users\balta\Desktop\FPS_Weapon_Pack\01_Source\ProceduralScripts\build_asset.py'
```

## Unity
Open `03_UnityProject` with Unity `6000.6.11f1`, then run `FPS Weapon Pack > Import Generated Assets` followed by `FPS Weapon Pack > Build Release Assets`. The generated weapon prefab includes the controller, rig builder, aim constraint, two hand IK constraints and binding metadata. Avatar hand bones remain project-specific; see `04_Documentation/ImportGuide.md`.

## Release
- Package: `02_Exports/FPS_Weapon_Pack.unitypackage`
- Inventory and hashes: `ReleaseManifest.json`
- Validation summary: `05_QA/ValidationReports/ReleaseReport.md`
- Rights record: `LICENSE.txt` and `04_Documentation/Provenance.md`

## Important
This is an original game asset inspired by the general functional language of SCAR-style carbines. It contains no FN branding, logos, markings or third-party source meshes. Read `04_Documentation/Provenance.md` before distribution.

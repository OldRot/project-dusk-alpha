
## Expanded asset library (v1.1)

The deterministic Blender 5.3 library adds **63 independent assets** alongside the four hero-pack models (67 total FBX/GLB models):

| Category | Count | Unity destination | Contents |
|---|---:|---|---|
| Weapons | 10 | `Models/Weapons` | AR, SMG, shotgun, marksman, LMG, carbine, pistol, anti-materiel and suppressed profiles; rigged; 17 weapon actions each |
| Attachments | 12 | `Models/Attachments` | Suppressor, muzzle devices, optics, laser, light, grips and mounts |
| Buildings | 16 | `Models/Buildings`, `Models/Buildings/Apocalyptic` | 6 modular shells plus 10 large enterable apocalyptic structures with openings, props, damage, AI markers, NavMesh and collision |
| Props | 12 | `Models/Props` | Crates, barrels, pallets, barriers, sandbags, tools, lighting, container, antenna, generator and hydrant |
| Characters | 3 | `Models/Characters` | Operator, heavy and ranger archetypes with humanoid rig and Idle/Walk/Run actions |
| Hands | 4 | `Models/Hands` | Operator/heavy left and right fallbacks, 17 deformable bones each |
| Vehicles | 6 | `Models/Vehicles` | Buggy, pickup, APC and truck designs with wheels and authored proportions |

All assets use the same deterministic seed (`731904`) with isolated per-asset child streams. Each asset is exported as independent FBX and GLB, imported into Unity 6 URP, and delivered as a categorized prefab. Expanded weapons include a dedicated Animator Controller with `Fire`, `Reload`, and `ADS` parameters, plus the same disabled-by-default Aim/IK proxy arrangement and runtime `WeaponRigMetadata` as the hero weapon. The apocalyptic building series uses consolidated floor-tile, facade and service meshes to keep object counts low while evaluating to 10,268–24,520 triangles per building. Every building includes exported `AI_Entrance_*`/`AI_InteriorBounds` markers and Unity-side `ApocalypticBuildingMetadata`, `NavMeshSurface`, static batching and structure collision.

Scale is in metres. Character, hand and vehicle models are gameplay-ready hard-surface prototypes with readable construction and modular proportions; they are not photoreal AAA scans. Vehicles are static visual assets and do not include physics, AI, drivetrain, damage or networking controllers.

# FPS Weapon Pack — Technical Specification

## Target
- Engine: Unity 6000.6.11f1, URP 17
- Rigging: Unity Animation Rigging 1.3
- Master format: Blender 5.3 `.blend`
- Interchange: FBX (Unity) and GLB (engine-neutral)
- Deterministic seed: `731904`
- Forward axis: Blender +X; Unity conversion is handled by the FBX importer.
- Nominal weapon length: 0.730 m

## Assets
- Original modern carbine based on the SCAR-H functional platform family.
- No FN logo, trademark, receiver markings or copied product identifiers.
- Polymer, gunmetal and black-oxide material families.
- Modular light, laser, red-dot, holographic, 1x/4x optics, suppressor and brake.
- Left/right anatomical hand fallback meshes with deformable armatures (wrist, forearm, thumb and four finger chains).

## Geometry and LOD
- LOD0: dense desktop presentation mesh.
- LOD1: 72% edge width reduction.
- LOD2: 45% decimation.
- LOD3: 24% decimation.
- Actual evaluated triangle counts are generated in `05_QA/ValidationReports/asset_report.json`.

## Materials
4K PNG maps: BaseColor, ORM (R=AO, G=roughness, B=metallic), Normal and Height. Normal and ORM data textures must use linear/non-color import settings in Unity.

## Rig
Root, Receiver, Barrel, Magazine, Trigger, Safety and Stock bones. Fallback hands include Root, Wrist, Forearm, Thumb_01/02 and Finger1-4_01/02/03 chains. The Unity release prefab includes `RigBuilder`, one `MultiAimConstraint`, two `TwoBoneIKConstraint` components, grip targets and named weapon metadata. Avatar hand bones cannot be known in advance, so avatar-compatible rig replacement and hand target assignment are an integration step; shipped proxy chains remain disabled by default.

## Animation
17 source actions: Idle, Walk, Run, Crouch, Sprint, SprintToADS, SprintToStand, ADS, FireRecoil, Reload, Trigger, Safety, Equip, Unequip, Land, HitReact and Inspection.

## Commercial-use provenance
All visible geometry and textures in this pack are generated from project-owned procedural source. No third-party meshes, photographs, logos or texture scans are included. See `Provenance.md`.

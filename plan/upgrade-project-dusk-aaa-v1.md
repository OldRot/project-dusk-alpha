---
goal: Upgrade Project Dusk to an authority-safe, AAA-quality survival shooter presentation
version: 1.0
date_created: 2026-12-12
last_updated: 2026-12-12
owner: Primary developer
status: 'Completed — verification follow-up applied'
tags: [upgrade, gameplay, survival, combat, ai, ui, audio, rendering, performance, networking]
---

# Introduction

![Status: Completed](https://img.shields.io/badge/status-Completed-brightgreen)

This package upgrades the active Project Dusk runtime without replacing its weather, persistence, deterministic generation, or LAN authority contracts. It delivers deeper movement and survival rules, authoritative combat and AI behavior, production-grade HUD/audio presentation, rendering upgrades, measurable performance guards, and regression evidence.

## 1. Requirements & Constraints

- **REQ-001**: Preserve the eight existing `WeatherKind` values and make `WeatherSimulation` their only authoritative profile source.
- **REQ-002**: Preserve host-only weather, time, persistence, inventory, campfire, vitals, and admin controls.
- **REQ-003**: Reject client attempts to mutate inventory, vitals, transforms, weather, time, or survival results.
- **REQ-004**: Make inventory, vitals, crafting, combat damage, and AI attack outcomes atomic, bounded, and deterministic.
- **REQ-005**: Add sprint stamina cost, fatigue, movement slowdown, recovery, and server-authoritative sprint gating.
- **REQ-006**: Add survival need thresholds, risk stages, recipe-driven atomic crafting, and host-authoritative effects.
- **REQ-007**: Add authoritative hitscan combat with deterministic spread/recoil, frame-rate-independent fire timing, ADS sensitivity, and hit/miss feedback.
- **REQ-008**: Add server-only zombie awareness, reaction delay, hysteresis, last-known position, deterministic wander, and attack telegraphing.
- **REQ-009**: Expand the HUD with vitals, needs, warnings, contextual information, navigation, and accessible color/state redundancy.
- **REQ-010**: Upgrade terrain, foliage, lighting, material layering, and model presentation while preserving URP shadow/depth/additional-light passes.
- **REQ-011**: Route procedural weapon, weather, campfire, warning, and impact audio through stable category names.
- **REQ-012**: Enforce measurable CPU/GPU/world budgets and expose deterministic performance diagnostics.
- **REQ-013**: Preserve atomic persistence, `.bak` recovery, schema migration, and host-only load/save behavior.
- **REQ-014**: Preserve deterministic seed rebuilds and deterministic spawn decoration.
- **SEC-001**: Client messages may carry intent and monotonically increasing sequence values only; they may not carry trusted inventory, damage, position, or survival payloads.
- **SEC-002**: Validate all network magnitudes, enum values, replay sequences, and request rates before state mutation.
- **CON-001**: Active source trees are `Assets/_Core`, `Assets/_Infrastructure`, `Assets/Features`, `Assets/Presentation`, and `Assets/Editor`; legacy/recovery/third-party trees are out of scope.
- **CON-002**: Unity `6000.6.11f1`, URP `17.6.0`, TextMeshPro `5.0.0`, AI Navigation `2.0.17`, and the bundled Mirror networking stack remain fixed.
- **CON-003**: Do not use `UnityEngine.Random` in authoritative simulation, AI decision, crafting, or combat spread paths.
- **CON-004**: Do not add subagents, reset/revert user work, or commit, push, or merge without explicit instruction.
- **GUD-001**: Keep simulation decisions pure/testable and presentation code event-driven or refresh-bounded.
- **GUD-002**: Prefer additive, source-compatible changes over rewrites of the completed comprehensive package.
- **GUD-003**: Keep HUD meaning redundant through labels, shape, and color rather than color alone.
- **PAT-001**: Follow host-authoritative request/response with targeted snapshots for LAN clients.
- **PAT-002**: Follow deterministic nearest-first chunk planning and combined meshes for distant props.

## 2. Implementation Steps

### Implementation Phase 1: Movement and endurance

- GOAL-001: Add authoritative stamina, fatigue, sprint gating, and movement speed degradation without weakening LAN validation.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-001 | Add fatigue and need-stage state to `Assets/_Core/Types/DuskTypes.cs`, clamp and restore it in `Assets/Features/Weather/PlayerSimulation.cs`, and serialize it in `Assets/_Infrastructure/Networking/DuskNextNetworkProtocol.cs`. | ✅ | 2026-12-12 |
| TASK-002 | Add pure movement/endurance rules in `Assets/Features/Player/DuskMovementRules.cs` for sprint eligibility, fatigue lock, and walk/sprint speed multipliers. | ✅ | 2026-12-12 |
| TASK-003 | Integrate the rules into `Assets/Features/Player/DuskNextPlayerController.cs`; client input remains intent while the host gates sprint using authoritative stamina/fatigue. | ✅ | 2026-12-12 |
| TASK-004 | Gate remote sprint intent in `Assets/Presentation/Runtime/DuskNextRuntime.cs` and keep authoritative activity/stamina feedback synchronized to the owning client. | ✅ | 2026-12-12 |

### Implementation Phase 2: Survival depth and crafting

- GOAL-002: Expand survival around measurable needs, atomic recipes, and host-authoritative consequences.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-005 | Define deterministic need stages and survival risk thresholds in `Assets/Features/Weather/PlayerSimulation.cs`, including temperature, radiation, hunger, thirst, fatigue, and morale effects. | ✅ | 2026-12-12 |
| TASK-006 | Add recipe definitions and an atomic inventory transaction in `Assets/Features/Player/DuskSurvivalGameplay.cs`; failed recipes must leave inventory byte-for-byte unchanged. | ✅ | 2026-12-12 |
| TASK-007 | Extend `DuskSurvivalActionKind` and the reliable request protocol with new crafting actions; requests remain action-kind plus sequence only. | ✅ | 2026-12-12 |
| TASK-008 | Apply crafting effects only after the host transaction succeeds and publish targeted inventory/vitals snapshots to the owning connection. | ✅ | 2026-12-12 |

### Implementation Phase 3: Authoritative combat

- GOAL-003: Deliver server-authoritative weapon fire, deterministic accuracy, useful feedback, and frame-rate-independent timing.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-009 | Implement pure deterministic spread/recoil and fire-interval calculations in `Assets/Features/Combat/DuskCombatBallistics.cs`. | ✅ | 2026-12-12 |
| TASK-010 | Extend `Assets/Features/Combat/DuskFirstPersonWeapon.cs` with local prediction feedback, authoritative fire requests, ADS sensitivity, reload safety, and hit/miss state. | ✅ | 2026-12-12 |
| TASK-011 | Add the reliable weapon request/result protocol and host validation in `Assets/_Infrastructure/Networking/DuskNextNetworkProtocol.cs` and `Assets/Presentation/Runtime/DuskNextRuntime.cs`; reject malformed inventory/campfire snapshot values at the network boundary. | ✅ | 2026-12-12 |
| TASK-012 | Resolve hits on the server against `ZombieHealth`, apply bounded damage exactly once, and synchronize the owning client's result. | ✅ | 2026-12-12 |

### Implementation Phase 4: Zombie perception and pacing

- GOAL-004: Replace direct visibility decisions with an observable server-only perception and reaction state machine.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-013 | Implement deterministic awareness scoring, reaction delay, hysteresis, last-known position, and wander selection in `Assets/Features/Zombies/ZombiePerception.cs`. | ✅ | 2026-12-12 |
| TASK-014 | Integrate perception states into `Assets/Features/Zombies/ZombieAI.cs`; remove `UnityEngine.Random` from the decision path and preserve leash/door behavior. | ✅ | 2026-12-12 |
| TASK-015 | Make `Assets/Features/Zombies/ZombieAttack.cs` deterministic, server-only, telegraphed, range-checked, and cooldown-safe. | ✅ | 2026-12-12 |

### Implementation Phase 5: HUD and interaction presentation

- GOAL-005: Replace the minimal HUD with a readable, responsive survival-shooter interface.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-016 | Expand `Assets/Presentation/Menus/DuskNextHud*.cs` with hunger, thirst, temperature, radiation, fatigue, morale, status warnings, and context feedback. | ✅ | 2026-12-12 |
| TASK-017 | Add a stable compass/heading strip, objective/threat context, hit marker, reload/ADS state, and non-color state cues. | ✅ | 2026-12-12 |
| TASK-018 | Add responsive safe-area, ultrawide, low-resolution, focus, contrast, and no-controls-guidance HUD tests. | ✅ | 2026-12-12 |

### Implementation Phase 6: World, materials, lighting, and audio

- GOAL-006: Raise environmental and weapon presentation quality while preserving active URP shader passes.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-019 | Extend `Assets/_Infrastructure/Rendering/DuskNextTerrain.shader` with wetness, detail breakup, height/depth shaping, and stable shadow/depth/additional-light passes. | ✅ | 2026-12-12 |
| TASK-020 | Improve deterministic city/nature material layering and prop LOD selection in `Assets/Features/World/DuskWorldRenderer.cs`, `DuskWorldDetailBuilder.cs`, and `DuskSpawnCityDetails.cs`. | ✅ | 2026-12-12 |
| TASK-021 | Add layered procedural weapon fire/reload and environmental routing in `Assets/Features/Combat/DuskFirstPersonWeapon.cs` and a presentation-side weather ambience component. | ✅ | 2026-12-12 |
| TASK-022 | Ensure category names map consistently to the existing `DuskAudioSettings` music/ambience/SFX preference system. | ✅ | 2026-12-12 |

### Implementation Phase 7: Performance and verification

- GOAL-007: Make performance measurable and prevent regressions in world, UI, audio, AI, and combat.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-023 | Add deterministic runtime counters for streamed chunks, materials, active AI decisions, audio voices, combat requests, and HUD refresh rate. | ✅ | 2026-12-12 |
| TASK-024 | Enforce bounded chunk/material/prop/audio/AI budgets with deterministic warnings and no gameplay-state mutation. | ✅ | 2026-12-12 |
| TASK-025 | Add EditMode coverage for movement rules, need stages, recipes, combat ballistics, AI perception, protocol round trips, HUD state, and deterministic budgets. | ✅ | 2026-12-12 |
| TASK-026 | Add PlayMode coverage for LAN authority rejection, authoritative combat, stamina synchronization, atomic crafting, AI server-only behavior, and runtime integration. | ✅ | 2026-12-12 |
| TASK-027 | Run the complete EditMode and PlayMode suites with zero failures, runtime errors, or assertion failures. | ✅ | 2026-12-12 |
| TASK-028 | Produce a Windows build, run startup smoke verification, capture a gameplay PNG, and verify the PNG and log are non-empty. | ✅ | 2026-12-12 |
| TASK-029 | Run active-tree secret, duplicate-GUID, missing-meta, temporary-artifact, trailing-whitespace, and diff review checks. | ✅ | 2026-12-12 |

### Implementation Phase 8: Delivery

- GOAL-008: Close the package with reproducible evidence and an explicit uncommitted-work summary.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-030 | Update this plan to `Completed`, record exact test/build/visual evidence, list residual risks, and summarize the uncommitted working tree without committing, pushing, or merging. | ✅ | 2026-12-12 |

## 3. Alternatives

- **ALT-001**: Let clients request damage directly. Rejected because it trusts an untrusted damage payload and permits modified clients to award arbitrary damage.
- **ALT-002**: Use Unity's global random source for weapon spread or zombie wander. Rejected because results would differ across machines and frame schedules.
- **ALT-003**: Replace the existing custom Mirror protocol with a new networking package. Rejected because the completed package already enforces reliable channels, replay protection, payload limits, and host authority.
- **ALT-004**: Rebuild the scene and all authored assets from scratch. Rejected because it would discard accepted visuals and introduce unnecessary migration risk.
- **ALT-005**: Persist every runtime HUD/preference value in the world snapshot. Rejected because HUD preferences are player-local and world persistence already has a stable schema.

## 4. Dependencies

- **DEP-001**: Unity `6000.6.11f1` with URP `17.6.0`, TextMeshPro `5.0.0`, AI Navigation `2.0.17`, and the existing Mirror assemblies.
- **DEP-002**: Existing `DuskNextRuntime`, `PlayerSimulation`, `DuskSurvivalGameplay`, `DuskWorldRenderer`, `DuskNextHud`, and `DuskNextNetworkProtocol` contracts.
- **DEP-003**: Existing EditMode/PlayMode test assemblies under `Assets/Editor/Debug` and `Assets/Editor/PlayModeTests`.

## 5. Files

- **FILE-001**: `Assets/_Core/Types/DuskTypes.cs` — shared movement, fatigue, need-stage, action, and snapshot contracts.
- **FILE-002**: `Assets/_Core/Runtime/IDuskEnvironmentPresenter.cs` — authority-safe gameplay interface used by active features.
- **FILE-003**: `Assets/_Infrastructure/Networking/DuskNextNetworkProtocol.cs` — reliable request/result serializers and payload limits.
- **FILE-004**: `Assets/_Infrastructure/Networking/DuskNetworkRequestGuard.cs` — per-connection replay/rate/payload validation.
- **FILE-005**: `Assets/Features/Weather/PlayerSimulation.cs` — deterministic survival vitals, fatigue, need stages, and effects.
- **FILE-006**: `Assets/Features/Player/DuskMovementRules.cs` — pure sprint/fatigue/speed rules.
- **FILE-007**: `Assets/Features/Player/DuskNextPlayerController.cs` — local prediction and server-validated movement adapter.
- **FILE-008**: `Assets/Features/Player/DuskSurvivalGameplay.cs` — connection-scoped inventory, recipes, and host-authoritative actions.
- **FILE-009**: `Assets/Features/Combat/DuskCombatBallistics.cs` — deterministic spread/recoil/fire timing.
- **FILE-010**: `Assets/Features/Combat/DuskFirstPersonWeapon.cs` — weapon presentation, request generation, and feedback.
- **FILE-011**: `Assets/Features/Zombies/ZombiePerception.cs` — deterministic awareness and reaction state.
- **FILE-012**: `Assets/Features/Zombies/ZombieAI.cs` — server-only AI state machine integration.
- **FILE-013**: `Assets/Features/Zombies/ZombieAttack.cs` — deterministic telegraph and damage resolution.
- **FILE-014**: `Assets/Presentation/Runtime/DuskNextRuntime.cs` — host orchestration, targeted snapshots, admin guards, and performance diagnostics.
- **FILE-015**: `Assets/Presentation/Menus/DuskNextHud*.cs` — responsive HUD construction and refresh.
- **FILE-016**: `Assets/Presentation/DuskEnvironmentPresenter.cs` and `Assets/Presentation/DuskAtmosphereDirector.cs` — environment lighting and ambience routing.
- **FILE-017**: `Assets/_Infrastructure/Rendering/DuskNextTerrain.shader` and `DuskNextFoliageWind.shader` — URP surface quality.
- **FILE-018**: `Assets/Editor/Debug/DuskNextCoreTests.cs` and `Assets/Editor/Debug/DuskNextHudTests.cs` — EditMode acceptance coverage.
- **FILE-019**: `Assets/Editor/PlayModeTests/DuskNextAuthorityIntegrationTests.cs` — LAN/runtime integration coverage.
- **FILE-020**: `Tools/VerificationReports/*` — generated test, build, startup, and visual evidence.

## 6. Testing

- **TEST-001**: Movement rules preserve finite bounds, block sprint at zero stamina/fatigue lock, recover stamina, and reduce movement speed deterministically.
- **TEST-002**: Player simulation clamps restored fatigue, exposes stable need stages, and produces identical state for identical inputs.
- **TEST-003**: Every survival recipe succeeds atomically or leaves all resource counts unchanged; capacity overflow cannot partially consume inputs.
- **TEST-004**: Weapon ballistics are deterministic for a fixed shot index/seed and fire intervals are independent of render frame rate.
- **TEST-005**: Weapon protocol round trips preserve owner, sequence, aim state, and shot result while rejecting malformed values.
- **TEST-006**: AI perception uses hysteresis and deterministic wander selection, and clients cannot invoke authoritative attack behavior.
- **TEST-007**: HUD exposes labeled needs and status states, uses safe-area anchors, contains no control-guide copy, and has redundant non-color cues.
- **TEST-008**: LAN clients cannot mutate world, vitals, inventory, campfire, admin state, sprint authority, or damage results.
- **TEST-009**: Host-authoritative combat applies damage once and publishes a targeted hit/miss result.
- **TEST-010**: Full EditMode and PlayMode suites complete with zero failures and no runtime errors/assertions.
- **TEST-011**: Windows startup smoke reports ready state with zero runtime errors.
- **TEST-012**: Gameplay capture creates a non-empty PNG and a non-empty diagnostic log.

## 6. Verification Evidence

- **EditMode full suite:** `101/101` passed, `0` failed — `Tools/VerificationReports/editmode-network-contract-final-20261212.xml`
- **PlayMode full suite:** `31/31` passed, `0` failed — `Tools/VerificationReports/playmode-network-contract-final-serial-20261212.xml`
- **Targeted protocol tests:** writer/reader validation, vitals, weapon result, inventory, and campfire cases all passed — `Tools/VerificationReports/editmode-writer-validation-green-20261212.xml`
- **Windows build after network contract hardening:** succeeded — `Tools/VerificationReports/build-network-contract-final-20261212.log`
- **Player startup smoke:** `passed=True`, progress `100`, playable `9/9`, live ring `121/121`, `runtimeErrors=0` — `Tools/VerificationReports/startup-network-contract-final-20261212.log`
- **Previous visual evidence:** `Tools/VerificationReports/aaa-baseline-gameplay-20261212.png`
- **Repository state:** no baseline commit exists; the working tree remains intentionally uncommitted and no reset/revert was performed

## 7. Risks & Assumptions

- **RISK-001**: Protocol field additions can break an old client build; the package therefore keeps the protocol versioned internally and requires host/client from the same project build.
- **RISK-002**: Zombie and weapon components are not present in every runtime prefab; the network player prefab and builder must be updated together.
- **RISK-003**: Large scene/prefab edits can introduce missing meta files or duplicate GUIDs; automated active-tree checks gate completion.
- **RISK-004**: Procedural audio can increase CPU cost; voice counts and clip durations are bounded and category routed.
- **RISK-005**: Existing staged/deleted legacy assets make the repository diff unusually large; no reset or revert will be used.
- **ASSUMPTION-001**: The host is the only authority for multiplayer simulation state.
- **ASSUMPTION-002**: Unity command-line batch execution remains available at `C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe`.
- **ASSUMPTION-003**: Active runtime validation uses `Assets/DuskNext/Scenes/DuskNext.unity` and the network prefab at `Assets/DuskNext/Prefabs/DuskNextNetworkPlayer.prefab`.

## 8. Related Specifications / Further Reading

- `plan/upgrade-project-dusk-comprehensive-v1.md`
- Unity URP 17.6 shader and renderer documentation bundled with the project packages
- Mirror networking message serialization and channel conventions used by `DuskNextNetworkProtocol`

---
goal: Project Dusk — comprehensive gameplay, world, UI, networking, persistence, and quality upgrade
version: 1.0
date_created: 2026-12-12
last_updated: 2026-12-12
owner: Single primary OpenCode developer
status: 'Completed'
tags: [upgrade, gameplay, world-generation, ui, networking, persistence, testing]
---

# Introduction

![Status: Completed](https://img.shields.io/badge/status-Completed-brightgreen)

Project Dusk's comprehensive gameplay, world, UI, LAN authority, persistence, regression-test, and Windows-build work is complete. The implementation was performed by one primary developer without subagents; Unity batch execution was kept exclusive to that developer to avoid project-lock conflicts.

The active source-of-truth trees are `Assets/_Core`, `Assets/_Infrastructure`, `Assets/Features`, `Assets/Presentation`, and `Assets/Editor`. Legacy, archive, recovery, and third-party trees were not used as implementation targets.

## 1. Delivered Scope

- Eight realistic weather regimes with physically coherent measurements, smooth automatic transitions, queued admin requests, seasonal/diurnal temperature, precipitation-aware surface wetness, and continuous manual-regime temperature/wetness/lightning evolution.
- Host-only F8 administration for weather, time, freeze, atmosphere, and graphics; LAN clients see host-only controls and cannot mutate authoritative time or weather.
- Host-authoritative LAN world, player vitals, inventories, campfires, survival requests, and transform state.
- Per-connection replay, sequence, payload, and rate-limit validation for untrusted Mirror requests.
- Atomic, corruption-tolerant persistence with `.bak` recovery, schema normalization, bounded inventories, and bounded campfire fuel.
- Deterministic seed-based world generation, deterministic spawn decoration, full world rebuild after an authoritative client seed change, and deterministic `9/9` playable plus `121/121` live-chunk streaming.
- Authoritative inventory presentation in the inventory panel.
- Complete EditMode and PlayMode regression coverage, a successful Windows development build, and a headless player startup smoke test.

## 2. Requirements & Constraints

- **REQ-001**: Preserve the current `WeatherKind` contract and the completed realistic weather/admin-trigger behavior.
- **REQ-002**: Preserve deterministic world generation for a given seed and keep host-authoritative LAN state.
- **REQ-003**: Repair concrete defects in gameplay, survival, combat, crafting, campfires, world streaming, environment, UI, networking, persistence, and project tooling.
- **REQ-004**: Add regression coverage for every corrected invariant that can be tested deterministically.
- **REQ-005**: Produce a clean Unity script compilation with zero compiler errors or warnings.
- **REQ-006**: Run the complete EditMode and PlayMode suites after integration.
- **REQ-007**: Verify normal startup, loading progress, playable area creation, chunk streaming, and absence of runtime exceptions.
- **REQ-008**: Produce a successful Windows development build and a headless smoke-test result.
- **REQ-009**: Preserve all pre-existing user work; never reset, revert, commit, push, or merge without explicit instruction.
- **REQ-010**: Deliver a final report containing changed areas, test totals, known failures, artifact paths, and residual risks.
- **SEC-001**: Server-authoritative network state must not trust client-supplied admin weather, inventory, health, or transform mutations.
- **SEC-002**: Save data must use schema-aware, corruption-tolerant, atomic or safely recoverable writes.
- **CON-001**: Unity Editor version is `6000.6.11f1`; package and project versions remain unchanged.
- **CON-002**: A single primary developer owns implementation and Unity execution; no subagents or concurrent Unity instances were used.
- **CON-003**: Legacy, archive, recovery, and third-party trees are excluded unless a current source dependency is proven broken.
- **CON-004**: Source changes compile under the repository's C#/.NET Standard profile and preserve `.meta` GUID stability.
- **GUD-001**: Prefer small, cohesive fixes with explicit invariants over broad speculative rewrites.
- **GUD-002**: Keep diagnostics deterministic, seed-stable, and independent of wall-clock timing where possible.
- **GUD-003**: Keep UI behavior event-driven where practical and avoid per-frame allocations or duplicate listeners.
- **PAT-001**: Use host authority for mutable session state and broadcast validated snapshots.
- **PAT-002**: Use deterministic seed-based generation and bounded pooling for world/runtime objects.
- **PAT-003**: Use EditMode tests for pure state/invariants and PlayMode tests for component lifecycle and rendering behavior.

## 3. Implementation Steps

### Implementation Phase 1 — Baseline and ownership

- GOAL-001: Establish a reproducible baseline and preserve a single-owner integration workflow.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-001 | Capture the Unity version, project checker/compiler evidence, weather-focused results, full-suite baselines, and known failures in `Tools/VerificationReports/`. | ✅ | 2026-12-12 |
| TASK-002 | Keep implementation and Unity batch execution under one primary developer to avoid file and project-lock conflicts. | ✅ | 2026-12-12 |
| TASK-003 | Preserve and integrate the realistic weather implementation, including eight F8 triggers, host-only manual weather, dynamic wetness/lightning, queued transitions, persistence, and bounded particle/fog presentation. | ✅ | 2026-12-12 |

### Implementation Phase 2 — Domain implementation

- GOAL-002: Repair every active gameplay domain while preserving deterministic and authoritative behavior.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-004 | Audit and repair player vitals, survival resources, inventory/resource invariants, weapon/ammo transitions, campfire fuel/heat/save behavior, crafting data flow, null safety, and exploitable mutation paths under the active feature trees. | ✅ | 2026-12-12 |
| TASK-005 | Audit and repair deterministic generation, spawn safety, chunk streaming lifecycle, terrain/road intersections, environment effects, pooling/leaks, and frame-time regressions under `Assets/Features/World` and `Assets/Features/Environment`. | ✅ | 2026-12-12 |
| TASK-006 | Audit and repair HUD/menu/admin/inventory/map responsiveness, focus and navigation, cursor lifecycle, localization/readability, duplicate listeners, null handling, and safe-area behavior under `Assets/Presentation`. | ✅ | 2026-12-12 |
| TASK-007 | Audit and repair Mirror registration, host authority, spawn/despawn/disconnect, reconnect/seed handling, replicated-state validation, save/load authority, duplicate handlers, and client/server lifecycle. | ✅ | 2026-12-12 |
| TASK-008 | Audit and repair core RNG/event/loading contracts, persistence atomicity/migration/corruption handling, build tooling, test reliability, and the known baseline EditMode failures. | ✅ | 2026-12-12 |

### Implementation Phase 3 — Integration and regression repair

- GOAL-003: Reconcile changes and convert every confirmed defect into a deterministic regression check.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-009 | Review the active-source changes for API drift, duplicated logic, accidental legacy edits, ownership violations, and preservation of existing user work; resolve overlaps centrally. | ✅ | 2026-12-12 |
| TASK-010 | Integrate fixes and add focused EditMode/PlayMode tests for corrected invariants without weakening existing assertions. | ✅ | 2026-12-12 |
| TASK-011 | Resolve the baseline `SpawnCity_ContainsTerrainRoadsInteriorsVehiclesAndEquipment`, `Hud_ContainsNoGuidanceOrControlsPrompts`, and `Flashlight_DefaultsOffTogglesAndFollowsCamera` failures. | ✅ | 2026-12-12 |
| TASK-012 | Run Unity compilation/import integrity validation and require zero compiler errors and zero compiler warnings in the final logs. | ✅ | 2026-12-12 |

### Implementation Phase 4 — Integrated verification and build

- GOAL-004: Prove the integrated project compiles, tests, starts, streams, and builds.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-013 | Compile all Unity assemblies in batch mode and require zero `error CS` and zero `warning CS` matches. | ✅ | 2026-12-12 |
| TASK-014 | Run the complete EditMode suite and require every test to pass (`71/71`). | ✅ | 2026-12-12 |
| TASK-015 | Run the complete PlayMode suite and require every test to pass (`22/22`). | ✅ | 2026-12-12 |
| TASK-016 | Run the normal startup/headless smoke test and verify loading reaches 100%, the `3x3` playable area exists, the `121`-chunk live ring completes, and no runtime exception occurs. | ✅ | 2026-12-12 |
| TASK-017 | Build the Windows player and verify the executable plus required data files are produced. | ✅ | 2026-12-12 |

### Implementation Phase 5 — Acceptance and handoff

- GOAL-005: Close the plan only when all deliverables and evidence are complete.

| Task | Description | Completed | Date |
|------|-------------|-----------|------|
| TASK-018 | Perform the final standards/security/diff review, remove only newly introduced temporary artifacts, and confirm no secret, duplicate GUID, missing `.meta`, or unintended build artifact is present. | ✅ | 2026-12-12 |
| TASK-019 | Update this plan to `Completed`, record final test/build totals and artifact paths, and identify remaining non-blocking risks. | ✅ | 2026-12-12 |
| TASK-020 | Deliver the user-facing summary of implemented features, corrected defects, verification evidence, residual risks, and the uncommitted working-tree state. | ✅ | 2026-12-12 |

## 4. Verification Evidence

| Gate | Result | Evidence |
|------|--------|----------|
| EditMode acceptance | `71/71` passed, `0` failed, `0` skipped | `Tools/VerificationReports/editmode-acceptance-20261212.xml` and `.log` |
| PlayMode acceptance | `22/22` passed, `0` failed, `0` skipped | `Tools/VerificationReports/playmode-acceptance-20261212.xml` and `.log` |
| Focused corrupt-weather regression | `1/1` passed | `Tools/VerificationReports/editmode-final-review-targeted-20261212.xml` |
| Focused persistence normalization/recovery | `2/2` passed | `Tools/VerificationReports/editmode-final-review-persistence-20261212.xml` |
| Focused client persistence/admin authority | `1/1` passed | `Tools/VerificationReports/playmode-final-review-persistence-20261212.xml` |
| Focused client admin time/weather authority | `1/1` passed | `Tools/VerificationReports/playmode-final-review-admin-authority-20261212.xml` |
| Compiler/log hygiene | No `error CS`, `warning CS`, compilation failure, unhandled exception, null-reference assertion, or test assertion failure in final logs | Final EditMode, PlayMode, and build logs |
| Windows build | Succeeded; executable and data directory produced | `Tools/VerificationReports/build-final-authority-20261212.log`; `Builds/DuskNext-Realism/DuskNext-Realism.exe`; `Builds/DuskNext-Realism/DuskNext-Realism_Data/` |
| Player startup smoke | `passed=True`, `progress=100`, playable `9/9`, live ring `121/121`, `runtimeErrors=0`, ready in `9.85s` | `Tools/VerificationReports/startup-final-authority-20261212.log` |
| Security scan | `0` secret/private-key/API-token matches in active source, plan, and verification text | Final acceptance review |
| Unity asset integrity | `253` `.meta` files inspected, `0` duplicate GUIDs, `0` missing `.meta` files | Final acceptance review |
| Temporary artifact scan | `0` `.tmp`, `.bak`, `.orig`, `.rej`, editor backup, or OS temp files in active source trees | Final acceptance review |
| Whitespace/style review | `0` trailing-whitespace lines in all files touched by this implementation | Final acceptance review |

The Unity-generated `DuskNext-Realism_BackUpThisFolder_ButDontShipItWithYourGame` directory was removed after the final build. `Builds/` and Unity logs remain ignored by `.gitignore`; test XML summaries remain intentionally available as acceptance evidence.

## 5. Key Files

- **FILE-001**: `Assets/_Core/` — core types, events, loading, RNG, persistence, and runtime contracts.
- **FILE-002**: `Assets/_Infrastructure/Networking/` — Mirror protocol registration, serializers, request guard, and message contracts.
- **FILE-003**: `Assets/Features/Player/` — player controller, camera, vitals, inventory, flashlight, and survival interactions.
- **FILE-004**: `Assets/Features/Combat/` and `Assets/Features/Crafting/` — weapon, damage, anomaly, crafting, and inventory flows.
- **FILE-005**: `Assets/Features/Campfire/` and `Assets/Features/Weather/` — heat/fuel/camp persistence, deterministic weather, and survival rules.
- **FILE-006**: `Assets/Features/World/` — generation, city construction, spawn protection, and chunk rendering.
- **FILE-007**: `Assets/Features/Environment/` — rain, puddles, radiation, sky, and surface-wetness behavior.
- **FILE-008**: `Assets/Presentation/` — HUD, menus, settings, atmosphere, environment presentation, and runtime integration.
- **FILE-009**: `Assets/Editor/Debug/` and `Assets/Editor/PlayModeTests/` — deterministic regression and integration coverage.
- **FILE-010**: `Tools/VerificationReports/` — XML test results, Unity logs, build evidence, and final verification artifacts.
- **FILE-011**: `Assets/Editor/BuildTools/DuskNextSceneBuilder.cs` — generated scene/player prefab and Windows build entry point.

## 6. Testing Matrix

- **TEST-001**: Unity compilation/import integrity validation passes with zero compiler errors and warnings.
- **TEST-002**: Full EditMode suite passes with a zero failed-test count.
- **TEST-003**: Full PlayMode suite passes with a zero failed-test count.
- **TEST-004**: All eight `WeatherKind` admin buttons trigger their exact regime and preserve realistic profile constraints.
- **TEST-005**: Manual wetness/lightning evolve, automatic transitions remain continuous, and corrupt saved measurements fall back to a realistic regime.
- **TEST-006**: Gameplay resources, vitals, weapon/ammo, campfire, crafting, and inventory invariants pass deterministic state tests.
- **TEST-007**: World generation remains deterministic for the same seed and chunk streaming maintains `9/9` playable and `121/121` live chunks.
- **TEST-008**: LAN state mutation is host-authoritative; replay, payload, rate-limit, inventory, vitals, transform, persistence, admin time, and admin weather client paths are rejected or isolated.
- **TEST-009**: UI panels open/close cleanly, restore cursor state, expose focusable controls, and remain within safe layout bounds.
- **TEST-010**: Startup reaches 100% loading, creates the playable area, streams all live chunks, and logs no exceptions.
- **TEST-011**: The Windows player builds and launches through the existing startup smoke-test path.

## 7. Residual Risks & Non-Blocking Notes

- **RISK-001**: LAN authority is verified with Mirror integration seams, loopback sessions, and deterministic protocol tests; a physical multi-machine soak test across varied firewalls/NATs was not part of the automated acceptance run.
- **RISK-002**: The repository has no baseline commit and contains a very broad staged/untracked working tree. No `reset`, `revert`, commit, push, or merge was performed; final review therefore used active-tree scans plus explicit inspection of all implementation-touched files.
- **RISK-003**: Several migrated legacy-format feature files retain tab indentation and 17 trailing-space instances in three files. The implementation-touched files have zero trailing whitespace; broad reformatting was intentionally avoided to preserve pre-existing user work.
- **RISK-004**: The verified artifact is a Windows development build. Store signing, notarization, installer packaging, and production certification remain release-engineering tasks outside this iteration.
- **RISK-005**: Generated legacy `Assets/DuskNext` scene/prefab/material output remains outside the active source-of-truth scope and is regenerated by the build tool.

## 8. Handoff State

- All plan tasks are complete and all final acceptance gates pass.
- Final code state is uncommitted, unpushed, and unmerged, as requested.
- Windows player artifact: `Builds/DuskNext-Realism/DuskNext-Realism.exe`.
- Final test reports: `Tools/VerificationReports/editmode-acceptance-20261212.xml` and `Tools/VerificationReports/playmode-acceptance-20261212.xml`.
- Final build log: `Tools/VerificationReports/build-final-authority-20261212.log`.
- Final startup log: `Tools/VerificationReports/startup-final-authority-20261212.log`.

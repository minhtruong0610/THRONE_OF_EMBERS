# Migration progress

| Phase | Status | Notes |
|---|---|---|
| 1. Source analysis | **Done** | `MIGRATION_ANALYSIS.md`; all 26 scripts, scene, 5 prefabs, sprite metas, mock-ups read. |
| 2. Unity project setup | **Done (unopened)** | Folder structure, asmdefs, manifest, `ProjectVersion.txt`, art imported (40 sprites), shader, editor builder. Never opened in Unity. |
| 3. Core gameplay | **Implemented + Tested (logic)** | Board, matching, cascades, specials, 12 abilities in `DragonChess.Core`; 92 headless checks. Presentation implemented, not run. |
| 4. Combat | **Implemented + Tested (logic)** | Player/enemy state, timers, buffs, win/lose, level flow. Presentation implemented, not run. |
| 5. UI / visuals | **Implemented, unverified** | Builder reconstructs the full scene/prefabs; coroutine tweens; additive glow shader. Audio/particles: none exist in source. |
| 6. Testing / optimisation | **Partial** | Headless tests done; Unity play-testing and profiling **not done**. |
| 7. Final verification | **Not done** | Requires opening in Unity 6.7 (see TEST_CHECKLIST §B). |

## Verification actually performed
* `DragonChess.Core` compiled and tested with .NET 8 (0 errors, 92/92 checks).
* Runtime + Editor compiled against hand-written Unity API stubs (0 errors).
* **Not** performed: opening in Unity, shader compile, builder execution, play-testing.

## Risks to check first when opening in Unity
1. Package versions in `Packages/manifest.json` and the `Unity.InputSystem` reference in `DragonChess.Editor.asmdef`.
2. Builder run: look for `[DragonChess] Missing …` errors in the Console (serialized-field names are linked by string).
3. `DragonChess/UIAdditive` shader compile (glow on special gems).
4. Enemy portrait size (DEV-02) and HP-bar look (DEV-09) vs. your intent.
5. Chain Frost damage (spec: per bounce; code: once).

## Next steps
Open in Unity → fix any compile/builder issues → run TEST_CHECKLIST §B → tune `GameTuning` → optionally add audio/VFX (none existed) and a pause feature (button is inert, as in the original).

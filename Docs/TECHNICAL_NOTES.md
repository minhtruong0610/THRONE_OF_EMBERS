# Technical notes

## 1. Opening the project

1. Unity Hub → Add project from disk → this folder, Editor **6000.7.0f1** (as requested; I could not confirm that editor build exists — if Hub offers another 6000.x, it should work as well).
2. On first open Unity resolves `Packages/manifest.json` (uGUI 2.0.0, Input System 1.14.0 — versions chosen from knowledge of Unity 6.0-era packages; **adjust in Package Manager if Unity reports an unresolved version**).
3. After compilation, `DragonChessAutoBuild` runs once and calls `DragonChessProjectBuilder.BuildAll()`, which generates: sprite import settings, ScriptableObjects, material, 4 prefabs and `Scenes/Game.unity` (added to Build Settings). Re-run any time via **Dragon Chess ▸ Build Project Assets**. Headless: `Unity -batchmode -projectPath . -executeMethod DragonChess.EditorTools.DragonChessProjectBuilder.BuildAllBatch -quit`.
4. Open `Assets/DragonChess/Scenes/Game.unity`, press Play, pick a level.

Why a builder instead of committed `.unity` / `.prefab` files: those files contain editor-generated GUIDs and component fileIDs; hand-writing them without Unity risks silently broken references, while editor code uses the real serialization API. **Consequence: scene/prefab/ScriptableObject assets do not exist in this deliverable until Unity has run the builder.**

## 2. Architecture

```
DragonChess.Core      (asmdef, noEngineReferences — no UnityEngine at all)
  Data/       GemType, SpecialGemType, GridPos, GemData, IRandom, LevelData/LevelCatalog, DamageFormulas
  Abilities/  HeroAbilities (12 ability table), ResolutionEngine (+AbilityTimings)
  Board/      BoardModel (grid, swap, gravity/refill, shuffle)
  Matching/   MatchDetector, MatchInfo/MatchGroup
  Combat/     PlayerState, EnemyState
  Session/    GameSession (state machine + combat glue), BoardEvents
DragonChess.Runtime   (uGUI presentation, references Core)
  Core/ GameManager (composition root)   Board/ BoardView, GemView   Combat/ EnemyView, PlayerView, StatusEffect*
  UI/ HUDController, HpBarView, PanelBase, GameOverPanel, LevelSelectPanel, EnemyInfoPopup
  Effects/ DamagePopup(+Spawner), MatchScorePopup(+Spawner)   Data/ GameTuning, GameArt, LevelCatalogAsset, GemPalette
  Utilities/ Easing, Tween, Barrier
DragonChess.Editor    DragonChessProjectBuilder (+ auto-run)
```

### The key decision: logic emits events, the view plays them

`ResolutionEngine.Resolve()` is a lazy C# iterator that yields `BoardEvent`s (`Highlight`, `DestroyGems`, `Collapse`, `Ability`, `Convert`, `Wait`…). **The model is already mutated when an event is yielded.** `BoardView.PlayResolution` takes one event, applies its gameplay effects via `GameSession.Apply`, plays its animation, then asks for the next. Therefore:

* match detection, scoring, abilities and RNG never wait on an animation (original: logic and `await tween` interleaved);
* a slow/cancelled animation cannot create duplicate matches or desync the grid — the grid is already correct;
* the same engine runs headless in tests (92 checks, incl. a 9,000-resolution fuzz test with board invariants);
* restarting simply drops the iterator and stops the coroutines (`BoardView.Rebuild`).

Combat is likewise pure: `EnemyState` owns its attack clock (wind-up 0.2 s → damage → recovery 0.2 s); `EnemyView` plays the lunge when `AttackStarted` fires.

### Events and lifetimes
All cross-system communication is C# `event Action<…>` on `GameSession` / `PlayerState` / `EnemyState`. Every view subscribes in `Initialize` and unsubscribes in `OnDestroy` (no lambdas are subscribed, so removal is exact; duplicate subscription is impossible because `Initialize` is called once by `GameManager.Start`).

### Performance
* Gem views, status chips and both popup kinds are pooled (`Stack<T>`); the board pre-warms 80 gem views; no `Instantiate/Destroy` during normal play.
* No `Update` on gems/popups (coroutines only run while animating); `StatusEffectItem.Update` runs only on visible chips; `GameManager.Update` is one call to `session.Tick`.
* No LINQ in gameplay code. Per-resolution allocations are small lists/events (iterator + `GemData` objects); no per-frame allocations in the steady state.
* Large art uses CompressedHQ, mipmaps off.

### Input
uGUI pointer events (`IPointerDownHandler`/`IPointerUpHandler`) work with either Input System (via `InputSystemUIInputModule`, chosen with `#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER`) or the legacy module. Swipe distance is converted to canvas units with `Canvas.scaleFactor`, so the 20-unit threshold is resolution independent.

## 3. Deviations from the Cocos behaviour

| ID | Deviation | Why |
|---|---|---|
| DEV-01 | Enemy name label is wired and updated | Original's `enemyNameLabel` was unassigned in the scene (obvious wiring omission) |
| DEV-02 | Enemy portrait capped at `GameTuning.enemyPortraitMaxSize` (260; 0 = native size) | Original auto-sized to ≥480 px and overflowed the 280 px column onto the board. **Please confirm the intended size.** |
| DEV-03 | Enemy attack is cancelled when the enemy is deactivated or the game restarts | Original tween callback could damage the player after victory/restart |
| DEV-04 | Restart / new level cancels the in-flight resolution | Original's pending `await` chain kept mutating the regenerated board |
| DEV-05 | A press rejected on pointer-down cannot turn into a swipe on release | Stale `touchStartPos` in original |
| DEV-06 | Moving a gem does not cancel its "scale back to 1" | `stopAllByTarget` side effect in original |
| DEV-07 | Score/combo texts initialised at game start; score reset on restart | Placeholder strings / stale score in original |
| DEV-08 | Shuffle retry cap 20 → 200 | 20 left a pre-matched board in ~11 % of shuffles (measured) |
| DEV-09 | HP bar = background + coloured fill + the original travelling handle | Original had only a slider handle; its default sprites are not in the upload |
| DEV-10 | `Defeat` cannot override `Victory` (or vice-versa) | Race in original |
| DEV-11 | Legacy `UnityEngine.UI.Text` + `Outline` instead of TextMeshPro | TMP needs "Import TMP Essentials" (an interactive step); `LegacyRuntime.ttf` works out of the box |
| DEV-12 | Popups genuinely return to their pools | Original destroyed them |
| DEV-13 | Buttons use Unity colour-tint, not sprite swap | Cocos default button sprites not available |

### Quirks intentionally preserved
* Chain Frost applies its 15 damage **once** (spec table says per bounce) — see analysis finding #10; one-line change in `HeroAbilities`/engine if wanted.
* Special gems stay at 1.15× scale after the highlight (the highlight tween is never undone).
* Debug "4"/"5" labels on special gems are visible (toggle: `GameTuning.showSpecialLabel`).
* Score keeps accumulating while a victory resolution finishes; the panel shows the score at the moment of death.
* Unused-but-present code is ported inert: `DamageFormulas.CalculateMatchDamage/AreaBombDamage`, `GameState.EnemyTurn`, inert Pause button, Winter Wyvern hero (implemented, no level uses it).
* "Column up" fires towards higher Y (screen top); the original comment says "towards the enemy", which is stale (enemy is to the right).
* Match damage counts the gem that becomes a special; ability-destroyed gems deal no extra match damage.

## 4. Testing
`Tools~/CoreTests` (ignored by Unity because of the `~`) compiles the *same* `Scripts/Core/**/*.cs` files with .NET 8 and runs 92 checks: `cd Tools~/CoreTests && dotnet run`. Output of the last run: `Docs/TEST_RESULTS.txt`.
Runtime/Editor code was compiled against hand-written Unity API stubs (types and member names only — it proves internal consistency, **not** that Unity accepts every call).

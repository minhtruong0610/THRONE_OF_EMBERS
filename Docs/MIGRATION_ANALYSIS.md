# Dragon Chess — Migration Analysis (Cocos Creator 3.8.8 → Unity 6)

Source analysed: the uploaded `assets/` folder (276 files incl. `.meta`, ~3,030 lines of TypeScript, 1 scene, 5 prefabs).
Everything below was read from the source; nothing is assumed. Items that could **not** be verified are listed in §9.

## 1. What the game is

A single-screen, landscape (1280×720) **match-3 duel**. The player swaps gems on an 8×8 board; matches damage the enemy.
Matching 4 / 5+ gems of one colour creates a **special ability gem** which fires a hero-specific ability when it is later
matched or destroyed. The enemy attacks on a real-time timer; the player loses at 0 HP, the enemy at 0 HP means victory.
5 levels (enemies), selected from a level-select panel.

## 2. Original architecture (Cocos)

| Layer | Scripts | Responsibility |
|---|---|---|
| Core | `GameManager`, `GameState`, `LevelData` | Wires every component via `@property` refs; owns the state machine (`PlayerInput → ResolvingBoard → PlayerInput`, `Victory`, `Defeat`; `EnemyTurn` is declared but never entered); level flow; routes events (damage → enemy HP, popups, status chips). |
| Board | `BoardManager`, `BoardCell`, `Gem`, `GemType`, `MatchDetector`, `MatchResolver`, `AbilityRunner`, `HeroAbilities` | Grid + gem nodes, swipe input, swap/validate, match scan, resolve loop, ability execution. Logic and tweens are interleaved with `await`. |
| Combat | `PlayerCombat`, `EnemyCombat`, `DamageSystem`, `StatusEffectItem`, `Enemy/PlayerStatusPanel` | HP, timers (stun, slow, lifesteal, heal-over-time), enemy attack timer + lunge tween, status chips. |
| UI | `HUDController`, `GameOverPanel`, `LevelSelectPanel`, `EnemyInfoPopup`, `DamagePopup(+Spawner)`, `MatchScorePopup(+Spawner)` | HP bars, combo, score, panels, floating text. |
| Utilities | `TweenUtils` | `wait()` and `tweenPromise()` helpers (promise-wrapped tweens). |

Communication: `EventTarget`-style emitters on `BoardManager` / `MatchResolver` / `EnemyCombat` / `PlayerCombat`, subscribed to by `GameManager`.
Animation: **100 % code-driven `tween()`**. `Animations/` is empty; no `.anim`, no particle systems, no audio, no fonts.

## 3. Game flow

1. `GameManager.start` → hides panels, shows **Level Select**, enemy inactive (no board yet).
2. Pick level → `applyLevel` (enemy HP/damage/interval, name, portrait) → `startGame`: reset player/enemy, `generateBoard`, state `PlayerInput`, enemy active.
3. Player swipes a gem ≥ 20 canvas-px (dominant axis) → neighbour. State → `ResolvingBoard`.
4. Swap animates (0.15 s). If **no match anywhere** on the board → swap back, state → `PlayerInput`.
5. Otherwise `MatchResolver.resolveAll` loop (see §5), repeated until the board is stable (cascades, `combo` counter).
6. State → `PlayerInput`; if the board has no possible move → shuffle (blocks input).
7. Enemy HP 0 → Victory panel; player HP 0 → Defeat panel (Restart = same level, Levels = back to select).

## 4. Rules and numbers (all taken from code/scene)

* Board 8×8, cell 90 px, gems: 6 colours; initial fill avoids any 3-in-a-row (`pickNonMatchingType`); refill is uniformly random (may cascade).
* Match: run of ≥3 in a row/column (compared to the run's first gem). Horizontal + vertical runs of the same colour that **share a cell are one group** (L/T/+).
* Special gem: **normal** (non-special) gem count in the group: 4 → Match4, ≥5 → Match5. Spawn cell = middle normal cell of the group list (insertion order), skipping already-claimed cells. Existing special gems inside a match fire and are destroyed; they do not count towards making a new special.
* Damage: `damagePerGem` (1) × all matched cells (including the cell that becomes special). Ability damage is flat and separate.
* Score per group: base 100/200/400 (3/4/5+) + 25×(combo−1) + 150 if group ≥4.
* Enemy attack: every `attackInterval` s of *effective* time: lunge 0.2 s, damage lands at the end of the first leg, 0.2 s return. Timer paused while stunned or attacking; slowed to (100−slow%)% speed. Level table: HP 120/160/200/240/280, DMG 8–12, interval 4.5→3.5 s. Player HP 500 (scene value; the script default 200 is overridden).
* Player buffs: lifesteal (heal = round(match dmg × pct/100) for a duration), Cold Embrace (heal 150 over 8 s + immune to enemy damage).
* 12 abilities (6 heroes × Match4/Match5) — table in `HeroAbilities.ts`, reproduced 1:1 in `Core/Abilities/HeroAbilities.cs`. Board effects: column-up, square r=2, 8-neighbours, N random within r, N random anywhere, 12-bounce chain, convert N, convert a whole colour.
* Chain reactions: a special gem destroyed by another ability is queued (cap 64). Newly created special gems are protected from the same step's ability effects.
* Dead board: any adjacent swap that yields a type-match is a "move"; otherwise Fisher-Yates shuffle of types+special flags, retry if the result already contains a match.

## 5. Resolution loop (MatchResolver.resolveAll)

`find matches → combo++ → highlight (scale 1.15, 0.08 s) → per group: score popup, decide special → destroy list = matched minus special spawn cell → collect special triggers → emit damage + score → destroy anim (0.2 s) → promote spawn cell to special → run ability queue → collapse + refill (bounce) → wait 0.12 s → re-scan`.

## 6. Scene and prefab hierarchy (game.scene)

```
Canvas 1280×720
  BG                      black full-screen sprite (Cocos built-in splash, tinted black)
  Board (720×720)
    BoardManager node     gems are parented here; Gem prefab instances
    MatchScorePopupSpawner
  HUDController node
    ComboLabel (-500,-227)  ScoreLabel (-500,-260)  PauseButton (578,-332) [no handler]
    EnemyArea (500,0)   EnemyCombat(visual) → portrait sprite (0,109); EnemyStatusPanel (0,-80); EnemyHPBar (0,-150); EnemyNameLabel (-20,200); EnemyInfoButton (120,200)
    PlayerArea (-500,0) PlayerCombat(visual, no sprite); PlayerStatusPanel (0,-80); PlayerHPBar (0,-150)
    DamagePopupSpawner
  GameOverPanel · LevelSelectPanel · EnemyInfoPopup   (later siblings = drawn on top)
Prefabs: Gem (90², Glow 150² additive + Icon 80² + "4/5" label), Cell, StatusEffectItem (64×86), DamagePopup, MatchScorePopup
```

## 7. Dependencies

`GameManager` references everything. `BoardManager → MatchDetector/MatchResolver/AbilityRunner/HeroAbilities`; `MatchResolver → DamageSystem, AbilityRunner`; `AbilityRunner → HeroAbilities, BoardManager (destroy/convert/collapse)`. `UI/*` and `Combat/*` have no dependency on Board code (only on events/data), which made the logic/presentation split straightforward.

## 8. Defects and risks found in the original

| # | Finding | Evidence | Unity decision |
|---|---|---|---|
| 1 | Enemy name never shown: `HUDController.enemyNameLabel` is null in the scene although `EnemyNameLabel` exists | scene dump | **Fixed** (DEV-01) |
| 2 | In-flight enemy attack still damages the player after Victory (could show Defeat after Victory) or after Restart | `performAttack` tween callback | **Fixed** (DEV-03/10) |
| 3 | Restart/Levels during board resolution leaves the old async `resolveAll` mutating the new board | no cancellation | **Fixed** (DEV-04) |
| 4 | Touch that starts on a moving gem keeps a stale `touchStartPos` → phantom swipe on release | `Gem.onTouchEnd` | **Fixed** (DEV-05) |
| 5 | `moveTo` calls `stopAllByTarget`, cancelling the deselect "scale back to 1" tween → gem can stay slightly enlarged | `Gem.ts` | **Fixed** (DEV-06) |
| 6 | HUD shows placeholder strings ("ComboLabel", "ScoreLabel") until first event; score label not reset on restart | scene + `HUDController` | **Fixed** (DEV-07) |
| 7 | Shuffle retries only 20× → ~11 % of shuffles leave a pre-existing match | measured | **Changed** to 200 (DEV-08) |
| 8 | Enemy portrait auto-sizes to the sprite's native 512 px (`sizeMode = TRIMMED`) in a 280 px column → overflows the board | scene + sprite meta | Capped, configurable (DEV-02) |
| 9 | `Cell.prefab` is assigned to `BoardManager.cellPrefab` but never instantiated (no grid background drawn); Pause button has no handler; `EnemyTurn` state, `DamageSystem.calculateMatchDamage/AreaBombDamage`, comboMultipliers unused; Winter Wyvern never used as an enemy | grep | **Preserved** (ported, inert) |
| 10 | Spec table (`Mockup/Gem_Ability*.png`) says Chain Frost deals 15 dmg **per bounce**; code deals 15 once | mockup vs `HeroAbilities.ts` | **Code preserved**; open question for owner |
| 11 | Popup spawners pre-warm a pool, but finished popups are destroyed instead of being returned to it | `DamagePopupSpawner` / `MatchScorePopupSpawner` | Real pools (DEV-12) |
| 12 | `Sprites/old` (26 PNG) and `Sprites/Symbols` (20 PNG) + `MG_*`/`PU_*` PNGs are leftovers of an earlier prototype; none is referenced | uuid scan | Not imported |

Other observations: hero and ability names (Lina, Broodmother, Crystal Maiden, Lich, Vengeful Spirit, Winter Wyvern, Dragon Slave …) are Dota 2 names although the README says no Dota assets are used, and `Spider.png` looks like a Spider-Man mask. Worth a legal check before shipping; the migration reproduces them unchanged.

## 9. Not in the upload (documented, not invented)

* `settings/` and `project.json`: the **design resolution and fit policy** are not available. 1280×720 is inferred from the Canvas `UITransform`. Unity uses *Scale With Screen Size, Expand* so the 720-px-tall board is never cropped.
* Cocos **built-in** assets referenced by the scene (default button sprites, slider background/handle, `default_sprite_splash`): not part of the upload. Unity's built-in UI sprites / a generated white sprite are used instead.
* No audio, fonts, animation clips, particle effects exist — so "audio playback" has nothing to migrate.

## 10. Cocos → Unity mapping of concepts

| Cocos | Unity |
|---|---|
| `Component` + `@property` | `MonoBehaviour` + `[SerializeField]` |
| Inspector numbers / `LEVELS` const | `GameTuning` / `LevelCatalogAsset` ScriptableObjects |
| `EventTarget.emit/on` | C# `event Action<…>` (subscribed/unsubscribed in `Initialize`/`OnDestroy`) |
| `tween()` + `await tweenPromise` | coroutine tweens (`Tween`, `Easing`) sequenced by `BoardView` |
| `UITransform`/`Widget` | `RectTransform` (centre anchors; Canvas Scaler *Expand*) |
| `Sprite` TRIMMED + SpriteAtlas auto-trim | `Image` with full-rect sprites (same on-screen result) |
| Additive blend (SRC_ALPHA, ONE) | `DragonChess/UIAdditive` UI shader |
| `Label` + outline | legacy `Text` + `Outline` |
| `instantiate/destroy` | pools (`Stack<T>`) |

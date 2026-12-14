# Gameplay feature checklist

Status labels: Not Started · In Progress · **Implemented** (code written, compiles against stubs) · **Tested** (automated headless test passes) · **Verified** (seen working in the Unity editor — *nothing is Verified yet; no Unity editor was available*).

"Logic" = `DragonChess.Core` (pure C#, compiled and tested with .NET 8, see `TEST_RESULTS.txt`).
"View" = `DragonChess.Runtime` (needs Unity; type-checked against hand-written stubs only).

| Feature | Original (Cocos) | Unity implementation | Logic | View | Known issues |
|---|---|---|---|---|---|
| Scene/level-select flow | `GameManager.start`, `LevelSelectPanel` | `GameManager`, `LevelSelectPanel`, `GameSession.StartLevel` | Tested | Implemented | — |
| Board generation (no initial match) | `BoardManager.generateBoard` | `BoardModel.Generate` | Tested (500 seeds) | Implemented | — |
| Grid placement / cell maths | `getWorldPosition` | `BoardView.CellPos` | — | Implemented | — |
| Gem selection + pulse | `Gem.playSelectPulse` | `GemView.PlaySelectPulse` | — | Implemented | — |
| Swipe input (≥20 px, dominant axis) | `Gem.onTouchEnd` | `GemView.OnPointerUp` (uGUI events) | — | Implemented | DEV-05 |
| Adjacent swap / invalid swap back | `trySwap` | `BoardModel.TrySwap` + `BoardView.TurnRoutine` | Tested | Implemented | — |
| Horizontal / vertical match detection | `MatchDetector` | `MatchDetector.Find` | Tested | n/a | — |
| L / T / + merge into one group | `buildGroups` | `MatchDetector.BuildGroups` | Tested | n/a | — |
| Clear, collapse, refill | `collapseAndRefill` | `BoardModel.CollapseAndRefill` + `CollapseRoutine` | Tested | Implemented | — |
| Cascades / combo counter | `resolveAll` | `ResolutionEngine.Resolve` | Tested (3,895 cascades in fuzz) | Implemented | — |
| Match-4 → special gem | `getSpecialTypeForMatch` | `GemRules.SpecialForMatch` | Tested | Implemented | — |
| Match-5+ → stronger special | same | same | Tested | Implemented | — |
| Spawn cell choice (middle normal cell) | `pickSpecialSpawnCell` | `TryPickSpecialSpawnCell` | Tested | n/a | — |
| Special gem visuals (sprite, glow, label) | `Gem.setSpecialType` | `GemView.Refresh` + `UIAdditive` shader | — | Implemented | shader unverified in Unity |
| Ability: Dragon Slave / Light Strike Array | `HeroAbilities`, `AbilityRunner` | `HeroAbilities`, `ResolutionEngine.RunBoardEffect` | Tested | Implemented | — |
| Ability: Insatiable Hunger / Spawn Spiderlings | same | same | Tested | Implemented | — |
| Ability: Crystal Nova / Freezing Field | same | same | Tested | Implemented | — |
| Ability: Frost Blast / Chain Frost | same | same | Tested | Implemented | Chain Frost damage once vs spec "per bounce" (§MIGRATION_ANALYSIS #10) |
| Ability: Magic Missile / Nether Swap | same | same | Tested | Implemented | — |
| Ability: Splinter Blast / Cold Embrace | same | same | Tested | Implemented | — |
| Chained special activation (cap 64) / protected new specials | `runAbilities` | `Resolve` queue + `protectedCells` | Tested | Implemented | — |
| Score formula + score popups | `DamageSystem`, `MatchScorePopup` | `DamageFormulas`, `MatchScorePopup` | Tested | Implemented | — |
| Dead-board detection + shuffle | `hasPossibleMoves`, `shuffleBoard` | `BoardModel.HasPossibleMoves/Shuffle`, `ShuffleRoutine` | Tested | Implemented | DEV-08 |
| Enemy HP, level stats | `EnemyCombat`, `LevelData` | `EnemyState`, `LevelCatalogAsset` | Tested | Implemented | — |
| Enemy attack timer, stun, slow | `EnemyCombat.update` | `EnemyState.Tick` | Tested | Implemented | DEV-03 |
| Enemy lunge / hit pulse | `EnemyCombat` tweens | `EnemyView` | — | Implemented | — |
| Player HP, lifesteal, heal-over-time, immunity | `PlayerCombat` | `PlayerState` | Tested | Implemented | — |
| Status chips (stun/slow/buffs/hit) | `*StatusPanel`, `StatusEffectItem` | `StatusEffectPanel`, `StatusEffectItem` | — | Implemented | — |
| Win / lose + game-over panel | `GameManager`, `GameOverPanel` | `GameSession`, `GameOverPanel` | Tested | Implemented | DEV-10 |
| Restart / back to level select | same | same | Tested | Implemented | DEV-04 |
| Enemy info popup | `EnemyInfoPopup` | `EnemyInfoPopup` | Tested (text) | Implemented | — |
| HUD: HP bars, combo, score | `HUDController` | `HUDController`, `HpBarView` | — | Implemented | DEV-01/07/09 |
| Damage / ability-name popups | `DamagePopup(+Spawner)` | same (pooled) | — | Implemented | DEV-12 |
| Pause button | no handler | inert button | n/a | Implemented | by design (as original) |
| Audio | none in project | none | n/a | n/a | nothing to migrate |
| Particle effects | none in project | none | n/a | n/a | nothing to migrate |

# Test checklist

**A. Automated (headless, Core)** — run `Tools~/CoreTests`; result in `TEST_RESULTS.txt`: **92 passed, 0 failed**.

| Area | Covered | Result |
|---|---|---|
| Initial board generation | 500 seeds: full, unique ids, zero matches | Pass |
| Horizontal / vertical matches, 3/4/5 runs | yes | Pass |
| L / T / + merging; disjoint & different-colour runs stay separate | yes | Pass |
| Valid swap, invalid swap restore, non-adjacent rejected | yes | Pass |
| Match-4 → Match4 gem, Match-5 / L-shape → Match5 gem, spawn at middle normal cell | yes | Pass |
| No new special from a group that already contains a special | yes | Pass |
| Score formula, combo bonus, damage per gem | yes | Pass |
| All 12 abilities (targets, counts, damage, stun/slow/lifesteal/heal, conversions) | yes | Pass |
| Chained special activation; protected fresh specials | yes | Pass |
| Cascades + board refill | fuzz: 9,000 resolutions, 3,895 cascading, 12,269 ability fires; board full, coordinates in sync, no leftover match, clean termination | Pass |
| Enemy attack timing, stun, slow (50 %/100 %), strongest-wins rules | yes | Pass |
| Attack cancelled on victory/restart (race fix) | yes | Pass |
| Player HP, lifesteal rounding, Cold Embrace immunity + heal | yes | Pass |
| Victory, Defeat, no Defeat-after-Victory, Restart reset | yes | Pass |
| Level data text for Enemy Info popup | yes | Pass |
| Dead-board shuffle keeps types/specials/identities, no immediate match | 200 seeds | Pass |

**B. Manual in Unity — NOT YET DONE (no editor available). Please run:**

- [ ] Project opens in 6000.7.0f1, no compile errors, builder creates `Scenes/Game.unity`; no "missing script/reference" warnings.
- [ ] Level select shows 5 rows; picking one starts the game; enemy name, portrait, HP bars correct.
- [ ] Select pulse; swipe in 4 directions; short taps do not swap; valid swap resolves; invalid swap animates back.
- [ ] Rapid swipes / swiping during resolution are ignored; no phantom swipe after a rejected press.
- [ ] Match popups, combo pop, score count-up, damage popups, highlight/destroy/fall-in animations look right.
- [ ] Match-4 / Match-5 gems appear with glow (additive) and "4"/"5" label; each of the 12 abilities visibly does what the analysis table says.
- [ ] Enemy lunges every N s; Player HP drops; stun/slow chips count down; Cold Embrace blocks damage.
- [ ] Victory / Defeat panels; Restart mid-cascade; Levels button; Enemy Info popup content.
- [ ] Aspect ratios 16:9, 16:10, 21:9, 4:3, portrait-ish: board never cropped; text readable.
- [ ] Dead board → shuffle pulse; input locked while shuffling.
- [ ] Profiler: no per-frame GC in idle; no Instantiate during a cascade.

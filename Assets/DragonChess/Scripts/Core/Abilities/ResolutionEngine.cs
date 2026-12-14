using System.Collections.Generic;

namespace DragonChess.Core
{
    /// <summary>Tunable resolution numbers (originally Inspector fields on MatchResolver).</summary>
    public sealed class ResolutionSettings
    {
        /// <summary>Damage per gem cleared by a match (Dragon Chess: every matched gem = 1 point).</summary>
        public int DamagePerGem = 1;
        /// <summary>Seconds gems stay highlighted before being destroyed.</summary>
        public float HighlightDelay = 0.08f;
        /// <summary>Pause between chain-reaction steps, for readability.</summary>
        public float BetweenChainDelay = 0.12f;
    }

    /// <summary>Fixed pacing values from AbilityRunner.ts (presentation hints carried in the events).</summary>
    public static class AbilityTimings
    {
        public const float ColumnUpStagger = 0.04f;
        public const float RandomNearbyStagger = 0.03f;
        public const float RandomAnywhereStagger = 0.08f;
        public const float ChainBounceWait = 0.08f;
        public const float ConvertWait = 0.25f;
        public const int MaxChainedAbilities = 64;
    }

    /// <summary>A special gem whose ability must fire (it was matched, or destroyed by another ability).</summary>
    public readonly struct TriggeredAbility
    {
        public readonly GemType GemType;
        public readonly SpecialGemType Special;
        public readonly GridPos Pos;
        public TriggeredAbility(GemType gemType, SpecialGemType special, GridPos pos) { GemType = gemType; Special = special; Pos = pos; }
    }

    /// <summary>
    /// The full resolution pipeline (MatchResolver.resolveAll + AbilityRunner) as a lazy event generator:
    /// Match found -> highlight -> score/damage -> destroy -> create special gems -> run abilities (with chains)
    /// -> collapse + refill -> re-scan for cascades -> repeat. Each yielded event describes a model change that
    /// has already happened; nothing in here waits on, or knows about, animation.
    /// </summary>
    public sealed class ResolutionEngine
    {
        private struct SpecialSpawn
        {
            public GridPos Pos;
            public SpecialGemType Type;
        }

        private readonly BoardModel board;
        private readonly IRandom rng;
        private readonly HashSet<GridPos> protectedCells = new HashSet<GridPos>();

        public ResolutionSettings Settings { get; }

        public ResolutionEngine(BoardModel board, ResolutionSettings settings)
        {
            this.board = board;
            this.rng = board.Random;
            Settings = settings ?? new ResolutionSettings();
        }

        /// <summary>Drops any state left behind by an abandoned resolution (e.g. restart mid-cascade).</summary>
        public void Reset() => protectedCells.Clear();

        public IEnumerator<BoardEvent> Resolve(MatchInfo firstMatch)
        {
            protectedCells.Clear();
            int comboCount = 0;
            MatchInfo current = firstMatch;

            while (current != null && current.HasMatches)
            {
                comboCount++;
                yield return new ComboChangedEvent(comboCount);

                var matchedGems = new List<GemData>(current.AllCells.Count);
                foreach (GridPos pos in current.AllCells)
                {
                    GemData g = board[pos.X, pos.Y];
                    if (g != null) matchedGems.Add(g);
                }
                yield return new HighlightEvent(matchedGems, Settings.HighlightDelay);

                int scoreThisStep = 0;
                var specialsToCreate = new List<SpecialSpawn>();

                foreach (MatchGroup group in current.Groups)
                {
                    // A horizontal and a vertical run that cross were merged by MatchDetector, so L/T/plus
                    // shapes are counted together here, not as two separate matches.
                    bool isSpecialGroup = group.Cells.Count >= 4;
                    int groupScore = DamageFormulas.CalculateScore(group.Cells.Count, comboCount, isSpecialGroup);
                    scoreThisStep += groupScore;

                    float sumX = 0f, sumY = 0f;
                    foreach (GridPos c in group.Cells) { sumX += c.X; sumY += c.Y; }
                    yield return new MatchScoredEvent(group.Cells.Count, groupScore, sumX / group.Cells.Count, sumY / group.Cells.Count);

                    // Match count uses NORMAL gems only, so a group that contains a special gem cannot spawn another one.
                    SpecialGemType specialType = GemRules.SpecialForMatch(group.NormalCells.Count);
                    if (specialType != SpecialGemType.None && TryPickSpecialSpawnCell(group.NormalCells, specialsToCreate, out GridPos spawnPos))
                        specialsToCreate.Add(new SpecialSpawn { Pos = spawnPos, Type = specialType });
                }

                // Reserve the special-gem spawn cells so they are not destroyed with the rest of the match.
                var cellsToDestroy = new List<GridPos>(current.AllCells.Count);
                foreach (GridPos pos in current.AllCells)
                {
                    bool reserved = false;
                    foreach (SpecialSpawn s in specialsToCreate) if (s.Pos == pos) { reserved = true; break; }
                    if (!reserved) cellsToDestroy.Add(pos);
                }

                // Special gems inside the match fire their ability (read BEFORE they are destroyed).
                var triggered = CollectTriggers(cellsToDestroy);

                // Every matched gem (including the one that becomes a special) = DamagePerGem damage.
                int matchDamage = current.AllCells.Count * Settings.DamagePerGem;
                if (matchDamage > 0) yield return new DamageEvent(matchDamage, true);
                if (scoreThisStep > 0) yield return new ScoreEvent(scoreThisStep);

                var destroyed = new List<GemData>(cellsToDestroy.Count);
                foreach (GridPos pos in cellsToDestroy)
                {
                    GemData g = board.Remove(pos.X, pos.Y);
                    if (g != null) destroyed.Add(g);
                }
                yield return new DestroyGemsEvent(destroyed, 0f);

                foreach (SpecialSpawn s in specialsToCreate)
                {
                    GemData g = board[s.Pos.X, s.Pos.Y];
                    if (g == null) continue;
                    g.Special = s.Type;
                    yield return new SpecialCreatedEvent(g);
                }

                // Newly created special gems are protected from this step's ability effects.
                protectedCells.Clear();
                foreach (SpecialSpawn s in specialsToCreate) protectedCells.Add(s.Pos);

                var queue = new Queue<TriggeredAbility>(triggered);
                int guard = 0;
                while (queue.Count > 0 && guard++ < AbilityTimings.MaxChainedAbilities)
                {
                    TriggeredAbility t = queue.Dequeue();
                    var chained = new List<TriggeredAbility>();
                    foreach (BoardEvent e in RunAbility(t, chained)) yield return e;
                    foreach (TriggeredAbility c in chained) queue.Enqueue(c); // special gems destroyed by an ability chain
                }
                protectedCells.Clear();

                yield return board.CollapseAndRefill();
                yield return new WaitEvent(Settings.BetweenChainDelay);

                current = MatchDetector.Find(board);
            }

            yield return new ComboChangedEvent(0);
            yield return new ResolutionCompleteEvent();
        }

        /// <summary>Middle normal cell of the group, skipping cells already claimed by another special gem this step.</summary>
        private static bool TryPickSpecialSpawnCell(List<GridPos> normalCells, List<SpecialSpawn> taken, out GridPos result)
        {
            int mid = normalCells.Count / 2;
            for (int i = 0; i < normalCells.Count; i++)
            {
                GridPos c = normalCells[(mid + i) % normalCells.Count];
                bool isTaken = false;
                foreach (SpecialSpawn t in taken) if (t.Pos == c) { isTaken = true; break; }
                if (!isTaken) { result = c; return true; }
            }
            result = default;
            return false;
        }

        /// <summary>Reads which special gems sit in these cells. Call BEFORE the cells are removed.</summary>
        private List<TriggeredAbility> CollectTriggers(List<GridPos> cells)
        {
            var found = new List<TriggeredAbility>();
            foreach (GridPos pos in cells)
            {
                GemData gem = board.InBounds(pos.X, pos.Y) ? board[pos.X, pos.Y] : null;
                if (gem != null && gem.Special != SpecialGemType.None)
                    found.Add(new TriggeredAbility(gem.Type, gem.Special, pos));
            }
            return found;
        }

        // =============================================================== abilities

        private IEnumerable<BoardEvent> RunAbility(TriggeredAbility t, List<TriggeredAbility> chained)
        {
            AbilityDef def = HeroAbilities.GetAbility(t.GemType, t.Special);
            if (def == null) yield break;

            yield return new AbilityEvent(def, t.GemType, t.Special);
            foreach (BoardEvent e in RunBoardEffect(def.Board, t, chained)) yield return e;
        }

        private IEnumerable<BoardEvent> RunBoardEffect(BoardEffect effect, TriggeredAbility t, List<TriggeredAbility> chained)
        {
            int x = t.Pos.X, y = t.Pos.Y;
            switch (effect.Kind)
            {
                case BoardEffectKind.None:
                    yield break;

                case BoardEffectKind.ColumnUp:
                {
                    var cells = new List<GridPos>();
                    for (int cy = y; cy < board.Height; cy++) cells.Add(new GridPos(x, cy));
                    DestroyGemsEvent e = DestroySequence(cells, AbilityTimings.ColumnUpStagger, chained);
                    if (e != null) yield return e;
                    yield break;
                }

                case BoardEffectKind.Square:
                {
                    var cells = new List<GridPos>();
                    for (int dx = -effect.Radius; dx <= effect.Radius; dx++)
                        for (int dy = -effect.Radius; dy <= effect.Radius; dy++)
                            cells.Add(new GridPos(x + dx, y + dy));
                    DestroyGemsEvent e = DestroyNow(cells, chained);
                    if (e != null) yield return e;
                    yield break;
                }

                case BoardEffectKind.Adjacent:
                {
                    var cells = new List<GridPos>();
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            if (dx != 0 || dy != 0) cells.Add(new GridPos(x + dx, y + dy));
                    DestroyGemsEvent e = DestroyNow(cells, chained);
                    if (e != null) yield return e;
                    yield break;
                }

                case BoardEffectKind.RandomNearby:
                {
                    List<GridPos> pool = LiveCells(c => System.Math.Abs(c.X - x) <= effect.Radius && System.Math.Abs(c.Y - y) <= effect.Radius);
                    Shuffle(pool);
                    DestroyGemsEvent e = DestroySequence(Take(pool, effect.Count), AbilityTimings.RandomNearbyStagger, chained);
                    if (e != null) yield return e;
                    yield break;
                }

                case BoardEffectKind.RandomAnywhere:
                {
                    List<GridPos> pool = LiveCells(c => true);
                    Shuffle(pool);
                    DestroyGemsEvent e = DestroySequence(Take(pool, effect.Count), AbilityTimings.RandomAnywhereStagger, chained);
                    if (e != null) yield return e;
                    yield break;
                }

                case BoardEffectKind.ChainBounce:
                {
                    GridPos current = t.Pos;
                    for (int i = 0; i < effect.Bounces; i++)
                    {
                        GridPos from = current;
                        List<GridPos> pool = LiveCells(c => c != from);
                        if (pool.Count == 0) break;
                        GridPos next = pool[rng.Next(pool.Count)];
                        DestroyGemsEvent e = DestroyNow(new List<GridPos> { next }, chained);
                        if (e != null) yield return e;
                        current = next;
                        yield return new WaitEvent(AbilityTimings.ChainBounceWait);
                    }
                    yield break;
                }

                case BoardEffectKind.ConvertRandomToHero:
                {
                    GemType target = t.GemType;
                    List<GridPos> pool = LiveCells(c =>
                    {
                        GemData g = board[c.X, c.Y];
                        return g.Special == SpecialGemType.None && g.Type != target;
                    });
                    Shuffle(pool);
                    yield return Convert(Take(pool, effect.Count), target);
                    yield return new WaitEvent(AbilityTimings.ConvertWait);
                    yield break;
                }

                case BoardEffectKind.ConvertRandomHeroToThis:
                {
                    GemType target = t.GemType;
                    var present = new List<GemType>();
                    foreach (GridPos c in LiveCells(c => true))
                    {
                        GemData g = board[c.X, c.Y];
                        if (g.Special == SpecialGemType.None && g.Type != target && !present.Contains(g.Type)) present.Add(g.Type);
                    }
                    if (present.Count == 0) yield break;
                    GemType victim = present[rng.Next(present.Count)];
                    List<GridPos> cells = LiveCells(c =>
                    {
                        GemData g = board[c.X, c.Y];
                        return g.Special == SpecialGemType.None && g.Type == victim;
                    });
                    yield return Convert(cells, target);
                    yield return new WaitEvent(AbilityTimings.ConvertWait);
                    yield break;
                }
            }
        }

        // -------------------------------------------------------------- helpers

        private ConvertGemsEvent Convert(List<GridPos> cells, GemType toType)
        {
            var gems = new List<GemData>(cells.Count);
            foreach (GridPos c in cells)
            {
                GemData g = board[c.X, c.Y];
                if (g == null) continue;
                g.Type = toType;
                gems.Add(g);
            }
            return new ConvertGemsEvent(gems);
        }

        /// <summary>Non-empty, unprotected cells that satisfy the filter, in column-major order (x outer, y inner).</summary>
        private List<GridPos> LiveCells(System.Func<GridPos, bool> filter)
        {
            var result = new List<GridPos>();
            for (int cx = 0; cx < board.Width; cx++)
            {
                for (int cy = 0; cy < board.Height; cy++)
                {
                    var c = new GridPos(cx, cy);
                    if (board[cx, cy] != null && !protectedCells.Contains(c) && filter(c)) result.Add(c);
                }
            }
            return result;
        }

        private bool IsValidTarget(GridPos c)
        {
            return board.InBounds(c.X, c.Y) && board[c.X, c.Y] != null && !protectedCells.Contains(c);
        }

        private GemData TakeTarget(GridPos c, List<TriggeredAbility> chained)
        {
            GemData gem = board[c.X, c.Y];
            if (gem.Special != SpecialGemType.None) chained.Add(new TriggeredAbility(gem.Type, gem.Special, c));
            board.Remove(c.X, c.Y);
            return gem;
        }

        /// <summary>Destroys the valid cells at once (skips empty/protected/out-of-bounds). Returns null if nothing to destroy.</summary>
        private DestroyGemsEvent DestroyNow(List<GridPos> cells, List<TriggeredAbility> chained)
        {
            var gems = new List<GemData>(cells.Count);
            foreach (GridPos c in cells)
                if (IsValidTarget(c)) gems.Add(TakeTarget(c, chained));
            return gems.Count > 0 ? new DestroyGemsEvent(gems, 0f) : null;
        }

        /// <summary>Same as DestroyNow but staggered; invalid cells become null placeholders that still cost one stagger slot.</summary>
        private DestroyGemsEvent DestroySequence(List<GridPos> cells, float stagger, List<TriggeredAbility> chained)
        {
            var gems = new List<GemData>(cells.Count);
            bool any = false;
            foreach (GridPos c in cells)
            {
                if (IsValidTarget(c)) { gems.Add(TakeTarget(c, chained)); any = true; }
                else gems.Add(null);
            }
            return any ? new DestroyGemsEvent(gems, stagger) : null;
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
            }
        }

        private static List<GridPos> Take(List<GridPos> list, int count)
        {
            return list.Count <= count ? list : list.GetRange(0, count);
        }
    }
}

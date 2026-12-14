using System.Collections;
using System.Collections.Generic;
using DragonChess.Core;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>
    /// Presents the <see cref="BoardModel"/>: owns the pooled gem views, forwards player input to the session,
    /// and plays the resolution event stream one event at a time. The model is always already up to date when an
    /// animation runs, so a slow or interrupted animation can never produce a duplicate match or a wrong turn.
    /// </summary>
    public sealed class BoardView : MonoBehaviour, IGemInput
    {
        [SerializeField] private RectTransform gemRoot;
        [SerializeField] private GemView gemPrefab;
        [SerializeField] private MatchScorePopupSpawner matchPopups;
        [SerializeField] private Canvas canvas;

        private GameSession session;
        private GameTuning tuning;
        private GameArt art;

        private readonly Stack<GemView> pool = new Stack<GemView>();
        private readonly Dictionary<int, GemView> views = new Dictionary<int, GemView>();
        private readonly List<GemView> releaseScratch = new List<GemView>();

        private GemView selected;
        private bool busy;

        public bool IsBusy => busy;

        public float UiScale => canvas != null ? canvas.scaleFactor : 1f;
        public float SwipeThreshold => tuning != null ? tuning.swipeThreshold : 20f;

        public void Initialize(GameSession gameSession, GameTuning gameTuning, GameArt gameArt)
        {
            session = gameSession;
            tuning = gameTuning;
            art = gameArt;
            session.BoardGenerated += Rebuild;

            int prewarm = tuning.boardWidth * tuning.boardHeight + tuning.boardHeight * 2;
            for (int i = 0; i < prewarm; i++) pool.Push(CreateView());
        }

        private void OnDestroy()
        {
            if (session != null) session.BoardGenerated -= Rebuild;
        }

        // ------------------------------------------------------------------ pooling

        private GemView CreateView()
        {
            GemView v = Instantiate(gemPrefab, gemRoot);
            v.gameObject.SetActive(false);
            return v;
        }

        private GemView Acquire(GemData data)
        {
            GemView v = pool.Count > 0 ? pool.Pop() : CreateView();
            v.gameObject.SetActive(true);
            v.Bind(data, art, this, tuning.showSpecialLabel);
            views[data.Id] = v;
            return v;
        }

        private void Release(GemView v)
        {
            v.Unbind();
            v.gameObject.SetActive(false);
            pool.Push(v);
        }

        private Vector2 CellPos(float x, float y)
        {
            return new Vector2(
                (x - (tuning.boardWidth - 1) * 0.5f) * tuning.cellSize,
                (y - (tuning.boardHeight - 1) * 0.5f) * tuning.cellSize);
        }

        /// <summary>The board was regenerated (level start / restart): drop everything in flight and rebuild from the model.</summary>
        private void Rebuild()
        {
            StopAllCoroutines(); // cancels any in-flight turn/resolution from the previous round
            busy = false;
            selected = null;

            releaseScratch.Clear();
            releaseScratch.AddRange(views.Values);
            views.Clear();
            foreach (GemView v in releaseScratch) Release(v);

            BoardModel board = session.Board;
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    GemData data = board[x, y];
                    if (data == null) continue;
                    GemView v = Acquire(data);
                    v.SetPosition(CellPos(x, y));
                }
            }
        }

        // ------------------------------------------------------------------ input (IGemInput)

        public void OnGemPressed(GemView gem)
        {
            if (busy || !session.AcceptsInput) return;
            if (selected == gem) return;

            if (selected != null) selected.StopSelectPulse();
            selected = gem;
            selected.PlaySelectPulse();
        }

        public void OnGemSwiped(GemView gem, int dx, int dy)
        {
            if (busy || !session.AcceptsInput) return;

            if (selected != null) selected.StopSelectPulse();
            selected = null;

            int tx = gem.Data.X + dx, ty = gem.Data.Y + dy;
            if (!session.Board.InBounds(tx, ty)) return;

            GemData otherData = session.Board[tx, ty];
            if (otherData == null || !views.TryGetValue(otherData.Id, out GemView other)) return;
            if (gem.IsMoving || other.IsMoving) return;

            StartCoroutine(TurnRoutine(gem, other));
        }

        // ------------------------------------------------------------------ turn

        private IEnumerator TurnRoutine(GemView a, GemView b)
        {
            busy = true;
            session.BeginSwap();

            SwapAttempt attempt = session.Board.TrySwap(a.Data, b.Data);
            yield return AnimateSwap(a, attempt.FromB, b, attempt.FromA);

            if (!attempt.Valid)
            {
                yield return AnimateSwap(a, attempt.FromA, b, attempt.FromB); // swap back
                busy = false;
                session.SwapBackCompleted();
                yield break;
            }

            yield return PlayResolution(session.BeginResolution(attempt.Matches));

            bool needsShuffle = session.CompleteResolution();
            if (needsShuffle) yield return ShuffleRoutine(); // input stays locked, as in the original
            busy = false;
        }

        private IEnumerator AnimateSwap(GemView a, GridPos posA, GemView b, GridPos posB)
        {
            var barrier = new Barrier();
            barrier.Add(); a.MoveTo(CellPos(posA.X, posA.Y), tuning.swapDuration, Ease.QuadOut, barrier.Done);
            barrier.Add(); b.MoveTo(CellPos(posB.X, posB.Y), tuning.swapDuration, Ease.QuadOut, barrier.Done);
            while (!barrier.IsDone) yield return null;
        }

        private IEnumerator PlayResolution(IEnumerator<BoardEvent> events)
        {
            while (events.MoveNext())
            {
                BoardEvent e = events.Current;
                session.Apply(e);              // gameplay consequences (damage, score, status effects)
                IEnumerator anim = PlayEvent(e); // then its visuals
                if (anim != null) yield return anim;
            }
        }

        private IEnumerator PlayEvent(BoardEvent e)
        {
            switch (e)
            {
                case HighlightEvent h:
                    foreach (GemData g in h.Gems)
                        if (views.TryGetValue(g.Id, out GemView v)) v.Highlight(h.Duration);
                    return Tween.Delay(h.Duration);

                case MatchScoredEvent m:
                    if (matchPopups != null) matchPopups.Spawn(m.Size, m.Score, CellPos(m.CenterX, m.CenterY));
                    return null;

                case DestroyGemsEvent d:
                    return DestroyRoutine(d);

                case SpecialCreatedEvent s:
                    if (views.TryGetValue(s.Gem.Id, out GemView sv)) sv.Refresh();
                    return null;

                case ConvertGemsEvent c:
                    foreach (GemData g in c.Gems)
                    {
                        if (!views.TryGetValue(g.Id, out GemView cv)) continue;
                        cv.Refresh();
                        cv.PopConvert();
                    }
                    return null;

                case CollapseEvent col:
                    return CollapseRoutine(col);

                case WaitEvent w:
                    return Tween.Delay(w.Seconds);

                default:
                    return null; // combo / damage / score / ability / complete: handled by GameSession.Apply + HUD listeners
            }
        }

        private IEnumerator DestroyRoutine(DestroyGemsEvent ev)
        {
            var barrier = new Barrier();
            foreach (GemData g in ev.Gems)
            {
                if (g != null && views.TryGetValue(g.Id, out GemView v))
                {
                    views.Remove(g.Id);
                    barrier.Add();
                    GemView captured = v;
                    v.PlayDestroy(() => { Release(captured); barrier.Done(); });
                }
                if (ev.Stagger > 0f) yield return Tween.Delay(ev.Stagger);
            }
            while (!barrier.IsDone) yield return null;
        }

        private IEnumerator CollapseRoutine(CollapseEvent ev)
        {
            var barrier = new Barrier();

            foreach (GemMove move in ev.Moves)
            {
                if (!views.TryGetValue(move.Gem.Id, out GemView v)) continue;
                int distance = move.FromY - move.ToY;
                float duration = Mathf.Clamp(tuning.fallDurationPerCell * distance, 0.15f, 0.5f);
                barrier.Add();
                v.MoveTo(CellPos(move.Gem.X, move.Gem.Y), duration, Ease.BounceOut, barrier.Done);
            }

            foreach (GemSpawn spawn in ev.Spawns)
            {
                GemView v = Acquire(spawn.Gem);
                Vector2 target = CellPos(spawn.Gem.X, spawn.Gem.Y);
                Vector2 from = target + new Vector2(0f, tuning.cellSize * (2 + spawn.Index));
                barrier.Add();
                v.PlaySpawn(from, target, tuning.spawnFallDuration, barrier.Done);
            }

            while (!barrier.IsDone) yield return null;
        }

        private IEnumerator ShuffleRoutine()
        {
            do
            {
                List<GemData> shuffled = session.Board.Shuffle();
                foreach (GemData g in shuffled)
                {
                    if (!views.TryGetValue(g.Id, out GemView v)) continue;
                    v.Refresh();
                    v.ShufflePulse();
                }
                yield return Tween.Delay(0.35f);
            }
            while (!session.Board.HasPossibleMoves());
        }
    }
}

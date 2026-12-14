using System;
using System.Collections.Generic;

namespace DragonChess.Core
{
    /// <summary>
    /// Pure grid data + the rules that change it: generation, swaps, gravity/refill and shuffling
    /// (the data half of BoardManager.ts). Knows nothing about animation or Unity.
    /// grid[x, y]: x = column (0 = left), y = row (0 = bottom).
    /// </summary>
    public sealed class BoardModel
    {
        public const int MaxShuffleAttempts = 200; // original: 20 (left a pre-matched board ~11% of the time)

        public int Width { get; }
        public int Height { get; }
        public IRandom Random { get; }

        private readonly GemData[,] grid;
        private readonly int[,] typeScratch;
        private int nextId = 1;

        public BoardModel(int width, int height, IRandom random)
        {
            if (width < 3 || height < 3) throw new ArgumentException("Board must be at least 3x3.");
            Width = width;
            Height = height;
            Random = random ?? new SystemRandom();
            grid = new GemData[width, height];
            typeScratch = new int[width, height];
        }

        public GemData this[int x, int y] => grid[x, y];
        public GemData Get(GridPos p) => grid[p.X, p.Y];
        public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        // ------------------------------------------------------------------ generation

        public void Clear()
        {
            Array.Clear(grid, 0, grid.Length);
        }

        /// <summary>Fills the board (row by row, bottom to top) so that no 3-in-a-row exists.</summary>
        public void Generate()
        {
            Clear();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    Place(x, y, PickNonMatchingType(x, y));
        }

        private GemType PickNonMatchingType(int x, int y)
        {
            int left1 = x >= 1 && grid[x - 1, y] != null ? (int)grid[x - 1, y].Type : -1;
            int left2 = x >= 2 && grid[x - 2, y] != null ? (int)grid[x - 2, y].Type : -1;
            int down1 = y >= 1 && grid[x, y - 1] != null ? (int)grid[x, y - 1].Type : -1;
            int down2 = y >= 2 && grid[x, y - 2] != null ? (int)grid[x, y - 2].Type : -1;

            bool horizontalRisk = x >= 2 && left1 != -1 && left1 == left2;
            bool verticalRisk = y >= 2 && down1 != -1 && down1 == down2;

            var pool = new List<int>(GemRules.GemTypeCount);
            for (int c = 0; c < GemRules.GemTypeCount; c++)
            {
                if (horizontalRisk && c == left1) continue;
                if (verticalRisk && c == down1) continue;
                pool.Add(c);
            }
            if (pool.Count == 0)
                for (int c = 0; c < GemRules.GemTypeCount; c++) pool.Add(c);

            return (GemType)pool[Random.Next(pool.Count)];
        }

        public GemData Place(int x, int y, GemType type)
        {
            var gem = new GemData(nextId++, type, x, y);
            grid[x, y] = gem;
            return gem;
        }

        /// <summary>Removes and returns the gem at a cell (null if empty).</summary>
        public GemData Remove(int x, int y)
        {
            GemData gem = grid[x, y];
            grid[x, y] = null;
            return gem;
        }

        // ------------------------------------------------------------------ swapping

        /// <summary>
        /// Swaps two adjacent gems and checks for matches. If the swap creates none the model is swapped back
        /// immediately and the attempt is flagged invalid (the view animates there-and-back).
        /// </summary>
        public SwapAttempt TrySwap(GemData a, GemData b)
        {
            GridPos fromA = a.Pos, fromB = b.Pos;
            if (Math.Abs(fromA.X - fromB.X) + Math.Abs(fromA.Y - fromB.Y) != 1)
                return new SwapAttempt(a, b, fromA, fromB, false, new MatchInfo());

            SwapInGrid(a, b);
            MatchInfo info = MatchDetector.Find(this);
            bool valid = info.HasMatches;
            if (!valid) SwapInGrid(a, b);
            return new SwapAttempt(a, b, fromA, fromB, valid, info);
        }

        private void SwapInGrid(GemData a, GemData b)
        {
            int ax = a.X, ay = a.Y, bx = b.X, by = b.Y;
            grid[ax, ay] = b;
            grid[bx, by] = a;
            a.X = bx; a.Y = by;
            b.X = ax; b.Y = ay;
        }

        // ------------------------------------------------------------------ gravity / refill

        /// <summary>
        /// Drops every gem as far down as it can go, then fills the empty top of each column with random gems.
        /// Column order is left to right; refill order is bottom to top (affects RNG draw order only).
        /// </summary>
        public CollapseEvent CollapseAndRefill()
        {
            var result = new CollapseEvent();
            for (int x = 0; x < Width; x++)
            {
                int writeY = 0;
                for (int y = 0; y < Height; y++)
                {
                    GemData gem = grid[x, y];
                    if (gem == null) continue;
                    if (writeY != y)
                    {
                        grid[x, writeY] = gem;
                        grid[x, y] = null;
                        gem.Y = writeY;
                        result.Moves.Add(new GemMove(gem, y, writeY));
                    }
                    writeY++;
                }

                int spawned = 0;
                for (int y = writeY; y < Height; y++)
                {
                    var type = (GemType)Random.Next(GemRules.GemTypeCount);
                    GemData gem = Place(x, y, type);
                    result.Spawns.Add(new GemSpawn(gem, spawned));
                    spawned++;
                }
            }
            return result;
        }

        // ------------------------------------------------------------------ dead board + shuffle

        /// <summary>True if at least one adjacent swap would create a match.</summary>
        public bool HasPossibleMoves()
        {
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    typeScratch[x, y] = grid[x, y] != null ? (int)grid[x, y].Type : (int)GemType.Red;

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    if (x < Width - 1 && MatchDetector.WouldSwapMatch(typeScratch, Width, Height, x, y, x + 1, y)) return true;
                    if (y < Height - 1 && MatchDetector.WouldSwapMatch(typeScratch, Width, Height, x, y, x, y + 1)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Re-deals existing gem types AND special flags (they travel together) with a Fisher-Yates shuffle,
        /// retrying up to <see cref="MaxShuffleAttempts"/> times if the result contains an immediate match.
        /// Returns the gems whose appearance should be refreshed.
        /// </summary>
        public List<GemData> Shuffle()
        {
            var gems = new List<GemData>(Width * Height);
            var types = new List<GemType>(Width * Height);
            var specials = new List<SpecialGemType>(Width * Height);
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    GemData g = grid[x, y];
                    if (g == null) continue;
                    gems.Add(g);
                    types.Add(g.Type);
                    specials.Add(g.Special);
                }
            }

            for (int attempt = 0; attempt < MaxShuffleAttempts; attempt++)
            {
                ShuffleParallel(types, specials);
                if (!WouldProduceImmediateMatch(types)) break;
            }

            for (int i = 0; i < gems.Count; i++)
            {
                gems[i].Type = types[i];
                gems[i].Special = specials[i];
            }
            return gems;
        }

        private void ShuffleParallel(List<GemType> types, List<SpecialGemType> specials)
        {
            for (int i = types.Count - 1; i > 0; i--)
            {
                int j = Random.Next(i + 1);
                GemType t = types[i]; types[i] = types[j]; types[j] = t;
                SpecialGemType s = specials[i]; specials[i] = specials[j]; specials[j] = s;
            }
        }

        private bool WouldProduceImmediateMatch(List<GemType> flat)
        {
            if (flat.Count < Width * Height) return false; // partially empty board: nothing meaningful to test
            int i = 0;
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    typeScratch[x, y] = (int)flat[i++];
            return MatchDetector.AnyMatch(typeScratch, Width, Height);
        }
    }
}

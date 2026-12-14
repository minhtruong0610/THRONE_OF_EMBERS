using System.Collections.Generic;

namespace DragonChess.Core
{
    /// <summary>One straight run of 3+ identical gems, before merging with any run it crosses.</summary>
    public sealed class LineMatch
    {
        public readonly List<GridPos> Cells = new List<GridPos>();
        /// <summary>Cells holding a NORMAL (non-special) gem. Special-gem creation uses this, not Cells.Count.</summary>
        public readonly List<GridPos> NormalCells = new List<GridPos>();
        public GemType Type;
        public bool Horizontal = true;
    }

    /// <summary>
    /// A cluster of same-type runs that touch (share a cell): a horizontal-3 and a vertical-3 crossing
    /// form ONE group (L/T/plus shapes). Match-4 / Match-5 is decided on the group's cell count.
    /// </summary>
    public sealed class MatchGroup
    {
        public GemType Type;
        public readonly List<GridPos> Cells = new List<GridPos>();
        public readonly List<GridPos> NormalCells = new List<GridPos>();
    }

    public sealed class MatchInfo
    {
        /// <summary>Distinct matched cells in discovery order (all rows first, then all columns), as in the original Map insertion order.</summary>
        public readonly List<GridPos> AllCells = new List<GridPos>();
        public readonly List<LineMatch> Lines = new List<LineMatch>();
        public readonly List<MatchGroup> Groups = new List<MatchGroup>();
        private readonly HashSet<GridPos> cellSet = new HashSet<GridPos>();

        public bool HasMatches => AllCells.Count > 0;

        internal void AddCell(GridPos p)
        {
            if (cellSet.Add(p)) AllCells.Add(p);
        }

        public bool Contains(GridPos p) => cellSet.Contains(p);
    }

    /// <summary>Stateless match scanning (MatchDetector.ts). Reads the board, never mutates it.</summary>
    public static class MatchDetector
    {
        public static MatchInfo Find(BoardModel board)
        {
            var info = new MatchInfo();
            int width = board.Width, height = board.Height;

            // Horizontal runs
            for (int y = 0; y < height; y++)
            {
                int runStart = 0;
                for (int x = 1; x <= width; x++)
                {
                    bool sameAsStart = x < width
                        && board[x, y] != null && board[runStart, y] != null
                        && board[x, y].Type == board[runStart, y].Type;
                    if (!sameAsStart)
                    {
                        int runLength = x - runStart;
                        if (runLength >= 3) AddLine(info, board, runStart, y, runLength, true);
                        runStart = x;
                    }
                }
            }

            // Vertical runs
            for (int x = 0; x < width; x++)
            {
                int runStart = 0;
                for (int y = 1; y <= height; y++)
                {
                    bool sameAsStart = y < height
                        && board[x, y] != null && board[x, runStart] != null
                        && board[x, y].Type == board[x, runStart].Type;
                    if (!sameAsStart)
                    {
                        int runLength = y - runStart;
                        if (runLength >= 3) AddLine(info, board, x, runStart, runLength, false);
                        runStart = y;
                    }
                }
            }

            BuildGroups(info);
            return info;
        }

        private static void AddLine(MatchInfo info, BoardModel board, int startX, int startY, int length, bool horizontal)
        {
            var line = new LineMatch { Horizontal = horizontal, Type = board[startX, startY].Type };
            for (int i = 0; i < length; i++)
            {
                var pos = horizontal ? new GridPos(startX + i, startY) : new GridPos(startX, startY + i);
                line.Cells.Add(pos);
                if (board[pos.X, pos.Y].Special == SpecialGemType.None) line.NormalCells.Add(pos);
                info.AddCell(pos);
            }
            info.Lines.Add(line);
        }

        /// <summary>Union-find over lines that share a cell and have the same type. Group order = order of each set's first line.</summary>
        private static void BuildGroups(MatchInfo info)
        {
            int n = info.Lines.Count;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;

            int Find(int i)
            {
                while (parent[i] != i)
                {
                    parent[i] = parent[parent[i]];
                    i = parent[i];
                }
                return i;
            }

            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (info.Lines[i].Type != info.Lines[j].Type) continue;
                    if (!SharesCell(info.Lines[i], info.Lines[j])) continue;
                    int ra = Find(i), rb = Find(j);
                    if (ra != rb) parent[ra] = rb;
                }
            }

            var groupByRoot = new Dictionary<int, MatchGroup>();
            for (int i = 0; i < n; i++)
            {
                int root = Find(i);
                if (!groupByRoot.TryGetValue(root, out MatchGroup group))
                {
                    group = new MatchGroup { Type = info.Lines[i].Type };
                    groupByRoot[root] = group;
                    info.Groups.Add(group);
                }
                foreach (GridPos c in info.Lines[i].Cells) if (!group.Cells.Contains(c)) group.Cells.Add(c);
                foreach (GridPos c in info.Lines[i].NormalCells) if (!group.NormalCells.Contains(c)) group.NormalCells.Add(c);
            }
        }

        private static bool SharesCell(LineMatch a, LineMatch b)
        {
            foreach (GridPos ca in a.Cells)
                foreach (GridPos cb in b.Cells)
                    if (ca == cb) return true;
            return false;
        }

        /// <summary>Type-only match test used for dead-board detection and shuffle validation.</summary>
        public static bool AnyMatch(int[,] types, int width, int height)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width - 2; x++)
                    if (types[x, y] == types[x + 1, y] && types[x + 1, y] == types[x + 2, y]) return true;
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height - 2; y++)
                    if (types[x, y] == types[x, y + 1] && types[x, y + 1] == types[x, y + 2]) return true;
            return false;
        }

        public static bool WouldSwapMatch(int[,] types, int width, int height, int ax, int ay, int bx, int by)
        {
            int tmp = types[ax, ay];
            types[ax, ay] = types[bx, by];
            types[bx, by] = tmp;
            bool found = AnyMatch(types, width, height);
            tmp = types[ax, ay];
            types[ax, ay] = types[bx, by];
            types[bx, by] = tmp;
            return found;
        }
    }
}

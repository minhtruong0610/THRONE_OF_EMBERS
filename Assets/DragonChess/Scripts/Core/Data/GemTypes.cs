using System;

namespace DragonChess.Core
{
    /// <summary>Gem colours. Numeric values match the original Cocos enum (used as array indices).</summary>
    public enum GemType
    {
        Red = 0,     // Lina
        Blue = 1,    // Crystal Maiden
        Green = 2,   // Broodmother
        Yellow = 3,  // Winter Wyvern
        Purple = 4,  // Vengeful Spirit
        White = 5,   // Lich
    }

    /// <summary>What a gem turns into after a 4-match / 5+-match. None = ordinary gem.</summary>
    public enum SpecialGemType
    {
        None = 0,
        Match4 = 1, // Special Ability Gem
        Match5 = 2, // Ultimate Ability Gem (5 or more)
    }

    public static class GemRules
    {
        public const int GemTypeCount = 6;

        /// <summary>Normal-gem count in a matched group -> special gem it creates (3 -> None, 4 -> Match4, 5+ -> Match5).</summary>
        public static SpecialGemType SpecialForMatch(int normalCount)
        {
            if (normalCount == 4) return SpecialGemType.Match4;
            if (normalCount >= 5) return SpecialGemType.Match5;
            return SpecialGemType.None;
        }

        /// <summary>Debug label shown on special gems ("4" / "5"). Never used for gameplay decisions.</summary>
        public static string SpecialLabel(SpecialGemType special)
        {
            switch (special)
            {
                case SpecialGemType.Match4: return "4";
                case SpecialGemType.Match5: return "5";
                default: return string.Empty;
            }
        }
    }

    /// <summary>Board cell coordinate. (0,0) is bottom-left; Y grows upwards (gravity pulls towards Y = 0).</summary>
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y) { X = x; Y = y; }

        public bool Equals(GridPos other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridPos p && Equals(p);
        public override int GetHashCode() => (X * 397) ^ Y;
        public static bool operator ==(GridPos a, GridPos b) => a.Equals(b);
        public static bool operator !=(GridPos a, GridPos b) => !a.Equals(b);
        public override string ToString() => X + "," + Y;
    }

    /// <summary>
    /// One gem in the board model. Reference identity is stable for the gem's whole life
    /// (swaps/falls change X/Y, conversions change Type), so the view layer can key on Id.
    /// </summary>
    public sealed class GemData
    {
        public readonly int Id;
        public GemType Type;
        public SpecialGemType Special;
        public int X;
        public int Y;

        public GemData(int id, GemType type, int x, int y)
        {
            Id = id;
            Type = type;
            X = x;
            Y = y;
            Special = SpecialGemType.None;
        }

        public GridPos Pos => new GridPos(X, Y);
        public bool IsSpecial => Special != SpecialGemType.None;
    }

    public enum GameState
    {
        PlayerInput,
        ResolvingBoard,
        EnemyTurn, // declared by the original but never entered (enemy attacks on a real-time timer)
        Victory,
        Defeat,
    }

    /// <summary>Random source abstraction so gameplay logic is deterministic under test.</summary>
    public interface IRandom
    {
        /// <summary>Uniform integer in [0, maxExclusive).</summary>
        int Next(int maxExclusive);
    }

    public sealed class SystemRandom : IRandom
    {
        private readonly Random random;
        public SystemRandom() { random = new Random(); }
        public SystemRandom(int seed) { random = new Random(seed); }
        public int Next(int maxExclusive) => random.Next(maxExclusive);
    }
}

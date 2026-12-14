using System;

namespace DragonChess.Core
{
    /// <summary>The six Dragon Chess heroes. Each gem colour belongs to exactly one hero.</summary>
    public enum HeroId
    {
        Lina,
        Broodmother,
        CrystalMaiden,
        Lich,
        VengefulSpirit,
        WinterWyvern,
    }

    public enum BoardEffectKind
    {
        None,
        ColumnUp,                // from the gem upwards (towards higher Y)
        Square,                  // all pieces within a (2r+1)^2 area
        Adjacent,                // the 8 neighbours
        RandomNearby,            // N random pieces within a square radius
        RandomAnywhere,          // N random pieces on the whole board
        ChainBounce,             // ball hops between random pieces
        ConvertRandomToHero,     // turn N random other normal pieces into this hero's colour
        ConvertRandomHeroToThis, // turn ALL normal pieces of one random other colour into this hero's colour
    }

    /// <summary>What an ability does to the board. Non-board effects (damage, stun, ...) live on <see cref="AbilityDef"/>.</summary>
    public readonly struct BoardEffect
    {
        public readonly BoardEffectKind Kind;
        public readonly int Radius;
        public readonly int Count;
        public readonly int Bounces;

        private BoardEffect(BoardEffectKind kind, int radius, int count, int bounces)
        {
            Kind = kind; Radius = radius; Count = count; Bounces = bounces;
        }

        public static BoardEffect None => new BoardEffect(BoardEffectKind.None, 0, 0, 0);
        public static BoardEffect ColumnUp => new BoardEffect(BoardEffectKind.ColumnUp, 0, 0, 0);
        public static BoardEffect Square(int radius) => new BoardEffect(BoardEffectKind.Square, radius, 0, 0);
        public static BoardEffect Adjacent => new BoardEffect(BoardEffectKind.Adjacent, 0, 0, 0);
        public static BoardEffect RandomNearby(int count, int radius) => new BoardEffect(BoardEffectKind.RandomNearby, radius, count, 0);
        public static BoardEffect RandomAnywhere(int count) => new BoardEffect(BoardEffectKind.RandomAnywhere, 0, count, 0);
        public static BoardEffect ChainBounce(int bounces) => new BoardEffect(BoardEffectKind.ChainBounce, 0, 0, bounces);
        public static BoardEffect ConvertRandomToHero(int count) => new BoardEffect(BoardEffectKind.ConvertRandomToHero, 0, count, 0);
        public static BoardEffect ConvertRandomHeroToThis => new BoardEffect(BoardEffectKind.ConvertRandomHeroToThis, 0, 0, 0);
    }

    public sealed class AbilityDef
    {
        public string Name;
        public int Damage;            // flat damage to the enemy, 0 = none
        public float StunSeconds;
        public int SlowPercent;       // 0-100
        public float SlowSeconds;
        public int LifestealPercent;  // 0 = none
        public float LifestealSeconds;
        public int HealAmount;        // healed over HealSeconds, player is immune to enemy attacks meanwhile
        public float HealSeconds;
        public BoardEffect Board;
    }

    /// <summary>
    /// Hero/ability tables, ported 1:1 from HeroAbilities.ts. [hero][0] = Match 4, [hero][1] = Match 5+.
    /// This is the single source of truth for ability numbers; the Enemy Info popup reads from it too.
    /// </summary>
    public static class HeroAbilities
    {
        private static readonly AbilityDef[][] Table = BuildTable();

        public static HeroId HeroOf(GemType type)
        {
            switch (type)
            {
                case GemType.Red: return HeroId.Lina;
                case GemType.Green: return HeroId.Broodmother;
                case GemType.Blue: return HeroId.CrystalMaiden;
                case GemType.White: return HeroId.Lich;
                case GemType.Purple: return HeroId.VengefulSpirit;
                case GemType.Yellow: return HeroId.WinterWyvern;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public static GemType GemTypeOf(HeroId hero)
        {
            switch (hero)
            {
                case HeroId.Lina: return GemType.Red;
                case HeroId.Broodmother: return GemType.Green;
                case HeroId.CrystalMaiden: return GemType.Blue;
                case HeroId.Lich: return GemType.White;
                case HeroId.VengefulSpirit: return GemType.Purple;
                case HeroId.WinterWyvern: return GemType.Yellow;
                default: throw new ArgumentOutOfRangeException(nameof(hero));
            }
        }

        /// <summary>Returns [Match4, Match5] for a hero.</summary>
        public static AbilityDef[] OfHero(HeroId hero) => Table[(int)hero];

        /// <summary>Ability of a special gem, or null for a normal gem. Gameplay reads this, never the label.</summary>
        public static AbilityDef GetAbility(GemType gemType, SpecialGemType special)
        {
            if (special == SpecialGemType.None) return null;
            AbilityDef[] pair = Table[(int)HeroOf(gemType)];
            return special == SpecialGemType.Match4 ? pair[0] : pair[1];
        }

        private static AbilityDef Make(
            string name, BoardEffect board,
            int damage = 0, float stun = 0, int slowPercent = 0, float slowSeconds = 0,
            int lifestealPercent = 0, float lifestealSeconds = 0, int heal = 0, float healSeconds = 0)
        {
            return new AbilityDef
            {
                Name = name, Board = board, Damage = damage, StunSeconds = stun,
                SlowPercent = slowPercent, SlowSeconds = slowSeconds,
                LifestealPercent = lifestealPercent, LifestealSeconds = lifestealSeconds,
                HealAmount = heal, HealSeconds = healSeconds,
            };
        }

        private static AbilityDef[][] BuildTable()
        {
            var t = new AbilityDef[6][];
            t[(int)HeroId.Lina] = new[]
            {
                Make("Dragon Slave", BoardEffect.ColumnUp, damage: 20),
                Make("Light Strike Array", BoardEffect.Square(2), damage: 25, stun: 5),
            };
            t[(int)HeroId.Broodmother] = new[]
            {
                Make("Insatiable Hunger", BoardEffect.None, lifestealPercent: 200, lifestealSeconds: 10),
                Make("Spawn Spiderlings", BoardEffect.ConvertRandomToHero(12)),
            };
            t[(int)HeroId.CrystalMaiden] = new[]
            {
                Make("Crystal Nova", BoardEffect.Adjacent, damage: 10, slowPercent: 50, slowSeconds: 6),
                Make("Freezing Field", BoardEffect.RandomNearby(30, 3)),
            };
            t[(int)HeroId.Lich] = new[]
            {
                Make("Frost Blast", BoardEffect.Adjacent, damage: 15, slowPercent: 100, slowSeconds: 3),
                Make("Chain Frost", BoardEffect.ChainBounce(12), damage: 15),
            };
            t[(int)HeroId.VengefulSpirit] = new[]
            {
                Make("Magic Missile", BoardEffect.None, damage: 20, stun: 2),
                Make("Nether Swap", BoardEffect.ConvertRandomHeroToThis),
            };
            t[(int)HeroId.WinterWyvern] = new[]
            {
                // First splinter hits the enemy (damage 15), the other 4 destroy random pieces.
                Make("Splinter Blast", BoardEffect.RandomAnywhere(4), damage: 15),
                Make("Cold Embrace", BoardEffect.None, heal: 150, healSeconds: 8),
            };
            return t;
        }
    }
}

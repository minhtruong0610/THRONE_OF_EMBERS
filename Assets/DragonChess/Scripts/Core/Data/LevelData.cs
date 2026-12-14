using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DragonChess.Core
{
    /// <summary>
    /// One playable level: which enemy, how tough, and the two abilities shown in the Enemy Info popup.
    /// Pure data. Levels never change which gem colour triggers which hero ability (that mapping is fixed
    /// by <see cref="HeroAbilities"/>); the ability numbers shown here are read live from it.
    /// </summary>
    public sealed class LevelData
    {
        public int LevelId;
        public string LevelName;
        public string EnemyId;
        public string EnemyName;
        public int EnemyHP;
        public int EnemyDamage;
        public float AttackInterval;
        public string Match4AbilityName;
        public string Match4AbilityDescription;
        public string Match5AbilityName;
        public string Match5AbilityDescription;
        public int Match4Damage;   // 0 = none
        public int Match5Damage;   // 0 = none
        public float Match4Duration; // 0 = none
        public float Match5Duration; // 0 = none
        public HeroId HeroId;
    }

    public static class LevelCatalog
    {
        /// <summary>Short human-readable summary of an ability's numbers, for the Enemy Info popup.</summary>
        public static string DescribeAbility(AbilityDef def)
        {
            var parts = new List<string>();
            if (def.Damage > 0) parts.Add(Fmt(def.Damage) + " damage");
            if (def.StunSeconds > 0) parts.Add(Fmt(def.StunSeconds) + "s stun");
            if (def.SlowPercent > 0) parts.Add(Fmt(def.SlowPercent) + "% slow for " + Fmt(def.SlowSeconds) + "s");
            if (def.LifestealPercent > 0) parts.Add(Fmt(def.LifestealPercent) + "% lifesteal for " + Fmt(def.LifestealSeconds) + "s");
            if (def.HealAmount > 0) parts.Add("Heals " + Fmt(def.HealAmount) + " over " + Fmt(def.HealSeconds) + "s");
            return parts.Count > 0 ? string.Join(", ", parts) : def.Name;
        }

        /// <summary>The duration worth showing for an ability: whichever of stun/slow/lifesteal/heal it has (0 if none).</summary>
        public static float PrimaryDuration(AbilityDef def)
        {
            if (def.StunSeconds > 0) return def.StunSeconds;
            if (def.SlowSeconds > 0) return def.SlowSeconds;
            if (def.LifestealSeconds > 0) return def.LifestealSeconds;
            if (def.HealSeconds > 0) return def.HealSeconds;
            return 0f;
        }

        /// <summary>Builds one level, reading ability display numbers from <see cref="HeroAbilities"/>.</summary>
        public static LevelData Build(int levelId, string enemyName, HeroId hero, int enemyHP, int enemyDamage, float attackInterval)
        {
            AbilityDef[] abilities = HeroAbilities.OfHero(hero);
            AbilityDef m4 = abilities[0];
            AbilityDef m5 = abilities[1];
            return new LevelData
            {
                LevelId = levelId,
                LevelName = "Level " + levelId,
                EnemyId = MakeId(enemyName),
                EnemyName = enemyName,
                EnemyHP = enemyHP,
                EnemyDamage = enemyDamage,
                AttackInterval = attackInterval,
                Match4AbilityName = m4.Name,
                Match4AbilityDescription = DescribeAbility(m4),
                Match5AbilityName = m5.Name,
                Match5AbilityDescription = DescribeAbility(m5),
                Match4Damage = m4.Damage,
                Match5Damage = m5.Damage,
                Match4Duration = PrimaryDuration(m4),
                Match5Duration = PrimaryDuration(m5),
                HeroId = hero,
            };
        }

        /// <summary>The 5 levels shipped by the Cocos project (LevelData.ts). HeroId.WinterWyvern is intentionally unused.</summary>
        public static List<LevelData> CreateDefault()
        {
            return new List<LevelData>
            {
                Build(1, "Fire Mage", HeroId.Lina, 120, 8, 4.5f),
                Build(2, "Spider Queen", HeroId.Broodmother, 160, 9, 4.2f),
                Build(3, "Crystal Mage", HeroId.CrystalMaiden, 200, 10, 4.0f),
                Build(4, "Frost Warrior", HeroId.Lich, 240, 11, 3.8f),
                Build(5, "Vengeful Spirit", HeroId.VengefulSpirit, 280, 12, 3.5f),
            };
        }

        private static string Fmt(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string MakeId(string name)
        {
            // enemyName.toLowerCase().replace(/\s+/g, '_')
            var sb = new StringBuilder();
            bool inSpace = false;
            foreach (char c in name.ToLowerInvariant())
            {
                if (char.IsWhiteSpace(c))
                {
                    if (!inSpace) sb.Append('_');
                    inSpace = true;
                }
                else
                {
                    sb.Append(c);
                    inSpace = false;
                }
            }
            return sb.ToString();
        }
    }
}

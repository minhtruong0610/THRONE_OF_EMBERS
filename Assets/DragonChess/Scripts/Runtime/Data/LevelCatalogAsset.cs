using System;
using System.Collections.Generic;
using DragonChess.Core;
using UnityEngine;

namespace DragonChess.Runtime
{
    [Serializable]
    public sealed class LevelEntry
    {
        public string enemyName = "Enemy";
        public HeroId hero = HeroId.Lina;
        public int enemyHP = 100;
        public int enemyDamage = 10;
        public float attackInterval = 4f;
        public Sprite portrait;
    }

    /// <summary>
    /// Data-driven level list (LevelData.ts + GameManager.enemySprites). Ability names/numbers are NOT stored
    /// here: they are read live from HeroAbilities, so the Enemy Info popup can never drift from board behaviour.
    /// Level id = list index + 1. Add a level by adding an entry; no code changes needed.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelCatalog", menuName = "Dragon Chess/Level Catalog")]
    public sealed class LevelCatalogAsset : ScriptableObject
    {
        public List<LevelEntry> levels = new List<LevelEntry>();

        public List<LevelData> BuildLevels()
        {
            var result = new List<LevelData>(levels.Count);
            for (int i = 0; i < levels.Count; i++)
            {
                LevelEntry e = levels[i];
                result.Add(LevelCatalog.Build(i + 1, e.enemyName, e.hero, e.enemyHP, e.enemyDamage, e.attackInterval));
            }
            return result;
        }

        public Sprite PortraitFor(int levelId)
        {
            int i = levelId - 1;
            return i >= 0 && i < levels.Count ? levels[i].portrait : null;
        }
    }
}

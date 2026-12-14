using System;
using DragonChess.Core;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>The three sprites one colour/hero can show: normal, Match 4 and Match 5+ (GemVisualSet in the Cocos project).</summary>
    [Serializable]
    public sealed class SpriteSet
    {
        public Sprite normal;
        public Sprite match4;
        public Sprite match5;

        /// <summary>Falls back to the normal sprite when a variant is missing.</summary>
        public Sprite For(SpecialGemType special)
        {
            if (special == SpecialGemType.Match4) return match4 != null ? match4 : normal;
            if (special == SpecialGemType.Match5) return match5 != null ? match5 : normal;
            return normal;
        }
    }

    /// <summary>All sprite references the gameplay code needs, indexed by GemType / HeroId.</summary>
    [CreateAssetMenu(fileName = "GameArt", menuName = "Dragon Chess/Game Art")]
    public sealed class GameArt : ScriptableObject
    {
        [Tooltip("Index = (int)GemType: Red, Blue, Green, Yellow, Purple, White")]
        public SpriteSet[] gems = new SpriteSet[GemRules.GemTypeCount];

        [Tooltip("Index = (int)HeroId: Lina, Broodmother, CrystalMaiden, Lich, VengefulSpirit, WinterWyvern")]
        public SpriteSet[] heroIcons = new SpriteSet[6];

        public Sprite specialGlow;
        public Sprite hitIcon;
        public Sprite statusBarBackground;
        public Sprite statusBarFill;

        public Sprite GetGemSprite(GemType type, SpecialGemType special)
        {
            int i = (int)type;
            return i >= 0 && i < gems.Length && gems[i] != null ? gems[i].For(special) : null;
        }

        /// <summary>Ability icon for a gem colour + tier, resolved through the colour's hero.</summary>
        public Sprite GetHeroIcon(GemType type, SpecialGemType special)
        {
            int i = (int)HeroAbilities.HeroOf(type);
            return i >= 0 && i < heroIcons.Length && heroIcons[i] != null ? heroIcons[i].For(special) : null;
        }
    }
}

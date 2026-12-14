using System;

namespace DragonChess.Core
{
    /// <summary>
    /// Pure formulas for damage and score (DamageSystem.ts). Only <see cref="CalculateScore"/> is used by the
    /// original game flow; the other helpers are ported verbatim because they exist in the source.
    /// </summary>
    public static class DamageFormulas
    {
        public static float[] DefaultComboMultipliers() => new[] { 1.0f, 1.5f, 2.2f, 3.0f, 3.8f, 4.6f, 5.4f, 6.2f, 7.0f, 8.0f };

        /// <summary>JavaScript Math.round semantics (.5 rounds up), unlike Math.Round's banker's rounding.</summary>
        public static int JsRound(double value) => (int)Math.Floor(value + 0.5);

        /// <summary>[Unused by the original game flow.]</summary>
        public static int CalculateMatchDamage(int baseDamage, int comboIndex, int matchSize, float[] comboMultipliers, int sizeBonusPerExtraGem)
        {
            float multiplier = MultiplierFor(comboIndex, comboMultipliers);
            int sizeBonus = Math.Max(0, matchSize - 3) * sizeBonusPerExtraGem;
            return JsRound(baseDamage * multiplier) + sizeBonus;
        }

        private static float MultiplierFor(int comboIndex, float[] comboMultipliers)
        {
            if (comboMultipliers == null || comboMultipliers.Length == 0) return 1f;
            int index = Math.Min(comboIndex - 1, comboMultipliers.Length - 1);
            return comboMultipliers[Math.Max(0, index)];
        }

        /// <summary>[Unused by the original game flow.]</summary>
        public static int CalculateAreaBombDamage(int baseDamage, int cellsDestroyed)
        {
            return baseDamage + cellsDestroyed * (baseDamage / 4);
        }

        /// <summary>Score for one matched group: 100 (3), 200 (4), 400 (5+), +25 per extra combo step, +150 for a special-size group.</summary>
        public static int CalculateScore(int matchSize, int comboIndex, bool isSpecial)
        {
            int baseScore;
            if (matchSize == 3) baseScore = 100;
            else if (matchSize == 4) baseScore = 200;
            else baseScore = 400;

            int comboBonus = (comboIndex - 1) * 25;
            int specialBonus = isSpecial ? 150 : 0;
            return baseScore + comboBonus + specialBonus;
        }
    }
}

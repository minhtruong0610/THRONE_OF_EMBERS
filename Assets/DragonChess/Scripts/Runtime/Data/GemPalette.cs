using DragonChess.Core;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>Tint per gem colour, used for the special-gem glow (GEM_COLORS in GemType.ts).</summary>
    public static class GemPalette
    {
        private static readonly Color32[] Colors =
        {
            new Color32(255, 80, 80, 255),    // Red
            new Color32(80, 150, 255, 255),   // Blue
            new Color32(80, 220, 120, 255),   // Green
            new Color32(255, 220, 80, 255),   // Yellow
            new Color32(180, 100, 255, 255),  // Purple
            new Color32(255, 255, 255, 255),  // White
        };

        public static Color Get(GemType type) => Colors[(int)type];
    }
}

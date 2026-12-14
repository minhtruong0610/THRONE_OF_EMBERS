using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>
    /// Every number the Cocos project exposed as an Inspector field or hard-coded constant outside the
    /// ability table. Defaults equal the values saved in game.scene.
    /// </summary>
    [CreateAssetMenu(fileName = "GameTuning", menuName = "Dragon Chess/Game Tuning")]
    public sealed class GameTuning : ScriptableObject
    {
        [Header("Board (BoardManager)")]
        public int boardWidth = 8;
        public int boardHeight = 8;
        [Tooltip("Size of one grid cell in canvas units")] public float cellSize = 90f;
        public float swapDuration = 0.15f;
        public float fallDurationPerCell = 0.08f;
        public float spawnFallDuration = 0.25f;
        [Tooltip("Canvas units a drag must travel before it counts as a swipe")] public float swipeThreshold = 20f;
        [Tooltip("The original shows a '4' / '5' label on special gems (documented there as debug-only)")] public bool showSpecialLabel = true;

        [Header("Resolution (MatchResolver)")]
        public int damagePerGem = 1;
        public float highlightDelay = 0.08f;
        public float betweenChainDelay = 0.12f;

        [Header("Combat")]
        public int playerMaxHP = 500;
        public float lungeDistance = 40f;
        [Tooltip("Seconds for one leg of the enemy lunge. Also the attack wind-up and recovery time in the logic.")]
        public float lungeDuration = 0.2f;
        public float hitFlashSeconds = 1.2f;

        [Header("HUD")]
        public float hpBarAnimDuration = 0.3f;
        public float scoreAnimDuration = 0.3f;
        public float statusChipSpacing = 68f;
        public int damagePopupPrewarm = 8;
        public int matchPopupPrewarm = 6;

        [Header("Enemy portrait")]
        [Tooltip("Largest width/height of the enemy portrait in canvas units. 0 = native sprite size, which is what the Cocos scene did (512px, overflowing its 280px column).")]
        public float enemyPortraitMaxSize = 260f;
    }
}

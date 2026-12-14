using System;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>Shared Victory / Defeat panel: same layout, different headline text and colour.</summary>
    public sealed class GameOverPanel : PanelBase
    {
        [SerializeField] private Text headlineText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button levelsButton;

        private static readonly Color VictoryColor = new Color32(255, 217, 51, 255);
        private static readonly Color DefeatColor = new Color32(204, 51, 51, 255);

        public event Action RestartRequested;
        public event Action LevelSelectRequested;

        public void Initialize()
        {
            restartButton.onClick.RemoveAllListeners();
            levelsButton.onClick.RemoveAllListeners();
            restartButton.onClick.AddListener(() => RestartRequested?.Invoke());
            levelsButton.onClick.AddListener(() => LevelSelectRequested?.Invoke());
            Hide(true);
        }

        public void Show(bool victory, int score)
        {
            headlineText.text = victory ? "VICTORY" : "DEFEAT";
            headlineText.color = victory ? VictoryColor : DefeatColor;
            scoreText.text = "Score: " + score;
            FadeIn(0.3f, 0.35f);
        }

        public void Hide(bool instant = false) => FadeOut(instant, 0.2f);
    }
}

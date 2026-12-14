using System.Collections;
using DragonChess.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>Binds HP bars, combo text, score text and the enemy name to the session; every change is tweened.</summary>
    public sealed class HUDController : MonoBehaviour
    {
        [SerializeField] private HpBarView playerHpBar;
        [SerializeField] private HpBarView enemyHpBar;
        [SerializeField] private Text comboText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text enemyNameLabel;

        private GameSession session;
        private GameTuning tuning;
        private int displayedScore;
        private Coroutine scoreCo, comboCo;

        public void Initialize(GameSession gameSession, GameTuning gameTuning)
        {
            session = gameSession;
            tuning = gameTuning;
            session.Player.HpChanged += OnPlayerHp;
            session.Enemy.HpChanged += OnEnemyHp;
            session.ComboChanged += OnCombo;
            session.ScoreChanged += OnScore;

            comboText.text = string.Empty;
            SetScoreText(0);
        }

        private void OnDestroy()
        {
            if (session == null) return;
            session.Player.HpChanged -= OnPlayerHp;
            session.Enemy.HpChanged -= OnEnemyHp;
            session.ComboChanged -= OnCombo;
            session.ScoreChanged -= OnScore;
        }

        public void SetEnemyName(string enemyName)
        {
            if (enemyNameLabel != null) enemyNameLabel.text = enemyName;
        }

        private void OnPlayerHp(int current, int max) => playerHpBar.AnimateTo(max > 0 ? (float)current / max : 0f, tuning.hpBarAnimDuration);
        private void OnEnemyHp(int current, int max) => enemyHpBar.AnimateTo(max > 0 ? (float)current / max : 0f, tuning.hpBarAnimDuration);

        private void OnCombo(int combo)
        {
            if (comboCo != null) { StopCoroutine(comboCo); comboCo = null; }
            if (combo <= 0)
            {
                comboText.text = string.Empty;
                return;
            }
            comboText.text = "Combo x" + combo;
            comboCo = StartCoroutine(ComboPop());
        }

        private IEnumerator ComboPop()
        {
            Transform t = comboText.transform;
            t.localScale = Vector3.one;
            yield return Tween.Scale(t, 1.3f, 0.08f, Ease.Linear);
            yield return Tween.Scale(t, 1f, 0.17f, Ease.Linear);
            comboCo = null;
        }

        private void OnScore(int total)
        {
            if (scoreCo != null) { StopCoroutine(scoreCo); scoreCo = null; }
            if (total == 0 || !isActiveAndEnabled)
            {
                displayedScore = total;
                SetScoreText(total);
                return;
            }
            scoreCo = StartCoroutine(AnimateScore(displayedScore, total));
            displayedScore = total;
        }

        private IEnumerator AnimateScore(int from, int to)
        {
            yield return Tween.Value(tuning.scoreAnimDuration, Ease.QuadOut, p => SetScoreText(Mathf.RoundToInt(Mathf.LerpUnclamped(from, to, p))));
            scoreCo = null;
        }

        private void SetScoreText(int value) => scoreText.text = "SCORE\n" + value;
    }
}

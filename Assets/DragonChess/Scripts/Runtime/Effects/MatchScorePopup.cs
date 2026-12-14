using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>Two-line popup: "Match / 4-Match / 5-Match" over "+score". Drifts up and fades (0.9s).</summary>
    public sealed class MatchScorePopup : MonoBehaviour
    {
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text scoreLabel;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private float riseDistance = 70f;
        [SerializeField] private float duration = 0.9f;

        public RectTransform Rect => (RectTransform)transform;

        public void Play(int tier, int score, Vector2 position, Action<MatchScorePopup> onDone)
        {
            StopAllCoroutines();
            StartCoroutine(Run(tier, score, position, onDone));
        }

        private IEnumerator Run(int tier, int score, Vector2 position, Action<MatchScorePopup> onDone)
        {
            titleLabel.text = tier <= 3 ? "Match" : tier + "-Match";
            scoreLabel.text = "+" + score;

            float baseScale = tier >= 5 ? 1.25f : tier == 4 ? 1.1f : 1f;
            group.alpha = 1f;
            Rect.anchoredPosition = position;
            Rect.localScale = new Vector3(baseScale, baseScale, 1f);

            Vector2 end = new Vector2(position.x, position.y + riseDistance);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float n = Mathf.Clamp01(t / duration);
                Rect.anchoredPosition = Vector2.LerpUnclamped(position, end, Easing.Evaluate(Ease.CubicOut, n));

                float s = baseScale;
                if (n < 0.25f) s = Mathf.Lerp(baseScale, baseScale * 1.15f, Easing.Evaluate(Ease.QuadOut, n / 0.25f));
                else if (n < 0.5f) s = Mathf.Lerp(baseScale * 1.15f, baseScale, (n - 0.25f) / 0.25f);
                Rect.localScale = new Vector3(s, s, 1f);

                group.alpha = n < 0.5f ? 1f : 1f - (n - 0.5f) / 0.5f;
                yield return null;
            }
            group.alpha = 0f;
            onDone?.Invoke(this);
        }
    }
}

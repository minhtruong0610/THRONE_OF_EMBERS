using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>A single floating text: drifts up, fades out, then hands itself back to its spawner (~0.7s).</summary>
    public sealed class DamagePopup : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private float riseDistance = 60f;
        [SerializeField] private float duration = 0.7f;

        private static readonly Color Normal = new Color32(255, 255, 255, 255);
        private static readonly Color Critical = new Color32(255, 90, 60, 255);

        public RectTransform Rect => (RectTransform)transform;

        public void Play(string text, bool critical, Vector2 position, Action<DamagePopup> onDone)
        {
            StopAllCoroutines();
            StartCoroutine(Run(text, critical, position, onDone));
        }

        private IEnumerator Run(string text, bool critical, Vector2 position, Action<DamagePopup> onDone)
        {
            label.text = text;
            label.color = critical ? Critical : Normal;
            float baseScale = critical ? 1.3f : 1f;
            Rect.localScale = new Vector3(baseScale, baseScale, 1f);
            group.alpha = 1f;
            Rect.anchoredPosition = position;

            Vector2 end = new Vector2(position.x, position.y + riseDistance);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float n = Mathf.Clamp01(t / duration);
                Rect.anchoredPosition = Vector2.LerpUnclamped(position, end, Easing.Evaluate(Ease.CubicOut, n));

                // scale: x1.1 over the first 30%, back over the next 30% (linear)
                float s = baseScale;
                if (n < 0.3f) s = Mathf.Lerp(baseScale, baseScale * 1.1f, n / 0.3f);
                else if (n < 0.6f) s = Mathf.Lerp(baseScale * 1.1f, baseScale, (n - 0.3f) / 0.3f);
                Rect.localScale = new Vector3(s, s, 1f);

                // fade: hold for 40%, then fade over the remaining 60%
                group.alpha = n < 0.4f ? 1f : 1f - (n - 0.4f) / 0.6f;
                yield return null;
            }
            group.alpha = 0f;
            onDone?.Invoke(this);
        }
    }
}

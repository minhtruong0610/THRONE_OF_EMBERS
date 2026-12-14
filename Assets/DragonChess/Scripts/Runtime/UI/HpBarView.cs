using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>
    /// HP bar. The Cocos bar was a Slider whose handle travels the full bar width (handle.x = (progress - 0.5) * width);
    /// that is reproduced here, plus a fill so the value is readable.
    /// </summary>
    public sealed class HpBarView : MonoBehaviour
    {
        [SerializeField] private RectTransform track;
        [SerializeField] private Image fill;
        [SerializeField] private RectTransform handle;

        private float progress = 1f;
        private Coroutine animCo;

        public float Progress => progress;

        public void SetImmediate(float value)
        {
            if (animCo != null) { StopCoroutine(animCo); animCo = null; }
            Apply(value);
        }

        public void AnimateTo(float target, float duration)
        {
            if (!isActiveAndEnabled) { Apply(target); return; }
            if (animCo != null) StopCoroutine(animCo);
            animCo = StartCoroutine(Animate(target, duration));
        }

        private IEnumerator Animate(float target, float duration)
        {
            float from = progress;
            yield return Tween.Value(duration, Ease.QuadOut, p => Apply(Mathf.LerpUnclamped(from, target, p)));
            animCo = null;
        }

        private void Apply(float value)
        {
            progress = Mathf.Clamp01(value);
            if (fill != null) fill.fillAmount = progress;
            if (handle != null && track != null)
                handle.anchoredPosition = new Vector2((progress - 0.5f) * track.rect.width, 0f);
        }
    }
}

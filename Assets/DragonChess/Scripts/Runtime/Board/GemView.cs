using System;
using System.Collections;
using DragonChess.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>What a gem needs from the board presenter: input forwarding and the canvas scale for swipe maths.</summary>
    public interface IGemInput
    {
        float UiScale { get; }
        float SwipeThreshold { get; }
        void OnGemPressed(GemView gem);
        void OnGemSwiped(GemView gem, int dx, int dy);
    }

    /// <summary>
    /// Visual for one <see cref="GemData"/>: sprite, special glow, debug label, animations and pointer input.
    /// Holds no gameplay state of its own; it is re-bound to model data every time it comes out of the pool.
    /// </summary>
    public sealed class GemView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Image icon;
        [SerializeField] private Image glow;
        [SerializeField] private Text label;
        [SerializeField] private CanvasGroup group;

        public RectTransform Rect { get; private set; }
        public GemData Data { get; private set; }
        public bool IsMoving { get; private set; }
        public bool IsDestroying { get; private set; }

        private GameArt art;
        private IGemInput input;
        private bool showLabel;

        private Coroutine moveCo, scaleCo, pulseCo, glowCo;
        private bool pointerDownValid;
        private Vector2 pointerDownPos;

        private void Awake()
        {
            Rect = (RectTransform)transform;
        }

        // ------------------------------------------------------------------ pooling / binding

        /// <summary>Call after the GameObject is active.</summary>
        public void Bind(GemData data, GameArt gemArt, IGemInput gemInput, bool showSpecialLabel)
        {
            if (Rect == null) Rect = (RectTransform)transform;
            StopAllCoroutines();
            moveCo = scaleCo = pulseCo = glowCo = null;

            Data = data;
            art = gemArt;
            input = gemInput;
            showLabel = showSpecialLabel;
            IsMoving = false;
            IsDestroying = false;
            pointerDownValid = false;

            Rect.localScale = Vector3.one;
            group.alpha = 1f;
            Refresh();
        }

        public void Unbind()
        {
            StopAllCoroutines();
            moveCo = scaleCo = pulseCo = glowCo = null;
            Data = null;
            input = null;
            IsMoving = false;
            IsDestroying = false;
            pointerDownValid = false;
        }

        /// <summary>Re-reads type + special from the model: sprite, glow tint, glow pulse and label.</summary>
        public void Refresh()
        {
            if (Data == null) return;

            icon.sprite = art != null ? art.GetGemSprite(Data.Type, Data.Special) : null;

            bool special = Data.Special != SpecialGemType.None;
            if (special)
            {
                Color c = GemPalette.Get(Data.Type);
                c.a = glow.color.a;
                glow.color = c;
                glow.gameObject.SetActive(true);
                if (glowCo == null) glowCo = StartCoroutine(GlowPulse());
            }
            else
            {
                if (glowCo != null) { StopCoroutine(glowCo); glowCo = null; }
                glow.gameObject.SetActive(false);
            }

            string text = GemRules.SpecialLabel(Data.Special);
            label.text = text;
            label.gameObject.SetActive(showLabel && text.Length > 0);
        }

        public void SetPosition(Vector2 anchored) => Rect.anchoredPosition = anchored;

        // ------------------------------------------------------------------ animations

        public void MoveTo(Vector2 target, float duration, Ease ease, Action onComplete)
        {
            IsMoving = true;
            if (moveCo != null) StopCoroutine(moveCo);
            moveCo = StartCoroutine(MoveRoutine(target, duration, ease, onComplete));
        }

        private IEnumerator MoveRoutine(Vector2 target, float duration, Ease ease, Action onComplete)
        {
            yield return Tween.Move(Rect, target, duration, ease);
            IsMoving = false;
            moveCo = null;
            onComplete?.Invoke();
        }

        private void RunScale(IEnumerator routine)
        {
            if (scaleCo != null) StopCoroutine(scaleCo);
            scaleCo = StartCoroutine(routine);
        }

        public void Highlight(float duration) => RunScale(Tween.Scale(Rect, 1.15f, duration, Ease.QuadOut));

        public void PlaySelectPulse()
        {
            if (pulseCo != null) StopCoroutine(pulseCo);
            if (scaleCo != null) { StopCoroutine(scaleCo); scaleCo = null; }
            pulseCo = StartCoroutine(SelectPulse());
        }

        public void StopSelectPulse()
        {
            if (pulseCo != null) { StopCoroutine(pulseCo); pulseCo = null; }
            RunScale(Tween.Scale(Rect, 1f, 0.1f, Ease.Linear));
        }

        private IEnumerator SelectPulse()
        {
            while (true)
            {
                yield return Tween.Scale(Rect, 1.1f, 0.25f, Ease.SineInOut);
                yield return Tween.Scale(Rect, 1f, 0.25f, Ease.SineInOut);
            }
        }

        private IEnumerator GlowPulse()
        {
            Transform t = glow.transform;
            t.localScale = Vector3.one;
            while (true)
            {
                yield return Tween.Scale(t, 1.15f, 0.3f, Ease.SineInOut);
                yield return Tween.Scale(t, 1f, 0.3f, Ease.SineInOut);
            }
        }

        /// <summary>Colour-change pop used by Spawn Spiderlings / Nether Swap: 1 -> 1.3 -> 1 over 0.2s.</summary>
        public void PopConvert()
        {
            RunScale(PopRoutine());
        }

        private IEnumerator PopRoutine()
        {
            yield return Tween.Scale(Rect, 1.3f, 0.1f, Ease.Linear);
            yield return Tween.Scale(Rect, 1f, 0.1f, Ease.Linear);
        }

        /// <summary>Shuffle feedback: grow by 0.2 and back, twice (0.075s per leg).</summary>
        public void ShufflePulse()
        {
            RunScale(ShuffleRoutine());
        }

        private IEnumerator ShuffleRoutine()
        {
            float baseScale = Rect.localScale.x;
            for (int i = 0; i < 2; i++)
            {
                yield return Tween.Scale(Rect, baseScale + 0.2f, 0.075f, Ease.Linear);
                yield return Tween.Scale(Rect, baseScale, 0.075f, Ease.Linear);
            }
        }

        /// <summary>Scale 1 -> 1.2 (0.08s) -> 0 (0.12s) while fading out over 0.15s, then onDone.</summary>
        public void PlayDestroy(Action onDone)
        {
            IsDestroying = true;
            IsMoving = false;
            StopAllCoroutines();
            moveCo = scaleCo = pulseCo = glowCo = null;
            StartCoroutine(DestroyRoutine(onDone));
        }

        private IEnumerator DestroyRoutine(Action onDone)
        {
            float startScale = Rect.localScale.x;
            float startAlpha = group.alpha;
            float t = 0f;
            const float grow = 0.08f, shrink = 0.12f, fade = 0.15f;
            while (t < grow + shrink)
            {
                t += Time.deltaTime;
                float s = t < grow
                    ? Mathf.Lerp(startScale, 1.2f, t / grow)
                    : Mathf.Lerp(1.2f, 0f, (t - grow) / shrink);
                Rect.localScale = new Vector3(s, s, 1f);
                group.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(t / fade));
                yield return null;
            }
            Rect.localScale = Vector3.zero;
            group.alpha = 0f;
            onDone?.Invoke();
        }

        public void PlaySpawn(Vector2 from, Vector2 to, float duration, Action onComplete)
        {
            Rect.localScale = Vector3.one;
            group.alpha = 1f;
            Rect.anchoredPosition = from;
            MoveTo(to, duration, Ease.BounceOut, onComplete);
        }

        // ------------------------------------------------------------------ input

        public void OnPointerDown(PointerEventData e)
        {
            if (input == null || IsMoving || IsDestroying) { pointerDownValid = false; return; }
            pointerDownValid = true;
            pointerDownPos = e.position;
            input.OnGemPressed(this);
        }

        public void OnPointerUp(PointerEventData e)
        {
            // A press that was rejected on the way down must not turn into a swipe later (stale start position).
            if (!pointerDownValid) return;
            pointerDownValid = false;
            if (input == null || IsMoving || IsDestroying) return;

            Vector2 delta = (e.position - pointerDownPos) / Mathf.Max(0.0001f, input.UiScale);
            if (delta.magnitude < input.SwipeThreshold) return; // a tap, not a swipe

            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                input.OnGemSwiped(this, delta.x > 0f ? 1 : -1, 0);
            else
                input.OnGemSwiped(this, 0, delta.y > 0f ? 1 : -1);
        }
    }
}

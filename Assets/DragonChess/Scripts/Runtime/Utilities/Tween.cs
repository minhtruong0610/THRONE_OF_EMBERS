using System;
using System.Collections;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>
    /// Minimal coroutine tweens (replacement for Cocos' tween()). All of them are pure presentation: nothing
    /// in gameplay waits on them except through the board presenter's explicit sequencing.
    /// </summary>
    public static class Tween
    {
        public static IEnumerator Delay(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>Calls apply(easedProgress) every frame, finishing with exactly apply(1).</summary>
        public static IEnumerator Value(float duration, Ease ease, Action<float> apply)
        {
            if (duration <= 0f)
            {
                apply(1f);
                yield break;
            }
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                apply(Easing.Evaluate(ease, t / duration));
                yield return null;
            }
        }

        public static IEnumerator Move(RectTransform rt, Vector2 to, float duration, Ease ease)
        {
            Vector2 from = rt.anchoredPosition;
            return Value(duration, ease, p => rt.anchoredPosition = Vector2.LerpUnclamped(from, to, p));
        }

        public static IEnumerator Scale(Transform tr, float to, float duration, Ease ease)
        {
            float from = tr.localScale.x;
            return Value(duration, ease, p =>
            {
                float s = Mathf.LerpUnclamped(from, to, p);
                tr.localScale = new Vector3(s, s, 1f);
            });
        }

        public static IEnumerator Alpha(CanvasGroup group, float to, float duration, Ease ease)
        {
            float from = group.alpha;
            return Value(duration, ease, p => group.alpha = Mathf.LerpUnclamped(from, to, p));
        }
    }

    /// <summary>Counts outstanding parallel animations so a coroutine can wait for all of them.</summary>
    public sealed class Barrier
    {
        private int pending;
        public bool IsDone => pending <= 0;
        public void Add() { pending++; }
        public void Done() { pending--; }
    }
}

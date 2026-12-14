using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>The subset of Cocos tween easings the original game uses.</summary>
    public enum Ease
    {
        Linear,
        QuadOut,
        QuadIn,
        SineInOut,
        BackOut,
        BounceOut,
        CubicOut,
    }

    public static class Easing
    {
        public static float Evaluate(Ease ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case Ease.QuadOut: return 1f - (1f - t) * (1f - t);
                case Ease.QuadIn: return t * t;
                case Ease.SineInOut: return -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
                case Ease.CubicOut: { float u = t - 1f; return u * u * u + 1f; }
                case Ease.BackOut: { const float s = 1.70158f; float u = t - 1f; return u * u * ((s + 1f) * u + s) + 1f; }
                case Ease.BounceOut: return BounceOut(t);
                default: return t;
            }
        }

        private static float BounceOut(float t)
        {
            if (t < 1f / 2.75f) return 7.5625f * t * t;
            if (t < 2f / 2.75f) { t -= 1.5f / 2.75f; return 7.5625f * t * t + 0.75f; }
            if (t < 2.5f / 2.75f) { t -= 2.25f / 2.75f; return 7.5625f * t * t + 0.9375f; }
            t -= 2.625f / 2.75f;
            return 7.5625f * t * t + 0.984375f;
        }
    }
}

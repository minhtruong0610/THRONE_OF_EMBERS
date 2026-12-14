using System.Collections;
using DragonChess.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>
    /// Enemy visuals: portrait, hit pulse and the lunge. Purely reactive: the lunge plays when the logic says an
    /// attack started; the damage itself lands on the logic's own clock (<see cref="EnemyState"/>).
    /// </summary>
    public sealed class EnemyView : MonoBehaviour
    {
        [Tooltip("Node that is scaled on hit and moved by the lunge (EnemyCombat node in the Cocos scene). The portrait is its child.")]
        [SerializeField] private RectTransform visual;
        [SerializeField] private Image portrait;

        private GameSession session;
        private GameTuning tuning;
        private Vector2 restingPos;
        private Coroutine pulseCo, lungeCo;

        public void Initialize(GameSession gameSession, GameTuning gameTuning)
        {
            session = gameSession;
            tuning = gameTuning;
            restingPos = visual.anchoredPosition;
            session.Enemy.Hit += OnHit;
            session.Enemy.AttackStarted += OnAttackStarted;
            session.BoardGenerated += ResetPose;
        }

        private void OnDestroy()
        {
            if (session == null) return;
            session.Enemy.Hit -= OnHit;
            session.Enemy.AttackStarted -= OnAttackStarted;
            session.BoardGenerated -= ResetPose;
        }

        public void SetPortrait(Sprite sprite)
        {
            if (portrait == null) return;
            portrait.sprite = sprite;
            portrait.enabled = sprite != null;
            if (sprite == null) return;

            // Original: Sprite.sizeMode = TRIMMED, i.e. the node takes the sprite's native size.
            Vector2 size = sprite.rect.size;
            float max = tuning != null ? tuning.enemyPortraitMaxSize : 0f;
            if (max > 0f)
            {
                float scale = Mathf.Min(1f, max / Mathf.Max(size.x, size.y));
                size *= scale;
            }
            portrait.rectTransform.sizeDelta = size;
        }

        private void ResetPose()
        {
            if (pulseCo != null) StopCoroutine(pulseCo);
            if (lungeCo != null) StopCoroutine(lungeCo);
            pulseCo = lungeCo = null;
            visual.localScale = Vector3.one;
            visual.anchoredPosition = restingPos;
        }

        private void OnHit()
        {
            if (pulseCo != null) StopCoroutine(pulseCo);
            pulseCo = StartCoroutine(HitPulse());
        }

        private IEnumerator HitPulse()
        {
            visual.localScale = Vector3.one;
            yield return Tween.Scale(visual, 1.15f, 0.1f, Ease.Linear);
            yield return Tween.Scale(visual, 1f, 0.1f, Ease.Linear);
            pulseCo = null;
        }

        private void OnAttackStarted()
        {
            if (lungeCo != null) StopCoroutine(lungeCo);
            lungeCo = StartCoroutine(Lunge());
        }

        private IEnumerator Lunge()
        {
            visual.anchoredPosition = restingPos;
            Vector2 forward = new Vector2(restingPos.x, restingPos.y - tuning.lungeDistance);
            yield return Tween.Move(visual, forward, tuning.lungeDuration, Ease.QuadOut);
            yield return Tween.Move(visual, restingPos, tuning.lungeDuration, Ease.QuadIn);
            lungeCo = null;
        }
    }
}

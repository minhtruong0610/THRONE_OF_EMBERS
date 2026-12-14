using System.Collections;
using DragonChess.Core;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>
    /// Player hit feedback (horizontal shake). The Cocos scene's PlayerVisual node has no sprite, so the shake is
    /// invisible there; it is kept so a player avatar can be dropped under <c>visual</c> later.
    /// </summary>
    public sealed class PlayerView : MonoBehaviour
    {
        [SerializeField] private RectTransform visual;

        private GameSession session;
        private Vector2 origin;
        private Coroutine shakeCo;

        public void Initialize(GameSession gameSession)
        {
            session = gameSession;
            origin = visual.anchoredPosition;
            session.Player.Hit += OnHit;
        }

        private void OnDestroy()
        {
            if (session != null) session.Player.Hit -= OnHit;
        }

        private void OnHit()
        {
            if (shakeCo != null) StopCoroutine(shakeCo);
            shakeCo = StartCoroutine(Shake());
        }

        private IEnumerator Shake()
        {
            for (int i = 0; i < 6; i++)
            {
                float offset = (i % 2 == 0 ? 1f : -1f) * 15f * (1f - i / 6f);
                yield return Tween.Move(visual, new Vector2(origin.x + offset, origin.y), 0.05f, Ease.Linear);
            }
            yield return Tween.Move(visual, origin, 0.05f, Ease.Linear);
            shakeCo = null;
        }
    }
}

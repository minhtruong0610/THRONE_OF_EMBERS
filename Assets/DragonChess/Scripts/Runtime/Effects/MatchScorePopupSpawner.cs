using System.Collections.Generic;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>
    /// Pooled spawner for <see cref="MatchScorePopup"/>. The container sits under the board root so positions from
    /// the board's cell maths can be used as-is.
    /// </summary>
    public sealed class MatchScorePopupSpawner : MonoBehaviour
    {
        [SerializeField] private RectTransform container;
        [SerializeField] private MatchScorePopup popupPrefab;

        private readonly Stack<MatchScorePopup> pool = new Stack<MatchScorePopup>();

        public void Initialize(int prewarm)
        {
            for (int i = 0; i < prewarm; i++) pool.Push(Create());
        }

        private MatchScorePopup Create()
        {
            MatchScorePopup p = Instantiate(popupPrefab, container);
            p.gameObject.SetActive(false);
            return p;
        }

        public void Spawn(int tier, int score, Vector2 position)
        {
            MatchScorePopup p = pool.Count > 0 ? pool.Pop() : Create();
            p.gameObject.SetActive(true);
            p.Play(tier, score, position, Release);
        }

        private void Release(MatchScorePopup p)
        {
            p.gameObject.SetActive(false);
            pool.Push(p);
        }
    }
}

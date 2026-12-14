using System.Collections.Generic;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>Pooled spawner for <see cref="DamagePopup"/>; popups return to the pool when their animation ends.</summary>
    public sealed class DamagePopupSpawner : MonoBehaviour
    {
        [SerializeField] private RectTransform container;
        [SerializeField] private DamagePopup popupPrefab;

        private readonly Stack<DamagePopup> pool = new Stack<DamagePopup>();

        public void Initialize(int prewarm)
        {
            for (int i = 0; i < prewarm; i++) pool.Push(Create());
        }

        private DamagePopup Create()
        {
            DamagePopup p = Instantiate(popupPrefab, container);
            p.gameObject.SetActive(false);
            return p;
        }

        public void Spawn(string text, Vector2 position, bool critical)
        {
            DamagePopup p = pool.Count > 0 ? pool.Pop() : Create();
            p.gameObject.SetActive(true);
            p.Play(text, critical, position, Release);
        }

        private void Release(DamagePopup p)
        {
            p.gameObject.SetActive(false);
            pool.Push(p);
        }
    }
}

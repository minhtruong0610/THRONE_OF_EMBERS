using System.Collections.Generic;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>
    /// A centred row of pooled status chips (EnemyStatusPanel / PlayerStatusPanel in the Cocos project were two
    /// copies of this; one component serves both here).
    /// </summary>
    public sealed class StatusEffectPanel : MonoBehaviour
    {
        [SerializeField] private StatusEffectItem itemPrefab;
        [SerializeField] private RectTransform container;

        private float spacing = 68f;
        private readonly Stack<StatusEffectItem> pool = new Stack<StatusEffectItem>();
        private readonly List<StatusEffectItem> active = new List<StatusEffectItem>();
        private readonly List<StatusEffectItem> scratch = new List<StatusEffectItem>();

        public void Initialize(float chipSpacing)
        {
            spacing = chipSpacing;
        }

        public void AddEffect(Sprite icon, float durationSeconds)
        {
            if (itemPrefab == null || container == null || durationSeconds <= 0f) return;

            StatusEffectItem item = pool.Count > 0 ? pool.Pop() : Instantiate(itemPrefab, container);
            item.gameObject.SetActive(true);
            active.Add(item);
            Layout();
            item.Play(icon, durationSeconds, Release);
        }

        private void Release(StatusEffectItem item)
        {
            if (!active.Remove(item)) return;
            item.gameObject.SetActive(false);
            pool.Push(item);
            Layout();
        }

        /// <summary>Removes every chip immediately (game restart).</summary>
        public void ClearAll()
        {
            scratch.Clear();
            scratch.AddRange(active);
            foreach (StatusEffectItem item in scratch) Release(item);
        }

        private void Layout()
        {
            float totalWidth = Mathf.Max(0, active.Count - 1) * spacing;
            float x = -totalWidth * 0.5f;
            foreach (StatusEffectItem item in active)
            {
                item.Rect.anchoredPosition = new Vector2(x, 0f);
                x += spacing;
            }
        }
    }
}

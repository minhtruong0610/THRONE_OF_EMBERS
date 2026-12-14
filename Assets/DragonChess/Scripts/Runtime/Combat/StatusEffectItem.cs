using System;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>One chip: an ability icon with a countdown bar and "Ns" label. Reports back once when it expires.</summary>
    public sealed class StatusEffectItem : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Image barFill;
        [SerializeField] private Text timeLabel;

        private float duration;
        private float remaining;
        private Action<StatusEffectItem> onExpire;

        public RectTransform Rect => (RectTransform)transform;

        public void Play(Sprite iconSprite, float durationSeconds, Action<StatusEffectItem> expire)
        {
            icon.sprite = iconSprite;
            icon.enabled = iconSprite != null;
            duration = Mathf.Max(0.01f, durationSeconds);
            remaining = duration;
            onExpire = expire;
            barFill.fillAmount = 1f;
            UpdateLabel();
        }

        private void Update()
        {
            if (remaining <= 0f || onExpire == null) return;

            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
            barFill.fillAmount = remaining / duration;
            UpdateLabel();

            if (remaining <= 0f)
            {
                Action<StatusEffectItem> cb = onExpire;
                onExpire = null; // guard against firing twice
                cb(this);
            }
        }

        private void UpdateLabel()
        {
            timeLabel.text = Mathf.CeilToInt(remaining) + "s";
        }
    }
}

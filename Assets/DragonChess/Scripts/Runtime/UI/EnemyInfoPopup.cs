using System.Globalization;
using DragonChess.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>Enemy name, HP/damage/attack speed and its Match 4 / Match 5 signature abilities. Pure display.</summary>
    public sealed class EnemyInfoPopup : PanelBase
    {
        [SerializeField] private Text nameLabel;
        [SerializeField] private Text statsLabel;
        [SerializeField] private Text match4Label;
        [SerializeField] private Text match5Label;
        [SerializeField] private Button closeButton;

        public void Initialize()
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() => Hide(false));
            Hide(true);
        }

        public void Show(LevelData level)
        {
            if (level == null) return;

            nameLabel.text = level.EnemyName;
            statsLabel.text = "HP " + level.EnemyHP + "   DMG " + level.EnemyDamage + "   Attacks every "
                              + level.AttackInterval.ToString("0.##", CultureInfo.InvariantCulture) + "s";
            match4Label.text = "Match 4 - " + level.Match4AbilityName + "\n" + level.Match4AbilityDescription;
            match5Label.text = "Match 5 - " + level.Match5AbilityName + "\n" + level.Match5AbilityDescription;
            FadeIn(0.25f, 0.3f);
        }

        public void Hide(bool instant) => FadeOut(instant, 0.18f);
    }
}

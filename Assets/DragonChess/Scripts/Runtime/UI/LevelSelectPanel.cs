using System;
using System.Collections.Generic;
using DragonChess.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>
    /// One clickable row per level, cloned from a template button. Adding a level to the catalog needs no change
    /// here or in the scene. Rows are created once and reused on later shows.
    /// </summary>
    public sealed class LevelSelectPanel : MonoBehaviour
    {
        [SerializeField] private Button buttonTemplate;
        [SerializeField] private RectTransform buttonContainer;
        [SerializeField] private float rowSpacing = 90f;

        private readonly List<Button> rows = new List<Button>();

        public void Initialize()
        {
            if (buttonTemplate != null) buttonTemplate.gameObject.SetActive(false);
            Hide();
        }

        public void Show(IReadOnlyList<LevelData> levels, Action<int> onSelect)
        {
            while (rows.Count < levels.Count)
                rows.Add(Instantiate(buttonTemplate, buttonContainer));

            float startY = (levels.Count - 1) * rowSpacing * 0.5f;
            for (int i = 0; i < rows.Count; i++)
            {
                Button row = rows[i];
                bool used = i < levels.Count;
                row.gameObject.SetActive(used);
                if (!used) continue;

                LevelData level = levels[i];
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0f, startY - i * rowSpacing);
                row.GetComponentInChildren<Text>().text = level.LevelName + "   -   " + level.EnemyName;
                row.onClick.RemoveAllListeners();
                int id = level.LevelId;
                row.onClick.AddListener(() => onSelect?.Invoke(id));
            }
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace HopOn.UI
{
    [RequireComponent(typeof(UIScreen))]
    public sealed class LevelsView : MonoBehaviour
    {
        private const int StarsPerLevel = 3;

        [SerializeField] private LevelCell cellPrefab;
        [SerializeField] private Transform grid;
        [SerializeField] private TMP_Text starsText;

        private readonly List<LevelCell> _cells = new List<LevelCell>();
        private UIScreen _screen;

        public event Action<int> LevelPicked;

        public bool IsShown => _screen.IsShown;

        private void Awake()
        {
            _screen = GetComponent<UIScreen>();
        }

        public void Show(int levelCount, int newestLevel, IReadOnlyList<int> stars)
        {
            while (_cells.Count < levelCount)
            {
                LevelCell cell = Instantiate(cellPrefab, grid);
                cell.Setup(_cells.Count + 1, level => LevelPicked?.Invoke(level));
                _cells.Add(cell);
            }
            for (int i = 0; i < _cells.Count; i++)
            {
                _cells[i].Refresh(newestLevel, stars[i]);
            }
            starsText.text = $"{stars.Sum()}/{levelCount * StarsPerLevel}";
            _screen.Show();
        }

        public void Hide(bool instant = false)
        {
            _screen.Hide(instant);
        }
    }
}

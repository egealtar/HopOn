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

        /// <summary>Called behind the closed doors at start-up. All cells at once would stutter later.</summary>
        public void Build(int levelCount)
        {
            for (int level = 1; level <= levelCount; level++)
            {
                LevelCell cell = Instantiate(cellPrefab, grid);
                cell.Setup(level, picked => LevelPicked?.Invoke(picked));
                _cells.Add(cell);
            }
        }

        public void Show(int newestLevel, IReadOnlyList<int> stars)
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                _cells[i].Refresh(newestLevel, stars[i]);
            }
            starsText.text = $"{stars.Sum()}/{_cells.Count * StarsPerLevel}";
            _screen.Show();
        }

        public void Hide(bool instant = false)
        {
            _screen.Hide(instant);
        }
    }
}

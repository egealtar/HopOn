using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HopOn.UI
{
    [RequireComponent(typeof(Button))]
    public sealed class LevelCell : MonoBehaviour
    {
        [SerializeField] private Image face;
        [SerializeField] private TMP_Text number;
        [SerializeField] private GameObject padlock;
        [SerializeField] private Sprite doneFace;
        [SerializeField] private Sprite currentFace;
        [SerializeField] private Sprite lockedFace;
        [Tooltip("Font material with the blue shadow.")]
        [SerializeField] private Material doneNumber;
        [Tooltip("Font material with the green shadow.")]
        [SerializeField] private Material currentNumber;

        [Header("Stars won")]
        [SerializeField] private GameObject starRow;
        [SerializeField] private Image[] stars;
        [SerializeField] private Sprite wonStar;
        [SerializeField] private Sprite emptyStar;

        private Button _button;
        private int _level;

        public void Setup(int level, Action<int> pressed)
        {
            _level = level;
            number.text = level.ToString();
            _button = GetComponent<Button>();
            _button.onClick.AddListener(() => pressed(_level));
        }

        public void Refresh(int newestLevel, int starsWon)
        {
            bool locked = _level > newestLevel;
            bool current = _level == newestLevel;
            face.sprite = locked ? lockedFace : current ? currentFace : doneFace;
            number.fontSharedMaterial = current ? currentNumber : doneNumber;
            starRow.SetActive(!locked);
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].sprite = i < starsWon ? wonStar : emptyStar;
            }
            padlock.SetActive(locked);
            number.gameObject.SetActive(!locked);
            _button.interactable = !locked;
        }
    }
}

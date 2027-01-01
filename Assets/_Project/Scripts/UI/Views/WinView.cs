using System.Collections;
using DG.Tweening;
using HopOn.Audio;
using TMPro;
using UnityEngine;

namespace HopOn.UI
{
    [RequireComponent(typeof(UIScreen))]
    public sealed class WinView : MonoBehaviour
    {
        private const float StarFlightSeconds = 0.15f;
        private const float StarSpacingSeconds = 0.28f;

        // Semitones of a major chord, one per star.
        private static readonly int[] StarNotes = { 0, 4, 7 };

        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text nextButtonLabel;

        [Header("Stars")]
        [Tooltip("Punched by every landing star.")]
        [SerializeField] private RectTransform card;
        [Tooltip("Left to right. Inactive in the scene, the clip plays on activation.")]
        [SerializeField] private GameObject[] stars;
        [Tooltip("Delay of the first star. The card has to be in place by then.")]
        [SerializeField] private float firstStarSeconds = 2.45f;

        private UIScreen _screen;

        private void Awake()
        {
            _screen = GetComponent<UIScreen>();
        }

        public void Show(int level, int nextLevel, float secondsLeft, int starsWon)
        {
            titleText.text = nextLevel > level ? $"Level {level} Complete!" : "All Levels Complete!";
            timeText.text = TimeFormat.Clock(secondsLeft);
            nextButtonLabel.text = $"Level {nextLevel}";
            _screen.Show();
            StartCoroutine(LandStars(starsWon));
        }

        private IEnumerator LandStars(int starsWon)
        {
            yield return new WaitForSeconds(firstStarSeconds);
            for (int i = 0; i < starsWon; i++)
            {
                stars[i].SetActive(true);
                yield return new WaitForSeconds(StarFlightSeconds);
                Sounds.Play(Sound.Star, StarNotes[i]);
                Haptics.Medium();
                card.DOPunchAnchorPos(Vector2.down * 12f, 0.25f, 6);
                yield return new WaitForSeconds(StarSpacingSeconds - StarFlightSeconds);
            }
        }

        public void Hide(bool instant = false)
        {
            StopAllCoroutines();
            foreach (GameObject star in stars)
            {
                star.SetActive(false);
            }
            card.DOComplete();
            _screen.Hide(instant);
        }
    }
}

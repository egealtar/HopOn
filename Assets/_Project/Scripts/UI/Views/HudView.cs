using DG.Tweening;
using HopOn.Audio;
using HopOn.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HopOn.UI
{
    [RequireComponent(typeof(UIScreen))]
    public sealed class HudView : MonoBehaviour
    {
        private const float BusDriveSeconds = 0.5f;

        private static readonly int CalmState = Animator.StringToHash("Calm");
        private static readonly int BeatState = Animator.StringToHash("Beat");
        private static readonly int LitParameter = Animator.StringToHash("Lit");

        [SerializeField] private TMP_Text levelText;

        [Header("Clock")]
        [SerializeField] private TMP_Text timeText;
        [Tooltip("Plays the Beat clip once per second while the time is short.")]
        [SerializeField] private Animator beat;
        [Tooltip("Left to right.")]
        [SerializeField] private Animator[] stars;

        [Header("The way to the last bus")]
        [SerializeField] private TMP_Text busText;
        [Tooltip("Progress through the buses of the level. The handle is the small bus.")]
        [SerializeField] private Slider journey;
        [SerializeField] private Image miniBus;
        [Tooltip("One sprite per colour, in the order of PassengerColor.")]
        [SerializeField] private Sprite[] busPictures;

        private UIScreen _screen;
        private int _shownSeconds;
        private int _shownBuses;
        private int _shownStars;
        private bool _hurry;

        private void Awake()
        {
            _screen = GetComponent<UIScreen>();
        }

        private void OnDestroy()
        {
            journey.DOKill();
        }

        public void Show(int levelNumber, float seconds)
        {
            levelText.text = $"Level {levelNumber}";
            _shownSeconds = -1;
            _shownBuses = -1;
            _shownStars = 0;
            foreach (Animator star in stars)
            {
                star.Rebind();
            }
            journey.value = 0f;
            SetTime(seconds);
            _screen.Show(instant: true);
        }

        public void SetTime(float remainingSeconds)
        {
            int whole = TimeFormat.WholeSeconds(remainingSeconds);
            if (whole == _shownSeconds)
            {
                return;
            }
            _shownSeconds = whole;
            timeText.text = TimeFormat.Clock(remainingSeconds);
            if (_hurry)
            {
                beat.Play(BeatState, 0, 0f);
                Sounds.Play(Sound.Tick);
            }
        }

        public void SetHurry(bool hurry)
        {
            if (_hurry && !hurry)
            {
                beat.Play(CalmState);
                // Applied immediately, because the time scale is 0 while paused.
                beat.Update(0f);
            }
            _hurry = hurry;
        }

        public void SetStars(int count)
        {
            if (count == _shownStars)
            {
                return;
            }
            if (count < _shownStars)
            {
                Sounds.Play(Sound.StarLost);
            }
            _shownStars = count;
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].SetBool(LitParameter, i < count);
            }
        }

        public void SetBuses(int gone, BusQueue buses)
        {
            if (gone == _shownBuses)
            {
                return;
            }
            _shownBuses = gone;
            busText.text = $"{gone}/{buses.Count}";
            if (gone < buses.Count)
            {
                miniBus.sprite = busPictures[(int)buses.ColorAt(gone)];
            }
            journey.DOKill();
            journey.DOValue((float)gone / buses.Count, BusDriveSeconds);
        }

        public void Hide(bool instant = false)
        {
            _screen.Hide(instant);
        }
    }
}

using HopOn.Logic;
using TMPro;
using UnityEngine;

namespace HopOn.UI
{
    [RequireComponent(typeof(UIScreen))]
    public sealed class LoseView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text tipText;
        [Tooltip("Shown when the time ran out.")]
        [SerializeField] private GameObject timeUpPicture;
        [Tooltip("Shown when all waiting places are taken.")]
        [SerializeField] private GameObject noSeatsPicture;

        [Header("Buttons: one of the two groups is on")]
        [SerializeField] private GameObject withSecondChance;
        [SerializeField] private GameObject withoutSecondChance;
        [Tooltip("Offers extra time.")]
        [SerializeField] private GameObject moreTimeButton;
        [Tooltip("Offers an extra waiting place.")]
        [SerializeField] private GameObject morePlacesButton;

        private UIScreen _screen;

        private void Awake()
        {
            _screen = GetComponent<UIScreen>();
        }

        public void Show(LoseReason reason, bool canContinue)
        {
            bool timeUp = reason == LoseReason.TimeUp;
            titleText.text = timeUp ? "Time's Up!" : "No Space Left!";
            tipText.text = Tip(timeUp, canContinue);
            timeUpPicture.SetActive(timeUp);
            noSeatsPicture.SetActive(!timeUp);
            withSecondChance.SetActive(canContinue);
            withoutSecondChance.SetActive(!canContinue);
            moreTimeButton.SetActive(timeUp);
            morePlacesButton.SetActive(!timeUp);
            _screen.Show();
        }

        private static string Tip(bool timeUp, bool canContinue)
        {
            if (!canContinue)
            {
                return "So close! Try once more.";
            }
            return timeUp ? "Need a little more time?" : "Make a little more room?";
        }

        public void Hide(bool instant = false)
        {
            _screen.Hide(instant);
        }
    }
}

using HopOn.Logic;
using HopOn.World;
using TMPro;
using UnityEngine;

namespace HopOn.UI
{
    [RequireComponent(typeof(UIScreen), typeof(Animator))]
    public sealed class StartView : MonoBehaviour
    {
        private static readonly int EnterState = Animator.StringToHash("Enter");

        [SerializeField] private TMP_Text playButtonLabel;
        [Tooltip("3D scenery behind the screen. Only active while the screen is visible.")]
        [SerializeField] private GameObject scenery;
        [SerializeField] private StartBus startBus;

        private UIScreen _screen;
        private Animator _animator;

        private void Awake()
        {
            _screen = GetComponent<UIScreen>();
            _animator = GetComponent<Animator>();
        }

        public void Show(int levelNumber, PassengerColor firstBus)
        {
            scenery.SetActive(true);
            startBus.Show(firstBus);
            playButtonLabel.text = $"Level {levelNumber}";
            _screen.Show(instant: true);
            _animator.Play(EnterState, 0, 0f);
        }

        public void Hide()
        {
            scenery.SetActive(false);
            _screen.Hide(instant: true);
        }
    }
}

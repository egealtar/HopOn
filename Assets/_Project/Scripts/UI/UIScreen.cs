using DG.Tweening;
using HopOn.Audio;
using UnityEngine;

namespace HopOn.UI
{
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
    public sealed class UIScreen : MonoBehaviour
    {
        [SerializeField] private float fadeSeconds = 0.25f;
        [Tooltip("Card of a popup, scaled while the screen fades. Empty for full screens.")]
        [SerializeField] private RectTransform card;
        [SerializeField] private float cardStartScale = 0.7f;
        [SerializeField] private float cardSeconds = 0.35f;
        [Tooltip("Delay before the screen fades in, for example to show the fireworks first.")]
        [SerializeField] private float delaySeconds;

        private Canvas _canvas;
        private CanvasGroup _group;

        public bool IsShown { get; private set; }

        private void Awake()
        {
            _canvas = GetComponent<Canvas>();
            _group = GetComponent<CanvasGroup>();
        }

        public void Show(bool instant = false)
        {
            IsShown = true;
            KillTweens();
            _canvas.enabled = true;
            _group.blocksRaycasts = true;
            if (instant)
            {
                _group.alpha = 1f;
                _group.interactable = true;
                return;
            }
            _group.interactable = false;
            _group.DOFade(1f, fadeSeconds).SetDelay(delaySeconds).SetUpdate(true).OnComplete(() => _group.interactable = true);
            if (card != null)
            {
                card.localScale = Vector3.one * cardStartScale;
                card.DOScale(1f, cardSeconds).SetDelay(delaySeconds).SetEase(Ease.OutBack).SetUpdate(true).OnStart(() => Sounds.Play(Sound.Popup));
            }
        }

        public void Hide(bool instant = false)
        {
            IsShown = false;
            KillTweens();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            if (instant)
            {
                _group.alpha = 0f;
                _canvas.enabled = false;
                return;
            }
            _group.DOFade(0f, fadeSeconds).SetUpdate(true).OnComplete(() => _canvas.enabled = false);
            if (card != null)
            {
                card.DOScale(cardStartScale, fadeSeconds).SetEase(Ease.InBack).SetUpdate(true);
            }
        }

        private void KillTweens()
        {
            _group.DOKill();
            if (card != null)
            {
                card.DOKill();
            }
        }

        private void OnDestroy()
        {
            KillTweens();
        }
    }
}

using DG.Tweening;
using HopOn.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HopOn.UI
{
    /// <summary>Shrinks a button while it is pressed and plays the click.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class PressEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField, Range(0.8f, 1f)] private float pressedScale = 0.92f;

        private Button _button;
        private Vector4 _touchPadding;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(() => Sounds.Play(Sound.Click));
            _touchPadding = _button.targetGraphic.raycastPadding;
        }

        private void OnDisable()
        {
            transform.DOKill();
            transform.localScale = Vector3.one;
            _button.targetGraphic.raycastPadding = _touchPadding;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button.IsInteractable())
            {
                ScaleTo(pressedScale, 0.07f, Ease.OutQuad);
            }
        }

        public void OnPointerUp(PointerEventData eventData) => ScaleTo(1f, 0.25f, Ease.OutBack);

        private void ScaleTo(float scale, float seconds, Ease ease)
        {
            // The touch area does not shrink with the button, otherwise a tap on the edge is released outside.
            Vector2 size = ((RectTransform)transform).rect.size / 2f;
            var half = new Vector4(size.x, size.y, size.x, size.y);
            _button.targetGraphic.raycastPadding = half - (half - _touchPadding) / scale;
            transform.DOKill();
            transform.DOScale(scale, seconds).SetEase(ease).SetUpdate(true);
        }
    }
}

using System.Collections;
using DG.Tweening;
using HopOn.Audio;
using UnityEngine;

namespace HopOn.UI
{
    /// <summary>Screen transition: two bus doors close, the screen changes, the doors open.</summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class Curtain : MonoBehaviour
    {
        [Tooltip("Covers the left half of the screen when closed.")]
        [SerializeField] private RectTransform leftDoor;
        [SerializeField] private RectTransform rightDoor;
        [SerializeField] private float closeSeconds = 0.4f;
        [SerializeField] private float openSeconds = 0.42f;
        [Tooltip("Overshoot of the easing.")]
        [SerializeField] private float squeeze = 0.66f;

        private bool _opening;

        /// <summary>Waits for a running opening animation first.</summary>
        public IEnumerator Close()
        {
            while (_opening)
            {
                yield return null;
            }
            gameObject.SetActive(true);
            Sounds.Play(Sound.DoorsClose);
            yield return Slide(leftDoor.rect.width, 0f, closeSeconds, Ease.OutBounce);
        }

        public IEnumerator Open()
        {
            _opening = true;
            Sounds.Play(Sound.DoorsOpen);
            yield return Slide(0f, leftDoor.rect.width, openSeconds, Ease.InOutBack);
            gameObject.SetActive(false);
            _opening = false;
        }

        private IEnumerator Slide(float from, float to, float seconds, Ease ease)
        {
            leftDoor.anchoredPosition = Vector2.left * from;
            rightDoor.anchoredPosition = Vector2.right * from;
            leftDoor.DOAnchorPosX(-to, seconds).SetEase(ease, squeeze).SetUpdate(true);
            yield return rightDoor.DOAnchorPosX(to, seconds).SetEase(ease, squeeze).SetUpdate(true).WaitForCompletion();
        }

        private void OnDestroy()
        {
            leftDoor.DOKill();
            rightDoor.DOKill();
        }
    }
}

using DG.Tweening;
using HopOn.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HopOn.UI
{
    /// <summary>Settings row that toggles sound, music or vibration.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class Switch : MonoBehaviour
    {
        private const float SlideSeconds = 0.15f;

        [SerializeField] private Setting setting;
        [SerializeField] private Image icon;
        [SerializeField] private Sprite iconOn;
        [SerializeField] private Sprite iconOff;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Color labelOn = Color.black;
        [SerializeField] private Color labelOff = Color.gray;
        [SerializeField] private Image track;
        [SerializeField] private Sprite trackOn;
        [SerializeField] private Sprite trackOff;
        [SerializeField] private RectTransform knob;
        [SerializeField] private float knobTravel = 36f;

        private void Awake()
        {
            GetComponent<Button>().onClick.AddListener(Flip);
            Preferences.Changed += Refresh;
            Refresh();
            knob.DOComplete();
        }

        private void OnDestroy()
        {
            Preferences.Changed -= Refresh;
            knob.DOKill();
        }

        private void Flip()
        {
            Preferences.Set(setting, !Preferences.IsOn(setting));
            if (setting == Setting.Vibration)
            {
                Haptics.Light();
            }
        }

        private void Refresh()
        {
            bool on = Preferences.IsOn(setting);
            icon.sprite = on ? iconOn : iconOff;
            label.color = on ? labelOn : labelOff;
            track.sprite = on ? trackOn : trackOff;
            knob.DOKill();
            knob.DOAnchorPosX(on ? knobTravel : -knobTravel, SlideSeconds).SetUpdate(true);
        }
    }
}

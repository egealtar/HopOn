using HopOn.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace HopOn.UI
{
    [RequireComponent(typeof(Button))]
    public sealed class ClickSound : MonoBehaviour
    {
        private void Awake()
        {
            GetComponent<Button>().onClick.AddListener(() => Sounds.Play(Sound.Click));
        }
    }
}

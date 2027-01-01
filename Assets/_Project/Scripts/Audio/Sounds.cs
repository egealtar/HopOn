using System;
using HopOn.Data;
using UnityEngine;

namespace HopOn.Audio
{
    public sealed class Sounds : MonoBehaviour
    {
        [Serializable]
        private struct Entry
        {
            public Sound sound;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
        }

        private static Sounds _instance;

        [SerializeField] private Entry[] entries;
        [Tooltip("Used in turn, so that sounds can overlap.")]
        [SerializeField] private AudioSource[] voices;
        [SerializeField] private AudioSource music;

        private int _nextVoice;

        private void Awake()
        {
            _instance = this;
            Preferences.Changed += PlayOrStopMusic;
            AudioSettings.OnAudioConfigurationChanged += OnAudioDeviceChanged;
        }

        private void OnDestroy()
        {
            Preferences.Changed -= PlayOrStopMusic;
            AudioSettings.OnAudioConfigurationChanged -= OnAudioDeviceChanged;
        }

        public static void StartMusic()
        {
            _instance.PlayOrStopMusic();
        }

        /// <summary>Pitched up by the given number of semitones.</summary>
        public static void Play(Sound sound, float semitones = 0f)
        {
            if (_instance != null && Preferences.IsOn(Setting.Sound))
            {
                _instance.PlayOnNextVoice(sound, Mathf.Pow(2f, semitones / 12f));
            }
        }

        private void PlayOnNextVoice(Sound sound, float pitch)
        {
            Entry entry = Array.Find(entries, e => e.sound == sound);
            if (entry.clip == null)
            {
                return;
            }
            AudioSource voice = voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % voices.Length;
            voice.clip = entry.clip;
            voice.volume = entry.volume;
            voice.pitch = pitch;
            voice.Play();
        }

        private void PlayOrStopMusic()
        {
            if (!Preferences.IsOn(Setting.Music))
            {
                music.Stop();
            }
            else if (!music.isPlaying)
            {
                music.Play();
            }
        }

        // Unity stops all sources when the audio device changes.
        private void OnAudioDeviceChanged(bool deviceWasChanged)
        {
            PlayOrStopMusic();
        }
    }
}

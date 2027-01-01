#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using HopOn.Data;
using UnityEngine;

namespace HopOn.UI
{
    public static class Haptics
    {
        private enum Kind
        {
            Light,
            Medium,
            Success,
        }

        public static void Light() => Play(Kind.Light);

        public static void Medium() => Play(Kind.Medium);

        public static void Success() => Play(Kind.Success);

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void HopOnHaptic(int kind);

        private static void Play(Kind kind)
        {
            if (Preferences.IsOn(Setting.Vibration))
            {
                HopOnHaptic((int)kind);
            }
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        // EFFECT_TICK, EFFECT_CLICK and EFFECT_HEAVY_CLICK of VibrationEffect. Older versions of Android only take a duration.
        private static readonly int[] Effects = { 2, 0, 5 };
        private static readonly long[] OlderPhoneMilliseconds = { 15, 25, 45 };

        private static readonly AndroidJavaObject[] Ready = new AndroidJavaObject[Effects.Length];
        private static AndroidJavaObject _vibrator;
        private static bool _unavailable;

        private static void Play(Kind kind)
        {
            if (_unavailable || !Preferences.IsOn(Setting.Vibration))
            {
                return;
            }
            try
            {
                if (_vibrator == null)
                {
                    Connect();
                }
                if (_unavailable)
                {
                    return;
                }
                if (Ready[(int)kind] != null)
                {
                    _vibrator.Call("vibrate", Ready[(int)kind]);
                }
                else
                {
                    _vibrator.Call("vibrate", OlderPhoneMilliseconds[(int)kind]);
                }
            }
            catch (AndroidJavaException e)
            {
                // Vibration is optional: after the first failure it stays off.
                _unavailable = true;
                Debug.LogWarning("No vibration on this phone: " + e.Message);
            }
        }

        private static void Connect()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                _unavailable = _vibrator == null || !_vibrator.Call<bool>("hasVibrator");
                if (_unavailable || version.GetStatic<int>("SDK_INT") < 29)
                {
                    return;
                }
                using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                {
                    for (int i = 0; i < Effects.Length; i++)
                    {
                        Ready[i] = effects.CallStatic<AndroidJavaObject>("createPredefined", Effects[i]);
                    }
                }
            }
        }
#else
        private static void Play(Kind kind)
        {
        }
#endif
    }
}

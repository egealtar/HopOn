using System;
using UnityEngine;

namespace HopOn.Data
{
    public enum Setting
    {
        Sound,
        Music,
        Vibration,
    }

    /// <summary>Settings of the player, stored in PlayerPrefs.</summary>
    public static class Preferences
    {
        public static event Action Changed;

        public static bool IsOn(Setting setting)
        {
            return PlayerPrefs.GetInt(setting.ToString(), 1) == 1;
        }

        public static void Set(Setting setting, bool on)
        {
            PlayerPrefs.SetInt(setting.ToString(), on ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}

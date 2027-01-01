using UnityEngine;

namespace HopOn.UI
{
    public static class TimeFormat
    {
        public static int WholeSeconds(float seconds) => Mathf.CeilToInt(Mathf.Max(0f, seconds));

        public static string Clock(float seconds)
        {
            int whole = WholeSeconds(seconds);
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}

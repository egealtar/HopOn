using System;

namespace HopOn.Data
{
    [Serializable]
    public sealed class LevelFile
    {
        public float timeLimitSeconds = 90f;

        public string buses = "";

        public string[] cells = Array.Empty<string>();

        /// <summary>Passengers of each burrow, in reading order. The first letter comes out first.</summary>
        public string[] burrows = Array.Empty<string>();
    }
}

using System;
using System.Collections.Generic;
using HopOn.Logic;

namespace HopOn.Data
{
    [Serializable]
    public sealed class SavedGame
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public string levelId;
        public int levelNumber;
        public int newestLevel;

        /// <summary>Best result per level.</summary>
        public int[] stars = Array.Empty<int>();

        public bool inProgress;
        public float remainingSeconds;
        public int[] moves = Array.Empty<int>();

        public static SavedGame LevelToPlay(string levelId, int levelNumber)
        {
            return new SavedGame { levelId = levelId, levelNumber = levelNumber };
        }

        public static SavedGame LevelInPlay(int levelNumber, LevelSession session)
        {
            var flat = new int[session.Moves.Count * 2];
            for (int i = 0; i < session.Moves.Count; i++)
            {
                flat[2 * i] = session.Moves[i].Row;
                flat[2 * i + 1] = session.Moves[i].Col;
            }
            return new SavedGame
            {
                levelId = session.Level.Id,
                levelNumber = levelNumber,
                inProgress = true,
                remainingSeconds = session.RemainingSeconds,
                moves = flat,
            };
        }

        public bool TryResume(Level level, out LevelSession session)
        {
            session = null;
            return inProgress && levelId == level.Id && LevelSession.TryResume(level, Moves(), remainingSeconds, out session);
        }

        private List<GridPos> Moves()
        {
            var cells = new List<GridPos>(moves.Length / 2);
            for (int i = 0; i + 1 < moves.Length; i += 2)
            {
                cells.Add(new GridPos(moves[i], moves[i + 1]));
            }
            return cells;
        }

        public bool IsUsable => version == CurrentVersion && !string.IsNullOrEmpty(levelId) && levelNumber >= 1
                                && stars != null && moves != null && moves.Length % 2 == 0;
    }
}

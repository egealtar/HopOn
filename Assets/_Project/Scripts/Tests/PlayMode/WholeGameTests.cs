using System.Collections;
using System.Collections.Generic;
using HopOn.Flow;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HopOn.PlayTests
{
    /// <summary>Every level can be won with at least two stars at almost two seconds per tap.</summary>
    public sealed class WholeGameTests : SceneTest
    {
        private const float SecondsPerTap = 1.8f;
        private const int LevelsPerTest = 10;

        [UnityTest, Timeout(3600000)]
        public IEnumerator EveryLevel_IsWonAtAnEasyPace_OneAfterTheOther([Values(1, 11, 21)] int first)
        {
            WriteSave(SaveAtLevel(first));
            yield return StartApp();
            yield return Tap("PlayButton");

            var tooShort = new List<string>();
            for (int level = first; level < first + LevelsPerTest; level++)
            {
                yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, $"level {level} starts");
                Assert.AreEqual($"Level_{level:00}", Session.Level.Id);

                yield return WinTheLevel(SecondsPerTap);
                float limit = Session.Level.TimeLimitSeconds;
                Debug.Log($"{Session.Level.Id}: won in {limit - Session.RemainingSeconds:0.0} of {limit:0} seconds, {Session.Stars} stars");
                if (Session.Stars < 2)
                {
                    tooShort.Add(Session.Level.Id);
                }
                yield return Tap("NextButton");
            }

            yield return Until(() => Flow.State == GameState.Playing, "the next level comes, after the last one the first");
            Assert.AreEqual($"Level_{(first + LevelsPerTest - 1) % Flow.LevelCount + 1:00}", Session.Level.Id);
            Assert.IsEmpty(tooShort, "levels with too little time");
        }
    }
}

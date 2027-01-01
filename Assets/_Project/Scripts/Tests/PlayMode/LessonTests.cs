using System.Collections;
using System.Linq;
using HopOn.Logic;
using HopOn.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HopOn.PlayTests
{
    public sealed class LessonTests : SceneTest
    {
        private const float SecondsPerPress = 1f;

        [UnityTest]
        public IEnumerator Hand_IsAlwaysNearestToTheFriendItMeans([Values(1, 2, 4)] int level)
        {
            yield return StartLevel(level);
            UIScreen bubble = Object.FindObjectsOfType<UIScreen>().First(screen => screen.name == "Tutorial");
            Assert.IsTrue(bubble.IsShown, "the lesson begins");
            while (bubble.IsShown)
            {
                yield return Until(() => GameObject.Find("Glove") != null || !bubble.IsShown, "the hand comes back");
                if (!bubble.IsShown)
                {
                    break;
                }
                GameObject glove = GameObject.Find("Glove");
                GridPos meant = LevelSolver.Solve(Session).Moves[Session.Moves.Count];
                for (float time = 0f; time < SecondsPerPress; time += Time.captureDeltaTime)
                {
                    yield return Frame();
                    Assert.AreEqual(meant, NearestFriend(glove.transform.position), "the friend the hand touches");
                }
                TapCell(meant);
                yield return Frame();
                yield return Frame();
                Assert.IsTrue(Session.Buses.IsAtStop || GameObject.Find("Glove") == null, "the hand waits while the buses change");
            }
            Assert.IsNull(GameObject.Find("Glove"), "the hand goes with the bubble");
        }

        private GridPos NearestFriend(Vector2 fingertip)
        {
            return Session.Level.AllPositions().Where(cell => Session.Board.PassengerAt(cell) != null)
                .OrderBy(cell => Vector2.Distance(View.ScreenPointOf(cell), fingertip)).First();
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HopOn.Flow;
using HopOn.Logic;
using HopOn.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Random = System.Random;

namespace HopOn.PlayTests
{
    /// <summary>Random taps with two fingers, sometimes with an interruption of the app.</summary>
    public sealed class MonkeyTests : SceneTest
    {
        private const int TapsOnTheBoard = 600;
        private const int MostFrames = 40000;

        [UnityTest, Timeout(900000)]
        public IEnumerator NothingBreaks([Values(1, 2, 3)] int seed)
        {
            WriteSave(SaveAtLevel(3 * seed, newest: 30));
            yield return StartApp();
            LongestEnding = 11f;
            var random = new Random(seed);
            var fingers = new[] { new Finger(), new Finger() };
            var visited = new SortedDictionary<string, int> { { "LevelView", 0 } };

            for (int frame = 0; visited["LevelView"] < TapsOnTheBoard; frame++)
            {
                Assert.Less(frame, MostFrames, "the monkey hardly plays");
                foreach (Finger finger in fingers)
                {
                    if (finger.IsDown)
                    {
                        if (random.Next(3) != 0)
                        {
                            finger.Release();
                        }
                    }
                    else if (random.Next(3) == 0)
                    {
                        Count(visited, finger.Press(Aim(random)));
                    }
                }
                if (random.Next(400) == 0)
                {
                    yield return PressBack();
                }
                if (random.Next(400) == 0)
                {
                    Flow.SendMessage("OnApplicationPause", true);
                    yield return Frame();
                    Flow.SendMessage("OnApplicationPause", false);
                }
                yield return Frame();
            }

            Debug.Log($"seed {seed} pressed: {string.Join(", ", visited.Select(entry => $"{entry.Key} x{entry.Value}"))}");
        }

        private Vector2 Aim(Random random)
        {
            int choice = random.Next(100);
            if (choice < 80 && Flow.State == GameState.Playing)
            {
                return View.ScreenPointOf(PickCell(random));
            }
            Button[] buttons = Object.FindObjectsOfType<Button>().Where(button => button.IsInteractable() && IsOnTop(button)).ToArray();
            if (choice < 95 && buttons.Length > 0)
            {
                return CenterOf(buttons[random.Next(buttons.Length)]);
            }
            return new Vector2(random.Next(PhoneWidth), random.Next(PhoneHeight));
        }

        // Prefers passengers who fit the bus, so that levels are also won.
        private GridPos PickCell(Random random)
        {
            GridPos[] ready = Session.Board.CellsWithWayOut().Where(cell => Session.Board.PassengerAt(cell) != null).ToArray();
            GridPos[] fitting = ready.Where(cell => Session.Buses.CanBoard(Session.Board.PassengerAt(cell).Color)).ToArray();
            GridPos[] picks = fitting.Length > 0 && random.Next(4) != 0 ? fitting : ready;
            return picks.Length > 0 ? picks[random.Next(picks.Length)] : new GridPos(random.Next(BoardLayout.MaxBoardHeight), random.Next(BoardLayout.MaxBoardWidth));
        }

        private static void Count(IDictionary<string, int> visited, GameObject hit)
        {
            Button button = hit != null ? hit.GetComponentInParent<Button>() : null;
            string name = button != null ? button.name.Replace("(Clone)", "") : hit != null ? hit.name : "nothing";
            visited.TryGetValue(name, out int count);
            visited[name] = count + 1;
        }
    }
}

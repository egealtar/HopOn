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

namespace HopOn.PlayTests
{
    /// <summary>Pausing and killing the app, broken saves, and time that runs out during animations.</summary>
    public sealed class InterruptionTests : SceneTest
    {
        private static readonly string[] BrokenSaves =
        {
            "",
            "{",
            "not a save",
            "null",
            "[]",
            "{\"version\":99,\"levelId\":\"Level_03\",\"levelNumber\":3}",
            "{\"version\":2}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":-7}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":50,\"moves\":[0]}",
        };

        private static readonly string[] OddSaves =
        {
            "{\"version\":2,\"levelId\":\"Level_999\",\"levelNumber\":999}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"newestLevel\":-5}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"newestLevel\":2147483647}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"stars\":[3,-1,99]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"stars\":[1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":-1,\"moves\":[]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":1e30,\"moves\":[]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":50,\"moves\":[99,99]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":50,\"moves\":[3,1,3,1]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":50,\"moves\":[-1,-1]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":50,\"moves\":[-2,-2,-2,-2]}",
            "{\"version\":2,\"levelId\":\"Level_03\",\"levelNumber\":3,\"inProgress\":true,\"remainingSeconds\":50,\"moves\":[-9,0]}",
        };

        [UnityTest]
        public IEnumerator BrokenSave_StartsAtLevelOne([ValueSource(nameof(BrokenSaves))] string save)
        {
            ExpectsWarnings = true;
            WriteSave(save);
            yield return StartApp();
            Assert.AreEqual("Level_01", Session.Level.Id);
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing, "the level starts");
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator OddSave_StillStartsALevel([ValueSource(nameof(OddSaves))] string save)
        {
            WriteSave(save);
            yield return StartApp();
            yield return Tap("Levels");
            yield return PressBack();
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing, "the level starts");
            yield return PlayMoves(4);
        }

        [UnityTest]
        public IEnumerator AppPutAway_PausesTheLevel_AtAnyMoment()
        {
            yield return StartLevel(4);
            for (int taps = 0; Flow.State == GameState.Playing; taps++)
            {
                yield return PlayMoves(1, 0f);
                yield return Wait(taps % 5 * 0.1f);
                if (Flow.State != GameState.Playing)
                {
                    break;
                }
                Flow.SendMessage("OnApplicationPause", true);
                yield return Frame();
                Flow.SendMessage("OnApplicationPause", false);
                yield return Frame();
                Assert.AreEqual(GameState.Paused, Flow.State);
                yield return Tap("ResumeButton");
            }
            yield return Until(() => Flow.State == GameState.Won, "the level is won");
        }

        [UnityTest]
        public IEnumerator AppPutAway_InFrontOfAClosedDoor_OrDuringTheFireworks_ChangesNothing()
        {
            yield return StartLevel(1);
            yield return WinTheLevel();
            Flow.SendMessage("OnApplicationPause", true);
            yield return Frame();
            Flow.SendMessage("OnApplicationPause", false);
            yield return Tap("NextButton");
            yield return Wait(0.2f);
            Flow.SendMessage("OnApplicationPause", true);
            yield return Frame();
            Flow.SendMessage("OnApplicationPause", false);
            yield return Until(() => Flow.State != GameState.Won && !Flow.IsChangingScreen, "level 2 starts");
            Assert.AreEqual("Level_02", Session.Level.Id);
        }

        [UnityTest]
        public IEnumerator KilledApp_ComesBackToTheSameBoard([Values(1, 2, 3, 4, 5, 7, 9, 12, 14)] int taps)
        {
            yield return StartLevel(4);
            yield return PlayMoves(taps, 0f);
            string board = Describe();
            float left = Session.RemainingSeconds;

            yield return StartApp();
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing, "the level goes on");

            Assert.AreEqual(board, Describe());
            Assert.AreEqual(left, Session.RemainingSeconds, 1f);
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator HomeInTheMiddleOfABusChange_ThenPlay_GoesOnWithTheNextBus([NUnit.Framework.Range(0, 40, 4)] int frames)
        {
            yield return StartLevel(4);
            yield return PlayUntilABusIsFull();
            yield return Wait(frames / 30f);
            string board = Describe();

            yield return Tap("PauseButton");
            yield return Tap("HomeButton");
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing, "the level goes on");

            Assert.AreEqual(board, Describe());
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator HomeWhileTheLastBusComesForThoseWhoWait_ThenPlay_IsAWin()
        {
            yield return StartLevel(3);
            yield return PlayMoves(Session.Level.Buses.Count * Level.BusCapacity, 0f);
            Assert.AreEqual(SessionState.Playing, Session.State, "Nobody is left on the board, but the last bus is not there yet.");

            yield return Tap("PauseButton");
            yield return Tap("HomeButton");
            yield return Tap("PlayButton");
            yield return Until(() => ButtonOnTop("NextButton") != null, "the win card");
        }

        [UnityTest]
        public IEnumerator TimeRunsOut_AtAnyMomentOfABusChange_EverybodyStops_AndGoesOnWithMoreTime([NUnit.Framework.Range(0, 72, 3)] int frames)
        {
            yield return StartLevel(6);
            yield return PlayUntilABusIsFull();
            yield return Wait(frames / 30f);
            Session.Tick(Session.RemainingSeconds);
            yield return Until(() => Flow.State == GameState.Lost, "the level is lost", 2f);
            yield return Frame();
            Vector3[] places = WhereEverybodyStands();
            yield return Until(() => ButtonOnTop("ContinueButton") != null, "the lose card", 8f);
            CollectionAssert.AreEqual(places, WhereEverybodyStands(), "somebody walks on after the loss");

            yield return Tap("ContinueButton");
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator LastSeconds_OnlyTheClockBeats_TheBoardStandsStill()
        {
            yield return StartLevel(30);
            Session.Tick(Session.RemainingSeconds - 9f);
            yield return Wait(3f);
            Assert.AreEqual(GameState.Playing, Flow.State);
        }

        [UnityTest]
        public IEnumerator LastTenSeconds_EverybodyAwakeIsNervous_AndSadWhenTheTimeIsUp()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RB", "BRRR", "BB##");
            TapCell(new GridPos(0, 0));
            yield return Until(() => !View.IsBusy, "the first friend waits");
            Session.Tick(Session.RemainingSeconds - 10.5f);
            yield return Wait(0.3f);
            CheckWhatEverybodyDoes("Idle");
            Assert.AreEqual(0f, Glow, "the edge before the last ten seconds");

            yield return Wait(0.8f);
            CheckWhatEverybodyDoes("Nervous");
            yield return Until(() => Glow > 0.3f, "the edge glows");

            yield return Tap("PauseButton");
            Assert.AreEqual(0f, Glow, "the edge behind the pause card");
            yield return Tap("ResumeButton");
            yield return Until(() => Glow > 0.3f, "the edge glows again");

            Session.Tick(Session.RemainingSeconds);
            yield return Wait(0.05f);
            Assert.AreEqual(0f, Glow, "the edge after the loss");
            yield return Until(() => ButtonOnTop("ContinueButton") != null, "the lose card");
            CheckWhatEverybodyDoes("Sad", "Sad");
            yield return Tap("ContinueButton");
            yield return Wait(1f);
            CheckWhatEverybodyDoes("Idle");
            Assert.AreEqual(0f, Glow, "the edge with thirty seconds more");
        }

        [UnityTest]
        public IEnumerator EveryPlaceTaken_WhileFriendsWalk_ShowsTheLoseCard([NUnit.Framework.Range(0, 12, 2)] int frames)
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBBG", "RRBBBBB", "B######", "R######", "G######", "G######", "G######");
            for (int col = 0; col < 7; col++)
            {
                TapCell(new GridPos(0, col));
                yield return Wait(frames / 30f);
            }
            yield return Until(() => ButtonOnTop("RetryButton") != null, "the lose card", 8f);
            Assert.AreEqual(LoseReason.NoSeats, Session.LoseReason);
        }

        [UnityTest]
        public IEnumerator EveryoneTappedAsFastAsTheRulesAllow_IsPlayedBackToTheEnd()
        {
            yield return StartLevel(4);
            yield return PlayMoves(int.MaxValue, 0f);
            yield return Until(() => ButtonOnTop("NextButton") != null, "the win card", 12f);
        }

        [UnityTest]
        public IEnumerator FirstBus_FullBeforeItHasDrivenIn_StillLeaves()
        {
            WriteSave(SaveAtLevel(4));
            yield return StartApp();
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing, "the level is there");
            while (Session.Buses.CurrentIndex == 0)
            {
                Session.Tap(LevelSolver.Solve(Session).Moves[Session.Moves.Count]);
            }
            yield return Until(() => View.BusesGone == 1 && View.Bus(1).IsAtStop, "the second bus stands at the stop");
        }

        // B is called to its bus on the way to its place, and the next passenger gets that place immediately.
        [UnityTest]
        public IEnumerator FriendCalledOnTheWay_GetsOnTheBus_AndItsPlaceGoesToTheNext()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBGY", "GGGYYRR", "#####.R", "......#", ".######", ".......", "BBY###.", "B......");
            TapCell(new GridPos(0, 5));
            TapCell(new GridPos(0, 6));
            Passenger far = Session.Board.PassengerAt(new GridPos(6, 0));
            TapCell(new GridPos(6, 0));
            TapCell(new GridPos(1, 6));
            yield return Until(() => Session.Buses.CurrentIndex == 1 && Session.Buses.IsAtStop, "the B bus pulls in");
            Assert.AreEqual(1, Session.Buses.SeatsTaken, "The B has a seat in its bus.");
            Assert.IsFalse(View.ViewOf(far).IsWaiting, "The B is still on its way.");
            TapCell(new GridPos(0, 0));
            Assert.AreEqual(PassengerColor.Green, Session.Waiting.At(0).Color);
            yield return Until(() => !View.IsBusy, "everybody is where they belong");
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator BoxesAndBurrows_ArePlayedBackAtAnyPace([Values(0f, 0.1f, 0.4f, 1f)] float secondsPerTap)
        {
            yield return StartApp();
            yield return PlayOwnLevelWithBurrows("RBGYRB", new[] { "BRG", "GYB", "R" }, "Rb..<.Y", "Rr.#..B", "..>..#.", "yR...#B", "...^.BG");
            yield return WinTheLevel(secondsPerTap);
        }

        [UnityTest]
        public IEnumerator TapsWithoutThinking_EndTheLevelBeforeTheClockDoes([Values(9, 17, 24, 30)] int level)
        {
            yield return StartLevel(level);
            yield return TapAnybody();
            if (Session.State == SessionState.Lost)
            {
                yield return Tap("ContinueButton");
                yield return TapAnybody();
            }
        }

        [UnityTest]
        public IEnumerator SecondChance_GoesOn_ForOneStar([Values] LoseReason reason)
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBBG", "RRBBBBB", "R######", "B######", "G######", "G######", "G######");
            yield return Lose(reason, 0, 1, 2, 3, 4, 5, 6);
            yield return Until(() => ButtonOnTop("RetryButton") != null, "the lose card");
            yield return Tap("ContinueButton");
            Assert.AreEqual(GameState.Playing, Flow.State);
            Assert.AreEqual(reason == LoseReason.NoSeats ? Help.ExtraSeat : Help.ExtraTime, Session.Help);
            yield return Wait(1f);
            yield return WinTheLevel();
            Assert.AreEqual(1, Session.Stars);
        }

        [UnityTest]
        public IEnumerator LevelTakenAway_WhileABusRolls_LogsNothing([Values("BusLine", "LevelView", "Scene")] string first)
        {
            yield return StartLevel(1);
            yield return PlayMoves(3);
            yield return Until(() => View.BusesGone == 1, "the first bus drives off");

            if (first == "Scene")
            {
                yield return OpenApp();
            }
            else
            {
                Object buses = View.GetComponent<BusLine>();
                Object.Destroy(first == "BusLine" ? buses : View);
                yield return null;
                Object.Destroy(first == "BusLine" ? View : buses);
                yield return null;
            }
            yield return null;
            LookAtLog();
        }

        [UnityTest]
        public IEnumerator SecondChance_ThenTheAppIsKilled_KeepsTheExtraPlace()
        {
            yield return StartLevel(20);
            while (Session.State == SessionState.Playing)
            {
                yield return TapTheWorst();
            }
            yield return Until(() => ButtonOnTop("RetryButton") != null, "the lose card", 12f);
            yield return Tap("ContinueButton");
            string board = Describe();

            yield return StartApp();
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "the level goes on");
            Assert.AreEqual(board, Describe());
            Assert.AreEqual(Level.WaitingSeats + 1, Session.Waiting.SeatCount);
            yield return Wait(1f);
        }

        // Passengers who do not fit the bus first.
        private IEnumerator TapAnybody()
        {
            while (Session.State == SessionState.Playing)
            {
                int before = Session.Moves.Count;
                foreach (GridPos cell in Session.Board.CellsWithWayOut().Where(cell => Session.Board.PassengerAt(cell) != null)
                    .OrderBy(cell => Session.Buses.CanBoard(Session.Board.PassengerAt(cell).Color)).ToArray())
                {
                    if (Session.Moves.Count == before)
                    {
                        TapCell(cell);
                    }
                }
                yield return Wait(0.3f);
            }
            Assert.IsTrue(Session.State == SessionState.Won || Session.LoseReason == LoseReason.NoSeats, "only the clock ended it");
            yield return Until(() => Flow.State != GameState.Ending, "the card", 12f);
        }

        private IEnumerator Lose(LoseReason reason, params int[] cols)
        {
            if (reason == LoseReason.TimeUp)
            {
                Session.Tick(Session.RemainingSeconds);
                yield break;
            }
            foreach (int col in cols)
            {
                TapCell(new GridPos(0, col));
                yield return Frame();
            }
        }

        private Vector3[] WhereEverybodyStands()
        {
            return View.GetComponentsInChildren<PassengerView>().Where(friend => !friend.IsInBus).Select(friend => friend.transform.position).ToArray();
        }

        private static float Glow => GameObject.Find("HurryGlow").GetComponent<Image>().color.a;

        private void CheckWhatEverybodyDoes(string whoIsAwake, string whoSleeps = "Sleep")
        {
            GridPos[] awake = Session.Board.CellsWithWayOut().ToArray();
            foreach (GridPos cell in Session.Level.AllPositions().Where(cell => Session.Board.PassengerAt(cell) != null))
            {
                CheckWhatItDoes(Session.Board.PassengerAt(cell), awake.Contains(cell) ? whoIsAwake : whoSleeps);
            }
            CheckWhatItDoes(Session.Waiting.At(0), whoIsAwake);
        }

        private void CheckWhatItDoes(Passenger passenger, string clip)
        {
            AnimatorStateInfo now = View.ViewOf(passenger).GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(now.IsName(clip), $"passenger {passenger.Id} should be in {clip}");
        }

        private string Describe()
        {
            var rows = new List<string>();
            for (int row = 0; row < Session.Board.Height; row++)
            {
                rows.Add(string.Concat(Enumerable.Range(0, Session.Board.Width).Select(col => Session.Board.PassengerAt(new GridPos(row, col))?.Color.ToString()[0] ?? '.')));
            }
            return string.Join("\n", rows);
        }
    }
}

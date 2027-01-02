using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HopOn.Data;
using HopOn.Flow;
using HopOn.Logic;
using HopOn.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace HopOn.PlayTests
{
    public sealed class ButtonTests : SceneTest
    {
        [UnityTest]
        public IEnumerator LevelsAndSettings_CloseWithTheCross_WithBack_AndOutside()
        {
            WriteSave(SaveAtLevel(3));
            yield return StartApp();
            foreach (string tab in new[] { "Levels", "Settings" })
            {
                yield return Tap(tab);
                Assert.AreEqual(tab + "Screen", ShownPopup());
                yield return Tap("CloseButton");
                Assert.IsNull(ShownPopup());

                yield return Tap(tab);
                yield return PressBack();
                Assert.IsNull(ShownPopup());

                yield return Tap(tab);
                yield return Wait(0.5f);
                Finger.Tap(new Vector2(5f, 5f));
                Assert.IsNull(ShownPopup());
            }
        }

        [UnityTest]
        public IEnumerator SlowPressOnTheEdge_Counts()
        {
            WriteSave(SaveAtLevel(3));
            yield return StartApp();
            foreach (string name in new[] { "Levels", "CloseButton", "Settings", "CloseButton" })
            {
                yield return Until(() => ButtonOnTop(name) != null, $"the button '{name}' can be pressed");
                yield return Wait(0.5f);
                Button button = ButtonOnTop(name);
                string before = ShownPopup();
                var finger = new Finger();
                finger.Press(EdgeOf(button));
                yield return Until(() => button.transform.localScale.x < 0.925f, "the button is small");
                finger.Release();
                Assert.AreNotEqual(before, ShownPopup(), $"a slow press on the edge of '{name}'");
            }
        }

        private static Vector2 EdgeOf(Button button)
        {
            Rect rect = button.targetGraphic.rectTransform.rect;
            return button.transform.TransformPoint(new Vector2(rect.xMax - button.targetGraphic.raycastPadding.z - 1f, rect.center.y));
        }

        [UnityTest]
        public IEnumerator LevelList_OpensTheLevelsReached_AndKeepsTheOthersLocked()
        {
            WriteSave(SaveAtLevel(3, newest: 5));
            yield return StartApp();
            yield return Tap("Levels");
            yield return Wait(0.5f);
            LevelCell[] cells = Find<LevelsView>().GetComponentsInChildren<LevelCell>();

            Finger.Tap(CenterOf(cells[5]));
            yield return Wait(0.5f);
            Assert.AreEqual("LevelsScreen", ShownPopup(), "Level 6 is locked.");

            Finger.Tap(CenterOf(cells[1]));
            yield return Until(() => Flow.State == GameState.Playing, "level 2 starts");
            Assert.AreEqual("Level_02", Session.Level.Id);
        }

        [UnityTest]
        public IEnumerator Switches_TurnSoundMusicAndVibrationOffAndOn()
        {
            System.Array.ForEach(AllSettings, setting => Preferences.Set(setting, true));
            yield return StartApp();
            yield return Tap("Settings");
            yield return Tap("Sound");
            yield return Tap("Music");
            yield return Tap("Vibration");
            Assert.IsFalse(AllSettings.Any(Preferences.IsOn));

            yield return Tap("CloseButton");
            yield return Tap("PlayButton");
            yield return Tap("PauseButton");
            yield return Tap("Sound");
            yield return Tap("Music");
            yield return Tap("Vibration");
            Assert.IsTrue(AllSettings.All(Preferences.IsOn));
        }

        [UnityTest]
        public IEnumerator Pause_StopsTheClock_AndResumes()
        {
            yield return StartLevel(2);
            yield return Tap("PauseButton");
            float left = Session.RemainingSeconds;
            yield return Wait(1f);
            Assert.AreEqual(left, Session.RemainingSeconds);

            yield return Tap("ResumeButton");
            Assert.AreEqual(GameState.Playing, Flow.State);
            yield return PressBack();
            Assert.AreEqual(GameState.Paused, Flow.State);
            yield return PressBack();
            Assert.AreEqual(GameState.Playing, Flow.State);
            yield return Wait(1f);
            Assert.Less(Session.RemainingSeconds, left);
        }

        [UnityTest]
        public IEnumerator Restart_StartsTheLevelAgain_AndHomeKeepsIt()
        {
            yield return StartLevel(2);
            yield return PlayMoves(3);
            yield return Tap("PauseButton");
            yield return Tap("RestartButton");
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "the level starts again");
            Assert.AreEqual(0, Session.Moves.Count);

            yield return PlayMoves(2);
            yield return Tap("PauseButton");
            yield return Tap("HomeButton");
            yield return Until(() => Flow.State == GameState.Start, "home");
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing, "the level goes on");
            Assert.AreEqual(2, Session.Moves.Count, "The two friends are still in the bus.");
        }

        [UnityTest]
        public IEnumerator Won_NextOpensTheNextLevel_AndHomeOffersIt()
        {
            yield return StartLevel(1);
            yield return WinTheLevel();
            yield return Tap("NextButton");
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "level 2 starts");
            Assert.AreEqual("Level_02", Session.Level.Id);

            yield return WinTheLevel();
            yield return Tap("HomeButton");
            yield return Until(() => Flow.State == GameState.Start && !Flow.IsChangingScreen, "home");
            Assert.AreEqual("Level_03", Session.Level.Id);
        }

        [UnityTest]
        public IEnumerator Stars_StandInTheLevelList_AndTheBestResultStays()
        {
            yield return StartLevel(1);
            foreach ((float timeUsed, int inTheList) in new[] { (0.6f, 2), (0f, 3), (0.8f, 3) })
            {
                Session.Tick(Session.RemainingSeconds * timeUsed);
                yield return WinTheLevel();
                yield return Tap("HomeButton");
                yield return Tap("Levels");
                LevelCell levelOne = Find<LevelsView>().GetComponentsInChildren<LevelCell>()[0];
                Assert.AreEqual(inTheList, levelOne.GetComponentsInChildren<Image>().Count(image => image.sprite != null && image.sprite.name == "Star_Small"));

                yield return Wait(0.5f);
                Finger.Tap(CenterOf(levelOne));
                yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "level 1 starts again");
            }
        }

        [UnityTest]
        public IEnumerator Lost_RetryStartsTheSameLevel_AndHomeKeepsIt([Values] LoseReason reason)
        {
            yield return StartLevel(20);
            yield return LoseTheLevel(reason);
            yield return Tap("RetryButton");
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "the level starts again");
            Assert.AreEqual("Level_20", Session.Level.Id);
            Assert.AreEqual(0, Session.Moves.Count);

            yield return LoseTheLevel(reason);
            yield return Tap("HomeButton");
            yield return Until(() => Flow.State == GameState.Start && !Flow.IsChangingScreen, "home");
            Assert.AreEqual("Level_20", Session.Level.Id);
        }

        [UnityTest]
        public IEnumerator Back_WorksInEveryState()
        {
            yield return StartLevel(1);
            Finger.Tap(CenterOf(ButtonOnTop("PauseButton")));
            yield return PressBack();
            Assert.AreEqual(GameState.Playing, Flow.State, "back closes the pause card, even in the frame that opened it");
            yield return PressBack();
            Assert.AreEqual(GameState.Paused, Flow.State, "back pauses the level");
            yield return PressBack();
            Assert.AreEqual(GameState.Playing, Flow.State, "back goes on with the level");

            yield return WinTheLevel();
            yield return PressBack();
            yield return Until(() => Flow.State == GameState.Start && !Flow.IsChangingScreen, "home, out of the fireworks");

            yield return Tap("PlayButton");
            yield return PressBack();
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "back does nothing while the doors close");
            Session.Tick(Session.RemainingSeconds);
            yield return Until(() => Flow.State == GameState.Lost, "the time is up");
            yield return PressBack();
            yield return Until(() => Flow.State == GameState.Start && !Flow.IsChangingScreen, "home, before the card shows");
        }

        private static IEnumerable<string> PairsOfButtons()
        {
            var screens = new Dictionary<GameState, string[]>
            {
                { GameState.Start, new[] { "PlayButton", "Levels", "Settings" } },
                { GameState.Paused, new[] { "ResumeButton", "RestartButton", "HomeButton" } },
                { GameState.Won, new[] { "NextButton", "HomeButton" } },
                { GameState.Lost, new[] { "ContinueButton", "RetryButton", "HomeButton" } },
            };
            return from screen in screens
                   from first in screen.Value
                   from second in screen.Value
                   where first != second
                   select $"{screen.Key} {first} {second}";
        }

        [UnityTest]
        public IEnumerator TwoFingers_OnTwoButtons_OpenOnlyOneThing([ValueSource(nameof(PairsOfButtons))] string pair)
        {
            string[] words = pair.Split(' ');
            yield return Reach((GameState)System.Enum.Parse(typeof(GameState), words[0]));
            yield return Until(() => ButtonOnTop(words[1]) != null && ButtonOnTop(words[2]) != null, "both buttons can be pressed");

            Finger left = new Finger(), right = new Finger();
            left.Press(CenterOf(ButtonOnTop(words[1])));
            right.Press(CenterOf(ButtonOnTop(words[2])));
            yield return Frame();
            left.Release();
            right.Release();
            yield return Wait(4f);

            yield return GoHome();
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing, "the game can still be played");
        }

        private IEnumerator Reach(GameState state)
        {
            yield return StartLevel(1);
            if (state == GameState.Won)
            {
                yield return WinTheLevel();
            }
            else if (state == GameState.Lost)
            {
                yield return LoseTheLevel(LoseReason.TimeUp);
            }
            else
            {
                yield return Tap("PauseButton");
                if (state == GameState.Start)
                {
                    yield return Tap("HomeButton");
                }
            }
            yield return Until(() => Flow.State == state && !Flow.IsChangingScreen, $"the state {state}");
        }

        private IEnumerator GoHome()
        {
            while (Flow.State != GameState.Start || ShownPopup() != null)
            {
                if (Flow.State == GameState.Playing)
                {
                    yield return PressBack();
                }
                if (Flow.State == GameState.Paused)
                {
                    yield return Tap("HomeButton");
                }
                else
                {
                    yield return PressBack();
                }
                yield return Wait(4f);
            }
        }

        private IEnumerator LoseTheLevel(LoseReason reason)
        {
            if (reason == LoseReason.TimeUp)
            {
                Session.Tick(Session.RemainingSeconds);
            }
            while (Session.State == SessionState.Playing)
            {
                yield return TapTheWorst();
            }
            yield return Until(() => Flow.State == GameState.Lost, "the level is lost");
            Assert.AreEqual(reason, Session.LoseReason);
        }
    }
}

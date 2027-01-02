using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HopOn.Data;
using HopOn.Flow;
using HopOn.Logic;
using HopOn.UI;
using HopOn.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HopOn.PlayTests
{
    /// <summary>
    /// Runs the real scene and checks it after every frame: no warnings or errors in the log, one popup at a time,
    /// no stuck screen, and a view that matches the session.
    /// </summary>
    public abstract class SceneTest
    {
        protected const int PhoneWidth = 540;
        protected const int PhoneHeight = 960;

        private const float Step = 1f / 30f;
        private const float LongestCurtain = 2.5f;

        private static readonly Dictionary<GameState, string[]> PopupsOf = new Dictionary<GameState, string[]>
        {
            { GameState.Start, new[] { null, "LevelsScreen", "SettingsScreen" } },
            { GameState.Playing, new string[] { null } },
            { GameState.Paused, new[] { "PauseScreen" } },
            { GameState.Ending, new string[] { null } },
            { GameState.Won, new[] { "WinScreen" } },
            { GameState.Lost, new[] { "LoseScreen" } },
        };

        protected static readonly Setting[] AllSettings = (Setting[])Enum.GetValues(typeof(Setting));

        // Editor messages that have nothing to do with the game.
        private static readonly string[] NotTheGame = { "Default audio device was changed", "Unable to list connected devices" };

        private static readonly string SaveFile = Path.Combine(Application.persistentDataPath, "save.json");

        private readonly List<string> _complaints = new List<string>();
        private string _playersSave;
        private bool[] _playersSettings;
        private RenderTexture _phone;
        private UIScreen[] _popups;
        private float _curtainSeconds;
        private float _endingSeconds;
        private LevelSession _framedSession;
        private Vector3 _framedFrom;

        protected GameFlow Flow { get; private set; }

        protected LevelView View { get; private set; }

        protected LevelSession Session => Flow.Session;

        /// <summary>Time limit from the last tap to the result card. Longer for tests that tap faster than the animations.</summary>
        protected float LongestEnding { get; set; }

        protected bool ExpectsWarnings { get; set; }

        [SetUp]
        public void KeepThePlayersSave()
        {
            _playersSave = File.Exists(SaveFile) ? File.ReadAllText(SaveFile) : null;
            _playersSettings = AllSettings.Select(Preferences.IsOn).ToArray();
            _phone = new RenderTexture(PhoneWidth, PhoneHeight, 24);
            ExpectsWarnings = false;
            LongestEnding = 4f;
            Time.captureDeltaTime = Step;
            Application.logMessageReceived += Listen;
            SceneManager.sceneLoaded += ShowOnPhone;
        }

        [TearDown]
        public void GiveBackThePlayersSave()
        {
            Application.logMessageReceived -= Listen;
            SceneManager.sceneLoaded -= ShowOnPhone;
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            for (int i = 0; i < AllSettings.Length; i++)
            {
                Preferences.Set(AllSettings[i], _playersSettings[i]);
            }
            WriteSave(_playersSave);
        }

        /// <summary>Ends the running game first, because it would overwrite this save.</summary>
        protected static void WriteSave(string save)
        {
            foreach (GameFlow running in Object.FindObjectsOfType<GameFlow>(true))
            {
                Object.DestroyImmediate(running);
            }
            File.Delete(SaveFile);
            if (save != null)
            {
                File.WriteAllText(SaveFile, save);
            }
        }

        protected static string SaveAtLevel(int level, int newest = 0)
        {
            var saved = SavedGame.LevelToPlay($"Level_{level:00}", level);
            saved.newestLevel = Mathf.Max(level, newest);
            return JsonUtility.ToJson(saved);
        }

        /// <summary>Restarts the app with the save on disk.</summary>
        protected IEnumerator StartApp()
        {
            yield return OpenApp();
            yield return Until(() => ButtonOnTop("PlayButton") != null, "the start screen is ready");
        }

        protected IEnumerator OpenApp()
        {
            _complaints.Clear();
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Game");
            Flow = Find<GameFlow>();
            View = Find<LevelView>();
            _popups = new[] { "WinScreen", "LoseScreen", "PauseScreen", "LevelsScreen", "SettingsScreen" }
                .Select(name => Object.FindObjectsOfType<UIScreen>(true).First(screen => screen.name == name)).ToArray();
            // The browser stays closed during the tests.
            foreach (WebLink link in Object.FindObjectsOfType<WebLink>(true))
            {
                link.GetComponent<Button>().interactable = false;
            }
            _curtainSeconds = 0f;
            _endingSeconds = 0f;
        }

        protected IEnumerator StartLevel(int level)
        {
            WriteSave(SaveAtLevel(level));
            yield return StartApp();
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "the level starts");
        }

        protected IEnumerator PlayOwnLevel(string buses, params string[] rows)
        {
            return PlayOwnLevelWithBurrows(buses, null, rows);
        }

        protected IEnumerator PlayOwnLevelWithBurrows(string buses, string[] burrows, params string[] rows)
        {
            Assert.IsTrue(Level.TryCreate("Own", rows, buses, 90f, out Level level, out List<string> errors, burrows), string.Join(" ", errors));
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(GameFlow).GetField("_session", flags).SetValue(Flow, new LevelSession(level));
            yield return Tap("PlayButton");
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "the level starts");
        }

        /// <summary>Waits one frame and runs all checks.</summary>
        protected IEnumerator Frame()
        {
            yield return null;
            LookAtLog();
            LookAtScreens();
            LookAtBoard();
            LookAtCamera();
        }

        protected IEnumerator Wait(float seconds)
        {
            for (float time = 0f; time < seconds; time += Step)
            {
                yield return Frame();
            }
        }

        protected IEnumerator Until(Func<bool> condition, string what, float limit = 20f)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup - start, limit, "waited too long: " + what);
                yield return Frame();
            }
        }

        protected IEnumerator Tap(string button)
        {
            yield return Until(() => ButtonOnTop(button) != null, $"the button '{button}' can be pressed");
            Finger.Tap(CenterOf(ButtonOnTop(button)));
            yield return Frame();
        }

        protected IEnumerator PressBack()
        {
            Flow.OnBack();
            yield return Frame();
        }

        protected void TapCell(GridPos cell)
        {
            Finger.Tap(View.ScreenPointOf(cell));
        }

        protected static T Find<T>() where T : Object => Object.FindObjectsOfType<T>(true)[0];

        /// <summary>Button with this name that is not covered, or null.</summary>
        protected static Button ButtonOnTop(string name)
        {
            return Object.FindObjectsOfType<Button>().FirstOrDefault(button => button.name == name && button.IsInteractable() && IsOnTop(button));
        }

        protected static bool IsOnTop(Component target)
        {
            GameObject top = Finger.WhatLiesAt(CenterOf(target));
            return top != null && top.transform.IsChildOf(target.transform);
        }

        protected static Vector2 CenterOf(Component target)
        {
            var rect = (RectTransform)target.transform;
            return rect.TransformPoint(rect.rect.center);
        }

        protected string ShownPopup()
        {
            return _popups.FirstOrDefault(popup => popup.IsShown)?.name;
        }

        /// <summary>Plays the next moves of the solver, with a pause before each.</summary>
        protected IEnumerator PlayMoves(int taps, float secondsPerTap = 0.15f)
        {
            IReadOnlyList<GridPos> moves = LevelSolver.Solve(Session).Moves;
            Assert.Greater(moves.Count, Session.Moves.Count, "there is no way to win from here");
            while (taps > 0 && Session.State == SessionState.Playing)
            {
                yield return Wait(Mathf.Max(secondsPerTap, Step));
                yield return Until(() => Session.State != SessionState.Playing || LevelSession.IsTap(moves[Session.Moves.Count]), "the next bus pulls in");
                if (Session.State == SessionState.Playing)
                {
                    int before = Session.Moves.Count;
                    TapCell(moves[before]);
                    taps -= Session.Moves.Count - before;
                }
            }
            yield return Frame();
        }

        protected IEnumerator PlayUntilABusIsFull()
        {
            while (Session.Buses.IsAtStop)
            {
                yield return PlayMoves(1, 0f);
            }
        }

        /// <summary>A passenger who does not fit the bus, while there is a free place.</summary>
        protected IEnumerator TapTheWorst()
        {
            if (!Session.Waiting.IsFull)
            {
                TapCell(Session.Board.CellsWithWayOut().Where(cell => Session.Board.PassengerAt(cell) != null)
                    .OrderBy(cell => Session.Buses.CanBoard(Session.Board.PassengerAt(cell).Color)).First());
            }
            yield return Frame();
        }

        protected IEnumerator WinTheLevel(float secondsPerTap = 0.15f)
        {
            yield return PlayMoves(int.MaxValue, secondsPerTap);
            yield return Until(() => Flow.State == GameState.Won, "the level is won");
        }

        // Renders into a texture with the proportions of a phone, one canvas unit per pixel.
        private void ShowOnPhone(Scene scene, LoadSceneMode mode)
        {
            var eye = new GameObject("Phone Screen").AddComponent<Camera>();
            eye.orthographic = true;
            eye.orthographicSize = _phone.height * 0.5f;
            eye.transform.position = new Vector3(_phone.width * 0.5f, _phone.height * 0.5f, -100f);
            eye.cullingMask = 0;
            foreach (Camera camera in Object.FindObjectsOfType<Camera>(true))
            {
                camera.targetTexture = _phone;
            }
            foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>(true).Where(canvas => canvas.transform.parent == null))
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = eye;
            }
        }

        private void Listen(string message, string trace, LogType type)
        {
            if (type != LogType.Log && !NotTheGame.Any(message.StartsWith))
            {
                _complaints.Add($"{type}: {message}");
            }
        }

        protected void LookAtLog()
        {
            if (!ExpectsWarnings)
            {
                Assert.IsEmpty(_complaints, "the log complains");
            }
        }

        private void LookAtScreens()
        {
            UIScreen[] shown = _popups.Where(popup => popup.IsShown).ToArray();
            Assert.LessOrEqual(shown.Length, 1, "popups at the same time: " + string.Join(", ", shown.Select(popup => popup.name)));
            Assert.Contains(ShownPopup(), PopupsOf[Flow.State], $"the popup in the state {Flow.State}");
            Assert.AreEqual(Flow.State == GameState.Paused ? 0f : 1f, Time.timeScale, $"the speed of time in the state {Flow.State}");

            _curtainSeconds = Flow.IsChangingScreen ? _curtainSeconds + Time.unscaledDeltaTime : 0f;
            Assert.Less(_curtainSeconds, LongestCurtain, "the curtain is stuck");
            _endingSeconds = Flow.State == GameState.Ending ? _endingSeconds + Step : 0f;
            Assert.Less(_endingSeconds, LongestEnding, $"the end of the level does not come ({Session.State})");
        }

        private void LookAtBoard()
        {
            if (Flow.State != GameState.Playing || Session.State != SessionState.Playing || View.IsBusy)
            {
                return;
            }
            foreach (GridPos cell in Session.Level.AllPositions())
            {
                Passenger passenger = Session.Board.PassengerAt(cell);
                if (passenger != null)
                {
                    CheckPlace(passenger, BoardLayout.CellToWorld(cell, Session.Board.Width), $"on the board at {cell}");
                }
            }
            for (int seat = 0; seat < Session.Waiting.SeatCount; seat++)
            {
                if (Session.Waiting.At(seat) != null)
                {
                    CheckPlace(Session.Waiting.At(seat), BoardLayout.WaitingSeat(seat, Session.Waiting.SeatCount), $"at the waiting place {seat}");
                }
            }
            foreach (Passenger passenger in Session.Queue)
            {
                Vector3 place = View.ViewOf(passenger).transform.position;
                Assert.IsTrue(View.ViewOf(passenger).IsInLine, $"passenger {passenger.Id} stands in the line");
                Assert.IsFalse(View.ViewOf(passenger).IsPastTheLine, "the line is beside the board");
                Assert.AreEqual(1, Session.Queue.Count(other => Vector3.Distance(place, View.ViewOf(other).transform.position) < 0.1f), "two in the same spot");
            }
            for (int burrow = 0; burrow < Session.Level.Burrows.Count; burrow++)
            {
                IReadOnlyList<Passenger> inside = Session.Board.InBurrow(burrow);
                for (int i = 0; i < inside.Count; i++)
                {
                    CheckPlace(inside[i], BoardLayout.CellToWorld(Session.Level.Burrows[burrow].Cell, Session.Board.Width), $"in burrow {burrow}");
                    Assert.AreEqual(i == 0, View.ViewOf(inside[i]).transform.localScale.x > 0f, $"only the next friend looks out of burrow {burrow}");
                }
            }
            BusView bus = View.Bus(Session.Buses.CurrentIndex);
            Assert.AreEqual(Session.Buses.CurrentIndex, View.BusesGone, "buses that have left");
            Assert.IsTrue(bus.IsAtStop && Session.Buses.IsAtStop, "the bus stands at the stop");
            Assert.AreEqual(Session.Buses.SeatsTaken, bus.GetComponentsInChildren<PassengerView>().Length, "passengers in the bus");
        }

        private void LookAtCamera()
        {
            Assert.AreEqual(2, Camera.allCamerasCount, "the phone's camera and one of the game: each costs a full picture");
            if (Flow.State != GameState.Playing || Flow.IsChangingScreen)
            {
                return;
            }
            Vector3 place = Camera.main.transform.position;
            if (_framedSession == Session)
            {
                Assert.AreEqual(_framedFrom, place, "the board moved on the screen in the middle of a level");
            }
            _framedSession = Session;
            _framedFrom = place;
        }

        private void CheckPlace(Passenger passenger, Vector3 place, string where)
        {
            Vector3 seen = View.ViewOf(passenger).transform.position;
            Assert.Less(Vector2.Distance(new Vector2(seen.x, seen.z), new Vector2(place.x, place.z)), 0.02f, "a passenger is not where it should be: " + where);
        }
    }
}

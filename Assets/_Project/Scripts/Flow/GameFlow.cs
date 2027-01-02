using System;
using System.Collections;
using HopOn.Audio;
using HopOn.Data;
using HopOn.Logic;
using HopOn.UI;
using HopOn.World;
using UnityEngine;

namespace HopOn.Flow
{
    public enum GameState
    {
        Start,
        Playing,
        Paused,
        Ending,
        Won,
        Lost,
    }

    public sealed class GameFlow : MonoBehaviour
    {
        private const int LevelsPerMood = 5;

        // Upper limit for the animations at the end, so the player can never get stuck.
        private const float MaxEndingSeconds = 10f;

        [SerializeField] private LevelCatalog levelCatalog;
        [SerializeField] private LevelView levelView;
        [SerializeField] private Tutorial tutorial;

        [Header("Screens")]
        [SerializeField] private StartView startView;
        [SerializeField] private LevelsView levelsView;
        [SerializeField] private UIScreen settingsScreen;
        [SerializeField] private HudView hudView;
        [SerializeField] private UIScreen pauseScreen;
        [SerializeField] private WinView winView;
        [SerializeField] private LoseView loseView;
        [Tooltip("Transition between the start screen and a level.")]
        [SerializeField] private Curtain curtain;

        [Header("Win")]
        [Tooltip("Played when a level is won, after the last bus has left.")]
        [SerializeField] private ParticleSystem winFireworks;
        [Tooltip("Text over the fireworks. Inactive in the scene, the clip plays on activation and hides it again.")]
        [SerializeField] private GameObject winWord;

        private ILevelProvider _levels;
        private SaveStore _saves;
        private LevelSession _session;
        private GameState _state;
        private int _levelIndex;
        private int _newestLevel = 1;
        private int[] _stars;
        private float _endingSeconds;
        private int _movesSaved;
        private bool _changingScreen;

        internal GameState State => _state;

        internal LevelSession Session => _session;

        internal bool IsChangingScreen => _changingScreen;

        internal int LevelCount => _levels.Count;

        private int LevelNumber => _levelIndex + 1;

        private int NextLevelIndex => (_levelIndex + 1) % _levels.Count;

        private bool StartScreenIsFree => _state == GameState.Start && !_changingScreen && !levelsView.IsShown && !settingsScreen.IsShown;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            _levels = new CatalogLevelProvider(levelCatalog);
            _saves = SaveStore.InDataFolder();
            _stars = new int[_levels.Count];
            levelsView.LevelPicked += OnLevelPicked;
        }

        private void Start()
        {
            levelsView.Build(_levels.Count);
            HideScreens();
            ShowStartScreen();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                Pause();
            }
        }

        private void OnApplicationQuit()
        {
            if (_state == GameState.Playing)
            {
                SaveProgress();
            }
        }

        private void Update()
        {
            // Back button on Android.
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                OnBack();
            }
            if (_state == GameState.Playing && !_changingScreen)
            {
                _session.Tick(Time.deltaTime);
                hudView.SetHurry(_session.IsTimeShort);
                hudView.SetTime(_session.RemainingSeconds);
                hudView.SetStars(_session.Stars);
                if (_session.State != SessionState.Playing)
                {
                    _state = GameState.Ending;
                    _endingSeconds = 0f;
                    SaveProgress();
                }
                else if (_session.Moves.Count != _movesSaved)
                {
                    SaveProgress();
                }
            }
            if (_state == GameState.Ending)
            {
                _endingSeconds += Time.deltaTime;
                if (levelView.ShowsTheEnd)
                {
                    ShowResult();
                }
                else if (_endingSeconds >= MaxEndingSeconds)
                {
                    Debug.LogWarning($"The level view did not finish within {MaxEndingSeconds} s; showing the result anyway.");
                    ShowResult();
                }
            }
            if (_state != GameState.Start)
            {
                hudView.SetBuses(levelView.BusesGone, _session.Buses);
            }
        }

        private void ShowStartScreen()
        {
            SavedGame saved = _saves.Load();
            if (saved != null)
            {
                int index = _levels.IndexOf(saved.levelId);
                _levelIndex = index >= 0 ? index : (saved.levelNumber - 1) % _levels.Count;
                _newestLevel = Mathf.Clamp(Mathf.Max(saved.newestLevel, LevelNumber), 1, _levels.Count + 1);
                Array.Copy(saved.stars, _stars, Mathf.Min(saved.stars.Length, _stars.Length));
            }
            NewSession(saved);
            _state = GameState.Start;
            startView.Show(LevelNumber, _session.Buses.ColorAt(0));
        }

        private void NewSession(SavedGame saved = null)
        {
            Level level = _levels.Get(_levelIndex);
            _session = saved != null && saved.TryResume(level, out LevelSession resumed) ? resumed : new LevelSession(level);
            _movesSaved = -1;
            levelView.SetMood(_levelIndex / LevelsPerMood);
        }

        private void SaveProgress()
        {
            SavedGame game;
            switch (_session.State)
            {
                case SessionState.Playing:
                    game = SavedGame.LevelInPlay(LevelNumber, _session);
                    break;
                case SessionState.Won:
                    _newestLevel = Mathf.Max(_newestLevel, LevelNumber + 1);
                    _stars[_levelIndex] = Mathf.Max(_stars[_levelIndex], _session.Stars);
                    game = SavedGame.LevelToPlay(_levels.IdAt(NextLevelIndex), NextLevelIndex + 1);
                    break;
                default:
                    game = SavedGame.LevelToPlay(_session.Level.Id, LevelNumber);
                    break;
            }
            game.newestLevel = _newestLevel;
            game.stars = _stars;
            _saves.Write(game);
            _movesSaved = _session.Moves.Count;
        }

        internal void OnBack()
        {
            if (_state == GameState.Playing)
            {
                Pause();
            }
            else if (_state == GameState.Paused)
            {
                Resume();
            }
            else if (_state == GameState.Won || _state == GameState.Lost)
            {
                GoHome();
            }
            else if (levelsView.IsShown)
            {
                levelsView.Hide();
            }
            else if (settingsScreen.IsShown)
            {
                settingsScreen.Hide();
            }
            else if (_state == GameState.Start && !_changingScreen)
            {
                Application.Quit();
            }
        }

        // Called by the buttons, see On Click in the scene.
        public void OnPlayPressed()
        {
            if (StartScreenIsFree)
            {
                ChangeScreen(EnterLevel);
            }
        }

        public void OnLevelsPressed()
        {
            if (StartScreenIsFree)
            {
                levelsView.Show(_newestLevel, _stars);
            }
        }

        public void OnSettingsPressed()
        {
            if (StartScreenIsFree)
            {
                settingsScreen.Show();
            }
        }

        public void Pause()
        {
            if (_state == GameState.Playing)
            {
                _state = GameState.Paused;
                Time.timeScale = 0f;
                hudView.SetHurry(false);
                SaveProgress();
                pauseScreen.Show();
            }
        }

        public void Resume()
        {
            if (_state == GameState.Paused && !_changingScreen)
            {
                _state = GameState.Playing;
                Time.timeScale = 1f;
                pauseScreen.Hide();
            }
        }

        public void Restart()
        {
            if (_state == GameState.Paused || _state == GameState.Lost)
            {
                ChangeScreen(() => StartLevel(_levelIndex));
            }
        }

        public void OnContinuePressed()
        {
            if (_state == GameState.Lost && !_changingScreen && _session.CanContinue)
            {
                _session.Continue();
                _state = GameState.Playing;
                SaveProgress();
                Sounds.Play(Sound.SecondChance);
                loseView.Hide();
                levelView.ShowHelp();
            }
        }

        public void OnNextPressed()
        {
            if (_state == GameState.Won)
            {
                ChangeScreen(() => StartLevel(NextLevelIndex));
            }
        }

        public void GoHome()
        {
            if (_state == GameState.Paused || _state == GameState.Won || _state == GameState.Lost)
            {
                ChangeScreen(() =>
                {
                    HideScreens();
                    levelView.Clear();
                    ShowStartScreen();
                });
            }
        }

        private void OnLevelPicked(int levelNumber)
        {
            if (levelNumber == LevelNumber)
            {
                ChangeScreen(EnterLevel);
            }
            else
            {
                ChangeScreen(() => StartLevel(levelNumber - 1));
            }
        }

        private void ChangeScreen(Action change)
        {
            if (!_changingScreen)
            {
                StartCoroutine(ChangeScreenBehindCurtain(change));
            }
        }

        private IEnumerator ChangeScreenBehindCurtain(Action change)
        {
            _changingScreen = true;
            yield return curtain.Close();
            Time.timeScale = 1f;
            change();
            yield return null;
            yield return curtain.Open();
            _changingScreen = false;
        }

        private void StartLevel(int index)
        {
            _levelIndex = index;
            NewSession();
            EnterLevel();
        }

        private void EnterLevel()
        {
            startView.Hide();
            HideScreens();
            levelView.Show(_session, busesDriveIn: true);
            hudView.Show(LevelNumber, _session.RemainingSeconds);
            tutorial.Begin(_session);
            _session.Start();
            _state = GameState.Playing;
        }

        private void HideScreens()
        {
            winWord.SetActive(false);
            winFireworks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            tutorial.End();
            levelsView.Hide(instant: true);
            settingsScreen.Hide(instant: true);
            hudView.Hide(instant: true);
            pauseScreen.Hide(instant: true);
            winView.Hide(instant: true);
            loseView.Hide(instant: true);
        }

        private void ShowResult()
        {
            tutorial.End();
            if (_session.State == SessionState.Won)
            {
                _state = GameState.Won;
                Haptics.Success();
                Sounds.Play(Sound.Win);
                hudView.Hide();
                winFireworks.Play();
                winWord.SetActive(true);
                winView.Show(LevelNumber, NextLevelIndex + 1, _session.RemainingSeconds, _session.Stars);
            }
            else
            {
                _state = GameState.Lost;
                Sounds.Play(Sound.Lose);
                levelView.ShowLoss();
                loseView.Show(_session.LoseReason, _session.CanContinue);
            }
        }
    }
}

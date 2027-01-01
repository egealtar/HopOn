using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HopOn.Data;
using HopOn.Logic;
using HopOn.World;
using UnityEditor;
using UnityEngine;
using SessionState = HopOn.Logic.SessionState;

namespace HopOn.Tools
{
    public sealed class LevelEditor : MonoBehaviour
    {
        private const string LevelFolder = "Assets/_Project/Data/Levels";
        private const int MaxProblemsShown = 3;
        private const int FinishCheckStates = 20000;
        private const float SolutionTapSeconds = 0.4f;
        private const float Width = 1080f;
        private const int LevelsPerRow = 15;
        private const float TopHeight = 540f;
        private const float BottomHeight = 300f;
        private const int BrushesPerRow = 8;

        private static readonly Color PanelColour = new Color(0.1f, 0.13f, 0.23f);
        private static readonly Color ButtonColour = new Color(0.78f, 0.83f, 0.93f);
        private static readonly Color InkColour = new Color(0.07f, 0.09f, 0.17f);

        private static readonly char[] Brushes = { '.', ' ', '#', LevelDraft.BoxBrush, '^', 'v', '<', '>', 'R', 'B', 'G', 'Y', 'P', 'O' };
        private static readonly string[] BrushNames = { "Floor", "Hole", "Hedge", "Box", "^", "v", "<", ">", "Red", "Blue", "Green", "Yellow", "Purple", "Orange" };

        [SerializeField] private LevelView levelView;
        [SerializeField] private LevelCatalog catalog;
        [SerializeField] private Camera boardCamera;

        private string _id;
        private LevelDraft _draft;
        private int _busSelected = -1;
        private char _brush = 'R';
        private LevelSession _test;
        private List<string> _problems = new List<string>();
        private string _status = "";
        // Runs in the next Update, because IMGUI must not change between Layout and Repaint.
        private System.Action _clicked;

        private bool _strokeOnBoard;
        private GridPos? _painted;

        private Level _level;
        private string _boardText = "";
        private string _savedText;

        private readonly Dictionary<string, SolveResult> _solved = new Dictionary<string, SolveResult>();
        private Task<SolveResult> _solving;
        private string _solvingText;

        private GUIStyle _button, _label, _small, _inside;

        private string SaveText => _boardText + "|" + _draft.TimeLimit;
        private bool HasUnsavedChanges => SaveText != _savedText;

        private void Start()
        {
            if (catalog.Levels.Count == 0 || catalog.Levels[0] == null || !Load(0))
            {
                NewLevel();
            }
        }

        private void Update()
        {
            System.Action clicked = _clicked;
            _clicked = null;
            clicked?.Invoke();
            RunFinishCheck();

            if (_test != null)
            {
                _test.Tick(Time.deltaTime);
                if (_test.State == SessionState.Won || _test.State == SessionState.Lost)
                {
                    _status = _test.State == SessionState.Won ? "Test: won." : $"Test: lost ({_test.LoseReason}).";
                }
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                _strokeOnBoard = TryCellUnderMouse(out _);
                _draft.BeginStroke();
                _painted = null;
            }
            if (!Input.GetMouseButton(0))
            {
                _strokeOnBoard = false;
            }
            if (_strokeOnBoard && TryCellUnderMouse(out GridPos cell) && cell != _painted)
            {
                _painted = cell;
                _draft.Paint(cell, _brush);
            }
        }

        private bool Load(int index)
        {
            TextAsset asset = catalog.Levels[index];
            LevelFile file = null;
            try
            {
                file = JsonUtility.FromJson<LevelFile>(asset.text);
            }
            catch (System.ArgumentException)
            {
            }
            if (file == null)
            {
                _status = $"Could not read {asset.name}: the file is not a level.";
                return false;
            }
            _status = $"Loaded {asset.name}.";
            Open(asset.name, new LevelDraft(file));
            return true;
        }

        private void NewLevel()
        {
            string id = NextFreeId();
            _status = $"New level {id}: paint passengers, add buses, then save.";
            Open(id, LevelDraft.Empty());
        }

        private void Open(string id, LevelDraft draft)
        {
            _id = id;
            _draft = draft;
            _draft.Changed += ShowDraft;
            _busSelected = -1;
            Refresh();
            _savedText = SaveText;
        }

        private void LeaveLevel(System.Action next)
        {
            if (!HasUnsavedChanges || EditorUtility.DisplayDialog("Unsaved changes",
                    $"{_id} has changes that are not saved. Throw them away?", "Throw away", "Keep editing"))
            {
                next();
            }
        }

        private void AddBus(char colour)
        {
            int at = _busSelected < 0 ? _draft.Buses.Length : _busSelected + 1;
            _draft.InsertBus(at, colour);
            _busSelected = _busSelected < 0 ? -1 : at;
        }

        private void MoveBus(int by)
        {
            _draft.MoveBus(_busSelected, _busSelected + by);
            _busSelected += by;
        }

        private void RemoveBus()
        {
            _draft.RemoveBus(_busSelected);
            _busSelected = Mathf.Min(_busSelected, _draft.Buses.Length - 1);
        }

        private void AutoBuses()
        {
            _busSelected = -1;
            _draft.AutoBuses();
        }

        private void Undo() => StepBack(_draft.Undo);
        private void Redo() => StepBack(_draft.Redo);

        private void StepBack(System.Action step)
        {
            if (_test == null && !_strokeOnBoard)
            {
                _busSelected = -1;
                step();
            }
        }

        private void ShowDraft()
        {
            _status = "";
            Refresh();
        }

        private void Refresh()
        {
            _test = null;
            LevelFile file = _draft.AsFile();
            _boardText = string.Join("\n", file.cells) + "|" + string.Join(",", file.burrows) + "|" + file.buses;
            TryMakeLevel(file, out _level);
            if (Level.TryRead(_id, file.cells, file.buses, file.timeLimitSeconds, out Level shown, out _, file.burrows))
            {
                levelView.Show(new LevelSession(shown));
            }
        }

        private bool TryMakeLevel(LevelFile file, out Level level)
        {
            return Level.TryCreate(_id, file.cells, file.buses, file.timeLimitSeconds, out level, out _problems, file.burrows);
        }

        private bool TryCellUnderMouse(out GridPos cell)
        {
            cell = default;
            float scale = Screen.width / Width;
            float fromTop = Screen.height - Input.mousePosition.y;
            if (fromTop < TopHeight * scale || Input.mousePosition.y < BottomHeight * scale)
            {
                return false;
            }
            Ray ray = boardCamera.ScreenPointToRay(Input.mousePosition);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance))
            {
                return false;
            }
            return BoardLayout.TryWorldToCell(ray.GetPoint(distance), _draft.Cols, _draft.Rows, out cell);
        }

        private void RunFinishCheck()
        {
            if (_solving != null && _solving.IsCompleted)
            {
                if (_solving.IsFaulted)
                {
                    Debug.LogException(_solving.Exception);
                }
                _solved[_solvingText] = _solving.Status == TaskStatus.RanToCompletion ? _solving.Result : null;
                _solving = null;
            }
            if (_solving == null && _level != null && !Input.GetMouseButton(0) && !_solved.ContainsKey(_boardText))
            {
                Level level = _level;
                _solvingText = _boardText;
                _solving = Task.Run(() => LevelSolver.Solve(level, FinishCheckStates));
            }
        }

        private IReadOnlyList<GridPos> Solution()
        {
            if (_level != null && _solved.TryGetValue(_boardText, out SolveResult finish)
                && finish != null && finish.Outcome == SolveOutcome.Solvable)
            {
                return finish.Moves;
            }
            return null;
        }

        private string FinishText(out bool good)
        {
            good = true;
            if (!_solved.TryGetValue(_boardText, out SolveResult finish))
            {
                return "OK: every rule passes. Checking that it can be finished...";
            }
            if (finish == null)
            {
                return "OK: every rule passes. The finish check failed (see the Console), so play it through.";
            }
            switch (finish.Outcome)
            {
                case SolveOutcome.Solvable:
                    return "OK: every rule passes and it can be finished. Ready to save.";
                case SolveOutcome.Unsolvable:
                    good = false;
                    return "Cannot be finished: whatever the order of taps, the waiting places fill up before everyone is on a bus.";
                default:
                    return "OK: every rule passes. Too big to check that it can be finished, so play it through.";
            }
        }

        private bool StartTest()
        {
            if (!TryMakeLevel(_draft.AsFile(), out Level level))
            {
                _status = "Fix the problems first.";
                return false;
            }
            _test = new LevelSession(level);
            levelView.Show(_test);
            _test.Start();
            _status = "Testing: tap the passengers. Stop to edit again.";
            return true;
        }

        private void StartSolution()
        {
            IReadOnlyList<GridPos> moves = Solution();
            if (moves != null && StartTest())
            {
                _status = "Playing the solution. Stop to edit again.";
                StartCoroutine(PlaySolution(_test, moves));
            }
        }

        private IEnumerator PlaySolution(LevelSession session, IReadOnlyList<GridPos> moves)
        {
            for (int i = 0; i < moves.Count; i++)
            {
                GridPos move = moves[i];
                bool isTap = LevelSession.IsTap(move);
                yield return new WaitForSeconds(isTap ? SolutionTapSeconds : 0f);
                // A tap may have to wait until the next bus has arrived.
                while (session.Moves.Count == i)
                {
                    if (_test != session || session.State != SessionState.Playing)
                    {
                        yield break;
                    }
                    if (isTap && (session.Board.PassengerAt(move) == null || session.Tap(move) == TapResult.Blocked))
                    {
                        _status = "The solution stopped: the board is not as it expects (was it tapped by hand?).";
                        yield break;
                    }
                    yield return null;
                }
            }
        }

        private void Save(bool asNew)
        {
            string id = asNew ? NextFreeId() : _id;
            LevelFile file = _draft.AsFile();
            if (!TryMakeLevel(file, out _))
            {
                _status = "Not saved: the level breaks a rule (listed above).";
                return;
            }
            string path = $"{LevelFolder}/{id}.json";
            File.WriteAllText(path, JsonUtility.ToJson(file, true) + "\n");
            AssetDatabase.ImportAsset(path);
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            bool listed = false;
            foreach (TextAsset level in catalog.Levels)
            {
                listed |= level == asset;
            }
            if (!listed)
            {
                var so = new SerializedObject(catalog);
                SerializedProperty levels = so.FindProperty("levels");
                levels.arraySize++;
                levels.GetArrayElementAtIndex(levels.arraySize - 1).objectReferenceValue = asset;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
            _id = id;
            _savedText = SaveText;
            _status = listed ? $"Saved {id}." : $"Saved {id} and added it to the catalog as level {catalog.Levels.Count}.";
            _solved.TryGetValue(_boardText, out SolveResult finish);
            if (finish != null && finish.Outcome == SolveOutcome.Unsolvable)
            {
                _status += " Warning: the finish check found no way to finish it.";
            }
            else if (finish == null || finish.Outcome != SolveOutcome.Solvable)
            {
                _status += " Warning: it is not checked that the level can be finished, so play it through.";
            }
        }

        private static string NextFreeId()
        {
            for (int n = 1; ; n++)
            {
                string id = $"Level_{n:00}";
                if (!File.Exists($"{LevelFolder}/{id}.json"))
                {
                    return id;
                }
            }
        }

        private void OnGUI()
        {
            float scale = Screen.width / Width;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            MakeStyles();
            Shortcuts();
            float height = Screen.height / scale;

            GUI.backgroundColor = ButtonColour;
            Fill(new Rect(0, 0, Width, TopHeight), PanelColour);
            GUILayout.BeginArea(new Rect(20, 16, Width - 40, TopHeight - 24));
            TopPanel();
            GUILayout.EndArea();

            Fill(new Rect(0, height - BottomHeight, Width, BottomHeight), PanelColour);
            GUILayout.BeginArea(new Rect(20, height - BottomHeight + 16, Width - 40, BottomHeight - 24));
            BottomPanel();
            GUILayout.EndArea();

            if (_test == null)
            {
                ShowWhoIsInside(scale);
            }
        }

        // Shows hidden passengers in the level editor.
        private void ShowWhoIsInside(float scale)
        {
            for (int r = 0; r < _draft.Rows; r++)
            {
                for (int c = 0; c < _draft.Cols; c++)
                {
                    var cell = new GridPos(r, c);
                    string inside = _draft.WhoIsInside(cell);
                    if (inside.Length > 0)
                    {
                        Vector2 at = levelView.ScreenPointOf(cell);
                        float width = 24f + 22f * inside.Length;
                        var sign = new Rect(at.x / scale - width / 2f, (Screen.height - at.y) / scale, width, 40f);
                        Fill(sign, PanelColour);
                        GUI.Label(sign, string.Concat(inside.Select(InItsColour)), _inside);
                    }
                }
            }
        }

        private static void Fill(Rect place, Color colour, float frame = 0f)
        {
            GUI.DrawTexture(place, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, frame, 0f);
        }

        private static string InItsColour(char code) => $"<color=#{ColorUtility.ToHtmlStringRGB(ColourOf(code))}>{code}</color>";

        private void TopPanel()
        {
            bool editing = _test == null;
            GUILayout.BeginHorizontal();
            GUILayout.Label(_id + (HasUnsavedChanges ? " *" : ""), _label);
            GUILayout.FlexibleSpace();
            if (editing)
            {
                if (GUILayout.Button("New", _button))
                {
                    _clicked = () => LeaveLevel(NewLevel);
                }
                if (GUILayout.Button("Save", _button))
                {
                    _clicked = () => Save(false);
                }
                if (GUILayout.Button("Save as new", _button))
                {
                    _clicked = () => Save(true);
                }
                GUI.enabled = _draft.CanUndo;
                if (GUILayout.Button("Undo", _button))
                {
                    _clicked = Undo;
                }
                GUI.enabled = _draft.CanRedo;
                if (GUILayout.Button("Redo", _button))
                {
                    _clicked = Redo;
                }
                GUI.enabled = true;
                if (GUILayout.Button("Test", _button))
                {
                    _clicked = () => StartTest();
                }
            }
            else
            {
                GUI.enabled = Solution() != null;
                if (GUILayout.Button("Play solution", _button))
                {
                    _clicked = StartSolution;
                }
                GUI.enabled = true;
                if (GUILayout.Button("Stop", _button))
                {
                    _clicked = ShowDraft;
                }
            }
            GUILayout.EndHorizontal();

            GUI.enabled = editing;
            string[] numbers = Enumerable.Range(1, catalog.Levels.Count).Select(number => number.ToString()).ToArray();
            int picked = GUILayout.SelectionGrid(-1, numbers, LevelsPerRow, _button, GUILayout.MaxWidth(Width - 60f));
            if (picked >= 0 && catalog.Levels[picked] != null)
            {
                _clicked = () => LeaveLevel(() => Load(picked));
            }

            GUILayout.BeginHorizontal();
            Stepper("Columns", _draft.Cols, d => _draft.Resize(_draft.Rows, _draft.Cols + d), 1);
            Stepper("Rows", _draft.Rows, d => _draft.Resize(_draft.Rows + d, _draft.Cols), 1);
            Stepper("Time", Mathf.RoundToInt(_draft.TimeLimit), d => _draft.SetTime(_draft.TimeLimit + d), 5);
            GUILayout.EndHorizontal();

            BusOrder(editing);
            GUI.enabled = true;

            bool good = _problems.Count == 0;
            string problems = good ? FinishText(out good) : ProblemsText();
            GUI.contentColor = good ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.75f, 0.6f);
            GUILayout.Label(problems, _small);
            GUI.contentColor = Color.white;
            if (_status.Length > 0)
            {
                GUILayout.Label(_status, _small);
            }
        }

        private void BusOrder(bool editing)
        {
            string buses = _draft.Buses;
            GUILayout.BeginHorizontal();
            GUILayout.Label(buses.Length > 0 ? "Buses" : "Buses: none", _label);
            float width = Mathf.Clamp(900f / Mathf.Max(buses.Length, 1) - 4f, 20f, 64f);
            for (int i = 0; i < buses.Length; i++)
            {
                int index = i;
                Color colour = ColourOf(buses[i]);
                GUI.backgroundColor = _busSelected < 0 || _busSelected == i ? colour : Color.Lerp(colour, Color.black, 0.5f);
                if (GUILayout.Button(buses[i].ToString(), _button, GUILayout.Width(width)))
                {
                    _clicked = () => _busSelected = _busSelected == index ? -1 : index;
                }
            }
            GUI.backgroundColor = ButtonColour;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            bool selected = _busSelected >= 0;
            GUI.enabled = editing && _busSelected > 0;
            if (GUILayout.Button("<", _button, GUILayout.Width(64)))
            {
                _clicked = () => MoveBus(-1);
            }
            GUI.enabled = editing && selected && _busSelected < buses.Length - 1;
            if (GUILayout.Button(">", _button, GUILayout.Width(64)))
            {
                _clicked = () => MoveBus(1);
            }
            GUI.enabled = editing && selected;
            if (GUILayout.Button("Remove", _button, GUILayout.Width(140)))
            {
                _clicked = RemoveBus;
            }
            GUI.enabled = editing;
            GUILayout.FlexibleSpace();
            GUILayout.Label(selected ? $"Insert after bus {_busSelected + 1}:" : "Add at the end:", _label);
            foreach (char code in LevelDraft.Colours)
            {
                GUI.backgroundColor = ColourOf(code);
                if (GUILayout.Button(code.ToString(), _button, GUILayout.Width(56)))
                {
                    _clicked = () => AddBus(code);
                }
            }
            GUI.backgroundColor = ButtonColour;
            if (GUILayout.Button("Auto", _button, GUILayout.Width(100)))
            {
                _clicked = AutoBuses;
            }
            GUILayout.EndHorizontal();
        }

        private string ProblemsText()
        {
            var text = new StringBuilder();
            for (int i = 0; i < _problems.Count && i < MaxProblemsShown; i++)
            {
                text.Append(i > 0 ? "\n• " : "• ").Append(_problems[i]);
            }
            if (_problems.Count > MaxProblemsShown)
            {
                text.Append($" (and {_problems.Count - MaxProblemsShown} more)");
            }
            return text.ToString();
        }

        private void Shortcuts()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || !(e.control || e.command) || (e.keyCode != KeyCode.Z && e.keyCode != KeyCode.Y))
            {
                return;
            }
            if (e.keyCode == KeyCode.Y || e.shift)
            {
                _clicked = Redo;
            }
            else
            {
                _clicked = Undo;
            }
            e.Use();
        }

        private void BottomPanel()
        {
            GUI.enabled = _test == null;
            GUILayout.Label("Click or drag on the board. ^ v < > are burrows: paint colours onto them to add friends.", _small);
            for (int i = 0; i < Brushes.Length; i++)
            {
                if (i % BrushesPerRow == 0)
                {
                    GUILayout.BeginHorizontal();
                }
                char code = Brushes[i];
                GUI.backgroundColor = ColourOf(code);
                if (GUILayout.Button(BrushNames[i], _button))
                {
                    _brush = code;
                }
                if (code == _brush)
                {
                    Fill(GUILayoutUtility.GetLastRect(), Color.white, 6f);
                }
                if (i % BrushesPerRow == BrushesPerRow - 1 || i == Brushes.Length - 1)
                {
                    GUILayout.EndHorizontal();
                }
            }
            GUI.backgroundColor = ButtonColour;
            GUI.enabled = true;
            GUILayout.Label(SeatCounts(), _small);
        }

        private string SeatCounts()
        {
            var text = new StringBuilder();
            foreach (char code in LevelDraft.Colours)
            {
                int people = _draft.FriendsOf(code);
                int seats = (_draft.Buses.Split(code).Length - 1) * Level.BusCapacity;
                if (people + seats > 0)
                {
                    text.Append($"{BrushNames[System.Array.IndexOf(Brushes, code)]}\u00A0{people}/{seats}   ");
                }
            }
            return text.Length > 0 ? "Passengers / seats:   " + text : "No passengers yet.";
        }

        private void Stepper(string name, int value, System.Action<int> change, int step)
        {
            GUILayout.Label($"{name} {value}", _label, GUILayout.Width(176));
            if (GUILayout.Button("-", _button, GUILayout.Width(64)))
            {
                _clicked = () => change(-step);
            }
            if (GUILayout.Button("+", _button, GUILayout.Width(64)))
            {
                _clicked = () => change(step);
            }
            GUILayout.Space(12);
        }

        private static Color ColourOf(char code)
        {
            switch (code)
            {
                case 'R': return new Color(0.95f, 0.4f, 0.42f);
                case 'B': return new Color(0.4f, 0.62f, 1f);
                case 'G': return new Color(0.45f, 0.85f, 0.5f);
                case 'Y': return new Color(1f, 0.88f, 0.35f);
                case 'P': return new Color(0.72f, 0.52f, 0.95f);
                case 'O': return new Color(1f, 0.65f, 0.3f);
                case ' ': return new Color(0.5f, 0.53f, 0.63f);
                case '#': return new Color(0.55f, 0.75f, 0.5f);
                default: return ButtonColour;
            }
        }

        private void MakeStyles()
        {
            if (_button != null)
            {
                return;
            }
            _button = new GUIStyle(GUI.skin.button) { fontSize = 28, fontStyle = FontStyle.Bold, fixedHeight = 56 };
            foreach (GUIStyleState state in new[] { _button.normal, _button.hover, _button.active })
            {
                state.background = Texture2D.whiteTexture;
                state.textColor = InkColour;
            }
            _label = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, fixedHeight = 56, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 26, wordWrap = true };
            _inside = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
    }
}

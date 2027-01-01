using System;
using System.Collections.Generic;
using System.Text;
using HopOn.Data;
using HopOn.Logic;
using HopOn.World;
using UnityEngine;

namespace HopOn.Tools
{
    /// <summary>Editable level with undo, used by the level editor.</summary>
    public sealed class LevelDraft
    {
        public const string Colours = "RBGYPO";
        public const char BoxBrush = '?';

        private const string Arrows = "^v<>";
        private const int MinSize = 3;
        private const float MinTime = 5f;

        // Every step stores a complete level file.
        private readonly Stack<LevelFile> _undo = new Stack<LevelFile>();
        private readonly Stack<LevelFile> _redo = new Stack<LevelFile>();
        private char[,] _cells;
        // Passengers of the burrow on each cell, null without a burrow.
        private string[,] _burrows;
        private bool _strokeIsNew = true;

        public event Action Changed;

        public int Rows => _cells.GetLength(0);
        public int Cols => _cells.GetLength(1);
        public string Buses { get; private set; }
        public float TimeLimit { get; private set; }
        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        public LevelDraft(LevelFile file)
        {
            Read(file);
        }

        /// <summary>New level with floor only.</summary>
        public static LevelDraft Empty()
        {
            return new LevelDraft(new LevelFile { timeLimitSeconds = 60f, cells = new[] { ".....", ".....", ".....", ".....", "....." } });
        }

        public LevelFile AsFile()
        {
            var cells = new string[Rows];
            var burrows = new List<string>();
            for (int r = 0; r < Rows; r++)
            {
                var row = new StringBuilder();
                for (int c = 0; c < Cols; c++)
                {
                    row.Append(_cells[r, c]);
                    if (IsBurrow(_cells[r, c]))
                    {
                        burrows.Add(_burrows[r, c]);
                    }
                }
                cells[r] = row.ToString();
            }
            return new LevelFile { timeLimitSeconds = TimeLimit, buses = Buses, cells = cells, burrows = burrows.ToArray() };
        }

        /// <summary>All cells painted in one stroke are undone in one step.</summary>
        public void BeginStroke() => _strokeIsNew = true;

        /// <summary>Painting a colour on a burrow adds a passenger to it. The box brush puts an existing passenger into a box.</summary>
        public void Paint(GridPos cell, char brush)
        {
            char was = _cells[cell.Row, cell.Col];
            string lived = _burrows[cell.Row, cell.Col];
            bool movesIn = IsBurrow(was) && IsColour(brush);

            char code = movesIn ? was : brush == BoxBrush ? char.ToLowerInvariant(was) : brush;
            string live = movesIn ? lived + brush : IsBurrow(code) ? lived ?? "" : null;
            if (code == was && live == lived)
            {
                return;
            }
            if (_strokeIsNew)
            {
                Remember();
                _strokeIsNew = false;
            }
            _cells[cell.Row, cell.Col] = code;
            _burrows[cell.Row, cell.Col] = live;
            Changed?.Invoke();
        }

        public void Resize(int rows, int cols)
        {
            rows = Mathf.Clamp(rows, MinSize, BoardLayout.MaxBoardHeight);
            cols = Mathf.Clamp(cols, MinSize, BoardLayout.MaxBoardWidth);
            if (rows == Rows && cols == Cols)
            {
                return;
            }
            Remember();
            _cells = Resized(_cells, rows, cols, Level.FloorCode);
            _burrows = Resized(_burrows, rows, cols, null);
            Changed?.Invoke();
        }

        public void SetTime(float seconds)
        {
            seconds = Mathf.Max(MinTime, seconds);
            if (seconds != TimeLimit)
            {
                Remember();
                TimeLimit = seconds;
                Changed?.Invoke();
            }
        }

        public void InsertBus(int at, char colour) => SetBuses(Buses.Insert(at, colour.ToString()));

        public void RemoveBus(int at) => SetBuses(Buses.Remove(at, 1));

        public void MoveBus(int from, int to) => SetBuses(Buses.Remove(from, 1).Insert(to, Buses[from].ToString()));

        /// <summary>Creates the buses for all passengers, colours close to the exit first.</summary>
        public void AutoBuses()
        {
            string buses = "";
            foreach (char code in Everybody())
            {
                if (IsColour(code) && buses.IndexOf(code) < 0)
                {
                    buses += new string(code, Mathf.CeilToInt(FriendsOf(code) / (float)Level.BusCapacity));
                }
            }
            SetBuses(buses);
        }

        public int FriendsOf(char colour) => Everybody().Split(colour).Length - 1;

        /// <summary>Passengers in the box or the burrow on this cell, otherwise empty.</summary>
        public string WhoIsInside(GridPos cell)
        {
            char code = _cells[cell.Row, cell.Col];
            bool isBox = char.IsLower(code) && IsColour(char.ToUpperInvariant(code));
            return isBox ? code.ToString().ToUpperInvariant() : _burrows[cell.Row, cell.Col] ?? "";
        }

        public void Undo() => Step(_undo, _redo);

        public void Redo() => Step(_redo, _undo);

        private void Step(Stack<LevelFile> from, Stack<LevelFile> to)
        {
            if (from.Count > 0)
            {
                to.Push(AsFile());
                Read(from.Pop());
                Changed?.Invoke();
            }
        }

        private void Remember()
        {
            _undo.Push(AsFile());
            _redo.Clear();
        }

        private void Read(LevelFile file)
        {
            int cols = 1;
            foreach (string row in file.cells)
            {
                cols = Mathf.Max(cols, row.Length);
            }
            _cells = new char[Mathf.Max(file.cells.Length, 1), cols];
            _burrows = new string[Rows, Cols];
            int burrow = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    _cells[r, c] = r < file.cells.Length && c < file.cells[r].Length ? file.cells[r][c] : Level.VoidCode;
                    if (IsBurrow(_cells[r, c]))
                    {
                        _burrows[r, c] = burrow < file.burrows.Length ? file.burrows[burrow] : "";
                        burrow++;
                    }
                }
            }
            Buses = file.buses;
            TimeLimit = file.timeLimitSeconds;
        }

        private void SetBuses(string buses)
        {
            if (buses != Buses)
            {
                Remember();
                Buses = buses;
                Changed?.Invoke();
            }
        }

        private string Everybody()
        {
            LevelFile file = AsFile();
            return string.Concat(file.cells).ToUpperInvariant() + string.Concat(file.burrows);
        }

        private static bool IsBurrow(char code) => Arrows.IndexOf(code) >= 0;

        private static bool IsColour(char code) => Colours.IndexOf(code) >= 0;

        private static T[,] Resized<T>(T[,] old, int rows, int cols, T filling)
        {
            var cells = new T[rows, cols];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    cells[r, c] = r < old.GetLength(0) && c < old.GetLength(1) ? old[r, c] : filling;
                }
            }
            return cells;
        }
    }
}

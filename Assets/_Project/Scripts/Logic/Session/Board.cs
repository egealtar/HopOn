using System;
using System.Collections.Generic;

namespace HopOn.Logic
{
    public sealed class Board
    {
        private readonly Level _level;
        private readonly Passenger[] _cells;
        private readonly Passenger[][] _burrows;
        private readonly int[] _cameOut;

        public int Width => _level.Width;
        public int Height => _level.Height;

        internal Board(Level level)
        {
            _level = level;
            _cells = new Passenger[level.Width * level.Height];
            _burrows = new Passenger[level.Burrows.Count][];
            _cameOut = new int[level.Burrows.Count];

            int nextId = 0;
            foreach (var p in level.AllPositions())
            {
                var color = level.PassengerAt(p);
                if (color.HasValue)
                {
                    _cells[Index(p)] = new Passenger(nextId++, color.Value, level.IsBoxAt(p));
                }
            }
            for (int i = 0; i < _burrows.Length; i++)
            {
                IReadOnlyList<PassengerColor> friends = level.Burrows[i].Friends;
                _burrows[i] = new Passenger[friends.Count];
                for (int f = 0; f < friends.Count; f++)
                {
                    _burrows[i][f] = new Passenger(nextId++, friends[f]);
                }
            }
            foreach (Burrow burrow in level.Burrows)
            {
                TryLetOut(burrow.Door, out _, out _);
            }
        }

        private Board(Board other)
        {
            _level = other._level;
            _cells = (Passenger[])other._cells.Clone();
            _burrows = other._burrows;
            _cameOut = (int[])other._cameOut.Clone();
        }

        internal Board Clone() => new Board(this);

        public CellType CellAt(GridPos p) => _level.CellAt(p);
        public bool IsExit(GridPos p) => _level.IsExit(p);

        public Passenger PassengerAt(GridPos p) => _level.InBounds(p) ? _cells[Index(p)] : null;

        /// <summary>Passengers still inside, the next one first.</summary>
        public IReadOnlyList<Passenger> InBurrow(int burrow)
        {
            return new ArraySegment<Passenger>(_burrows[burrow], _cameOut[burrow], _burrows[burrow].Length - _cameOut[burrow]);
        }

        /// <summary>Breadth-first search, so the nearest exit is found first.</summary>
        public bool TryFindPathToExit(GridPos from, out List<GridPos> path)
        {
            path = null;
            if (CellAt(from) != CellType.Floor)
            {
                return false;
            }

            var cameFrom = new Dictionary<GridPos, GridPos> { [from] = from };
            var queue = new Queue<GridPos>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (IsExit(cell))
                {
                    path = TracePath(from, cell, cameFrom);
                    return true;
                }
                foreach (var next in new[] { cell.Up, cell.Left, cell.Right, cell.Down })
                {
                    if (IsEmptyFloor(next) && !cameFrom.ContainsKey(next))
                    {
                        cameFrom[next] = cell;
                        queue.Enqueue(next);
                    }
                }
            }
            return false;
        }

        /// <summary>All cells with a free path to the exit, the nearest first.</summary>
        public IReadOnlyList<GridPos> CellsWithWayOut()
        {
            var found = new List<GridPos>();
            var seen = new HashSet<GridPos>();
            foreach (var cell in _level.AllPositions())
            {
                if (IsExit(cell) && CellAt(cell) == CellType.Floor)
                {
                    seen.Add(cell);
                    found.Add(cell);
                }
            }
            for (int i = 0; i < found.Count; i++)
            {
                if (!IsEmptyFloor(found[i]))
                {
                    continue;
                }
                foreach (var next in new[] { found[i].Up, found[i].Left, found[i].Right, found[i].Down })
                {
                    if (CellAt(next) == CellType.Floor && seen.Add(next))
                    {
                        found.Add(next);
                    }
                }
            }
            return found;
        }

        internal void Remove(GridPos p)
        {
            _cells[Index(p)] = null;
        }

        /// <summary>Lets the next passenger out if the cell is empty and in front of a burrow.</summary>
        internal bool TryLetOut(GridPos cell, out int burrow, out Passenger friend)
        {
            friend = null;
            for (burrow = 0; burrow < _burrows.Length; burrow++)
            {
                if (_level.Burrows[burrow].Door == cell && IsEmptyFloor(cell) && InBurrow(burrow).Count > 0)
                {
                    friend = InBurrow(burrow)[0];
                    _cameOut[burrow]++;
                    _cells[Index(cell)] = friend;
                    return true;
                }
            }
            return false;
        }

        private bool IsEmptyFloor(GridPos p) => CellAt(p) == CellType.Floor && _cells[Index(p)] == null;

        private static List<GridPos> TracePath(GridPos from, GridPos exit, Dictionary<GridPos, GridPos> cameFrom)
        {
            var path = new List<GridPos>();
            for (var cell = exit; cell != from; cell = cameFrom[cell])
            {
                path.Add(cell);
            }
            path.Add(from);
            path.Reverse();
            return path;
        }

        private int Index(GridPos p) => p.Row * Width + p.Col;
    }
}

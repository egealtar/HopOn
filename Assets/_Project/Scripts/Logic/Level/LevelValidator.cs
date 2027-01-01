using System;
using System.Collections.Generic;

namespace HopOn.Logic
{
    internal static class LevelValidator
    {
        public static List<string> Validate(Level level)
        {
            var errors = new List<string>();
            if (!(level.TimeLimitSeconds > 0f) || float.IsInfinity(level.TimeLimitSeconds))
            {
                errors.Add("The time limit must be more than 0 seconds.");
            }
            if (level.Buses.Count == 0)
            {
                errors.Add("The level has no buses.");
            }
            CheckEdges(level, errors);
            CheckBurrows(level, errors);
            CheckColourCounts(level, errors);
            CheckEveryoneCanLeave(level, errors);
            return errors;
        }

        // The camera frames the whole board, so empty edges would only make it smaller.
        private static void CheckEdges(Level level, List<string> errors)
        {
            int bottom = 0;
            int left = level.Width;
            int right = 0;
            foreach (var p in level.AllPositions())
            {
                if (level.CellAt(p) != CellType.Void)
                {
                    bottom = p.Row;
                    left = Math.Min(left, p.Col);
                    right = Math.Max(right, p.Col);
                }
            }
            if (left > 0 || right < level.Width - 1 || bottom < level.Height - 1)
            {
                errors.Add("The board has an empty row or column at its edge: make it smaller.");
            }
        }

        private static void CheckBurrows(Level level, List<string> errors)
        {
            var doors = new HashSet<GridPos>();
            foreach (var burrow in level.Burrows)
            {
                if (burrow.Friends.Count == 0)
                {
                    errors.Add($"The burrow at {burrow.Cell} is empty.");
                }
                if (level.CellAt(burrow.Door) != CellType.Floor)
                {
                    errors.Add($"The burrow at {burrow.Cell} needs floor in front of it.");
                }
                if (!doors.Add(burrow.Door))
                {
                    errors.Add($"Two burrows open onto {burrow.Door}.");
                }
            }
        }

        private static void CheckColourCounts(Level level, List<string> errors)
        {
            var passengers = new Dictionary<PassengerColor, int>();
            foreach (var p in level.AllPositions())
            {
                var color = level.PassengerAt(p);
                if (color.HasValue)
                {
                    CountOneMore(passengers, color.Value);
                }
            }
            foreach (var burrow in level.Burrows)
            {
                foreach (var color in burrow.Friends)
                {
                    CountOneMore(passengers, color);
                }
            }
            if (passengers.Count == 0)
            {
                errors.Add("The level has no passengers.");
            }

            var buses = new Dictionary<PassengerColor, int>();
            foreach (var color in level.Buses)
            {
                CountOneMore(buses, color);
            }

            var colours = new HashSet<PassengerColor>(passengers.Keys);
            colours.UnionWith(buses.Keys);
            foreach (var color in colours)
            {
                passengers.TryGetValue(color, out int have);
                buses.TryGetValue(color, out int busCount);
                int seats = busCount * Level.BusCapacity;
                if (have != seats)
                {
                    errors.Add($"{color}: {have} passengers but {seats} bus seats ({busCount} {(busCount == 1 ? "bus" : "buses")} x {Level.BusCapacity}).");
                }
            }
        }

        private static void CountOneMore(Dictionary<PassengerColor, int> counts, PassengerColor color)
        {
            counts.TryGetValue(color, out int count);
            counts[color] = count + 1;
        }

        private static void CheckEveryoneCanLeave(Level level, List<string> errors)
        {
            bool hasExit = false;
            for (int col = 0; col < level.Width; col++)
            {
                hasExit |= level.IsExit(new GridPos(0, col));
            }
            if (!hasExit)
            {
                errors.Add("No exit: the top row needs at least one walkable cell.");
                return;
            }

            var board = new Board(level);
            bool someoneLeft = true;
            while (someoneLeft)
            {
                someoneLeft = false;
                foreach (var cell in board.CellsWithWayOut())
                {
                    if (board.PassengerAt(cell) != null)
                    {
                        board.Remove(cell);
                        board.TryLetOut(cell, out _, out _);
                        someoneLeft = true;
                    }
                }
            }

            foreach (var p in level.AllPositions())
            {
                if (board.PassengerAt(p) != null)
                {
                    errors.Add($"The passenger at {p} is walled in and can never reach an exit.");
                }
            }
        }
    }
}

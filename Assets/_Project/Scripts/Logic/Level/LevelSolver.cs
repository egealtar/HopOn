using System;
using System.Collections.Generic;
using System.Text;

namespace HopOn.Logic
{
    public enum SolveOutcome
    {
        Solvable,
        Unsolvable,
        TooBig,
    }

    public sealed class SolveResult
    {
        public SolveOutcome Outcome { get; }

        public IReadOnlyList<GridPos> Moves { get; }

        public int StatesVisited { get; }

        internal SolveResult(SolveOutcome outcome, IReadOnlyList<GridPos> moves, int statesVisited)
        {
            Outcome = outcome;
            Moves = moves;
            StatesVisited = statesVisited;
        }
    }

    /// <summary>Depth-first search for a solution, on copies of the real session.</summary>
    // Runs on a worker thread, so the Logic classes must not have static state.
    public static class LevelSolver
    {
        public const int DefaultMaxStates = 200000;

        public static SolveResult Solve(Level level, int maxStates = DefaultMaxStates)
        {
            var start = new LevelSession(level);
            start.Start();
            return Solve(start, maxStates);
        }

        /// <summary>Solves from the current state. The result starts with the moves already made.</summary>
        public static SolveResult Solve(LevelSession session, int maxStates = DefaultMaxStates)
        {
            var seen = new HashSet<string>();
            bool tooBig = false;
            var won = Search(session, seen, maxStates, ref tooBig);
            if (won != null)
            {
                return new SolveResult(SolveOutcome.Solvable, won.Moves, seen.Count);
            }
            return new SolveResult(tooBig ? SolveOutcome.TooBig : SolveOutcome.Unsolvable, new GridPos[0], seen.Count);
        }

        private static LevelSession Search(LevelSession session, HashSet<string> seen, int maxStates, ref bool tooBig)
        {
            if (session.State == SessionState.Won)
            {
                return session;
            }
            string key = Key(session);
            if (seen.Contains(key))
            {
                return null;
            }
            if (seen.Count >= maxStates)
            {
                tooBig = true;
                return null;
            }
            seen.Add(key);

            foreach (var move in MovesToTry(session))
            {
                var next = session.Clone();
                if (!TryPlay(next, move))
                {
                    continue;
                }
                var won = Search(next, seen, maxStates, ref tooBig);
                if (won != null || tooBig)
                {
                    return won;
                }
            }
            return null;
        }

        // Passengers for the current bus first, then those for the next one. This finds most solutions quickly.
        private static List<GridPos> MovesToTry(LevelSession session)
        {
            var moves = new List<GridPos>();
            var others = new List<GridPos>();
            foreach (var cell in session.Board.CellsWithWayOut())
            {
                var passenger = session.Board.PassengerAt(cell);
                if (passenger != null)
                {
                    (session.Buses.CanBoard(passenger.Color) ? moves : others).Add(cell);
                }
            }
            if (!session.Buses.IsAtStop)
            {
                moves.Add(LevelSession.BusArrivedMark);
            }
            moves.AddRange(others);
            return moves;
        }

        // Assumes that every passenger arrives before the next move.
        private static bool TryPlay(LevelSession session, GridPos move)
        {
            int bus = session.Buses.CurrentIndex;
            if (move == LevelSession.BusArrivedMark)
            {
                session.BusArrived();
            }
            else if (session.Tap(move) != TapResult.Moved)
            {
                return false;
            }
            if (session.Buses.CurrentIndex != bus)
            {
                session.BusBoarded();
            }
            session.WaitingSeatsFilled();
            return session.State != SessionState.Lost;
        }

        private static string Key(LevelSession session)
        {
            var key = new StringBuilder();
            foreach (var cell in session.Level.AllPositions())
            {
                key.Append(session.Board.PassengerAt(cell) != null ? '1' : '0');
            }
            for (int burrow = 0; burrow < session.Level.Burrows.Count; burrow++)
            {
                key.Append(' ').Append(session.Board.InBurrow(burrow).Count);
            }
            var waiting = new int[Enum.GetValues(typeof(PassengerColor)).Length];
            for (int seat = 0; seat < session.Waiting.SeatCount; seat++)
            {
                var passenger = session.Waiting.At(seat);
                if (passenger != null)
                {
                    waiting[(int)passenger.Color]++;
                }
            }
            key.Append(' ').Append(string.Join(",", waiting)).Append(' ');
            foreach (var passenger in session.Queue)
            {
                key.Append((int)passenger.Color);
            }
            key.Append(' ').Append(session.Buses.CurrentIndex)
               .Append(' ').Append(session.Buses.SeatsTaken)
               .Append(session.Buses.IsAtStop ? " at the stop" : " away");
            return key.ToString();
        }
    }
}

using System.Linq;
using HopOn.Data;
using HopOn.Logic;
using NUnit.Framework;
using UnityEngine;

namespace HopOn.Tests
{
    public sealed class LevelSolverTests
    {
        [Test]
        public void SolvableLevel_IsSolved_AndItsMovesWinTheRealGame()
        {
            var level = TestLevels.Make("RBG", ".R.B.", "GRBG.", ".RBG.");

            var result = LevelSolver.Solve(level);

            Assert.AreEqual(SolveOutcome.Solvable, result.Outcome);
            Assert.AreEqual(SessionState.Won, Replay(level, result).State);
        }

        [Test]
        public void FourInTheWay_IsSolvable_TheyAllFitInTheWaitingSeats()
        {
            var level = TestLevels.Make("RBB", "B", "B", "B", "B", "R", "R", "R", "B", "B");

            var result = LevelSolver.Solve(level);

            Assert.AreEqual(SolveOutcome.Solvable, result.Outcome);
            Assert.AreEqual(SessionState.Won, Replay(level, result).State);
        }

        [Test]
        public void FiveInTheWay_IsUnsolvable_TheFifthTakesTheLastSeatBesideTheBus()
        {
            var level = TestLevels.Make("RBB", "B", "B", "B", "B", "B", "R", "R", "R", "B");

            var result = LevelSolver.Solve(level);

            Assert.AreEqual(SolveOutcome.Unsolvable, result.Outcome);
            Assert.AreEqual(0, result.Moves.Count);
        }

        [Test]
        public void TwoColumns_AreUnsolvable_HoweverTheTapsAreOrdered()
        {
            var level = TestLevels.Make("RBGG", "GB", "BR", "R#", "GG", ".G", "GB", "GR");

            var result = LevelSolver.Solve(level);

            Assert.AreEqual(SolveOutcome.Unsolvable, result.Outcome);
        }

        [Test]
        public void Burrows_AreEmptiedToo()
        {
            var level = TestLevels.WithBurrows("RGB", new[] { "BRG", "GB" }, "RG.B", ">...", "R..<");

            var result = LevelSolver.Solve(level);

            Assert.AreEqual(SolveOutcome.Solvable, result.Outcome);
            Assert.AreEqual(9, result.Moves.Count(LevelSession.IsTap));
            Assert.AreEqual(SessionState.Won, Replay(level, result).State);
        }

        [Test]
        public void HalfPlayedGame_IsSolvedFromWhereItStands()
        {
            var level = TestLevels.Make("RBG", ".R.B.", "GRBG.", ".RBG.");
            var played = new LevelSession(level);
            played.Start();
            played.Tap(new GridPos(0, 3));

            var result = LevelSolver.Solve(played);

            Assert.AreEqual(SolveOutcome.Solvable, result.Outcome);
            Assert.AreEqual(new GridPos(0, 3), result.Moves[0]);
            Assert.AreEqual(SessionState.Won, Replay(level, result).State);
            Assert.AreEqual(1, played.Moves.Count);
        }

        [Test]
        public void TinyBudget_IsTooBig()
        {
            var level = TestLevels.Make("RBG", ".R.B.", "GRBG.", ".RBG.");

            var result = LevelSolver.Solve(level, 2);

            Assert.AreEqual(SolveOutcome.TooBig, result.Outcome);
            Assert.AreEqual(0, result.Moves.Count);
            Assert.AreEqual(2, result.StatesVisited);
        }

        [Test]
        public void ShippedLevels_CanAllBeFinished_WithoutHurryingBeforeTheNextBus()
        {
            string[] catalogs = UnityEditor.AssetDatabase.FindAssets("t:LevelCatalog");
            Assert.AreEqual(1, catalogs.Length, "Expected exactly one LevelCatalog asset.");
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelCatalog>(UnityEditor.AssetDatabase.GUIDToAssetPath(catalogs[0]));

            foreach (TextAsset file in catalog.Levels)
            {
                Assert.IsNotNull(file, "The level catalog has an empty entry.");
                bool ok = CatalogLevelProvider.TryParse(file.name, file.text, out Level level, out var errors);
                Assert.IsTrue(ok, $"{file.name}: {string.Join(" ", errors)}");

                var result = LevelSolver.Solve(level);

                Assert.AreEqual(SolveOutcome.Solvable, result.Outcome, $"{file.name} cannot be finished.");
                Assert.AreEqual(SessionState.Won, Replay(level, result, onlyAtTheStop: true).State, $"{file.name}: the solver's moves do not win.");
            }
        }

        [Test]
        public void Clone_IsItsOwnSession()
        {
            var session = TestLevels.Playing("RB", "RRRBBB");
            session.Tap(new GridPos(0, 3));
            bool originalHeard = false;
            session.PassengerLeftBoard += (passenger, path, seat) => originalHeard = true;

            var clone = session.Clone();
            CollectionAssert.AreEqual(session.Moves, clone.Moves);
            clone.Tap(new GridPos(0, 0));
            clone.Tap(new GridPos(0, 1));
            clone.Tap(new GridPos(0, 2));
            clone.Tap(new GridPos(0, 4));

            Assert.IsFalse(originalHeard, "The clone must not raise the original's events.");
            Assert.IsNotNull(session.Board.PassengerAt(new GridPos(0, 0)));
            Assert.AreEqual(0, session.Buses.CurrentIndex);
            Assert.AreEqual(0, session.Buses.SeatsTaken);
            Assert.IsTrue(session.Buses.IsAtStop);
            Assert.AreEqual(1, session.Waiting.Occupied);
            Assert.AreEqual(1, session.Moves.Count);
            Assert.AreEqual(1, clone.Buses.CurrentIndex);
            Assert.AreEqual(2, clone.Waiting.Occupied);
            Assert.AreEqual(5, clone.Moves.Count);
        }

        private static LevelSession Replay(Level level, SolveResult result, bool onlyAtTheStop = false)
        {
            var session = TestLevels.Play(level);
            foreach (var move in result.Moves)
            {
                int bus = session.Buses.CurrentIndex;
                if (move == LevelSession.BusArrivedMark)
                {
                    Assert.IsFalse(session.Buses.IsAtStop, "A bus is let in while one is at the stop.");
                    session.BusArrived();
                }
                else
                {
                    Assert.IsTrue(session.Buses.IsAtStop || !onlyAtTheStop, $"{level.Id}: the tap on {move} has to come before the next bus.");
                    Assert.AreEqual(TapResult.Moved, session.Tap(move), $"The tap on {move} did nothing.");
                    session.WaitingSeatsFilled();
                }
                if (session.Buses.CurrentIndex != bus)
                {
                    session.BusBoarded();
                }
            }
            CollectionAssert.AreEqual(result.Moves, session.Moves);
            return session;
        }
    }
}

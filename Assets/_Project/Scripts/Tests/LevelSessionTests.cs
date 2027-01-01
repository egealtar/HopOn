using System.Collections.Generic;
using System.Linq;
using HopOn.Logic;
using NUnit.Framework;

namespace HopOn.Tests
{
    public sealed class LevelSessionTests
    {
        [Test]
        public void Tap_BeforePlay_IsIgnored()
        {
            var session = new LevelSession(TestLevels.Make("R", "RRR"));

            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 0)));
            Assert.IsNotNull(session.Board.PassengerAt(new GridPos(0, 0)));
        }

        [Test]
        public void Tap_OnAnEmptyCell_OrBesideTheBoard_IsIgnored()
        {
            var session = TestLevels.Playing("R", "RRR.");

            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 3)));
            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(-1, 9)));
        }

        [Test]
        public void Tap_MatchingTheBus_GetsOn()
        {
            var session = TestLevels.Playing("R", "RRR");

            TapRow(session, 0);

            Assert.IsNull(session.Board.PassengerAt(new GridPos(0, 0)));
            Assert.AreEqual(1, session.Buses.SeatsTaken);
            Assert.AreEqual(0, session.Waiting.Occupied);
        }

        [Test]
        public void Tap_OtherColour_TakesTheLeftmostWaitingSeat()
        {
            var session = TestLevels.Playing("RB", "RRRBBB");

            TapRow(session, 3);

            Assert.AreEqual(PassengerColor.Blue, session.Waiting.At(0).Color);
        }

        [Test]
        public void Tap_WalledIn_IsBlocked_UntilThoseInFrontHaveGone()
        {
            var session = TestLevels.Playing("R", "R", "R", "R");

            Assert.AreEqual(TapResult.Blocked, session.Tap(new GridPos(2, 0)));
            Assert.AreEqual(TapResult.Moved, session.Tap(new GridPos(0, 0)));
            Assert.AreEqual(TapResult.Moved, session.Tap(new GridPos(1, 0)));
            Assert.AreEqual(TapResult.Moved, session.Tap(new GridPos(2, 0)));
        }

        [Test]
        public void Path_GoesAroundObstaclesAndPassengers()
        {
            var session = TestLevels.Playing("R", ".#RR", ".#..", "...R");

            Assert.IsTrue(session.Board.TryFindPathToExit(new GridPos(2, 3), out var path));
            var expected = new List<GridPos>
            {
                new GridPos(2, 3), new GridPos(2, 2), new GridPos(2, 1), new GridPos(2, 0), new GridPos(1, 0), new GridPos(0, 0),
            };
            CollectionAssert.AreEqual(expected, path);
        }

        [Test]
        public void CellsWithWayOut_AreExactlyThoseWithAPath()
        {
            var session = TestLevels.Playing("RGB", "R#B.", "RGB.", "#GG#", "BR..");

            AssertCellsWithWayOut(session);
            session.Tap(new GridPos(0, 0));
            session.Tap(new GridPos(1, 0));
            AssertCellsWithWayOut(session);
        }

        [Test]
        public void FullBus_Leaves_AndTheNextBusTakesItsWaitingPassengers()
        {
            var session = TestLevels.Playing("RB", "BRRR", "BB..");

            TapRow(session, 0, 1, 2, 3);

            Assert.AreEqual(1, session.Buses.CurrentIndex);
            Assert.IsFalse(session.Buses.IsAtStop);
            Assert.AreEqual(1, session.Waiting.Occupied, "The blue waits until its bus is at the stop.");

            session.BusArrived();

            Assert.IsTrue(session.Buses.IsAtStop);
            Assert.AreEqual(1, session.Buses.SeatsTaken);
            Assert.AreEqual(0, session.Waiting.Occupied);
            Assert.AreEqual(SessionState.Playing, session.State);
        }

        [Test]
        public void WaitingPassengers_FillingTheNextBus_SendItAwayToo()
        {
            var session = TestLevels.Playing("RBG", "BBBGRRRGG");
            TapRow(session, 0, 1, 2, 3, 4, 5, 6);

            session.BusArrived();
            Assert.AreEqual(2, session.Buses.CurrentIndex, "The blue bus was full at once.");
            Assert.IsFalse(session.Buses.IsAtStop);

            session.BusArrived();
            Assert.AreEqual(1, session.Buses.SeatsTaken, "The green one takes the green who waited.");
            Assert.AreEqual(0, session.Waiting.Occupied);
        }

        [Test]
        public void OnlyThreeOfTheWaiting_GetOnABus_TheLastSeatFirst()
        {
            var session = TestLevels.Playing("RBGB", "BBBBRRRGGGBB");
            var boarded = new List<int>();
            session.PassengerLeftWaiting += (passenger, seat) => boarded.Add(passenger.Id);

            TapRow(session, 0, 1, 2, 3, 4, 5, 6);
            session.BusArrived();

            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, boarded);
            Assert.AreEqual(0, session.Waiting.At(0).Id, "The first keeps its seat.");
        }

        [Test]
        public void WaitingSeats_DoNotShift_AndTheNextPassengerFillsTheGap()
        {
            var session = TestLevels.Playing("GBR", "RBRGGG", "BBR...");
            TapRow(session, 0, 1, 2, 3, 4, 5);
            session.BusArrived();

            Assert.AreEqual(PassengerColor.Red, session.Waiting.At(0).Color);
            Assert.IsNull(session.Waiting.At(1));
            Assert.AreEqual(PassengerColor.Red, session.Waiting.At(2).Color);

            session.Tap(new GridPos(1, 2));
            Assert.AreEqual(PassengerColor.Red, session.Waiting.At(1).Color);
        }

        [Test]
        public void LastBusLeaving_WinsTheLevel()
        {
            var session = TestLevels.Playing("RB", "BBBRRR");

            TapRow(session, 0, 1, 2, 3, 4, 5);
            Assert.AreEqual(SessionState.Playing, session.State);

            session.BusArrived();

            Assert.AreEqual(SessionState.Won, session.State);
            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 0)));
        }

        [Test]
        public void TapWhileBusesChange_GoesToAWaitingSeat_EvenForTheComingBusColour()
        {
            var session = TestLevels.Playing("RB", "RRRBBB");
            TapRow(session, 0, 1, 2);

            TapRow(session, 3);

            Assert.AreEqual(PassengerColor.Blue, session.Waiting.At(0).Color, "No bus is at the stop: it waits.");
            Assert.AreEqual(0, session.Buses.SeatsTaken);

            session.BusArrived();
            TapRow(session, 4);

            Assert.AreEqual(2, session.Buses.SeatsTaken);
            Assert.AreEqual(0, session.Waiting.Occupied);
        }

        [Test]
        public void BusArrived_WithNoBusOnItsWay_ChangesNothing()
        {
            var session = TestLevels.Playing("RB", "RRRBBB");
            TapRow(session, 0);

            session.BusArrived();

            Assert.AreEqual(0, session.Buses.CurrentIndex);
            Assert.AreEqual(1, session.Buses.SeatsTaken);
            Assert.AreEqual(1, session.Moves.Count, "Nothing to save.");
        }

        [Test]
        public void WaitingSeatsFillingWhileBusesChange_WaitForTheComingBus_WhichFreesThem()
        {
            var session = TestLevels.Playing("RBG", "RRRBBBGGG");
            TapRow(session, 0, 1, 2);
            session.BusBoarded();
            TapRow(session, 3, 4, 5, 6, 7);
            Assert.IsTrue(session.Waiting.IsFull);
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State, "The coming bus may still free seats.");

            session.BusArrived();

            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreEqual(2, session.Waiting.Occupied);
            session.BusArrived();
            TapRow(session, 8);

            Assert.AreEqual(SessionState.Won, session.State);
        }

        [Test]
        public void WaitingSeatsFullWhenTheComingBusTakesNobody_LosesWithNoSeats()
        {
            var session = TestLevels.Playing("RGBY", "RRRBBBYYYGGG");
            TapRow(session, 0, 1, 2);
            session.BusBoarded();
            TapRow(session, 3, 4, 5, 6, 7);
            Assert.AreEqual(SessionState.Playing, session.State);

            session.BusArrived();

            Assert.AreEqual(SessionState.Lost, session.State);
            Assert.AreEqual(LoseReason.NoSeats, session.LoseReason);
        }

        [Test]
        public void TapWhileBusesChange_WithEveryWaitingSeatTaken_IsHeldBack()
        {
            var session = TestLevels.Playing("RBG", "RRRBBBGGG");
            TapRow(session, 0, 1, 2);
            session.BusBoarded();
            TapRow(session, 3, 4, 5, 6, 7);

            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 8)), "Nowhere to go until the bus pulls in.");
            Assert.IsNotNull(session.Board.PassengerAt(new GridPos(0, 8)));
            Assert.AreEqual(0, session.Queue.Count);
        }

        [Test]
        public void RidersOnTheirWay_HoldBackTheTapForTheLastWaitingSeat_UntilTheyAreIn()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            TapRow(session, 0, 1, 2, 6, 7, 8);

            Assert.AreEqual(TapResult.Moved, session.Tap(new GridPos(0, 3)), "Not the last seat: it goes.");
            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 4)), "The last seat waits for the reds.");
            Assert.IsNotNull(session.Board.PassengerAt(new GridPos(0, 4)));

            session.BusBoarded();

            Assert.AreEqual(TapResult.Moved, session.Tap(new GridPos(0, 4)));
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State, "The coming blue bus decides.");
        }

        [Test]
        public void PassengerWithNowhereToGo_WaitsOffTheBoard_AndTakesTheSeatTheNextBusFrees_WithoutLosing()
        {
            var session = TestLevels.Playing("RBGY", "RRGGYBYRGBBY");
            TapRow(session, 0, 1, 2, 3, 4, 5, 6, 7);

            Assert.AreEqual(TapResult.Moved, session.Tap(new GridPos(0, 8)), "A green with nowhere to go sets off.");
            Assert.IsNull(session.Board.PassengerAt(new GridPos(0, 8)));
            Assert.AreEqual(1, session.Queue.Count);

            session.BusBoarded();
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State);

            session.BusArrived();

            Assert.AreEqual(0, session.Queue.Count);
            Assert.AreEqual(PassengerColor.Green, session.Waiting.At(3).Color);
            Assert.IsTrue(session.Waiting.IsFull);
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State, "Seats filled by the line moving up decide nothing.");

            TapRow(session, 9, 10);
            session.BusBoarded();
            session.BusArrived();
            session.BusArrived();
            TapRow(session, 11);

            Assert.AreEqual(SessionState.Won, session.State);
        }

        [Test]
        public void PassengerInTheLine_GetsStraightOnABusOfItsColour()
        {
            var session = TestLevels.Playing("RBGY", "RRGGGYYRBBBY");
            TapRow(session, 0, 1, 2, 3, 4, 5, 6, 7, 8);
            Assert.AreEqual(1, session.Queue.Count);
            Seat? seat = null;
            session.PassengerLeftQueue += (passenger, given) => seat = given;

            session.BusBoarded();
            session.BusArrived();

            Assert.AreEqual(0, session.Queue.Count);
            Assert.IsTrue(seat.HasValue && seat.Value.OnBus);
            Assert.AreEqual(SessionState.Playing, session.State, "The bus took somebody, though every seat is still taken.");
        }

        [Test]
        public void TheLineOffTheBoard_HoldsAtMostItsLength()
        {
            var session = TestLevels.Playing("RBBB", "BBBBBBBBBRRR");
            TapRow(session, 0, 1, 2, 3, 4);
            TapRow(session, Enumerable.Range(5, LevelSession.QueueLength).ToArray());

            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 5 + LevelSession.QueueLength)));
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Lost, session.State, "The red bus at the stop takes none of them.");
        }

        [Test]
        public void LastWaitingSeatSatIn_LosesWithNoSeats()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            TapRow(session, 0, 1, 2, 3, 4);
            Assert.AreEqual(SessionState.Playing, session.State, "Not before the last one sits down on screen.");

            session.WaitingSeatsFilled();

            Assert.AreEqual(SessionState.Lost, session.State);
            Assert.AreEqual(LoseReason.NoSeats, session.LoseReason);
            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 6)));
        }

        [Test]
        public void WaitingSeatsTaken_PassengersForTheBusAtTheStop_FillItBeforeTheSeatsAreSatIn_AndPlayGoesOn()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            TapRow(session, 0, 1, 2, 3, 4);

            TapRow(session, 6, 7, 8);
            Assert.IsFalse(session.Buses.IsAtStop);
            session.BusBoarded();
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State, "The coming blue bus decides.");

            session.BusArrived();
            session.BusArrived();
            TapRow(session, 5);

            Assert.AreEqual(SessionState.Won, session.State);
        }

        [Test]
        public void WaitingSeatsTaken_RiderForTheBusAtTheStop_ArrivingAfterTheLastSeatIsSatIn_Loses()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            TapRow(session, 6, 7, 0, 1, 2, 3, 4, 8);

            session.WaitingSeatsFilled();

            Assert.AreEqual(SessionState.Lost, session.State);
            Assert.AreEqual(LoseReason.NoSeats, session.LoseReason);
        }

        [Test]
        public void WaitingSeatsFillingAfterTheBusFilledNormally_StillWaitForTheComingBus()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            TapRow(session, 6, 7, 8);
            session.BusBoarded();
            TapRow(session, 0, 1, 2, 3, 4);

            session.WaitingSeatsFilled();

            Assert.AreEqual(SessionState.Playing, session.State);
        }

        [Test]
        public void WaitingSeatsTaken_BusAtTheStopNotFilledInTime_LosesWhenTheSeatsAreSatIn()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            TapRow(session, 0, 1, 2, 3, 4, 6);

            session.WaitingSeatsFilled();

            Assert.AreEqual(SessionState.Lost, session.State);
            Assert.AreEqual(LoseReason.NoSeats, session.LoseReason);
        }

        [Test]
        public void WaitingSeatsTaken_PassengerWithNowhereToGo_WaitsOffTheBoard_AndTheSeatsSatInStillLose()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            TapRow(session, 0, 1, 2, 3, 4);

            TapRow(session, 5);
            Assert.IsNull(session.Board.PassengerAt(new GridPos(0, 5)));
            Assert.AreEqual(1, session.Queue.Count);
            TapRow(session, 6);
            Assert.AreEqual(1, session.Buses.SeatsTaken);
            session.WaitingSeatsFilled();

            Assert.AreEqual(SessionState.Lost, session.State, "The bus did not fill in time.");
        }

        [Test]
        public void Tick_BeforePlay_DoesNothing()
        {
            var session = new LevelSession(TestLevels.MakeTimed(10f, "R", "RRR"));

            session.Tick(5f);

            Assert.AreEqual(10f, session.RemainingSeconds);
        }

        [Test]
        public void Tick_PastTheLimit_LosesWithTimeUp()
        {
            var session = TestLevels.Play(TestLevels.MakeTimed(10f, "R", "RRR"));

            session.Tick(4f);
            Assert.AreEqual(6f, session.RemainingSeconds, 0.001f);
            session.Tick(6.5f);

            Assert.AreEqual(SessionState.Lost, session.State);
            Assert.AreEqual(LoseReason.TimeUp, session.LoseReason);
            Assert.AreEqual(0f, session.RemainingSeconds);
            Assert.AreEqual(TapResult.Ignored, session.Tap(new GridPos(0, 0)));
        }

        [Test]
        public void Tick_AfterAWinInTheLastMoment_DoesNotLose()
        {
            var session = TestLevels.Play(TestLevels.MakeTimed(10f, "R", "RRR"));
            session.Tick(9.9f);
            TapRow(session, 0, 1, 2);

            session.Tick(5f);

            Assert.AreEqual(SessionState.Won, session.State);
        }

        [Test]
        public void TimeIsShort_InTheLastTenSeconds_WhileTheLevelIsPlayed()
        {
            var session = TestLevels.Playing("R", "RRR");

            session.Tick(session.RemainingSeconds - 10.5f);
            Assert.IsFalse(session.IsTimeShort, "10.5 seconds left");
            session.Tick(1f);
            Assert.IsTrue(session.IsTimeShort, "9.5 seconds left");
            session.Tick(10f);
            Assert.IsFalse(session.IsTimeShort, "lost");
            session.Continue();
            Assert.IsFalse(session.IsTimeShort, "30 seconds more");
        }

        [TestCase(0f, 3)]
        [TestCase(5f, 3)]
        [TestCase(5.1f, 2)]
        [TestCase(7.5f, 2)]
        [TestCase(7.6f, 1)]
        public void Stars_FallWithTheClock(float seconds, int stars)
        {
            var session = TestLevels.Play(TestLevels.MakeTimed(10f, "R", "RRR"));

            session.Tick(seconds);

            Assert.AreEqual(stars, session.Stars);
        }

        [Test]
        public void SecondChance_AfterNoSeats_IsOneMoreSeat_AndOnlyOnce()
        {
            var session = TestLevels.Playing("RBB", "BBBBBBRRR");
            Assert.IsFalse(session.CanContinue);
            LoseWithNoSeats(session);
            Assert.IsTrue(session.CanContinue);

            session.Continue();

            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreEqual(Level.WaitingSeats + 1, session.Waiting.SeatCount);
            Assert.AreEqual(1, session.Stars);
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State, "One seat is free.");

            TapRow(session, 5);
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Lost, session.State);
            Assert.IsFalse(session.CanContinue);
            session.Continue();
            Assert.AreEqual(SessionState.Lost, session.State);
        }

        [Test]
        public void SecondChance_GivesTheNewSeatToTheFirstInTheLine_AndThatIsNoLoss()
        {
            var session = TestLevels.Playing("RBBB", "BBBBBBBBBRRR");
            TapRow(session, 0, 1, 2, 3, 4, 5, 6);
            session.WaitingSeatsFilled();

            session.Continue();

            Assert.AreEqual(5, session.Waiting.At(Level.WaitingSeats).Id);
            Assert.AreEqual(1, session.Queue.Count);
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State);
            TapRow(session, 9, 10, 11);
            session.BusArrived();
            Assert.AreEqual(4, session.Waiting.Occupied, "Three got on, and the last of the line has sat down.");
        }

        [Test]
        public void EverySeatAndTheLineTaken_AndNobodyFits_IsLost_OnceEverybodyStands()
        {
            var session = TestLevels.Playing("RBBBB", "BBBBBBBBB", "BBB######", "RRR######");
            TapRow(session, 3, 4, 5, 6, 7, 8);
            session.WaitingSeatsFilled();
            session.Continue();
            Assert.IsTrue(session.Waiting.IsFull, "The first in the line took the new seat.");

            TapRow(session, 0, 1);
            session.EverybodyStands();
            Assert.AreEqual(SessionState.Playing, session.State, "There is room for one more in the line.");

            TapRow(session, 2);
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Playing, session.State);
            session.EverybodyStands();
            Assert.AreEqual(SessionState.Lost, session.State);
            Assert.AreEqual(LoseReason.NoSeats, session.LoseReason);
        }

        [Test]
        public void EverySeatAndTheLineTaken_ButSomeoneFits_GoesOn()
        {
            var session = TestLevels.Playing("RBBB", "BBBBBBBBBRRR");
            TapRow(session, 0, 1, 2, 3, 4, 5);
            session.WaitingSeatsFilled();
            session.Continue();
            TapRow(session, 6, 7, 8);
            Assert.AreEqual(LevelSession.QueueLength, session.Queue.Count);

            session.EverybodyStands();

            Assert.AreEqual(SessionState.Playing, session.State);
        }

        [Test]
        public void SecondChance_AfterTimeUp_IsMoreTime()
        {
            var session = TestLevels.Play(TestLevels.MakeTimed(60f, "R", "RRR"));
            session.Tick(60f);

            session.Continue();

            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreEqual(LevelSession.ExtraSeconds, session.RemainingSeconds);
            Assert.AreEqual(Level.WaitingSeats, session.Waiting.SeatCount);
            Assert.AreEqual(1, session.Stars);
            session.Tick(LevelSession.ExtraSeconds);
            Assert.IsFalse(session.CanContinue);
        }

        [Test]
        public void Box_IsOnlyForTheEyes()
        {
            var session = TestLevels.Playing("R", "Rr", "#r");

            Assert.IsFalse(session.Board.PassengerAt(new GridPos(0, 0)).InBox);
            Assert.IsTrue(session.Board.PassengerAt(new GridPos(0, 1)).InBox);
            Assert.AreEqual(PassengerColor.Red, session.Board.PassengerAt(new GridPos(1, 1)).Color);
            TapRow(session, 0, 1);
            session.Tap(new GridPos(1, 1));
            Assert.AreEqual(SessionState.Won, session.State);
        }

        [Test]
        public void Burrow_LetsTheNextOneOut_WheneverTheCellInFrontIsEmpty()
        {
            var session = TestLevels.Play(TestLevels.WithBurrows("RB", new[] { "BRB" }, "R.B", ".R<"));
            var door = new GridPos(1, 1);
            var cameOut = new List<PassengerColor>();
            session.PassengerCameOut += (passenger, burrow) => cameOut.Add(passenger.Color);

            Assert.AreEqual(3, session.Board.InBurrow(0).Count, "Somebody stands in front of it.");
            session.Tap(door);
            Assert.AreEqual(PassengerColor.Blue, session.Board.PassengerAt(door).Color);
            session.Tap(door);
            Assert.AreEqual(PassengerColor.Red, session.Board.PassengerAt(door).Color);
            session.Tap(door);
            session.Tap(door);

            CollectionAssert.AreEqual(new[] { PassengerColor.Blue, PassengerColor.Red, PassengerColor.Blue }, cameOut);
            Assert.AreEqual(0, session.Board.InBurrow(0).Count);
            Assert.IsNull(session.Board.PassengerAt(door));
        }

        [Test]
        public void Burrow_BesideAnEmptyCell_HasLetTheFirstOneOutAlready()
        {
            var session = TestLevels.Play(TestLevels.WithBurrows("R", new[] { "RRR" }, ".", "^"));

            Assert.IsNotNull(session.Board.PassengerAt(new GridPos(0, 0)));
            Assert.AreEqual(2, session.Board.InBurrow(0).Count);
            TapRow(session, 0, 0, 0);
            Assert.AreEqual(SessionState.Won, session.State);
        }

        [Test]
        public void Resume_ReplaysTheSavedTaps_ToTheSameState()
        {
            var level = TestLevels.WithBurrows("GBRB", new[] { "BGB" }, "RBRGG.", "BB..v.", ".B..R.");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1);
            Assert.AreEqual(TapResult.Blocked, played.Tap(new GridPos(2, 1)));
            Assert.AreEqual(TapResult.Moved, played.Tap(new GridPos(2, 4)));
            TapRow(played, 3);
            Assert.AreEqual(4, played.Moves.Count);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));

            Assert.AreEqual(SessionState.Ready, resumed.State);
            Assert.AreEqual(30f, resumed.RemainingSeconds);
            AssertSame(played, resumed);
        }

        [Test]
        public void Resume_ReplaysBusArrivals_ToTheSameState()
        {
            var level = TestLevels.Make("RB", "BRRR", "BB..");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3);
            played.Tap(new GridPos(1, 0));
            played.BusArrived();
            Assert.AreEqual(6, played.Moves.Count);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));

            AssertSame(played, resumed);
        }

        [Test]
        public void Resume_ReplaysTheTapThatHadToWaitForTheRiders()
        {
            var level = TestLevels.Make("RBB", "BBBBBBRRR");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3, 6, 7, 8);
            played.BusBoarded();
            TapRow(played, 4);
            played.BusArrived();

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));

            AssertSame(played, resumed, "the blue bus filled up at once and the next one has pulled in", arrivals: 1);
        }

        [Test]
        public void Resume_SavedWhileBusesChange_StartsWithTheBusAtTheStop()
        {
            var level = TestLevels.Make("RB", "BRRR", "BB..");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));

            Assert.IsTrue(resumed.Buses.IsAtStop, "The resumed level shows the bus at the stop.");
            Assert.AreEqual(1, resumed.Buses.SeatsTaken);
            Assert.AreEqual(0, resumed.Waiting.Occupied);
        }

        [Test]
        public void Resume_SavedWithEveryWaitingSeatTaken_LosesOnPlay()
        {
            var level = TestLevels.Make("RBB", "BBBBBBRRR");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3, 4);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));
            Assert.AreEqual(SessionState.Ready, resumed.State);
            resumed.Start();

            Assert.AreEqual(SessionState.Lost, resumed.State);
            Assert.AreEqual(LoseReason.NoSeats, resumed.LoseReason);
        }

        [Test]
        public void Resume_SavedWhileBusesChange_WithEveryWaitingSeatTaken_AndTheComingBusTakingNobody_LosesOnPlay()
        {
            var level = TestLevels.Make("RGBY", "RRRBBBYYYGGG");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2);
            played.BusBoarded();
            TapRow(played, 3, 4, 5, 6, 7);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));
            Assert.AreEqual(SessionState.Ready, resumed.State, "Nothing is decided before Play.");
            resumed.Start();

            Assert.AreEqual(SessionState.Lost, resumed.State);
        }

        [Test]
        public void Resume_WhereTheArrivingBusFillsAndLeaves_PullsInTheNextOne()
        {
            var level = TestLevels.Make("RBB", "BBBRRRBBB");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3, 4, 5);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));

            Assert.AreEqual(2, resumed.Buses.CurrentIndex, "The first blue bus took the waiting three and left.");
            Assert.IsTrue(resumed.Buses.IsAtStop);
            resumed.Start();
            TapRow(resumed, 6);
            Assert.AreEqual(1, resumed.Buses.SeatsTaken);
        }

        [Test]
        public void Resume_WhereTheLastBusFillsAndLeaves_WinsOnPlay()
        {
            var level = TestLevels.Make("RB", "BBBRRR");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3, 4, 5);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));
            Assert.AreEqual(SessionState.Ready, resumed.State, "Nothing is decided before Play.");
            resumed.Start();

            Assert.AreEqual(SessionState.Won, resumed.State);
        }

        [Test]
        public void Resume_SavedWithSomeoneInTheLine_SeatsItWhenTheNextBusFreesASeat()
        {
            var level = TestLevels.Make("RBGY", "RRGGYBYRGBBY");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3, 4, 5, 6, 7, 8);
            Assert.AreEqual(1, played.Queue.Count);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));

            Assert.AreEqual(0, resumed.Queue.Count, "The blue bus pulled in and freed a seat for it.");
            Assert.AreEqual(PassengerColor.Green, resumed.Waiting.At(3).Color);
            resumed.Start();
            Assert.AreEqual(SessionState.Playing, resumed.State);
        }

        [Test]
        public void Resume_AfterASecondChance_KeepsTheExtraSeat_AndGivesNoOther()
        {
            var level = TestLevels.Make("RBBB", "BBBBBBBBBRRR");
            var played = TestLevels.Play(level);
            TapRow(played, 0, 1, 2, 3, 4, 5, 6);
            played.WaitingSeatsFilled();
            played.Continue();

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 30f, out var resumed));

            AssertSame(played, resumed);
            resumed.Start();
            Assert.AreEqual(SessionState.Playing, resumed.State);
            Assert.AreEqual(1, resumed.Stars);
            resumed.Tick(30f);
            Assert.IsFalse(resumed.CanContinue);
        }

        [Test]
        public void Resume_AfterMoreTime_GivesNoOtherHelp()
        {
            var level = TestLevels.Make("R", "RRR");
            var played = TestLevels.Play(level);
            played.Tick(60f);
            played.Continue();
            TapRow(played, 0);

            Assert.IsTrue(LevelSession.TryResume(level, played.Moves, 12f, out var resumed));

            AssertSame(played, resumed);
            Assert.AreEqual(12f, resumed.RemainingSeconds);
            resumed.Start();
            resumed.Tick(12f);
            Assert.IsFalse(resumed.CanContinue);
        }

        [Test]
        public void Resume_WithMovesThatDoNotFit_StartsOver()
        {
            var level = TestLevels.Make("R", "R", "R", "R");

            Assert.IsFalse(LevelSession.TryResume(level, new[] { new GridPos(2, 0) }, 30f, out _));
            Assert.IsFalse(LevelSession.TryResume(level, new[] { new GridPos(-9, 0) }, 30f, out _));
            Assert.IsFalse(LevelSession.TryResume(level, new[] { LevelSession.BusArrivedMark }, 30f, out _));
            Assert.IsFalse(LevelSession.TryResume(level, new[] { LevelSession.ExtraSeatMark, LevelSession.ExtraSeatMark }, 30f, out _));
        }

        [Test]
        public void Resume_WithABrokenSave_StartsOver([Values(0f, -1f, 61f, float.NaN)] float seconds)
        {
            var level = TestLevels.Make("R", "RRR");

            Assert.IsFalse(LevelSession.TryResume(level, new GridPos[0], seconds, out _));
            Assert.IsFalse(LevelSession.TryResume(level, null, 30f, out _));
        }

        private static void TapRow(LevelSession session, params int[] cols)
        {
            foreach (int col in cols)
            {
                Assert.AreEqual(TapResult.Moved, session.Tap(new GridPos(0, col)), $"the tap on column {col}");
            }
        }

        private static void LoseWithNoSeats(LevelSession session)
        {
            TapRow(session, 0, 1, 2, 3, 4);
            session.WaitingSeatsFilled();
            Assert.AreEqual(SessionState.Lost, session.State);
        }

        private static void AssertCellsWithWayOut(LevelSession session)
        {
            var open = session.Level.AllPositions().Where(cell => session.Board.TryFindPathToExit(cell, out _));
            CollectionAssert.AreEquivalent(open, session.Board.CellsWithWayOut());
        }

        private static void AssertSame(LevelSession expected, LevelSession actual, string why = "", int arrivals = 0)
        {
            for (int i = 0; i < arrivals; i++)
            {
                expected.BusArrived();
            }
            CollectionAssert.AreEqual(expected.Moves, actual.Moves, why);
            Assert.AreEqual(expected.Help, actual.Help);
            Assert.AreEqual(expected.Buses.CurrentIndex, actual.Buses.CurrentIndex, why);
            Assert.AreEqual(expected.Buses.SeatsTaken, actual.Buses.SeatsTaken);
            Assert.AreEqual(expected.Buses.IsAtStop, actual.Buses.IsAtStop);
            CollectionAssert.AreEqual(expected.Queue.Select(passenger => passenger.Id), actual.Queue.Select(passenger => passenger.Id));
            Assert.AreEqual(expected.Waiting.SeatCount, actual.Waiting.SeatCount);
            for (int seat = 0; seat < expected.Waiting.SeatCount; seat++)
            {
                Assert.AreEqual(expected.Waiting.At(seat)?.Id, actual.Waiting.At(seat)?.Id, $"waiting seat {seat}");
            }
            foreach (var cell in expected.Level.AllPositions())
            {
                Assert.AreEqual(expected.Board.PassengerAt(cell)?.Id, actual.Board.PassengerAt(cell)?.Id, $"cell {cell}");
            }
            for (int burrow = 0; burrow < expected.Level.Burrows.Count; burrow++)
            {
                Assert.AreEqual(expected.Board.InBurrow(burrow).Count, actual.Board.InBurrow(burrow).Count, $"burrow {burrow}");
            }
        }
    }
}

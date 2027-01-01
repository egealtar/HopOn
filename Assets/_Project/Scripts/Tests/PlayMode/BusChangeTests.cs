using System.Collections;
using System.Linq;
using HopOn.Flow;
using HopOn.Logic;
using HopOn.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HopOn.PlayTests
{
    /// <summary>Cases that depend on the timing of the view: waiting for the next bus, the last place, the spots beside the board.</summary>
    public sealed class BusChangeTests : SceneTest
    {
        [UnityTest]
        public IEnumerator NobodyGetsOn_UntilTheNextBusIsAtTheStop()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RB", "RRRBBB");
            TapRow(0, 0, 1, 2, 3, 4);
            Assert.AreEqual(2, Session.Waiting.Occupied, "The blue ones wait.");

            while (View.BusesGone == 0 || !View.Bus(1).IsAtStop)
            {
                Assert.AreEqual(0, Session.Buses.SeatsTaken, "a seat in a bus that is not there yet");
                yield return Frame();
            }
            Assert.AreEqual(2, Session.Buses.SeatsTaken);
            yield return Until(() => !View.IsBusy, "the blue ones are in");
            TapRow(0, 5);
            yield return Until(() => Flow.State == GameState.Won, "the level is won");
        }

        [UnityTest]
        public IEnumerator RaceForTheLastPlace_TheBusIsFullFirst_AndPlayGoesOn()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBB", "BBBB#RR", "R....#.", ".......", "BB.....");
            TapRow(0, 0, 1, 2, 3, 5, 6);
            yield return Until(() => !View.IsBusy, "four places are taken");

            TapRow(3, 0);
            TapRow(1, 0);
            Assert.IsTrue(Session.Waiting.IsFull);
            yield return Until(() => Session.Waiting.Occupied == 2, "the next bus pulls in and takes three");
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator RaceForTheLastPlace_TheRiderIsLate_StandsStill_AndGoesOnWithASecondChance()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBB", "BBBB#RR", "B....#.", ".......", "BR.....");
            Passenger late = Session.Board.PassengerAt(new GridPos(3, 1));
            TapRow(0, 0, 1, 2, 3, 5, 6);
            yield return Until(() => !View.IsBusy, "four places are taken");

            Passenger last = Session.Board.PassengerAt(new GridPos(1, 0));
            TapRow(1, 0);
            yield return Until(() => View.ViewOf(last).transform.position.z > BoardLayout.LineZ - 0.5f, "the last place is almost taken");
            TapRow(3, 1);
            Assert.AreEqual(1, Session.Buses.CurrentIndex, "By the rules the bus is full.");
            yield return Until(() => Session.State != SessionState.Playing, "the race is over");
            Assert.AreEqual(LoseReason.NoSeats, Session.LoseReason);
            Vector3 place = View.ViewOf(late).transform.position;
            Assert.IsFalse(View.ViewOf(late).IsPastTheLine);

            yield return Until(() => ButtonOnTop("ContinueButton") != null, "the lose card");
            Assert.AreEqual(place, View.ViewOf(late).transform.position, "The late rider stands still.");
            Assert.AreEqual(0, View.BusesGone);
            yield return Tap("ContinueButton");
            yield return Until(() => View.BusesGone == 1 && View.Bus(1).IsAtStop, "the late rider gets on and the next bus comes");
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator NoPlaceFree_TheNextOnesStandBesideTheBoard_AndMoveUpWithTheNextBus()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBGBG", "RRRBBBG", ".......", "......G", "BBGGBGG");
            TapRow(0, 0, 1, 3, 4, 5, 6);
            yield return Until(() => !View.IsBusy, "four places are taken");

            TapRow(3, 3, 4, 2);
            Assert.IsTrue(Session.Waiting.IsFull);
            Passenger[] line = Session.Queue.ToArray();
            Assert.AreEqual(2, line.Length, "one place for three friends");
            TapRow(0, 2);
            yield return Until(() => line.All(friend => View.ViewOf(friend).IsInLine), "they stand beside the board");
            Assert.AreEqual(2, Session.Queue.Count);

            yield return Until(() => Session.Queue.Count == 0, "the next bus makes room for them");
            yield return Until(() => line.All(friend => View.ViewOf(friend).IsWaiting), "they take their places");
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator EveryPlaceTaken_DuringABusChange_TapsDoNothing()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBGB", "RRRBBGG", "...BB.G", "...BB..");
            TapRow(0, 0, 1, 2);
            yield return Until(() => View.BusesGone == 1, "the first bus drives off");
            TapRow(0, 3, 4, 5, 6);
            TapRow(1, 3);
            Assert.IsTrue(Session.Waiting.IsFull);

            Animator friend = View.ViewOf(Session.Board.PassengerAt(new GridPos(1, 4))).GetComponentInChildren<Animator>();
            TapRow(1, 4);
            Assert.IsNotNull(Session.Board.PassengerAt(new GridPos(1, 4)));
            yield return Frame();
            Assert.IsFalse(friend.GetNextAnimatorStateInfo(0).IsName("No") || friend.GetCurrentAnimatorStateInfo(0).IsName("No"), "a dead tap shakes no head");
            yield return WinTheLevel();
        }

        [UnityTest]
        public IEnumerator LastPlace_IsHeldBack_WhileTheRidersOfTheFullBusAreStillWalking()
        {
            yield return StartApp();
            yield return PlayOwnLevel("RBB", "BBBB#RR", "BB...#.", ".......", ".R.....");
            TapRow(0, 0, 1, 2, 3, 5, 6);
            TapRow(3, 1);
            TapRow(1, 0);
            Assert.IsNotNull(Session.Board.PassengerAt(new GridPos(1, 0)), "The last place is not given yet.");

            PassengerView[] riders = View.GetComponentsInChildren<PassengerView>().Where(friend => friend.BusIndex == 0).ToArray();
            Assert.AreEqual(3, riders.Length);
            yield return Until(() => riders.All(rider => rider.IsPastTheLine), "the riders are in");
            yield return Frame();
            TapRow(1, 0);
            Assert.IsNull(Session.Board.PassengerAt(new GridPos(1, 0)), "Now it is.");
            yield return WinTheLevel();
        }

        private void TapRow(int row, params int[] cols)
        {
            foreach (int col in cols)
            {
                TapCell(new GridPos(row, col));
            }
        }
    }
}

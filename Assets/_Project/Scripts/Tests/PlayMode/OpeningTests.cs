using System.Collections;
using System.Linq;
using HopOn.Flow;
using HopOn.Logic;
using HopOn.UI;
using HopOn.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HopOn.PlayTests
{
    public sealed class OpeningTests : SceneTest
    {
        private const int FriendCount = 6;
        private const float SeatTolerance = 0.001f;

        private static readonly (int level, PassengerColor firstBus)[] OneLevelPerColor =
        {
            (1, PassengerColor.Orange), (5, PassengerColor.Yellow), (6, PassengerColor.Red),
            (8, PassengerColor.Purple), (13, PassengerColor.Green), (14, PassengerColor.Blue),
        };

        private Vector3[] _seats;

        [UnityTest]
        public IEnumerator LevelButton_TakesATapWithinTwoSeconds()
        {
            WriteSave(null);
            yield return OpenApp();
            float opened = Time.time;
            yield return Until(() => ButtonOnTop("PlayButton") != null, "the Level button can be pressed");
            float seconds = Time.time - opened;
            Debug.Log($"from the first frame to the Level button: {seconds:0.00} s");
            Assert.Less(seconds, 2f);
        }

        [UnityTest]
        public IEnumerator Friends_WaitOnBothSidewalks_AndEverySeatIsTaken([ValueSource(nameof(OneLevelPerColor))] (int level, PassengerColor firstBus) home)
        {
            yield return OpenAppAndLookAtTheSeats(SaveAtLevel(home.level));
            Assert.IsNotNull(Find<StartBus>().transform.Find($"HomeBus_{home.firstBus}(Clone)"), "the bus has another color");
            yield return Until(() => !Friends().Any(IsInTheBus), "everybody waits outside");
            Assert.AreEqual(FriendCount / 2, Friends().Count(friend => friend.position.x < Find<StartBus>().transform.position.x), "friends on the left sidewalk");

            yield return Until(() => Friends().All(IsInTheBus), "everybody has left the sidewalks");
            yield return Wait(1f);
            yield return TheBusIsFull();
        }

        [UnityTest]
        public IEnumerator LevelPressedInTheFirstFrameItCanBe_ChangesTheScreenBehindClosedDoors()
        {
            WriteSave(null);
            yield return OpenApp();
            yield return Tap("PlayButton");
            yield return TheLevelComesBehindClosedDoors();
        }

        [UnityTest]
        public IEnumerator LevelAskedForWhileTheDoorsStillOpen_ChangesTheScreenBehindClosedDoors()
        {
            WriteSave(null);
            yield return OpenApp();
            yield return Until(() => DoorGap() > 50f, "the doors open");
            Flow.OnPlayPressed();
            yield return TheLevelComesBehindClosedDoors();
        }

        [UnityTest]
        public IEnumerator LevelPressedWhileFriendsAreInTheAir_ThenHome_ShowsAFullBus()
        {
            yield return OpenAppAndLookAtTheSeats(null);
            yield return Tap("PlayButton");
            Assert.Less(SeatsTaken(), FriendCount, "the button came too late, everybody sits");
            yield return Until(() => Flow.State == GameState.Playing && !Flow.IsChangingScreen, "the level starts");
            yield return Tap("PauseButton");
            yield return Tap("HomeButton");
            yield return Until(() => ButtonOnTop("PlayButton") != null, "the start screen is back");
            yield return TheBusIsFull();
        }

        [UnityTest]
        public IEnumerator PopupOpenedWhileFriendsAreInTheAir_StopsNobody([Values("Levels", "Settings")] string button)
        {
            yield return OpenAppAndLookAtTheSeats(null);
            yield return Tap(button);
            Assert.Less(SeatsTaken(), FriendCount, "the button came too late, everybody sits");
            yield return Tap("CloseButton");
            yield return Until(() => ButtonOnTop("PlayButton") != null, "the popup is gone");
            yield return Wait(1f);
            yield return TheBusIsFull();
        }

        [UnityTest]
        public IEnumerator AppPutAwayDuringTheOpening_GoesOnWhereItWas([Values(5, 15, 25, 35, 45, 55)] int frames)
        {
            yield return OpenAppAndLookAtTheSeats(null);
            yield return Wait(frames / 30f);
            Flow.SendMessage("OnApplicationPause", true);
            float step = Time.captureDeltaTime;
            Time.captureDeltaTime = 5f;
            yield return Frame();
            Time.captureDeltaTime = step;
            Flow.SendMessage("OnApplicationPause", false);
            yield return Until(() => ButtonOnTop("PlayButton") != null, "the start screen is ready");
            yield return Wait(1f);
            Assert.AreEqual(GameState.Start, Flow.State);
            yield return TheBusIsFull();
        }

        // The passengers are still seated behind the closed doors.
        private IEnumerator OpenAppAndLookAtTheSeats(string save)
        {
            WriteSave(save);
            yield return OpenApp();
            yield return Frame();
            _seats = Friends().Select(friend => friend.localPosition).ToArray();
            Assert.AreEqual(FriendCount, _seats.Length);
        }

        private static Transform[] Friends()
        {
            return Find<StartTown>().GetComponentsInChildren<Animator>()
                .Where(animator => animator.name.StartsWith("Friend")).Select(animator => animator.transform).ToArray();
        }

        private static bool IsInTheBus(Transform friend)
        {
            return friend.GetComponentInParent<StartBus>() != null;
        }

        private int SeatsTaken()
        {
            Transform[] inTheBus = Friends().Where(IsInTheBus).ToArray();
            return _seats.Count(seat => inTheBus.Any(friend => Vector3.Distance(friend.localPosition, seat) < SeatTolerance));
        }

        private IEnumerator TheLevelComesBehindClosedDoors()
        {
            yield return Until(() => Flow.State == GameState.Playing, "the level is there");
            Assert.IsTrue(Find<Curtain>().gameObject.activeInHierarchy, "no doors in front of the change");
            Assert.AreEqual(0f, DoorGap(), 1f, "the doors are not closed at the change");
            yield return Until(() => !Flow.IsChangingScreen, "the doors open again");
        }

        private static float DoorGap()
        {
            Transform doors = Find<Curtain>().transform;
            return ((RectTransform)doors.Find("RightDoor")).anchoredPosition.x - ((RectTransform)doors.Find("LeftDoor")).anchoredPosition.x;
        }

        private IEnumerator TheBusIsFull()
        {
            Assert.AreEqual(FriendCount, Friends().Length, "friends on the start screen");
            Assert.AreEqual(FriendCount, SeatsTaken(), "seats taken");
            yield return TheStreetMoves();
        }

        private IEnumerator TheStreetMoves()
        {
            Transform house = Find<StartTown>().GetComponentsInChildren<Transform>().First(piece => piece.name.StartsWith("House"));
            float before = house.position.z;
            yield return Wait(0.5f);
            Assert.AreNotEqual(before, house.position.z, "the street stands still");
        }
    }
}

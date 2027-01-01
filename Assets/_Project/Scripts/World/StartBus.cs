using System;
using System.Collections;
using System.Linq;
using DG.Tweening;
using HopOn.Audio;
using HopOn.Logic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HopOn.World
{
    /// <summary>Bus of the start screen, in the colour of the first bus of the next level.</summary>
    public sealed class StartBus : MonoBehaviour
    {
        // Semitones of the landing sounds.
        private static readonly int[] Melody = { 0, 2, 4, 7, 9, 12 };

        private static readonly int ArriveState = Animator.StringToHash("Arrive");
        private static readonly int DriveState = Animator.StringToHash("Drive");
        private static readonly int StopState = Animator.StringToHash("Stop");
        private static readonly int WaitState = Animator.StringToHash("Wait");
        private static readonly int LeapState = Animator.StringToHash("Leap");
        private static readonly int CheerState = Animator.StringToHash("Cheer");
        private static readonly int OffsetParameter = Animator.StringToHash("Offset");

        [Tooltip("One full bus per colour, in the order of PassengerColor.")]
        [SerializeField] private Animator[] buses;
        [Tooltip("Drives the bus to its place.")]
        [SerializeField] private Animator arrival;
        [SerializeField] private BoardCamera startCamera;
        [Tooltip("Points that always have to be visible, relative to the parent.")]
        [SerializeField] private Vector3[] edges;

        [Header("The opening: the bus comes empty and the friends hop on")]
        [Tooltip("One per passenger, in the order of boarding.")]
        [SerializeField] private Transform[] waitingPlaces;
        [SerializeField] private float firstLeapAfter = 0.55f;
        [SerializeField] private float leapEvery = 0.1f;
        [Tooltip("Time before the take-off, as in the Leap clip.")]
        [SerializeField] private float crouchSeconds = 0.08f;
        [SerializeField] private float leapSeconds = 0.38f;
        [SerializeField] private float leapHeight = 1.8f;
        [Tooltip("Lowers the jump to high seats, so that it stays on screen.")]
        [SerializeField] private float lowerPerSeatHeight = 0.7f;
        [Tooltip("Movement of the bus when a passenger lands.")]
        [SerializeField] private Vector3 dip = new Vector3(0.02f, -0.05f, 0.02f);
        [SerializeField] private float dipSeconds = 0.25f;

        private Animator _bus;
        private Animator[] _friends = Array.Empty<Animator>();

        public void Show(PassengerColor color)
        {
            Clear();
            _bus = Instantiate(buses[(int)color], transform);
            _friends = _bus.GetComponentsInChildren<Animator>().Where(animator => animator != _bus).ToArray();
            foreach (Animator friend in _friends)
            {
                friend.SetFloat(OffsetParameter, Random.value);
            }
            startCamera.Frame(Array.ConvertAll(edges, transform.parent.TransformPoint));
        }

        public IEnumerator FriendsHopOn()
        {
            arrival.Play(ArriveState, 0, 0f);
            _bus.Play(StopState);
            for (int i = 0; i < _friends.Length; i++)
            {
                StartCoroutine(HopOn(_friends[i], i));
            }
            yield return new WaitForSeconds(firstLeapAfter + (_friends.Length - 1) * leapEvery + crouchSeconds + leapSeconds);

            // A level may have been started in the meantime.
            if (isActiveAndEnabled)
            {
                Sounds.Play(Sound.BusFull);
                _bus.Play(DriveState);
                foreach (Animator friend in _friends)
                {
                    friend.Play(CheerState);
                }
            }
        }

        private IEnumerator HopOn(Animator friend, int number)
        {
            Transform seats = friend.transform.parent;
            Vector3 seat = friend.transform.localPosition;
            Quaternion ahead = friend.transform.localRotation;
            friend.transform.SetParent(waitingPlaces[number], false);
            friend.transform.localPosition = Vector3.zero;
            friend.transform.localRotation = Quaternion.identity;
            friend.Play(WaitState, 0, Random.value);
            yield return new WaitForSeconds(firstLeapAfter + number * leapEvery);

            friend.Play(LeapState);
            yield return new WaitForSeconds(crouchSeconds);

            friend.transform.SetParent(seats);
            friend.transform.DOLocalRotateQuaternion(ahead, leapSeconds).SetLink(friend.gameObject);
            yield return friend.transform.DOLocalJump(seat, leapHeight - seat.y * lowerPerSeatHeight, 1, leapSeconds).SetEase(Ease.Linear).SetLink(friend.gameObject).WaitForCompletion();

            Sounds.Play(Sound.SitDown, Melody[number]);
            _bus.transform.DOComplete();
            _bus.transform.DOPunchScale(dip, dipSeconds, 5).SetLink(_bus.gameObject);
        }

        private void Clear()
        {
            foreach (Animator friend in _friends)
            {
                Destroy(friend.gameObject);
            }
            if (_bus != null)
            {
                Destroy(_bus.gameObject);
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using HopOn.Audio;
using HopOn.Logic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HopOn.World
{
    public sealed class PassengerView : MonoBehaviour
    {
        private const float GetOnSpacingSeconds = 0.06f;
        private const float JumpHeight = 0.6f;
        private const float TurnSeconds = 0.15f;
        private const float DegreesPerSecond = 1400f;
        private const float BoxSquashSeconds = 0.08f;
        private const float LookOutSeconds = 0.25f;

        private static readonly int WalkingParameter = Animator.StringToHash("Walking");
        private static readonly int SittingParameter = Animator.StringToHash("Sitting");
        private static readonly int JumpParameter = Animator.StringToHash("Jump");
        private static readonly int NoParameter = Animator.StringToHash("No");
        private static readonly int CheerParameter = Animator.StringToHash("Cheer");
        private static readonly int AwakeParameter = Animator.StringToHash("Awake");
        private static readonly int NervousParameter = Animator.StringToHash("Nervous");
        private static readonly int SadParameter = Animator.StringToHash("Sad");
        private static readonly int OffsetParameter = Animator.StringToHash("Offset");

        [SerializeField] private Animator animator;
        [SerializeField] private SkinnedMeshRenderer suit;
        [SerializeField] private Material awakeLook;
        [Tooltip("Darker material for passengers who cannot leave the board yet.")]
        [SerializeField] private Material asleepLook;

        [Header("Box")]
        [Tooltip("Box that hides the colour.")]
        [SerializeField] private GameObject box;
        [Tooltip("Played when the box opens.")]
        [SerializeField] private ParticleSystem boxOpens;

        [Header("Motion")]
        [Tooltip("Board cells per second. Should match the speed of the Walk state in the Animator.")]
        [SerializeField] private float walkSpeed = 5f;
        [Tooltip("Distance over time, both from 0 to 1. Does not change the duration of the walk.")]
        [SerializeField] private AnimationCurve walkEase = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0.48f),
            new Keyframe(0.12f, 0.1f, 1.19f, 1.19f),
            new Keyframe(0.75f, 0.85f, 1.19f, 1.19f),
            new Keyframe(1f, 1f, 0f, 0f));
        [SerializeField] private float jumpSeconds = 0.25f;

        private LevelView _level;
        private Tween _walk;
        private bool _stopped;
        private bool _asleep;
        private bool _onItsCell = true;
        private bool _nervous;
        private int _waitingSeat;
        private GridPos _spotInLine;

        /// <summary>True once it has left its cell.</summary>
        public bool HasSetOff { get; private set; }

        public bool IsWaiting { get; private set; }

        /// <summary>True while it stands beside the board, without a place.</summary>
        public bool IsInLine { get; private set; }

        /// <summary>Index of its bus, or -1.</summary>
        public int BusIndex { get; private set; } = -1;

        public bool HasBus => BusIndex >= 0;

        public bool IsInBus { get; private set; }

        public bool IsPastTheLine => transform.position.z >= BoardLayout.LineZ;

        public void Setup(LevelView level, Mesh look, bool inBox = false)
        {
            _level = level;
            suit.sharedMesh = look;
            suit.enabled = !inBox;
            box.SetActive(inBox);
            transform.localRotation = BoardLayout.FacingPlayer;
            animator.SetFloat(OffsetParameter, Random.value);
        }

        public void FallAsleep()
        {
            _asleep = true;
            suit.sharedMaterial = asleepLook;
            animator.SetBool(AwakeParameter, false);
        }

        public bool WakeUp(float delay)
        {
            if (!_asleep)
            {
                return false;
            }
            _asleep = false;
            _level.Track(DOVirtual.DelayedCall(delay, GetUp, false));
            return true;
        }

        private void GetUp()
        {
            suit.sharedMaterial = awakeLook;
            animator.SetBool(AwakeParameter, true);
            if (box.activeSelf)
            {
                box.SetActive(false);
                boxOpens.Play();
                Sounds.Play(Sound.BoxOpens);
                _level.Track(DOVirtual.DelayedCall(BoxSquashSeconds, () => suit.enabled = true, false));
            }
        }

        public void StartInBurrow(Transform hole)
        {
            FallAsleep();
            _onItsCell = false;
            transform.SetParent(hole, false);
            transform.localPosition = Vector3.zero;
            transform.localScale = Vector3.zero;
        }

        /// <summary>Shows the passenger inside the burrow, still asleep.</summary>
        public void LookOut()
        {
            _level.Track(transform.DOScale(1f, LookOutSeconds).SetEase(Ease.OutBack));
        }

        public IEnumerator HopOut(Transform board, Vector3 cell)
        {
            while (_stopped)
            {
                yield return null;
            }
            transform.DOComplete();
            transform.SetParent(board, true);
            Sounds.Play(Sound.HopOut);
            animator.SetTrigger(JumpParameter);
            _level.Track(transform.DOScale(BoardLayout.BoardScale, jumpSeconds));
            yield return Jump(cell);
            _onItsCell = true;
        }

        public void StartInWaitingSeat(int seat)
        {
            _level.Turns.TakeTicket(seat);
            _waitingSeat = seat;
            IsWaiting = true;
        }

        public void StartInLine(GridPos spot)
        {
            _spotInLine = spot;
            IsInLine = true;
        }

        public void StartInBus(BusView bus, int seat)
        {
            SitIn(bus, seat);
        }

        public void LeaveBoard(IReadOnlyList<GridPos> path, int boardWidth, Seat seat)
        {
            BusIndex = seat.BusIndex;
            StartCoroutine(LeaveBoardRoutine(path, boardWidth, seat));
        }

        public void LeaveWaitingSeat(Seat busSeat)
        {
            BusIndex = busSeat.BusIndex;
            StartCoroutine(LeaveWaitingSeatRoutine(busSeat));
        }

        public void LeaveLine(Seat seat)
        {
            BusIndex = seat.BusIndex;
            StartCoroutine(LeaveLineRoutine(seat));
        }

        /// <summary>Pauses the movement after a loss. A second chance resumes it.</summary>
        public void SetStopped(bool stopped)
        {
            _stopped = stopped;
            if (_walk.IsActive())
            {
                _walk.timeScale = stopped ? 0f : 1f;
                animator.SetBool(WalkingParameter, !stopped);
            }
        }

        public void ShakeHead()
        {
            animator.SetTrigger(NoParameter);
        }

        public void Cheer()
        {
            animator.SetTrigger(CheerParameter);
        }

        public void SetNervous(bool nervous)
        {
            if (nervous != _nervous)
            {
                _nervous = nervous;
                animator.SetBool(NervousParameter, nervous);
            }
        }

        public void SetSad(bool sad)
        {
            animator.SetBool(SadParameter, sad);
        }

        private IEnumerator LeaveBoardRoutine(IReadOnlyList<GridPos> path, int boardWidth, Seat seat)
        {
            _level.BeginWork();
            while (!_onItsCell)
            {
                yield return null;
            }
            GetUp();
            HasSetOff = true;
            if (seat.OnBus)
            {
                yield return Walk(WayOut(path, boardWidth, BoardLayout.BusDoor(seat.Index)));
                yield return GetOnBus(seat);
            }
            else if (seat.Queued)
            {
                Vector3 spot = _level.Turns.TakeSpotInLine(path[path.Count - 1], out _spotInLine);
                yield return Walk(WayOut(path, boardWidth, spot));
                yield return TurnToThePlayer();
                IsInLine = true;
            }
            else
            {
                yield return GoToWaitingSeat(seat.Index, end => WayOut(path, boardWidth, end));
            }
            _level.EndWork();
        }

        private IEnumerator LeaveLineRoutine(Seat seat)
        {
            _level.BeginWork();
            while (!IsInLine)
            {
                yield return null;
            }
            IsInLine = false;
            _level.Turns.LeaveSpotInLine(_spotInLine);
            if (seat.OnBus)
            {
                yield return GetOnBus(seat);
            }
            else
            {
                yield return GoToWaitingSeat(seat.Index, end => new[] { end });
            }
            _level.EndWork();
        }

        private IEnumerator GoToWaitingSeat(int seat, Func<Vector3, Vector3[]> routeTo)
        {
            int ticket = _level.Turns.TakeTicket(seat);
            _waitingSeat = seat;
            if (_level.Turns.IsTurn(seat, ticket))
            {
                yield return Walk(routeTo(_level.WaitingSeat(seat)));
            }
            else
            {
                yield return Walk(routeTo(_level.InFrontOfWaitingSeat(seat)));
                while (!_level.Turns.IsTurn(seat, ticket))
                {
                    yield return null;
                }
                yield return Walk(_level.WaitingSeat(seat));
            }
            Sounds.Play(Sound.Wait);
            yield return TurnToThePlayer();
            IsWaiting = true;
        }

        private YieldInstruction TurnToThePlayer()
        {
            return _level.Track(transform.DORotateQuaternion(BoardLayout.FacingPlayer, TurnSeconds)).WaitForCompletion();
        }

        private IEnumerator LeaveWaitingSeatRoutine(Seat busSeat)
        {
            _level.BeginWork();
            while (!IsWaiting)
            {
                yield return null;
            }
            yield return new WaitForSeconds(busSeat.Index * GetOnSpacingSeconds);
            IsWaiting = false;
            _level.Turns.LeftSeat(_waitingSeat);
            yield return GetOnBus(busSeat);
            _level.EndWork();
        }

        // The first bus of a level may still be on its way, so wait for it at the door.
        private IEnumerator GetOnBus(Seat seat)
        {
            BusView bus = _level.Bus(seat.BusIndex);
            yield return Walk(BoardLayout.BusDoor(seat.Index));
            if (!bus.IsAtStop)
            {
                while (!bus.IsAtStop)
                {
                    yield return null;
                }
                yield return new WaitForSeconds(seat.Index * GetOnSpacingSeconds);
            }
            while (_stopped)
            {
                yield return null;
            }
            Transform busSeat = bus.Seat(seat.Index);
            animator.SetTrigger(JumpParameter);
            _level.Track(transform.DORotateQuaternion(busSeat.rotation, jumpSeconds));
            yield return Jump(busSeat.position);
            SitIn(bus, seat.Index);
            bus.Bounce(seat.Index);
        }

        private IEnumerator Jump(Vector3 to)
        {
            _level.Jumped();
            Tween jump = transform.DOJump(to, JumpHeight * BoardLayout.BoardScale, 1, jumpSeconds).SetEase(Ease.Linear);
            yield return _level.Track(jump).WaitForCompletion();
            _level.Landed();
        }

        private void SitIn(BusView bus, int seat)
        {
            bus.Add(this);
            IsInBus = true;
            transform.SetParent(bus.Seat(seat), false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            animator.SetBool(SittingParameter, true);
        }

        private static Vector3[] WayOut(IReadOnlyList<GridPos> path, int boardWidth, Vector3 end)
        {
            var points = new Vector3[path.Count];
            for (int i = 1; i < path.Count; i++)
            {
                points[i - 1] = BoardLayout.CellToWorld(path[i], boardWidth);
            }
            points[path.Count - 1] = end;
            return points;
        }

        private float WalkSeconds(Vector3[] points)
        {
            float distance = 0f;
            Vector3 from = transform.position;
            foreach (Vector3 point in points)
            {
                distance += Vector3.Distance(from, point);
                from = point;
            }
            return distance / (walkSpeed * BoardLayout.BoardScale);
        }

        private IEnumerator Walk(params Vector3[] points)
        {
            while (_stopped)
            {
                yield return null;
            }
            float seconds = WalkSeconds(points);
            if (seconds < 0.01f / (walkSpeed * BoardLayout.BoardScale))
            {
                yield break;
            }
            animator.SetBool(WalkingParameter, true);
            Vector3 last = transform.position;
            _walk = transform.DOPath(points, seconds, PathType.CatmullRom)
                .SetEase(walkEase)
                .OnUpdate(() =>
                {
                    TurnTowards(transform.position - last);
                    last = transform.position;
                });
            yield return _level.Track(_walk).WaitForCompletion();
            animator.SetBool(WalkingParameter, false);
        }

        private void TurnTowards(Vector3 way)
        {
            if (way != Vector3.zero)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), DegreesPerSecond * Time.deltaTime);
            }
        }
    }
}

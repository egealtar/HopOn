using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using HopOn.Audio;
using HopOn.Logic;
using HopOn.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HopOn.World
{
    /// <summary>Builds the level and plays the events of the session back. Contains no rules.</summary>
    // Taps come from the EventSystem: the PhysicsRaycaster of the camera hits the collider of this object.
    [RequireComponent(typeof(Collider))]
    public sealed class LevelView : MonoBehaviour, IPointerDownHandler
    {
        private const float WakeSpacingSeconds = 0.04f;
        private const float HopOutDelaySeconds = 0.12f;
        private const float SeatsMoveSeconds = 0.25f;
        private const float QuickTapSeconds = 0.7f;

        [SerializeField] private Ground ground;
        [SerializeField] private BusLine buses;
        [Tooltip("Noon, evening and night. They change every few levels.")]
        [SerializeField] private Mood[] moods;

        [Header("Passengers")]
        [SerializeField] private PassengerView passengerPrefab;
        [Tooltip("One mesh per colour, in the order of PassengerColor.")]
        [SerializeField] private Mesh[] suits = new Mesh[6];
        [SerializeField] private BurrowView burrowPrefab;

        [Header("Waiting places")]
        [Tooltip("Waiting places, part of the Environment.")]
        [SerializeField] private Transform waitingRow;
        [Tooltip("Sixth place, inactive in the scene. The clip plays on activation.")]
        [SerializeField] private GameObject extraPlace;

        [Header("Effects, made of particle modules")]
        [Tooltip("Played under a tapped passenger.")]
        [SerializeField] private ParticleSystem tapEffect;
        [Tooltip("Marks the last free waiting place.")]
        [SerializeField] private ParticleSystem lastSeatEffect;

        [Tooltip("Frames the level and converts taps into cells. Empty: Camera.main.")]
        [SerializeField] private BoardCamera boardCamera;

        // Semitones for quick taps in a row.
        private static readonly int[] TapScale = { 0, 2, 4, 5, 7, 9, 11, 12 };

        private readonly Dictionary<int, PassengerView> _passengers = new Dictionary<int, PassengerView>();
        private BurrowView[] _burrows = new BurrowView[0];
        private LevelSession _session;
        private Camera _camera;
        private Transform _root;
        private PassengerView _lastToLeave;
        private int _jobsRunning;
        private int _inMidAir;
        private int _freeSeats;
        private int _quickTaps;
        private float _lastTapTime;

        /// <summary>True while animations are still behind the state of the session.</summary>
        public bool IsBusy => _jobsRunning > 0 || buses.IsBusy;

        /// <summary>
        /// True when the end of the level is visible. After a loss this only waits for jumping passengers
        /// and, if the places ran out, for the passengers on their way to them.
        /// </summary>
        public bool ShowsTheEnd
        {
            get
            {
                if (!IsBusy)
                {
                    return true;
                }
                return _session.State == SessionState.Lost && _inMidAir == 0
                    && (_session.LoseReason == LoseReason.TimeUp || EveryPlaceIsTakenBy(passenger => passenger.IsWaiting));
            }
        }

        /// <summary>Number of buses that have driven off.</summary>
        public int BusesGone => buses.Gone;

        internal Turns Turns { get; private set; }

        private void Awake()
        {
            if (boardCamera == null)
            {
                boardCamera = Camera.main.GetComponent<BoardCamera>();
            }
            _camera = boardCamera.GetComponent<Camera>();
            SetMood(0);
        }

        private void OnDestroy() => LetGo();

        public void SetMood(int turn)
        {
            for (int i = 0; i < moods.Length; i++)
            {
                moods[i].gameObject.SetActive(i == turn % moods.Length);
            }
        }

        public void Show(LevelSession session, bool busesDriveIn = false)
        {
            Clear();
            _session = session;
            BoardLayout.FitBoard(session.Board.Width, session.Board.Height);
            Turns = new Turns(session.Board.Width);
            ground.Build(session.Board);
            buses.Show(session, busesDriveIn);
            Build();
            boardCamera.Frame(BoardLayout.FramedPoints(session.Board.Height));
            _session.PassengerLeftBoard += OnPassengerLeftBoard;
            _session.PassengerLeftWaiting += OnPassengerLeftWaiting;
            _session.PassengerLeftQueue += OnPassengerLeftQueue;
            _session.PassengerCameOut += OnPassengerCameOut;
        }

        public Vector2 ScreenPointOf(GridPos cell)
        {
            return _camera.WorldToScreenPoint(BoardLayout.CellToWorld(cell, _session.Board.Width) + Vector3.up * BoardLayout.TapHeight);
        }

        public void Clear()
        {
            LetGo();
            StopAllCoroutines();
            ground.Clear();
            buses.Clear();
            if (_root != null)
            {
                _root.gameObject.SetActive(false);
                Destroy(_root.gameObject);
                _root = null;
            }
            _passengers.Clear();
            _burrows = new BurrowView[0];
            _lastToLeave = null;
            _jobsRunning = 0;
            _inMidAir = 0;
            _freeSeats = Level.WaitingSeats;
            _quickTaps = 0;
            lastSeatEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // The buses may already be destroyed when the scene is unloaded, so they clean up themselves.
        private void LetGo()
        {
            if (_session != null)
            {
                _session.PassengerLeftBoard -= OnPassengerLeftBoard;
                _session.PassengerLeftWaiting -= OnPassengerLeftWaiting;
                _session.PassengerLeftQueue -= OnPassengerLeftQueue;
                _session.PassengerCameOut -= OnPassengerCameOut;
                _session = null;
            }
            DOTween.Kill(this);
        }

        /// <summary>Stops all passengers. Those outside a bus look sad.</summary>
        public void ShowLoss()
        {
            foreach (PassengerView passenger in _passengers.Values)
            {
                passenger.SetStopped(true);
                passenger.SetSad(!passenger.IsInBus);
            }
        }

        /// <summary>Resumes after a second chance and shows the extra place if there is one.</summary>
        public void ShowHelp()
        {
            foreach (PassengerView passenger in _passengers.Values)
            {
                passenger.SetStopped(false);
                passenger.SetSad(false);
            }
            if (_session.Help == Help.ExtraSeat)
            {
                StartCoroutine(MakeRoomForOneMore());
            }
        }

        private IEnumerator MakeRoomForOneMore()
        {
            BeginWork();
            extraPlace.SetActive(true);
            Tween move = Track(waitingRow.DOLocalMoveX(BoardLayout.WaitingRowShift(_session.Waiting.SeatCount), SeatsMoveSeconds));
            for (int seat = 0; seat < _session.Waiting.SeatCount; seat++)
            {
                Passenger waiting = _session.Waiting.At(seat);
                if (waiting != null && ViewOf(waiting).IsWaiting)
                {
                    Track(ViewOf(waiting).transform.DOMove(WaitingSeat(seat), SeatsMoveSeconds));
                }
            }
            yield return move.WaitForCompletion();
            EndWork();
        }

        internal BusView Bus(int busIndex) => buses.At(busIndex);
        internal PassengerView ViewOf(Passenger passenger) => _passengers[passenger.Id];
        internal Vector3 WaitingSeat(int seat) => BoardLayout.WaitingSeat(seat, _session.Waiting.SeatCount);
        internal Vector3 InFrontOfWaitingSeat(int seat) => BoardLayout.InFrontOfWaitingSeat(seat, _session.Waiting.SeatCount);

        internal void BeginWork() => _jobsRunning++;
        internal void EndWork() => _jobsRunning--;
        internal void Jumped() => _inMidAir++;
        internal void Landed() => _inMidAir--;
        internal Tween Track(Tween tween) => tween.SetId(this);

        private void Update()
        {
            if (_session != null)
            {
                WatchTheWaitingPlaces();
                ShowNerves();
            }
        }

        private void LateUpdate()
        {
            if (_session != null && _session.State == SessionState.Playing)
            {
                WatchTheLine();
                if (!IsBusy)
                {
                    _session.EverybodyStands();
                }
            }
        }

        // Reports whether the bus or the last place was filled first. The bus is checked first, so it wins a tie.
        private void WatchTheLine()
        {
            if (!_session.Buses.IsAtStop && !SomeoneIsLateFor(_session.Buses.CurrentIndex - 1))
            {
                _session.BusBoarded();
            }
            if (_session.Waiting.IsFull && EveryPlaceIsTakenBy(passenger => passenger.IsPastTheLine))
            {
                _session.WaitingSeatsFilled();
                if (_session.State == SessionState.Lost)
                {
                    StopTheLateRiders();
                }
            }
        }

        private bool SomeoneIsLateFor(int busIndex)
        {
            foreach (PassengerView passenger in _passengers.Values)
            {
                if (passenger.BusIndex == busIndex && !passenger.IsPastTheLine)
                {
                    return true;
                }
            }
            return false;
        }

        private void StopTheLateRiders()
        {
            foreach (PassengerView passenger in _passengers.Values)
            {
                if (passenger.HasBus && !passenger.IsPastTheLine)
                {
                    passenger.SetStopped(true);
                }
            }
        }

        private bool EveryPlaceIsTakenBy(Predicate<PassengerView> passenger)
        {
            for (int seat = 0; seat < _session.Waiting.SeatCount; seat++)
            {
                Passenger waiting = _session.Waiting.At(seat);
                if (waiting == null || !passenger(ViewOf(waiting)))
                {
                    return false;
                }
            }
            return true;
        }

        public void OnPointerDown(PointerEventData press)
        {
            if (_session != null && _session.State == SessionState.Playing && TryPick(press.position, out GridPos cell))
            {
                TapOn(cell);
            }
        }

        private bool TryPick(Vector2 screenPoint, out GridPos cell)
        {
            cell = default;
            Ray ray = _camera.ScreenPointToRay(screenPoint);
            var tapPlane = new Plane(Vector3.up, new Vector3(0f, BoardLayout.TapHeight, 0f));
            return tapPlane.Raycast(ray, out float distance)
                && BoardLayout.TryWorldToCell(ray.GetPoint(distance), _session.Board.Width, _session.Board.Height, out cell);
        }

        private void TapOn(GridPos cell)
        {
            Passenger tapped = _session.Board.PassengerAt(cell);
            TapResult result = _session.Tap(cell);
            if (result == TapResult.Moved)
            {
                Haptics.Light();
                Sounds.Play(Sound.Hop, NextTapNote());
                tapEffect.PlayAt(BoardLayout.CellToWorld(cell, _session.Board.Width));
                return;
            }
            Passenger stuck = result == TapResult.Blocked ? tapped : WhoLooksOutAt(cell);
            if (stuck != null)
            {
                Sounds.Play(Sound.No);
                ViewOf(stuck).ShakeHead();
            }
        }

        private Passenger WhoLooksOutAt(GridPos cell)
        {
            for (int i = 0; i < _burrows.Length; i++)
            {
                if (_session.Level.Burrows[i].Cell == cell && _session.Board.InBurrow(i).Count > 0)
                {
                    return _session.Board.InBurrow(i)[0];
                }
            }
            return null;
        }

        private int NextTapNote()
        {
            bool quick = Time.time - _lastTapTime < QuickTapSeconds;
            _quickTaps = quick ? Mathf.Min(_quickTaps + 1, TapScale.Length - 1) : 0;
            _lastTapTime = Time.time;
            return TapScale[_quickTaps];
        }

        private void WatchTheWaitingPlaces()
        {
            int free = _session.Waiting.Free;
            if (free == _freeSeats)
            {
                return;
            }
            _freeSeats = free;
            lastSeatEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (free == 1)
            {
                lastSeatEffect.PlayAt(WaitingSeat(_session.Waiting.FirstFreeSeat));
                Sounds.Play(Sound.LastSeat);
            }
        }

        // Waiting passengers are nervous when one place is left, all passengers without a bus when the time is short.
        private void ShowNerves()
        {
            bool fewPlaces = _session.Waiting.Free <= 1;
            foreach (PassengerView passenger in _passengers.Values)
            {
                passenger.SetNervous(!passenger.HasBus && (_session.IsTimeShort || (fewPlaces && (passenger.IsWaiting || passenger.IsInLine))));
            }
        }

        private void OnPassengerLeftBoard(Passenger passenger, IReadOnlyList<GridPos> path, Seat seat)
        {
            _lastToLeave = ViewOf(passenger);
            _lastToLeave.LeaveBoard(path, _session.Board.Width, seat);
            WakeWhoCanLeave();
        }

        private void OnPassengerLeftWaiting(Passenger passenger, Seat busSeat) => ViewOf(passenger).LeaveWaitingSeat(busSeat);

        private void OnPassengerLeftQueue(Passenger passenger, Seat seat) => ViewOf(passenger).LeaveLine(seat);

        private void OnPassengerCameOut(Passenger passenger, int burrow) => StartCoroutine(LetOut(ViewOf(passenger), burrow, _lastToLeave));

        private IEnumerator LetOut(PassengerView friend, int burrow, PassengerView before)
        {
            BeginWork();
            IReadOnlyList<Passenger> inside = _session.Board.InBurrow(burrow);
            Vector3 cell = BoardLayout.CellToWorld(_session.Level.Burrows[burrow].Door, _session.Board.Width);
            while (!before.HasSetOff)
            {
                yield return null;
            }
            yield return new WaitForSeconds(HopOutDelaySeconds);
            _burrows[burrow].ShowCount(inside.Count);
            yield return friend.HopOut(_root, cell);
            if (inside.Count > 0)
            {
                ViewOf(inside[0]).LookOut();
            }
            EndWork();
        }

        // Passengers with a free path wake up.
        private void WakeWhoCanLeave()
        {
            int woken = 0;
            foreach (GridPos cell in _session.Board.CellsWithWayOut())
            {
                Passenger passenger = _session.Board.PassengerAt(cell);
                if (passenger != null && ViewOf(passenger).WakeUp(woken * WakeSpacingSeconds))
                {
                    woken++;
                }
            }
            if (woken > 0 && _session.State == SessionState.Playing)
            {
                Sounds.Play(Sound.WakeUp);
            }
        }

        private void Build()
        {
            _root = new GameObject("Passengers").transform;
            _root.SetParent(transform, false);
            Board board = _session.Board;
            foreach (GridPos cell in _session.Level.AllPositions())
            {
                Passenger passenger = board.PassengerAt(cell);
                if (passenger != null)
                {
                    MakePassenger(passenger, BoardLayout.CellToWorld(cell, board.Width)).FallAsleep();
                }
            }
            BuildBurrows(board);
            WakeWhoCanLeave();
            BuildWaitingRow();
            BuildLine();
            SeatThoseOnTheBus();
        }

        private void BuildWaitingRow()
        {
            extraPlace.SetActive(_session.Help == Help.ExtraSeat);
            Vector3 places = waitingRow.localPosition;
            waitingRow.localPosition = new Vector3(BoardLayout.WaitingRowShift(_session.Waiting.SeatCount), places.y, places.z);
            for (int seat = 0; seat < _session.Waiting.SeatCount; seat++)
            {
                Passenger waiting = _session.Waiting.At(seat);
                if (waiting != null)
                {
                    MakePassenger(waiting, WaitingSeat(seat)).StartInWaitingSeat(seat);
                }
            }
        }

        private void BuildLine()
        {
            var middle = new GridPos(0, (_session.Board.Width - 1) / 2);
            foreach (Passenger passenger in _session.Queue)
            {
                Vector3 at = Turns.TakeSpotInLine(middle, out GridPos spot);
                MakePassenger(passenger, at).StartInLine(spot);
            }
        }

        private void SeatThoseOnTheBus()
        {
            BusQueue queue = _session.Buses;
            for (int seat = 0; seat < queue.SeatsTaken; seat++)
            {
                PassengerView rider = Instantiate(passengerPrefab, _root);
                rider.Setup(this, suits[(int)queue.ColorAt(queue.CurrentIndex)]);
                rider.StartInBus(Bus(queue.CurrentIndex), seat);
            }
        }

        private void BuildBurrows(Board board)
        {
            IReadOnlyList<Burrow> burrows = _session.Level.Burrows;
            _burrows = new BurrowView[burrows.Count];
            for (int i = 0; i < burrows.Count; i++)
            {
                BurrowView view = Instantiate(burrowPrefab, _root);
                Vector3 at = BoardLayout.CellToWorld(burrows[i].Cell, board.Width);
                view.transform.localPosition = at;
                view.transform.localScale = Vector3.one * BoardLayout.BoardScale;
                view.OpenTowards(BoardLayout.CellToWorld(burrows[i].Door, board.Width) - at);
                view.ShowCount(board.InBurrow(i).Count);
                _burrows[i] = view;
                foreach (Passenger inside in board.InBurrow(i))
                {
                    MakePassenger(inside, at).StartInBurrow(view.Hole);
                }
                if (board.InBurrow(i).Count > 0)
                {
                    ViewOf(board.InBurrow(i)[0]).LookOut();
                }
            }
        }

        private PassengerView MakePassenger(Passenger passenger, Vector3 at)
        {
            PassengerView view = Instantiate(passengerPrefab, _root);
            view.name = $"Passenger #{passenger.Id}";
            view.transform.localPosition = at;
            view.transform.localScale = Vector3.one * BoardLayout.BoardScale;
            view.Setup(this, suits[(int)passenger.Color], passenger.InBox);
            _passengers.Add(passenger.Id, view);
            return view;
        }
    }
}

using System;
using System.Collections.Generic;

namespace HopOn.Logic
{
    public enum SessionState
    {
        Ready,
        Playing,
        Won,
        Lost,
    }

    public enum TapResult
    {
        Ignored,
        Blocked,
        Moved,
    }

    /// <summary>Second chance after a loss, once per level.</summary>
    public enum Help
    {
        None,
        ExtraSeat,
        ExtraTime,
    }

    /// <summary>
    /// State and rules of one level. A tap is resolved immediately, the view plays the events back.
    /// The view reports the moments that depend on animations: BusBoarded, WaitingSeatsFilled, BusArrived and EverybodyStands.
    /// </summary>
    public sealed class LevelSession
    {
        public const int QueueLength = 3;
        public const float ExtraSeconds = 30f;

        private const float ShortSeconds = 10f;
        private const float ThreeStarsTimeLeft = 0.5f;
        private const float TwoStarsTimeLeft = 0.25f;

        public static readonly GridPos BusArrivedMark = new GridPos(-1, -1);
        public static readonly GridPos ExtraSeatMark = new GridPos(-2, -2);
        public static readonly GridPos ExtraTimeMark = new GridPos(-3, -3);

        private readonly List<GridPos> _moves = new List<GridPos>();
        private readonly List<Passenger> _queue = new List<Passenger>();

        private bool _ridersOnTheWay;
        private bool _lossPending;
        private bool _replaying;

        public Level Level { get; }
        public Board Board { get; }
        public BusQueue Buses { get; }
        public WaitingArea Waiting { get; }
        public SessionState State { get; private set; } = SessionState.Ready;

        /// <summary>Passengers who found no free place. They stand beside the board until the next bus arrives.</summary>
        public IReadOnlyList<Passenger> Queue => _queue;

        public LoseReason LoseReason { get; private set; }

        public Help Help { get; private set; }

        public float RemainingSeconds { get; private set; }

        /// <summary>True during the last seconds.</summary>
        public bool IsTimeShort => State == SessionState.Playing && RemainingSeconds <= ShortSeconds;

        /// <summary>All successful taps, with markers for arrived buses and for the second chance. Replaying them restores the session.</summary>
        public IReadOnlyList<GridPos> Moves => _moves;

        public bool CanContinue => State == SessionState.Lost && Help == Help.None;

        public event Action<Passenger, IReadOnlyList<GridPos>, Seat> PassengerLeftBoard;

        public event Action<Passenger, Seat> PassengerLeftWaiting;

        public event Action<Passenger, Seat> PassengerLeftQueue;

        public event Action<Passenger, int> PassengerCameOut;

        public LevelSession(Level level)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            Board = new Board(level);
            Buses = new BusQueue(level.Buses);
            Waiting = new WaitingArea();
            RemainingSeconds = level.TimeLimitSeconds;
        }

        private LevelSession(LevelSession other)
        {
            Level = other.Level;
            Board = other.Board.Clone();
            Buses = other.Buses.Clone();
            Waiting = other.Waiting.Clone();
            _moves.AddRange(other._moves);
            _queue.AddRange(other._queue);
            _ridersOnTheWay = other._ridersOnTheWay;
            _lossPending = other._lossPending;
            State = other.State;
            LoseReason = other.LoseReason;
            Help = other.Help;
            RemainingSeconds = other.RemainingSeconds;
        }

        internal LevelSession Clone() => new LevelSession(this);

        /// <summary>False for a marker.</summary>
        public static bool IsTap(GridPos move) => move.Row >= 0;

        public static bool TryResume(Level level, IReadOnlyList<GridPos> moves, float remainingSeconds, out LevelSession session)
        {
            session = null;
            // Also rejects NaN.
            if (moves == null || !(remainingSeconds > 0f && remainingSeconds <= level.TimeLimitSeconds))
            {
                return false;
            }
            var replay = new LevelSession(level) { _replaying = true };
            foreach (var move in moves)
            {
                if (!replay.TryReplay(move))
                {
                    return false;
                }
            }
            replay._ridersOnTheWay = false;
            while (replay.TryArrive())
            {
            }
            replay._replaying = false;
            replay.RemainingSeconds = remainingSeconds;
            session = replay;
            return true;
        }

        private bool TryReplay(GridPos move)
        {
            if (move == BusArrivedMark)
            {
                return TryArrive();
            }
            if (move == ExtraSeatMark || move == ExtraTimeMark)
            {
                if (Help != Help.None)
                {
                    return false;
                }
                Take(move == ExtraSeatMark ? Help.ExtraSeat : Help.ExtraTime);
                return true;
            }
            return Settle(move) == TapResult.Moved;
        }

        public void Start()
        {
            if (State == SessionState.Ready)
            {
                State = Buses.AllGone ? SessionState.Won : SessionState.Playing;
                WaitingSeatsFilled();
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (State != SessionState.Playing)
            {
                return;
            }
            RemainingSeconds -= deltaSeconds;
            if (RemainingSeconds <= 0f)
            {
                RemainingSeconds = 0f;
                Lose(LoseReason.TimeUp);
            }
        }

        public TapResult Tap(GridPos cell)
        {
            return State == SessionState.Playing ? Settle(cell) : TapResult.Ignored;
        }

        /// <summary>All waiting passengers have reached their places. The level is lost if a tap took the last place, unless the bus was filled first.</summary>
        public void WaitingSeatsFilled()
        {
            if (State == SessionState.Playing && _lossPending && Waiting.IsFull && (Buses.IsAtStop || _ridersOnTheWay))
            {
                Lose(LoseReason.NoSeats);
            }
        }

        /// <summary>The last passengers of the full bus have passed the waiting places.</summary>
        public void BusBoarded()
        {
            _ridersOnTheWay = false;
            _lossPending = false;
        }

        /// <summary>The next bus is at the stop. Until then tapped passengers go to the waiting places.</summary>
        public void BusArrived()
        {
            if (State == SessionState.Playing)
            {
                TryArrive();
            }
        }

        /// <summary>Nobody is moving. The level is lost if all places and the queue are taken and nobody can board.</summary>
        public void EverybodyStands()
        {
            if (State == SessionState.Playing && Waiting.IsFull && _queue.Count == QueueLength && !SomeoneCanBoard())
            {
                Lose(LoseReason.NoSeats);
            }
        }

        /// <summary>One star for winning and one for each time mark that was kept. Always one after a second chance.</summary>
        public int Stars
        {
            get
            {
                float timeLeft = RemainingSeconds / Level.TimeLimitSeconds;
                return Help != Help.None || timeLeft < TwoStarsTimeLeft ? 1 : timeLeft < ThreeStarsTimeLeft ? 2 : 3;
            }
        }

        /// <summary>Continues a lost level with extra time or an extra place.</summary>
        public void Continue()
        {
            if (CanContinue)
            {
                Take(LoseReason == LoseReason.NoSeats ? Help.ExtraSeat : Help.ExtraTime);
                State = SessionState.Playing;
            }
        }

        private void Take(Help help)
        {
            Help = help;
            _lossPending = false;
            if (help == Help.ExtraSeat)
            {
                _moves.Add(ExtraSeatMark);
                Waiting.AddSeat();
                MoveTheQueueUp();
            }
            else
            {
                _moves.Add(ExtraTimeMark);
                RemainingSeconds = Math.Min(ExtraSeconds, Level.TimeLimitSeconds);
            }
        }

        private bool TryArrive()
        {
            if (Buses.AllGone || Buses.IsAtStop)
            {
                return false;
            }
            _moves.Add(BusArrivedMark);
            Buses.Arrive();
            _ridersOnTheWay = false;
            bool tookSomeone = BoardWaitingPassengers();
            tookSomeone |= MoveTheQueueUp();
            _lossPending = Waiting.IsFull && !tookSomeone;
            WaitingSeatsFilled();
            SendFullBusAway();
            return true;
        }

        private TapResult Settle(GridPos cell)
        {
            var passenger = Board.PassengerAt(cell);
            if (passenger == null)
            {
                return TapResult.Ignored;
            }
            if (!Board.TryFindPathToExit(cell, out var path))
            {
                return TapResult.Blocked;
            }
            if (!TryGiveSeat(passenger, out var seat))
            {
                return TapResult.Ignored;
            }

            _moves.Add(cell);
            Board.Remove(cell);
            bool someoneCameOut = Board.TryLetOut(cell, out int burrow, out var friend);
            PassengerLeftBoard?.Invoke(passenger, path, seat);
            if (someoneCameOut)
            {
                PassengerCameOut?.Invoke(friend, burrow);
            }
            SendFullBusAway();
            return TapResult.Moved;
        }

        private bool TryGiveSeat(Passenger passenger, out Seat seat)
        {
            seat = default;
            if (Buses.CanBoard(passenger.Color))
            {
                seat = Buses.TakeSeat();
                return true;
            }
            if (Waiting.IsFull)
            {
                bool busIsFilling = Buses.IsAtStop || _ridersOnTheWay;
                if (!busIsFilling || _queue.Count == QueueLength)
                {
                    return false;
                }
                _queue.Add(passenger);
                seat = Seat.InQueue(_queue.Count - 1);
                return true;
            }
            // The passengers who fill the bus were tapped first, so the last place stays free until they have passed.
            if (Waiting.Free == 1 && _ridersOnTheWay && !_replaying)
            {
                return false;
            }
            seat = Seat.Waiting(Waiting.Sit(passenger));
            _lossPending |= Waiting.IsFull && Buses.IsAtStop;
            return true;
        }

        private bool SomeoneCanBoard()
        {
            foreach (var cell in Board.CellsWithWayOut())
            {
                var passenger = Board.PassengerAt(cell);
                if (passenger != null && Buses.CanBoard(passenger.Color))
                {
                    return true;
                }
            }
            return false;
        }

        private void SendFullBusAway()
        {
            if (!Buses.IsCurrentFull)
            {
                return;
            }
            Buses.SendFullBusAway();
            _ridersOnTheWay = true;
            if (Buses.AllGone && State == SessionState.Playing)
            {
                State = SessionState.Won;
            }
        }

        // From right to left, because the seats are filled from the front. This way the paths do not cross.
        private bool BoardWaitingPassengers()
        {
            bool tookSomeone = false;
            for (int seat = Waiting.SeatCount - 1; seat >= 0; seat--)
            {
                var waiting = Waiting.At(seat);
                if (waiting != null && Buses.CanBoard(waiting.Color))
                {
                    Waiting.StandUp(seat);
                    // Not inside the Invoke: ?. does not evaluate the arguments without listeners.
                    var busSeat = Buses.TakeSeat();
                    PassengerLeftWaiting?.Invoke(waiting, busSeat);
                    tookSomeone = true;
                }
            }
            return tookSomeone;
        }

        private bool MoveTheQueueUp()
        {
            bool tookSomeone = false;
            foreach (var passenger in _queue.ToArray())
            {
                Seat seat;
                if (Buses.CanBoard(passenger.Color))
                {
                    seat = Buses.TakeSeat();
                    tookSomeone = true;
                }
                else if (!Waiting.IsFull)
                {
                    seat = Seat.Waiting(Waiting.Sit(passenger));
                }
                else
                {
                    continue;
                }
                _queue.Remove(passenger);
                PassengerLeftQueue?.Invoke(passenger, seat);
            }
            return tookSomeone;
        }

        private void Lose(LoseReason reason)
        {
            LoseReason = reason;
            State = SessionState.Lost;
        }
    }
}

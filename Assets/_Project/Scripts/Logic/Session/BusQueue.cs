using System.Collections.Generic;

namespace HopOn.Logic
{
    public sealed class BusQueue
    {
        private readonly IReadOnlyList<PassengerColor> _colors;

        public int Count => _colors.Count;

        /// <summary>The bus at the stop or on its way to it.</summary>
        public int CurrentIndex { get; private set; }

        public int SeatsTaken { get; private set; }

        public bool AllGone => CurrentIndex >= Count;

        /// <summary>False from the moment a bus is full until the next one has arrived.</summary>
        public bool IsAtStop { get; private set; } = true;

        public PassengerColor ColorAt(int busIndex) => _colors[busIndex];

        internal bool IsCurrentFull => SeatsTaken >= Level.BusCapacity;

        internal BusQueue(IReadOnlyList<PassengerColor> colors)
        {
            _colors = colors;
        }

        internal BusQueue Clone()
        {
            return new BusQueue(_colors) { CurrentIndex = CurrentIndex, SeatsTaken = SeatsTaken, IsAtStop = IsAtStop };
        }

        public bool CanBoard(PassengerColor color) => IsAtStop && !AllGone && _colors[CurrentIndex] == color && !IsCurrentFull;

        internal Seat TakeSeat() => Seat.Bus(CurrentIndex, SeatsTaken++);

        internal void SendFullBusAway()
        {
            CurrentIndex++;
            SeatsTaken = 0;
            IsAtStop = false;
        }

        internal void Arrive()
        {
            IsAtStop = true;
        }
    }
}

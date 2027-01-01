using System;

namespace HopOn.Logic
{
    public sealed class WaitingArea
    {
        private Passenger[] _seats = new Passenger[Level.WaitingSeats];

        public int SeatCount => _seats.Length;
        public int Occupied { get; private set; }
        public int Free => SeatCount - Occupied;
        public bool IsFull => Free == 0;

        public Passenger At(int seat) => _seats[seat];

        /// <summary>-1 if all places are taken.</summary>
        public int FirstFreeSeat => Array.IndexOf(_seats, null);

        internal WaitingArea()
        {
        }

        internal WaitingArea Clone()
        {
            return new WaitingArea { Occupied = Occupied, _seats = (Passenger[])_seats.Clone() };
        }

        internal void AddSeat()
        {
            Array.Resize(ref _seats, _seats.Length + 1);
        }

        internal int Sit(Passenger passenger)
        {
            int seat = FirstFreeSeat;
            _seats[seat] = passenger;
            Occupied++;
            return seat;
        }

        internal void StandUp(int seat)
        {
            _seats[seat] = null;
            Occupied--;
        }
    }
}

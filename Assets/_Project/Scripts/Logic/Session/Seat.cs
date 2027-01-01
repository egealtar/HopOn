namespace HopOn.Logic
{
    public readonly struct Seat
    {
        public readonly bool OnBus;

        /// <summary>No seat yet, waits beside the board.</summary>
        public readonly bool Queued;

        public readonly int BusIndex;

        public readonly int Index;

        private Seat(bool onBus, bool queued, int busIndex, int index)
        {
            OnBus = onBus;
            Queued = queued;
            BusIndex = busIndex;
            Index = index;
        }

        public static Seat Bus(int busIndex, int seat) => new Seat(true, false, busIndex, seat);
        public static Seat Waiting(int place) => new Seat(false, false, -1, place);
        public static Seat InQueue(int place) => new Seat(false, true, -1, place);

        public override string ToString() => OnBus ? $"bus {BusIndex} seat {Index}" : Queued ? $"place {Index} in the line" : $"waiting seat {Index}";
    }
}

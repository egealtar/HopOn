namespace HopOn.Logic
{
    public sealed class Passenger
    {
        public int Id { get; }
        public PassengerColor Color { get; }

        /// <summary>The box only hides the colour from the player, it does not change the rules.</summary>
        public bool InBox { get; }

        public Passenger(int id, PassengerColor color, bool inBox = false)
        {
            Id = id;
            Color = color;
            InBox = inBox;
        }

        public override string ToString() => $"#{Id} {Color}";
    }
}

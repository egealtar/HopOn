using System.Collections.Generic;

namespace HopOn.Logic
{
    /// <summary>Releases its passengers one by one, each as soon as the cell in front of it is empty.</summary>
    public sealed class Burrow
    {
        public GridPos Cell { get; }

        public GridPos Door { get; }

        /// <summary>In the order of leaving.</summary>
        public IReadOnlyList<PassengerColor> Friends { get; }

        internal Burrow(GridPos cell, GridPos door, IReadOnlyList<PassengerColor> friends)
        {
            Cell = cell;
            Door = door;
            Friends = friends;
        }
    }
}

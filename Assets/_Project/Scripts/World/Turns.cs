using System.Collections.Generic;
using HopOn.Logic;
using UnityEngine;

namespace HopOn.World
{
    /// <summary>
    /// The rules can give a waiting place to the next passenger before the previous one has left it on screen.
    /// With a ticket per place the views use it in the right order. Also manages the spots beside the board.
    /// </summary>
    internal sealed class Turns
    {
        private readonly int[] _ticketsGiven = new int[Level.WaitingSeats + 1];
        private readonly int[] _turnsDone = new int[Level.WaitingSeats + 1];
        private readonly List<GridPos> _spotsTaken = new List<GridPos>();
        private readonly int _boardWidth;

        public Turns(int boardWidth)
        {
            _boardWidth = boardWidth;
        }

        public int TakeTicket(int seat) => _ticketsGiven[seat]++;
        public bool IsTurn(int seat, int ticket) => _turnsDone[seat] >= ticket;
        public void LeftSeat(int seat) => _turnsDone[seat]++;

        /// <summary>Nearest free spot to the exit. The second row is used when the first one is full.</summary>
        public Vector3 TakeSpotInLine(GridPos exit, out GridPos spot)
        {
            for (int i = 0; ; i++)
            {
                int side = i % (2 * _boardWidth);
                int col = exit.Col + (side % 2 == 0 ? side / 2 : -(side + 1) / 2);
                spot = new GridPos(i / (2 * _boardWidth), col);
                if (col >= 0 && col < _boardWidth && !_spotsTaken.Contains(spot))
                {
                    _spotsTaken.Add(spot);
                    return BoardLayout.SpotInLine(spot.Col, spot.Row, _boardWidth);
                }
            }
        }

        public void LeaveSpotInLine(GridPos spot) => _spotsTaken.Remove(spot);
    }
}

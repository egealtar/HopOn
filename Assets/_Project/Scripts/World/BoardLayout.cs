using HopOn.Logic;
using UnityEngine;

namespace HopOn.World
{
    public static class BoardLayout
    {
        private const float CellSize = 0.58f;
        private const float KerbWidth = 0.06f;

        private const float ParkEdgeZ = 2.68f;
        private const float BusStopX = 0.22f;
        private const float BusStopZ = 1.88f;
        private const float BusDoorZ = 0.92f;
        private const float BusDoorSpacing = 0.5f;
        private const float BusSpacing = 3.2f;
        private const float BusExitX = 9f;
        private const float WaitingRowZ = 0.645f;
        private const float WaitingHeight = 0.03f;
        private const float BoardTopZ = 0.90f - (0.255f + 0.235f + CellSize);

        private const float FitColumns = 9f;
        private const float FitDepth = 8.5f;
        private const float MaxBoardScale = 1.45f;

        private const float FramedWidth = 5.37f;
        private const float BusHalfLength = 1.7f;
        private const float BusTop = 1.75f;

        public const int MaxBoardWidth = 7;
        public const int MaxBoardHeight = 7;

        public static readonly Quaternion FacingPlayer = Quaternion.Euler(0f, 180f, 0f);

        public static float BoardScale { get; private set; } = 1f;

        public static float TapHeight => 0.45f * BoardScale;

        public static void FitBoard(int boardWidth, int boardHeight)
        {
            float byWidth = FitColumns / boardWidth;
            float byDepth = FitDepth / (ParkEdgeZ - BoardTopZ + boardHeight * CellSize);
            BoardScale = Mathf.Min(MaxBoardScale, Mathf.Min(byWidth, byDepth));
        }

        public static Vector3 CellToWorld(GridPos cell, int boardWidth)
        {
            return Scaled((cell.Col - (boardWidth - 1) * 0.5f) * CellSize, BoardTopZ - (cell.Row + 0.5f) * CellSize);
        }

        public static bool TryWorldToCell(Vector3 point, int boardWidth, int boardHeight, out GridPos cell)
        {
            float x = point.x / BoardScale;
            float z = ParkEdgeZ + (point.z - ParkEdgeZ) / BoardScale;
            int col = Mathf.RoundToInt(x / CellSize + (boardWidth - 1) * 0.5f);
            int row = Mathf.RoundToInt((BoardTopZ - z) / CellSize - 0.5f);
            cell = new GridPos(row, col);
            return row >= 0 && row < boardHeight && col >= 0 && col < boardWidth;
        }

        public static Vector3 WaitingSeat(int seat, int seatCount)
        {
            return Scaled(WaitingX(seat, seatCount), WaitingRowZ, WaitingHeight);
        }

        public static Vector3 InFrontOfWaitingSeat(int seat, int seatCount)
        {
            return Scaled(WaitingX(seat, seatCount), WaitingRowZ - 0.235f - 0.5f * CellSize);
        }

        /// <summary>Offset that keeps the row of waiting places centred.</summary>
        public static float WaitingRowShift(int seatCount) => WaitingX(0, seatCount) - WaitingX(0, Level.WaitingSeats);

        private static float WaitingX(int seat, int seatCount) => (seat - (seatCount - 1) * 0.5f) * CellSize;

        /// <summary>Just before the waiting places. Decides whether the last place or the bus was filled first.</summary>
        public static float LineZ => Scaled(0f, WaitingRowZ - 0.235f - 0.5f * CellSize + 0.03f).z;

        /// <summary>Between the board and the waiting places, for passengers without a place.</summary>
        public static Vector3 SpotInLine(int col, int row, int boardWidth)
        {
            return Scaled((col - (boardWidth - 1) * 0.5f) * CellSize, BoardTopZ + 0.15f - row * 0.14f);
        }

        public static Vector3 BusDoor(int seat)
        {
            return Scaled((1 - seat) * BusDoorSpacing, BusDoorZ);
        }

        public static Vector3 BusSlot(int place)
        {
            return Scaled(BusStopX - place * BusSpacing, BusStopZ);
        }

        public static Vector3 BusExit => Scaled(BusExitX, BusStopZ);

        public static Vector3 LowerEdge(int boardHeight)
        {
            return Scaled(0f, BoardTopZ - boardHeight * CellSize - KerbWidth);
        }

        /// <summary>Points the camera has to show: the lower edge of the board and the bus with its passengers.</summary>
        public static Vector3[] FramedPoints(int boardHeight)
        {
            Vector3 side = Vector3.right * (FramedWidth * 0.5f);
            return new[]
            {
                LowerEdge(boardHeight) - side,
                LowerEdge(boardHeight) + side,
                Scaled(-BusHalfLength, BusStopZ, BusTop),
                Scaled(BusHalfLength, BusStopZ, BusTop),
            };
        }

        private static Vector3 Scaled(float x, float z, float y = 0f)
        {
            return new Vector3(x, y, z - ParkEdgeZ) * BoardScale + new Vector3(0f, 0f, ParkEdgeZ);
        }
    }
}

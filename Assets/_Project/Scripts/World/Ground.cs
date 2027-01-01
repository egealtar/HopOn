using HopOn.Logic;
using UnityEngine;

namespace HopOn.World
{
    /// <summary>Static parts of a level: floor, hedges and the rim around them.</summary>
    public sealed class Ground : MonoBehaviour
    {
        private const int FloorPastBoard = 6;

        [SerializeField] private GameObject floorTilePrefab;
        [SerializeField] private GameObject obstaclePrefab;
        [Tooltip("Rim piece, one cell long. Placed on every side of a cell without a neighbour.")]
        [SerializeField] private GameObject rimPrefab;
        [Tooltip("Road and pavement below the board, scaled with the level. The pivot is on the lower edge of the park.")]
        [SerializeField] private Transform belowPark;

        private Transform _pieces;

        public void Build(Board board)
        {
            Clear();
            belowPark.localScale = Vector3.one * BoardLayout.BoardScale;
            _pieces = new GameObject("Ground").transform;
            _pieces.SetParent(transform, false);
            for (int row = 0; row < board.Height; row++)
            {
                for (int col = 0; col < board.Width; col++)
                {
                    var cell = new GridPos(row, col);
                    CellType type = board.CellAt(cell);
                    if (type == CellType.Floor || type == CellType.Burrow)
                    {
                        Place(floorTilePrefab, BoardLayout.CellToWorld(cell, board.Width), Quaternion.identity);
                    }
                    else if (type == CellType.Obstacle)
                    {
                        Place(obstaclePrefab, BoardLayout.CellToWorld(cell, board.Width), Quaternion.identity);
                    }
                }
            }
            BuildRim(board);
        }

        public void Clear()
        {
            if (_pieces != null)
            {
                _pieces.gameObject.SetActive(false);
                Destroy(_pieces.gameObject);
                _pieces = null;
            }
        }

        private void BuildRim(Board board)
        {
            for (int row = -1; row < board.Height; row++)
            {
                for (int col = -FloorPastBoard; col < board.Width + FloorPastBoard; col++)
                {
                    var cell = new GridPos(row, col);
                    if (!HasGround(board, cell))
                    {
                        continue;
                    }
                    foreach (GridPos beyond in new[] { cell.Up, cell.Down, cell.Left, cell.Right })
                    {
                        if (HasGround(board, beyond))
                        {
                            continue;
                        }
                        Vector3 side = (BoardLayout.CellToWorld(cell, board.Width) + BoardLayout.CellToWorld(beyond, board.Width)) * 0.5f;
                        Quaternion turn = beyond.Row == cell.Row ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                        Place(rimPrefab, side, turn);
                    }
                }
            }
        }

        private static bool HasGround(Board board, GridPos cell)
        {
            return cell.Row < 0 || board.CellAt(cell) != CellType.Void;
        }

        private void Place(GameObject prefab, Vector3 at, Quaternion turn)
        {
            Instantiate(prefab, at, turn, _pieces).transform.localScale *= BoardLayout.BoardScale;
        }
    }
}

using System;
using System.Collections.Generic;

namespace HopOn.Logic
{
    public enum CellType
    {
        Void,
        Floor,
        Obstacle,
        Burrow,
    }

    public sealed class Level
    {
        public const int BusCapacity = 3;

        public const int WaitingSeats = 5;

        public const char VoidCode = ' ';
        public const char FloorCode = '.';
        public const char ObstacleCode = '#';

        private const string Codes = "Use space, '.', '#', R B G Y P O, a small letter for somebody in a box, or ^ v < > for a burrow.";

        private readonly CellType[] _cells;
        private readonly PassengerColor?[] _passengers;
        private readonly bool[] _boxes;

        public string Id { get; }
        public int Width { get; }
        public int Height { get; }
        public float TimeLimitSeconds { get; }
        public IReadOnlyList<PassengerColor> Buses { get; }
        public IReadOnlyList<Burrow> Burrows { get; }

        private Level(string id, int width, int height, CellType[] cells, PassengerColor?[] passengers, bool[] boxes,
                      IReadOnlyList<Burrow> burrows, IReadOnlyList<PassengerColor> buses, float timeLimitSeconds)
        {
            Id = id;
            Width = width;
            Height = height;
            _cells = cells;
            _passengers = passengers;
            _boxes = boxes;
            Burrows = burrows;
            Buses = buses;
            TimeLimitSeconds = timeLimitSeconds;
        }

        public bool InBounds(GridPos p) => p.Row >= 0 && p.Row < Height && p.Col >= 0 && p.Col < Width;

        public CellType CellAt(GridPos p) => InBounds(p) ? _cells[Index(p)] : CellType.Void;

        public PassengerColor? PassengerAt(GridPos p) => InBounds(p) ? _passengers[Index(p)] : null;

        /// <summary>True if the passenger on this cell is in a box. The box hides the colour until the passenger can leave.</summary>
        public bool IsBoxAt(GridPos p) => InBounds(p) && _boxes[Index(p)];

        public bool IsExit(GridPos p) => p.Row == 0 && CellAt(p) == CellType.Floor;

        public IEnumerable<GridPos> AllPositions()
        {
            for (int row = 0; row < Height; row++)
            {
                for (int col = 0; col < Width; col++)
                {
                    yield return new GridPos(row, col);
                }
            }
        }

        private int Index(GridPos p) => p.Row * Width + p.Col;

        public static bool TryCreate(string id, IReadOnlyList<string> rows, string buses, float timeLimitSeconds,
                                     out Level level, out List<string> errors, IReadOnlyList<string> burrows = null)
        {
            if (!TryRead(id, rows, buses, timeLimitSeconds, out var candidate, out errors, burrows))
            {
                level = null;
                return false;
            }
            errors.AddRange(LevelValidator.Validate(candidate));
            level = errors.Count == 0 ? candidate : null;
            return level != null;
        }

        /// <summary>Only parses the text. LevelValidator checks whether the level can be played.</summary>
        public static bool TryRead(string id, IReadOnlyList<string> rows, string buses, float timeLimitSeconds,
                                   out Level level, out List<string> errors, IReadOnlyList<string> burrows = null)
        {
            errors = new List<string>();
            level = null;

            int height = rows?.Count ?? 0;
            int width = 0;
            for (int r = 0; r < height; r++)
            {
                width = Math.Max(width, rows[r]?.Length ?? 0);
            }
            if (height == 0 || width == 0)
            {
                errors.Add("The board is empty: 'cells' needs at least one row.");
                return false;
            }

            var cells = new CellType[width * height];
            var passengers = new PassengerColor?[width * height];
            var boxes = new bool[width * height];
            var holes = new List<Burrow>();
            for (int r = 0; r < height; r++)
            {
                string row = rows[r] ?? string.Empty;
                for (int c = 0; c < width; c++)
                {
                    char code = c < row.Length ? row[c] : VoidCode;
                    var cell = new GridPos(r, c);
                    int i = r * width + c;
                    if (code == VoidCode)
                    {
                        cells[i] = CellType.Void;
                    }
                    else if (code == FloorCode)
                    {
                        cells[i] = CellType.Floor;
                    }
                    else if (code == ObstacleCode)
                    {
                        cells[i] = CellType.Obstacle;
                    }
                    else if (TryParseBurrow(code, cell, out GridPos door))
                    {
                        cells[i] = CellType.Burrow;
                        string friends = holes.Count < (burrows?.Count ?? 0) ? burrows[holes.Count] : string.Empty;
                        holes.Add(new Burrow(cell, door, ReadColours(friends, $"in the burrow at {cell}", errors)));
                    }
                    else if (PassengerColorCodes.TryParse(code, out var color))
                    {
                        cells[i] = CellType.Floor;
                        passengers[i] = color;
                        boxes[i] = char.IsLower(code);
                    }
                    else
                    {
                        errors.Add($"Unknown cell '{code}' at row {r}, column {c}. {Codes}");
                    }
                }
            }
            if (burrows != null && burrows.Count > holes.Count)
            {
                errors.Add($"'burrows' has {burrows.Count} entries, but 'cells' has {holes.Count} burrows.");
            }
            List<PassengerColor> busColors = ReadColours(buses, "for a bus", errors);

            if (errors.Count > 0)
            {
                return false;
            }
            level = new Level(id, width, height, cells, passengers, boxes, holes.AsReadOnly(), busColors.AsReadOnly(), timeLimitSeconds);
            return true;
        }

        private static bool TryParseBurrow(char code, GridPos cell, out GridPos door)
        {
            switch (code)
            {
                case '^': door = cell.Up; return true;
                case 'v': door = cell.Down; return true;
                case '<': door = cell.Left; return true;
                case '>': door = cell.Right; return true;
                default: door = cell; return false;
            }
        }

        private static List<PassengerColor> ReadColours(string codes, string where, List<string> errors)
        {
            var colours = new List<PassengerColor>();
            foreach (char code in codes ?? string.Empty)
            {
                if (PassengerColorCodes.TryParse(code, out var color))
                {
                    colours.Add(color);
                }
                else
                {
                    errors.Add($"Unknown colour '{code}' {where}. Use R B G Y P O.");
                }
            }
            return colours;
        }
    }
}

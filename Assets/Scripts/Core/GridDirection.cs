using UnityEngine;

namespace ArrowEscape
{
    /// <summary>Eight compass directions, clockwise, in 45-degree steps. Even values are the 4 orthogonal ones.</summary>
    public enum GridDirection
    {
        None = -1,
        Up = 0,
        UpRight = 1,
        Right = 2,
        DownRight = 3,
        Down = 4,
        DownLeft = 5,
        Left = 6,
        UpLeft = 7,
    }

    public static class GridDirections
    {
        /// <summary>All 8 directions, clockwise from Up (index = (int)GridDirection).</summary>
        public static readonly Vector2Int[] Vectors =
        {
            new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 0), new Vector2Int(1, -1),
            new Vector2Int(0, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 0), new Vector2Int(-1, 1),
        };

        /// <summary>The 4 orthogonal directions.</summary>
        public static readonly Vector2Int[] Orthogonal = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public static Vector2Int ToVector(this GridDirection d) => d == GridDirection.None ? Vector2Int.zero : Vectors[(int)d];

        public static GridDirection FromVector(Vector2Int v)
        {
            for (int i = 0; i < Vectors.Length; i++)
                if (Vectors[i] == v) return (GridDirection)i;
            return GridDirection.None;
        }

        public static GridDirection Opposite(this GridDirection d) => d == GridDirection.None ? d : (GridDirection)(((int)d + 4) % 8);

        /// <summary>Rotates clockwise by <paramref name="steps"/> × 45 degrees (negative = counter-clockwise).</summary>
        public static GridDirection Rotate(this GridDirection d, int steps) =>
            d == GridDirection.None ? d : (GridDirection)((((int)d + steps) % 8 + 8) % 8);

        public static bool IsDiagonal(Vector2Int step) => step.x != 0 && step.y != 0;

        /// <summary>Rotation (degrees around Z) for something modelled pointing +Y.</summary>
        public static float Angle(Vector2 dir) => Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;

        /// <summary>
        /// True when two cells are adjacent: sharing an edge, or (when <paramref name="allowDiagonals"/>) a corner.
        /// No gaps / jumps either way.
        /// </summary>
        public static bool AreNeighbors(Vector2Int a, Vector2Int b, bool allowDiagonals = false)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return allowDiagonals ? Mathf.Max(dx, dy) == 1 : dx + dy == 1;
        }
    }
}

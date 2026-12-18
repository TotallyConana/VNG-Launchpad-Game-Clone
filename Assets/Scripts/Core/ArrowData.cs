using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// One arrow on the board: an ordered chain of grid cells from TAIL (index 0) to HEAD/TIP (last index).
    /// The arrow's facing direction is always derived from its last segment (head minus the cell before it),
    /// so an arrow needs at least two cells to have a direction.
    /// </summary>
    [Serializable]
    public class ArrowData
    {
        public const int MinLength = 2;

        [Tooltip("Cells from tail (first) to head/tip (last).")]
        public List<Vector2Int> cells = new List<Vector2Int>();

        [Tooltip("Palette slot (0 = first board palette colour). -1 = automatic colour.")]
        public int colorSlot = -1;

        [Tooltip("Legacy custom colour, used only when Color Slot is -1. Alpha 0 = automatic palette colour.")]
        public Color color = new Color(0, 0, 0, 0);

        public ArrowData() { }

        public ArrowData(IEnumerable<Vector2Int> points, Color? color = null)
        {
            cells = new List<Vector2Int>(points);
            if (color.HasValue) this.color = color.Value;
        }

        public int Length => cells.Count;
        public Vector2Int Tail => cells[0];
        public Vector2Int Head => cells[cells.Count - 1];

        /// <summary>Unit grid vector the tip points to (e.g. (1,0) = right). Zero if the arrow is too short.</summary>
        public Vector2Int Direction => cells.Count < MinLength ? Vector2Int.zero : cells[cells.Count - 1] - cells[cells.Count - 2];

        public GridDirection Facing => GridDirections.FromVector(Direction);

        /// <summary>True if any step of the arrow is diagonal (needs a level with diagonals allowed).</summary>
        public bool HasDiagonalStep
        {
            get
            {
                for (int i = 1; i < cells.Count; i++)
                    if (GridDirections.IsDiagonal(cells[i] - cells[i - 1])) return true;
                return false;
            }
        }

        /// <summary>Index counted from the head (head = 0, tail = Length-1). -1 if the cell isn't part of this arrow.</summary>
        public int IndexFromHead(Vector2Int cell)
        {
            int i = cells.IndexOf(cell);
            return i < 0 ? -1 : cells.Count - 1 - i;
        }

        public ArrowData Clone() => new ArrowData(cells, color) { colorSlot = colorSlot };

        public override string ToString() => $"Arrow(len {Length}, head {Head} facing {Facing})";
    }
}

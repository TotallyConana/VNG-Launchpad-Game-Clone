using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// Builds one arrow point by point on an <see cref="ArrowGrid"/>, enforcing the placement rules:
    ///   A. consecutive points are neighbours (no gaps / jumps; 45-degree steps only if the grid allows diagonals)
    ///   B. no point is revisited (the arrow can't cross itself)
    ///   C. no point overlaps another arrow, and no diagonal step crosses another diagonal segment
    ///   +  turns are at most 90 degrees (no 135-degree hairpins)
    ///   D. at least 2 points before it can be committed (one segment gives the direction)
    /// The first point is the TAIL, the latest point is the TIP; the tip's direction is always
    /// (tip - previous point), so it updates live as the arrow grows and turns.
    /// Pure C#: used by the Scene-view editor tool, the runtime placer and the level generator.
    /// </summary>
    public class ArrowPlacer
    {
        readonly ArrowGrid _grid;
        readonly List<Vector2Int> _points = new List<Vector2Int>();

        public ArrowPlacer(ArrowGrid grid) { _grid = grid; }

        public ArrowGrid Grid => _grid;
        public bool IsActive => _points.Count > 0;
        public int Length => _points.Count;
        public IReadOnlyList<Vector2Int> Points => _points;
        public PlacementResult LastResult { get; private set; } = PlacementResult.NotStarted;

        public Vector2Int Tip => _points[_points.Count - 1];
        public bool HasDirection => _points.Count >= ArrowData.MinLength;
        /// <summary>Direction of the tip, or zero while the arrow is a single point.</summary>
        public Vector2Int TipDirection => HasDirection ? _points[_points.Count - 1] - _points[_points.Count - 2] : Vector2Int.zero;
        public bool CanCommit => _points.Count >= ArrowData.MinLength;

        /// <summary>Starts a new arrow at <paramref name="tail"/>. Cancels any arrow in progress.</summary>
        public PlacementResult Begin(Vector2Int tail)
        {
            _points.Clear();
            return LastResult = Add(tail);
        }

        /// <summary>
        /// Tries to add the next point. Dropping a point onto the previous point removes the current tip
        /// (backtracking), which makes drag-to-draw feel natural.
        /// </summary>
        public PlacementResult TryAdd(Vector2Int cell)
        {
            if (_points.Count == 0) return LastResult = PlacementResult.NotStarted;
            if (cell == Tip) return LastResult = PlacementResult.Unchanged;
            if (_points.Count >= 2 && cell == _points[_points.Count - 2])
            {
                _points.RemoveAt(_points.Count - 1);
                return LastResult = PlacementResult.Backtracked;
            }
            return LastResult = Add(cell);
        }

        /// <summary>
        /// For fast mouse drags that skip cells: walks one neighbour step at a time toward
        /// <paramref name="target"/> (orthogonal grids: current heading if it helps, else the larger axis first;
        /// diagonal grids: diagonal steps while both axes differ), stopping at the first rule violation.
        /// Every step still goes through <see cref="TryAdd"/>, so the rules are never bypassed.
        /// </summary>
        public PlacementResult TryExtendTowards(Vector2Int target)
        {
            if (_points.Count == 0) return LastResult = PlacementResult.NotStarted;
            var result = PlacementResult.Unchanged;
            int guard = _grid.Width + _grid.Height + 2;
            while (Tip != target && guard-- > 0)
            {
                var d = target - Tip;
                Vector2Int step;
                if (_grid.AllowDiagonals)
                {
                    // king-move: go diagonally while both axes still differ, then straight
                    step = new Vector2Int(System.Math.Sign(d.x), System.Math.Sign(d.y));
                    result = TryAdd(Tip + step);
                    if (result != PlacementResult.Ok && result != PlacementResult.Backtracked) break;
                    continue;
                }
                // keep going in the current direction if it still helps, otherwise take the bigger axis first
                var cur = TipDirection;
                if (cur.x != 0 && Mathf.Sign(d.x) == cur.x && d.x != 0) step = cur;
                else if (cur.y != 0 && Mathf.Sign(d.y) == cur.y && d.y != 0) step = cur;
                else if (Mathf.Abs(d.x) >= Mathf.Abs(d.y)) step = new Vector2Int((int)Mathf.Sign(d.x), 0);
                else step = new Vector2Int(0, (int)Mathf.Sign(d.y));

                result = TryAdd(Tip + step);
                if (result != PlacementResult.Ok && result != PlacementResult.Backtracked) break;
            }
            return LastResult = result;
        }

        /// <summary>Removes the tip. Returns false when nothing is left.</summary>
        public bool RemoveLast()
        {
            if (_points.Count == 0) return false;
            _points.RemoveAt(_points.Count - 1);
            LastResult = PlacementResult.Backtracked;
            return _points.Count > 0;
        }

        /// <summary>Adds the finished arrow to the grid (rule D enforced here) and resets the placer.</summary>
        public PlacementResult Commit(out int arrowId, Color? color = null)
        {
            arrowId = ArrowGrid.Empty;
            if (_points.Count == 0) return LastResult = PlacementResult.NotStarted;
            if (_points.Count < ArrowData.MinLength) return LastResult = PlacementResult.TooShort;
            var r = _grid.TryAddArrow(new ArrowData(_points, color), out arrowId);
            if (r == PlacementResult.Ok) _points.Clear();
            return LastResult = r;
        }

        /// <summary>Returns the in-progress arrow without adding it to the grid.</summary>
        public ArrowData Peek(Color? color = null) => new ArrowData(_points, color);

        public void Cancel()
        {
            _points.Clear();
            LastResult = PlacementResult.NotStarted;
        }

        PlacementResult Add(Vector2Int cell)
        {
            var r = ArrowRules.CanAppend(_grid, _points, cell);
            if (r == PlacementResult.Ok) _points.Add(cell);
            return r;
        }
    }
}

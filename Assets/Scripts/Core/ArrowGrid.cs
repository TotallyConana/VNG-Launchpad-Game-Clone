using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// The base grid (pure C#, no MonoBehaviour): knows which arrow occupies each cell, where every
    /// arrow's head is and which way it points, and answers "can this arrow leave the board right now?".
    /// Cell (0,0) is bottom-left; x grows right, y grows up.
    ///
    /// With <see cref="AllowDiagonals"/> arrows may also take 45-degree steps. A diagonal step between cells
    /// A and D of a 2x2 block "crosses" the opposite diagonal B-C. Two things can collide: cells (as before),
    /// and a diagonal move against another diagonal segment joining B and C ("crossing-only" rule: two
    /// unconnected arrows on B and C leave a gap the line passes through).
    /// </summary>
    public class ArrowGrid
    {
        public const int Empty = -1;

        public int Width { get; }
        public int Height { get; }
        public bool AllowDiagonals { get; }

        readonly int[] _occupancy;   // arrow id per cell
        readonly int[] _cellIndex;   // index of the cell inside its arrow (0 = tail)
        readonly Dictionary<int, ArrowData> _arrows = new Dictionary<int, ArrowData>();
        int _nextId;

        /// <summary>Raised after an arrow is added or removed. Argument: arrow id.</summary>
        public event Action<int> ArrowAdded;
        public event Action<int> ArrowRemoved;

        public ArrowGrid(int width, int height, bool allowDiagonals = false)
        {
            if (width < 1 || height < 1) throw new ArgumentException("Grid must be at least 1x1");
            Width = width;
            Height = height;
            AllowDiagonals = allowDiagonals;
            _occupancy = new int[width * height];
            _cellIndex = new int[width * height];
            for (int i = 0; i < _occupancy.Length; i++) _occupancy[i] = Empty;
        }

        public static ArrowGrid FromLevel(ArrowLevel level)
        {
            var grid = new ArrowGrid(level.width, level.height, level.allowDiagonals);
            for (int i = 0; i < level.arrows.Count; i++)
            {
                var r = grid.TryAddArrow(level.arrows[i].Clone(), out _);
                if (r != PlacementResult.Ok)
                    Debug.LogWarning($"[ArrowGrid] Level '{level.name}' arrow #{i} skipped: {ArrowRules.Describe(r)}");
            }
            return grid;
        }

        public ArrowGrid Clone()
        {
            var g = new ArrowGrid(Width, Height, AllowDiagonals);
            foreach (var kv in _arrows) g.InsertUnchecked(kv.Key, kv.Value.Clone());
            g._nextId = _nextId;
            return g;
        }

        // ------------------------------------------------------------------ queries

        public int ArrowCount => _arrows.Count;
        public IEnumerable<int> ArrowIds => _arrows.Keys;
        public bool HasArrow(int id) => _arrows.ContainsKey(id);
        public ArrowData GetArrow(int id) => _arrows.TryGetValue(id, out var a) ? a : null;

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Width && c.y < Height;
        public bool IsFree(Vector2Int c) => InBounds(c) && _occupancy[Index(c)] == Empty;

        /// <summary>Arrow id at a cell, or <see cref="Empty"/>.</summary>
        public int GetArrowAt(Vector2Int c) => InBounds(c) ? _occupancy[Index(c)] : Empty;

        /// <summary>Index from the head (head = 0) of the arrow occupying <paramref name="c"/>, or -1.</summary>
        public int IndexFromHeadAt(Vector2Int c)
        {
            int id = GetArrowAt(c);
            return id == Empty ? -1 : _arrows[id].Length - 1 - _cellIndex[Index(c)];
        }

        public Vector2Int GetHead(int id) => _arrows[id].Head;
        public Vector2Int GetDirection(int id) => _arrows[id].Direction;

        /// <summary>
        /// If moving from <paramref name="from"/> to <paramref name="to"/> is a diagonal step that crosses a
        /// diagonal segment of an arrow on the grid, returns that arrow's id; otherwise <see cref="Empty"/>.
        /// <paramref name="tailSideIndexFromHead"/> is the index (from head) of the segment's tail-side cell;
        /// the segment exists as long as that cell is still part of the body.
        /// </summary>
        public int GetCrossingArrow(Vector2Int from, Vector2Int to, out int tailSideIndexFromHead)
        {
            tailSideIndexFromHead = -1;
            var step = to - from;
            if (!GridDirections.IsDiagonal(step)) return Empty;
            var b = new Vector2Int(to.x, from.y);
            var c = new Vector2Int(from.x, to.y);
            int idB = GetArrowAt(b), idC = GetArrowAt(c);
            if (idB == Empty || idB != idC) return Empty;
            int iB = _cellIndex[Index(b)], iC = _cellIndex[Index(c)];
            if (Mathf.Abs(iB - iC) != 1) return Empty;          // same arrow but not joined by that segment
            tailSideIndexFromHead = _arrows[idB].Length - 1 - Mathf.Min(iB, iC);
            return idB;
        }

        // ------------------------------------------------------------------ rays

        /// <summary>Cells from the one in front of the head up to the board edge, in travel order.</summary>
        public IEnumerable<Vector2Int> CellsInFront(int id)
        {
            var a = _arrows[id];
            var dir = a.Direction;
            for (var c = a.Head + dir; InBounds(c); c += dir) yield return c;
        }

        /// <summary>Number of cells between the head and the board edge.</summary>
        public int DistanceToEdge(int id)
        {
            int n = 0;
            foreach (var _ in CellsInFront(id)) n++;
            return n;
        }

        /// <summary>
        /// Finds what stops the arrow from sliding out. The arrow moves like a snake (body follows the head),
        /// so only the head's ray matters: each cell on it, and (diagonal arrows) each diagonal segment the
        /// head would cut through on the way. Its own body only blocks if it would still be there when the
        /// head arrives: own cell/segment whose tail-side index is j, reached after k steps, blocks when k + j &lt; Length.
        /// </summary>
        /// <param name="blockerId">Blocking arrow id (== id when the arrow blocks itself).</param>
        /// <param name="steps">How many steps the head travels before touching the blocker (1 = adjacent).</param>
        /// <returns>True if blocked.</returns>
        public bool TryGetBlocker(int id, out int blockerId, out int steps)
        {
            var a = _arrows[id];
            int k = 0;
            var prev = a.Head;
            foreach (var c in CellsInFront(id))
            {
                k++;
                int x = GetCrossingArrow(prev, c, out int j);
                if (x != Empty && (x != id || k + j < a.Length)) { blockerId = x; steps = k; return true; }

                int o = _occupancy[Index(c)];
                if (o != Empty && (o != id || k + IndexFromHeadAt(c) < a.Length)) { blockerId = o; steps = k; return true; }
                prev = c;
            }
            blockerId = Empty;
            steps = k;
            return false;
        }

        public bool CanEscape(int id) => !TryGetBlocker(id, out _, out _);

        /// <summary>Every distinct arrow on this arrow's ray (not just the first). Used by the scanner.</summary>
        public void GetAllBlockers(int id, HashSet<int> result, out bool selfBlocked)
        {
            result.Clear();
            selfBlocked = false;
            var a = _arrows[id];
            int k = 0;
            var prev = a.Head;
            foreach (var c in CellsInFront(id))
            {
                k++;
                int x = GetCrossingArrow(prev, c, out int j);
                if (x == id) { if (k + j < a.Length) selfBlocked = true; }
                else if (x != Empty) result.Add(x);

                int o = _occupancy[Index(c)];
                if (o == id) { if (k + IndexFromHeadAt(c) < a.Length) selfBlocked = true; }
                else if (o != Empty) result.Add(o);
                prev = c;
            }
        }

        // ------------------------------------------------------------------ mutation

        /// <summary>Adds an arrow after checking the placement rules. Returns the new id via <paramref name="id"/>.</summary>
        public PlacementResult TryAddArrow(ArrowData arrow, out int id)
        {
            id = Empty;
            var r = ArrowRules.ValidatePath(this, arrow.cells);
            if (r != PlacementResult.Ok) return r;
            id = _nextId++;
            InsertUnchecked(id, arrow);
            ArrowAdded?.Invoke(id);
            return PlacementResult.Ok;
        }

        /// <summary>
        /// Flips an arrow end to end: its tail cell becomes the tip, pointing the way the first segment leads out of it.
        /// The cells don't change, so the board stays valid (the placement rules read the same both ways).
        /// </summary>
        public bool ReverseArrow(int id)
        {
            if (!_arrows.TryGetValue(id, out var a)) return false;
            a.cells.Reverse();
            for (int i = 0; i < a.cells.Count; i++) _cellIndex[Index(a.cells[i])] = i;
            return true;
        }

        public bool RemoveArrow(int id)
        {
            if (!_arrows.TryGetValue(id, out var a)) return false;
            foreach (var c in a.cells) _occupancy[Index(c)] = Empty;
            _arrows.Remove(id);
            ArrowRemoved?.Invoke(id);
            return true;
        }

        public void Clear()
        {
            foreach (var id in new List<int>(_arrows.Keys)) RemoveArrow(id);
        }


        void InsertUnchecked(int id, ArrowData arrow)
        {
            _arrows[id] = arrow;
            for (int i = 0; i < arrow.cells.Count; i++)
            {
                int ix = Index(arrow.cells[i]);
                _occupancy[ix] = id;
                _cellIndex[ix] = i;
            }
        }

        int Index(Vector2Int c) => c.y * Width + c.x;
    }
}

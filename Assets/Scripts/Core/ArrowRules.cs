using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    public enum PlacementResult
    {
        Ok,
        /// <summary>Point lies outside the board.</summary>
        OutOfBounds,
        /// <summary>Rule A: consecutive points must be neighbours (no gaps; diagonals only when the level allows them).</summary>
        NotNeighbor,
        /// <summary>Rule B: a point may not be visited twice (the arrow can't cross itself).</summary>
        Revisit,
        /// <summary>Rule C: the point is already used by another arrow.</summary>
        Overlap,
        /// <summary>Rule D: an arrow needs at least two points to have a direction.</summary>
        TooShort,
        /// <summary>Rules B/C for diagonals: a 45-degree step would cut through a diagonal segment (own or another arrow's).</summary>
        Crosses,
        /// <summary>Turn sharper than 90 degrees (a 135-degree hairpin); such arrows are hard to read.</summary>
        TurnTooSharp,
        /// <summary>No arrow is being placed.</summary>
        NotStarted,
        /// <summary>The point removed the last point (dragging back onto the previous cell).</summary>
        Backtracked,
        /// <summary>The point is already the tip; nothing changed.</summary>
        Unchanged,
    }

    /// <summary>
    /// The placement rules (A-D) in one place, so the editor tool, the runtime placer,
    /// the level generator and level loading all agree.
    /// </summary>
    public static class ArrowRules
    {
        /// <summary>Checks whether <paramref name="next"/> may be appended to <paramref name="points"/>.</summary>
        /// <param name="ignoreArrowId">Arrow id whose cells don't count as overlap (e.g. when re-validating an existing arrow).</param>
        public static PlacementResult CanAppend(ArrowGrid grid, IReadOnlyList<Vector2Int> points, Vector2Int next, int ignoreArrowId = ArrowGrid.Empty)
        {
            if (!grid.InBounds(next)) return PlacementResult.OutOfBounds;

            int occupant = grid.GetArrowAt(next);
            if (occupant != ArrowGrid.Empty && occupant != ignoreArrowId) return PlacementResult.Overlap;   // C

            if (points.Count > 0)
            {
                var last = points[points.Count - 1];
                if (!GridDirections.AreNeighbors(last, next, grid.AllowDiagonals)) return PlacementResult.NotNeighbor; // A
                for (int i = 0; i < points.Count; i++)
                    if (points[i] == next) return PlacementResult.Revisit;                                             // B

                // max 90-degree turn: the new step may not point backwards relative to the previous one.
                // Orthogonal grids only ever hit this via a reversal (already a revisit); with diagonals it
                // rejects the 135-degree hairpin, e.g. up-right then down.
                if (points.Count >= 2)
                {
                    var prevStep = last - points[points.Count - 2];
                    var step = next - last;
                    if (prevStep.x * step.x + prevStep.y * step.y < 0) return PlacementResult.TurnTooSharp;
                }

                if (GridDirections.IsDiagonal(next - last))
                {
                    // the step last->next crosses the diagonal between these two corner cells
                    var b = new Vector2Int(next.x, last.y);
                    var c = new Vector2Int(last.x, next.y);
                    int crossing = grid.GetCrossingArrow(last, next, out _);
                    if (crossing != ArrowGrid.Empty && crossing != ignoreArrowId) return PlacementResult.Crosses;        // C
                    if (AreConsecutive(points, b, c)) return PlacementResult.Crosses;                                    // B
                }
            }
            return PlacementResult.Ok;
        }

        static bool AreConsecutive(IReadOnlyList<Vector2Int> points, Vector2Int a, Vector2Int b)
        {
            for (int i = 1; i < points.Count; i++)
                if (points[i - 1] == a && points[i] == b || points[i - 1] == b && points[i] == a) return true;
            return false;
        }

        /// <summary>Validates a complete arrow path against rules A-D.</summary>
        public static PlacementResult ValidatePath(ArrowGrid grid, IReadOnlyList<Vector2Int> cells, int ignoreArrowId = ArrowGrid.Empty)
        {
            if (cells == null || cells.Count < ArrowData.MinLength) return PlacementResult.TooShort;                // D
            var partial = new List<Vector2Int>(cells.Count);
            foreach (var c in cells)
            {
                var r = CanAppend(grid, partial, c, ignoreArrowId);
                if (r != PlacementResult.Ok) return r;
                partial.Add(c);
            }
            return PlacementResult.Ok;
        }

        public static string Describe(PlacementResult r)
        {
            switch (r)
            {
                case PlacementResult.Ok: return "OK";
                case PlacementResult.OutOfBounds: return "Outside the grid";
                case PlacementResult.NotNeighbor: return "Rule A: points must be neighbours (no gaps; diagonals only if the level allows)";
                case PlacementResult.Revisit: return "Rule B: arrow can't revisit / cross itself";
                case PlacementResult.Overlap: return "Rule C: cell belongs to another arrow";
                case PlacementResult.Crosses: return "Diagonal step would cross an arrow's diagonal";
                case PlacementResult.TurnTooSharp: return "Turn too sharp: max 90 degrees (no hairpins)";
                case PlacementResult.TooShort: return "Rule D: needs at least 2 points";
                case PlacementResult.NotStarted: return "No arrow in progress";
                case PlacementResult.Backtracked: return "Removed last point";
                case PlacementResult.Unchanged: return "Already the tip";
                default: return r.ToString();
            }
        }
    }
}

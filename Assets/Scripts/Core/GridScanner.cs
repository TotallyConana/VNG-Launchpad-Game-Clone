using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ArrowEscape
{
    /// <summary>
    /// Decides whether a board can be fully cleared, and explains why not.
    ///
    /// Key fact: removing an arrow only ever frees cells, so an arrow that can escape now can still escape
    /// after any other removal. That makes the puzzle a dependency graph ("A waits for B" when B sits on A's
    /// ray). The board is solvable exactly when that graph has no cycle and no arrow blocks itself, and a
    /// topological order of it is a valid solution. No search or backtracking is needed.
    /// With diagonals this still holds: a blocker is a cell or a diagonal segment of another arrow, and
    /// removing arrows only ever removes those.
    /// </summary>
    public static class GridScanner
    {
        public class Deadlock
        {
            /// <summary>Arrow ids in the cycle, each waiting for the next (last waits for first).</summary>
            public List<int> Cycle = new List<int>();
            /// <summary>Two arrows whose heads face each other on the same row/column.</summary>
            public bool IsHeadOn;
        }

        public class Report
        {
            public bool IsSolvable;
            /// <summary>A valid tap order that clears the board (only the clearable part when unsolvable).</summary>
            public List<int> SolutionOrder = new List<int>();
            /// <summary>Arrows that can escape right now (useful for hints).</summary>
            public List<int> FreeNow = new List<int>();
            /// <summary>Arrows that can never escape (every reason below, plus arrows waiting on those).</summary>
            public List<int> Stuck = new List<int>();
            /// <summary>Arrows that are part of a dependency cycle (arrows waiting on each other).</summary>
            public List<int> StuckInCycle = new List<int>();
            /// <summary>Stuck only because an arrow it waits on is stuck (fixing that one frees it).</summary>
            public List<int> WaitingOnStuck = new List<int>();
            /// <summary>Arrows whose own body sits in front of their head.</summary>
            public List<int> SelfBlocked = new List<int>();
            /// <summary>Cycles of arrows waiting on each other (e.g. two arrows pointing at each other).</summary>
            public List<Deadlock> Deadlocks = new List<Deadlock>();
            /// <summary>For each arrow: the arrows standing on its ray.</summary>
            public Dictionary<int, HashSet<int>> BlockedBy = new Dictionary<int, HashSet<int>>();

            public string Summary()
            {
                var sb = new StringBuilder();
                sb.AppendLine(IsSolvable
                    ? $"SOLVABLE - {SolutionOrder.Count} arrows, {FreeNow.Count} free at start."
                    : $"NOT SOLVABLE - {Stuck.Count} arrow(s) can never escape.");
                if (StuckInCycle.Count > 0)
                    sb.AppendLine("  Stuck in a cycle: " + string.Join(", ", StuckInCycle.Select(i => "#" + i)));
                foreach (var d in Deadlocks)
                    sb.AppendLine((d.IsHeadOn ? "  Head-on: " : "  Deadlock cycle: ") + string.Join(" -> ", d.Cycle.Select(i => "#" + i)) + " -> #" + d.Cycle[0]);
                foreach (var s in SelfBlocked)
                    sb.AppendLine($"  #{s} is blocked by its own body.");
                if (WaitingOnStuck.Count > 0)
                    sb.AppendLine("  Waiting on the above: " + string.Join(", ", WaitingOnStuck.Select(i => "#" + i)));
                if (IsSolvable && SolutionOrder.Count > 0)
                    sb.AppendLine("  Order: " + string.Join(", ", SolutionOrder.Select(i => "#" + i)));
                return sb.ToString().TrimEnd();
            }
        }

        public static Report Scan(ArrowGrid grid)
        {
            var report = new Report();
            var ids = grid.ArrowIds.ToList();
            var waitsOn = report.BlockedBy;                                  // A -> {B : B blocks A}
            var blocks = ids.ToDictionary(i => i, _ => new List<int>());     // B -> [A : B blocks A]
            var remaining = new Dictionary<int, int>();                     // number of blockers left
            var selfBlocked = new HashSet<int>();

            var tmp = new HashSet<int>();
            foreach (var id in ids)
            {
                grid.GetAllBlockers(id, tmp, out bool self);
                waitsOn[id] = new HashSet<int>(tmp);
                foreach (var b in tmp) blocks[b].Add(id);
                remaining[id] = tmp.Count;
                if (self) { report.SelfBlocked.Add(id); selfBlocked.Add(id); }
            }

            // Kahn's algorithm: repeatedly remove arrows with no blockers left.
            var queue = new Queue<int>();
            foreach (var id in ids)
                if (remaining[id] == 0 && !selfBlocked.Contains(id)) { queue.Enqueue(id); report.FreeNow.Add(id); }

            var removed = new HashSet<int>();
            while (queue.Count > 0)
            {
                int id = queue.Dequeue();
                removed.Add(id);
                report.SolutionOrder.Add(id);
                foreach (var dependent in blocks[id])
                    if (--remaining[dependent] == 0 && !selfBlocked.Contains(dependent)) queue.Enqueue(dependent);
            }

            report.Stuck = ids.Where(i => !removed.Contains(i)).ToList();
            report.IsSolvable = report.Stuck.Count == 0;
            if (!report.IsSolvable)
            {
                FindDeadlocks(grid, report);
                report.StuckInCycle.Sort();
                var root = new HashSet<int>(report.StuckInCycle.Concat(report.SelfBlocked));
                report.WaitingOnStuck = report.Stuck.Where(i => !root.Contains(i)).ToList();
            }
            return report;
        }

        /// <summary>Arrows that can leave right now (cheap; no full scan).</summary>
        public static List<int> FindFreeArrows(ArrowGrid grid) => grid.ArrowIds.Where(grid.CanEscape).ToList();

        // Tarjan SCC over the stuck arrows; every SCC with more than one arrow contains at least one cycle.
        static void FindDeadlocks(ArrowGrid grid, Report report)
        {
            var stuck = new HashSet<int>(report.Stuck);
            int index = 0;
            var idx = new Dictionary<int, int>();
            var low = new Dictionary<int, int>();
            var onStack = new HashSet<int>();
            var stack = new Stack<int>();
            var sccs = new List<List<int>>();

            void Strong(int v)
            {
                idx[v] = low[v] = index++;
                stack.Push(v); onStack.Add(v);
                foreach (var w in report.BlockedBy[v])
                {
                    if (!stuck.Contains(w)) continue;
                    if (!idx.ContainsKey(w)) { Strong(w); low[v] = System.Math.Min(low[v], low[w]); }
                    else if (onStack.Contains(w)) low[v] = System.Math.Min(low[v], idx[w]);
                }
                if (low[v] == idx[v])
                {
                    var scc = new List<int>();
                    int w;
                    do { w = stack.Pop(); onStack.Remove(w); scc.Add(w); } while (w != v);
                    if (scc.Count > 1) sccs.Add(scc);
                }
            }

            foreach (var v in report.Stuck) if (!idx.ContainsKey(v)) Strong(v);

            foreach (var scc in sccs)
            {
                foreach (var v in scc) report.StuckInCycle.Add(v);
                var cycle = ExtractCycle(scc, report.BlockedBy);
                var d = new Deadlock { Cycle = cycle };
                if (cycle.Count == 2)
                {
                    var a = grid.GetArrow(cycle[0]);
                    var b = grid.GetArrow(cycle[1]);
                    var between = b.Head - a.Head;
                    d.IsHeadOn = a.Facing.Opposite() == b.Facing &&
                                 between.x * a.Direction.x + between.y * a.Direction.y > 0 &&   // b is ahead of a
                                 between.x * a.Direction.y - between.y * a.Direction.x == 0;     // on a's line (works for diagonals too)
                }
                report.Deadlocks.Add(d);
            }
        }

        // Walk "waits on" edges inside the SCC until a node repeats; the loop is a simple cycle.
        static List<int> ExtractCycle(List<int> scc, Dictionary<int, HashSet<int>> waitsOn)
        {
            var inScc = new HashSet<int>(scc);
            var path = new List<int>();
            var pos = new Dictionary<int, int>();
            int v = scc.Min();
            while (!pos.ContainsKey(v))
            {
                pos[v] = path.Count;
                path.Add(v);
                v = waitsOn[v].Where(inScc.Contains).Min();
            }
            return path.GetRange(pos[v], path.Count - pos[v]);
        }
    }
}

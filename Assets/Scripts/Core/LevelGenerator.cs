using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// Random level generator that only ever produces solvable boards: every arrow is drawn with
    /// <see cref="ArrowPlacer"/> (so the placement rules hold) and kept only if <see cref="GridScanner"/> still says
    /// the board can be cleared.
    /// </summary>
    public static class LevelGenerator
    {
        public struct Settings
        {
            public int width, height;
            public int minLength, maxLength;
            [Range(0, 1)] public float turnChance;
            [Range(0, 1)] public float targetFill;
            public int seed;
            /// <summary>Allow 45-degree steps.</summary>
            public bool allowDiagonals;
            /// <summary>With diagonals: chance a walk starts diagonal / prefers a 45-degree turn over 90.</summary>
            [Range(0, 1)] public float diagonalChance;

            public static Settings Default(int w, int h, int seed, bool allowDiagonals = false, float diagonalChance = 0.35f) => new Settings
            {
                width = w, height = h, minLength = 2, maxLength = 7,
                turnChance = 0.35f, targetFill = 0.85f, seed = seed,
                allowDiagonals = allowDiagonals, diagonalChance = diagonalChance,
            };

            /// <summary>Defaults with the diagonal options taken from <see cref="ArrowEscapeSettings"/>.</summary>
            public static Settings FromProjectSettings(int w, int h, int seed)
            {
                var ps = ArrowEscapeSettings.Instance;
                return Default(w, h, seed, ps.generatedLevelsAllowDiagonals, ps.generatedDiagonalChance);
            }
        }

        public static ArrowGrid Generate(Settings s)
        {
            var rng = new System.Random(s.seed);
            var grid = new ArrowGrid(s.width, s.height, s.allowDiagonals);
            var placer = new ArrowPlacer(grid);
            int targetCells = Mathf.RoundToInt(s.width * s.height * s.targetFill);
            int used = 0;

            var starts = new List<Vector2Int>();
            for (int y = 0; y < s.height; y++)
                for (int x = 0; x < s.width; x++)
                    starts.Add(new Vector2Int(x, y));

            // a few passes over shuffled cells; later passes fill the gaps left by rejected arrows
            for (int pass = 0; pass < 3 && used < targetCells; pass++)
            {
                Shuffle(starts, rng);
                foreach (var start in starts)
                {
                    if (used >= targetCells) break;
                    if (!grid.IsFree(start)) continue;

                    int len = rng.Next(s.minLength, s.maxLength + 1);
                    if (!Walk(placer, start, len, s, rng) || placer.Length < s.minLength) { placer.Cancel(); continue; }

                    if (placer.Commit(out int id) != PlacementResult.Ok) { placer.Cancel(); continue; }
                    if (!GridScanner.Scan(grid).IsSolvable) { grid.RemoveArrow(id); continue; }
                    used += grid.GetArrow(id).Length;
                }
            }
            return grid;
        }

        static bool Walk(ArrowPlacer placer, Vector2Int start, int length, Settings s, System.Random rng)
        {
            if (placer.Begin(start) != PlacementResult.Ok) return false;

            // directions as 8-way indices; without diagonals only the even (orthogonal) ones are used
            bool diag = s.allowDiagonals;
            var dir = diag && rng.NextDouble() < s.diagonalChance
                ? (GridDirection)(rng.Next(4) * 2 + 1)
                : (GridDirection)(rng.Next(4) * 2);

            var rotations = new List<int>(8);
            while (placer.Length < length)
            {
                rotations.Clear();
                bool turn = rng.NextDouble() < s.turnChance;
                if (!turn) rotations.Add(0);
                if (diag)
                {
                    // prefer 45-degree turns with diagonalChance, otherwise 90 (135-degree hairpins aren't allowed)
                    var small = Pair(1, rng);
                    var right = Pair(2, rng);
                    if (rng.NextDouble() < s.diagonalChance) { rotations.AddRange(small); rotations.AddRange(right); }
                    else { rotations.AddRange(right); rotations.AddRange(small); }
                }
                else rotations.AddRange(Pair(2, rng));
                if (turn) rotations.Add(0);

                bool moved = false;
                foreach (var r in rotations)
                {
                    var d = dir.Rotate(r);
                    if (placer.TryAdd(placer.Tip + d.ToVector()) == PlacementResult.Ok) { dir = d; moved = true; break; }
                }
                if (!moved) break;
            }
            return placer.Length >= ArrowData.MinLength;
        }

        static int[] Pair(int steps, System.Random rng) => rng.Next(2) == 0 ? new[] { steps, -steps } : new[] { -steps, steps };

        static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}

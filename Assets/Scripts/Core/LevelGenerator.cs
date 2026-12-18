using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// Random level generator that only ever produces solvable boards: every arrow is drawn with
    /// <see cref="ArrowPlacer"/> (so the placement rules hold) and kept only if <see cref="GridScanner"/> still says
    /// the board can be cleared.
    /// Every arrow gets a random palette colour slot (0..colorSlots-1).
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
            /// <summary>Number of palette colour slots to pick arrow colours from.</summary>
            public int colorSlots;

            public static Settings Default(int w, int h, int seed, bool allowDiagonals = false, float diagonalChance = 0.35f) => new Settings
            {
                width = w, height = h, minLength = 2, maxLength = 7,
                turnChance = 0.35f, targetFill = 0.85f, seed = seed,
                allowDiagonals = allowDiagonals, diagonalChance = diagonalChance, colorSlots = 6,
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
                    grid.GetArrow(id).colorSlot = rng.Next(Mathf.Max(1, s.colorSlots));
                    if (!GridScanner.Scan(grid).IsSolvable) { grid.RemoveArrow(id); continue; }
                    used += grid.GetArrow(id).Length;
                }
            }
            return grid;
        }

        /// <summary>
        /// Adds one random arrow to an existing board (e.g. spawning during play). Starts are tried from shuffled free
        /// cells; each arrow is drawn with <see cref="ArrowPlacer"/> (all placement rules), aims for a random length in
        /// [minLength, maxLength] but is kept at any length >= minLength the free space allows, and is kept only if the
        /// board can still be cleared. Returns false, changing nothing, when no such arrow fits right now.
        /// </summary>
        /// <param name="colorSlots">Palette slots to pick the arrow's colour from.</param>
        /// <param name="attempts">Maximum start cells to try.</param>
        public static bool TryAddRandomArrow(ArrowGrid grid, int minLength, int maxLength, int colorSlots,
                                             System.Random rng, int attempts, out int id, float turnChance = 0.35f, float diagonalChance = 0.35f)
        {
            id = ArrowGrid.Empty;
            minLength = Mathf.Max(ArrowData.MinLength, minLength);
            maxLength = Mathf.Max(minLength, maxLength);
            var free = new List<Vector2Int>();
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    if (grid.IsFree(new Vector2Int(x, y))) free.Add(new Vector2Int(x, y));
            if (free.Count < minLength) return false;
            Shuffle(free, rng);

            var s = new Settings
            {
                width = grid.Width, height = grid.Height, minLength = minLength, maxLength = maxLength,
                turnChance = turnChance, allowDiagonals = grid.AllowDiagonals, diagonalChance = diagonalChance, colorSlots = colorSlots,
            };
            var placer = new ArrowPlacer(grid);
            int tries = 0;
            foreach (var start in free)
            {
                if (tries++ >= attempts) break;
                int len = rng.Next(minLength, maxLength + 1);
                if (!Walk(placer, start, len, s, rng) || placer.Length < minLength) { placer.Cancel(); continue; }
                if (placer.Commit(out int newId) != PlacementResult.Ok) { placer.Cancel(); continue; }
                if (!GridScanner.Scan(grid).IsSolvable) { grid.RemoveArrow(newId); continue; }
                grid.GetArrow(newId).colorSlot = rng.Next(Mathf.Max(1, colorSlots));
                id = newId;
                return true;
            }
            return false;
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

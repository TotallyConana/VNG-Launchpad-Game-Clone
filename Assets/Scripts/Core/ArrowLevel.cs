using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>Serialized level: board size, rule options, plus every arrow's cell chain.</summary>
    [CreateAssetMenu(menuName = "Arrow Escape/Level", fileName = "ArrowLevel")]
    public class ArrowLevel : ScriptableObject
    {
        [Min(2)] public int width = 8;
        [Min(2)] public int height = 10;

        [Tooltip("Allow 45-degree steps: arrows may run and point diagonally. Off = the classic 4-direction rules.")]
        public bool allowDiagonals = false;

        public List<ArrowData> arrows = new List<ArrowData>();

        public ArrowGrid CreateGrid() => ArrowGrid.FromLevel(this);

        public void CopyFrom(ArrowGrid grid)
        {
            width = grid.Width;
            height = grid.Height;
            allowDiagonals = grid.AllowDiagonals;
            arrows.Clear();
            foreach (var id in grid.ArrowIds)
                arrows.Add(grid.GetArrow(id).Clone());
        }

        /// <summary>True if any arrow takes a diagonal step (only valid when <see cref="allowDiagonals"/> is on).</summary>
        public int CountDiagonalArrows()
        {
            int n = 0;
            foreach (var a in arrows)
                if (a.HasDiagonalStep) n++;
            return n;
        }

        // Called when the asset is created in the editor: start from the project default.
        void Reset()
        {
            allowDiagonals = ArrowEscapeSettings.Instance.newLevelsAllowDiagonals;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    public enum ArrowCurveStyle
    {
        /// <summary>Straight runs with rounded 90-degree turns (Bezier corners).</summary>
        RoundedCorners,
        /// <summary>Catmull-Rom spline through every cell centre.</summary>
        CatmullRom,
        /// <summary>Sharp corners.</summary>
        Sharp,
    }

    /// <summary>
    /// Scene component for the base grid: maps cells to world positions (centred on this transform),
    /// owns the runtime <see cref="ArrowGrid"/> and one <see cref="ArrowView"/> per arrow.
    /// </summary>
    public class GridBoard : MonoBehaviour
    {
        [Tooltip("Level to show. Edit it in the Scene view with this component's inspector tools.")]
        public ArrowLevel level;

        [Header("Layout")]
        [Min(0.1f)] public float cellSize = 1f;

        [Header("Rules")]
        [Tooltip("How many times the player may reverse an arrow on this board per level (0 = never).")]
        [Min(0)] public int maxReversals = 3;

        [Header("Look")]
        public ArrowCurveStyle curveStyle = ArrowCurveStyle.RoundedCorners;
        [Range(0.05f, 0.5f)] public float lineWidth = 0.16f;
        [Range(0f, 0.5f)] public float cornerRadius = 0.35f;
        public Color dotColor = new Color(0.78f, 0.8f, 0.86f, 1f);
        public Color[] palette =
        {
            new Color(0.20f, 0.24f, 0.33f), new Color(0.91f, 0.36f, 0.33f), new Color(0.22f, 0.56f, 0.86f),
            new Color(0.16f, 0.68f, 0.50f), new Color(0.95f, 0.65f, 0.18f), new Color(0.58f, 0.38f, 0.80f),
        };

        [Header("Outline (applied when a level loads)")]
        public bool outline = false;
        public Color outlineColor = Color.black;
        [Tooltip("Outline thickness on each side, in cells.")]
        [Range(0.005f, 0.2f)] public float outlineWidth = 0.03f;

        public ArrowGrid Grid { get; private set; }
        public int Width => Grid != null ? Grid.Width : level != null ? level.width : 1;
        public int Height => Grid != null ? Grid.Height : level != null ? level.height : 1;

        readonly Dictionary<int, ArrowView> _views = new Dictionary<int, ArrowView>();
        Transform _viewRoot;
        static Material s_material;

        public static Material SharedMaterial
        {
            get
            {
                if (s_material == null)
                {
                    var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                    s_material = new Material(shader) { name = "ArrowEscape (runtime)", hideFlags = HideFlags.DontSave };
                }
                return s_material;
            }
        }

        // ------------------------------------------------------------------ coordinates

        public Vector3 CellToWorld(Vector2Int c) => CellToWorld((Vector2)c);

        public Vector3 CellToWorld(Vector2 c) =>
            transform.position + new Vector3((c.x - (Width - 1) * 0.5f) * cellSize, (c.y - (Height - 1) * 0.5f) * cellSize, 0f);

        public Vector2Int WorldToCell(Vector3 world)
        {
            var local = world - transform.position;
            return new Vector2Int(
                Mathf.RoundToInt(local.x / cellSize + (Width - 1) * 0.5f),
                Mathf.RoundToInt(local.y / cellSize + (Height - 1) * 0.5f));
        }

        public Bounds WorldBounds => new Bounds(transform.position, new Vector3(Width * cellSize, Height * cellSize, 0f));

        /// <summary>Arrow colour: its palette slot; with no slot (-1), its legacy custom colour or an automatic palette colour.</summary>
        public Color ColorFor(int id, ArrowData data) =>
            data.colorSlot >= 0 ? ColorForSlot(data.colorSlot)
            : data.color.a > 0 ? data.color
            : ColorForSlot(Mathf.Abs(id));

        /// <summary>Palette colour for a slot (wraps around if the palette is shorter).</summary>
        public Color ColorForSlot(int slot) =>
            palette != null && palette.Length > 0 ? palette[Mathf.Abs(slot) % palette.Length] : Color.black;

        // ------------------------------------------------------------------ build

        public void LoadLevel(ArrowLevel lvl)
        {
            level = lvl;
            Load(lvl.CreateGrid());
        }

        public void Load(ArrowGrid grid)
        {
            ClearViews();
            Grid = grid;
            EnsureRoot();
            BuildDots();
            foreach (var id in grid.ArrowIds) CreateView(id);
        }

        public ArrowView GetView(int id) => _views.TryGetValue(id, out var v) ? v : null;

        public void ForgetView(int id) => _views.Remove(id);

        /// <summary>Rebuilds an arrow's view from the grid (e.g. after it was reversed). Returns the new view.</summary>
        public ArrowView RefreshView(int id)
        {
            if (_views.TryGetValue(id, out var old) && old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            }
            _views.Remove(id);
            if (Grid == null || !Grid.HasArrow(id)) return null;
            EnsureRoot();
            CreateView(id);
            return _views[id];
        }

        public void ClearViews()
        {
            _views.Clear();
            if (_viewRoot == null) _viewRoot = transform.Find("Views");
            if (_viewRoot == null) return;
            for (int i = _viewRoot.childCount - 1; i >= 0; i--)
            {
                var child = _viewRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
        }

        void CreateView(int id)
        {
            var data = Grid.GetArrow(id);
            var go = new GameObject($"Arrow #{id}");
            go.transform.SetParent(_viewRoot, false);
            var view = go.AddComponent<ArrowView>();
            view.Init(this, id, data, ColorFor(id, data));
            _views[id] = view;
        }

        void EnsureRoot()
        {
            if (_viewRoot == null) _viewRoot = transform.Find("Views");
            if (_viewRoot == null)
            {
                _viewRoot = new GameObject("Views").transform;
                _viewRoot.SetParent(transform, false);
            }
        }

        // One mesh with a small quad on each cell centre, like the dotted board in the reference genre.
        void BuildDots()
        {
            var go = new GameObject("Dots", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_viewRoot, false);
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            float r = cellSize * 0.06f;
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var p = CellToWorld(new Vector2Int(x, y)) - transform.position;
                int b = verts.Count;
                verts.Add(p + new Vector3(-r, -r)); verts.Add(p + new Vector3(-r, r));
                verts.Add(p + new Vector3(r, r)); verts.Add(p + new Vector3(r, -r));
                for (int i = 0; i < 4; i++) cols.Add(dotColor);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var mesh = new Mesh { name = "GridDots" };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = SharedMaterial;
            mr.sortingOrder = 0;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1, 1, 1, 0.25f);
            var b = WorldBounds;
            Gizmos.DrawWireCube(b.center, b.size);

            // light preview of the level when the board isn't selected (the editor tool draws the full view)
            if (Application.isPlaying || level == null) return;
            for (int i = 0; i < level.arrows.Count; i++)
            {
                var cells = level.arrows[i].cells;
                if (cells.Count < 2) continue;
                Gizmos.color = ColorFor(i, level.arrows[i]);
                for (int k = 1; k < cells.Count; k++) Gizmos.DrawLine(CellToWorld(cells[k - 1]), CellToWorld(cells[k]));
                var head = CellToWorld(cells[cells.Count - 1]);
                Gizmos.DrawSphere(head, cellSize * 0.12f);
            }
        }
    }
}

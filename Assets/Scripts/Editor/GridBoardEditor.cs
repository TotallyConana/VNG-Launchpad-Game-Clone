using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowEscape.EditorTools
{
    /// <summary>
    /// Inspector + Scene-view level editor for <see cref="GridBoard"/>.
    ///
    /// Arrow placer controls (Scene view, "Place Arrows" on):
    ///   Drag from an empty cell        draw an arrow; release to commit (tail = first cell, tip = last cell)
    ///   Click, click, click...         place points one by one; click the tip again or press Enter to commit
    ///   Drag/click back onto previous  remove the tip (backtrack)
    ///   Right-click / Backspace        remove the tip; right-click an arrow when idle to delete it
    ///   R over an arrow                reverse it (tail becomes tip)
    ///   Esc                            cancel the arrow in progress
    /// Every point goes through <see cref="ArrowPlacer"/>, so rules A-D are enforced exactly as at runtime.
    ///
    ///   C over an arrow                give it the Paint Colour
    /// </summary>
    [CustomEditor(typeof(GridBoard))]
    public class GridBoardEditor : Editor
    {
        static bool s_placing;
        static int s_paintSlot;
        static readonly List<Vector2Int> s_points = new List<Vector2Int>();
        static bool s_dragging, s_dragMoved;
        static string s_status = "";
        static GridScanner.Report s_report;
        static bool s_autoScan = true;
        static int s_genSeed = 1;

        GridBoard Board => (GridBoard)target;
        ArrowLevel Level => Board.level;

        void OnEnable() { Undo.undoRedoPerformed += OnUndo; Rescan(); }
        void OnDisable() { Undo.undoRedoPerformed -= OnUndo; }
        void OnUndo() { s_points.Clear(); Rescan(); SceneView.RepaintAll(); Repaint(); }

        // ================================================================== inspector

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            if (Level == null)
            {
                EditorGUILayout.HelpBox("Assign or create an ArrowLevel to edit.", MessageType.Info);
                if (GUILayout.Button("Create New Level Asset")) CreateLevelAsset();
                return;
            }

            EditorGUILayout.LabelField("Level Editor", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUI.BeginChangeCheck();
                int w = EditorGUILayout.IntSlider("Width", Level.width, 2, 30);
                int h = EditorGUILayout.IntSlider("Height", Level.height, 2, 30);
                if (EditorGUI.EndChangeCheck()) Resize(w, h);

                bool diag = EditorGUILayout.Toggle(new GUIContent("Allow Diagonals", "45-degree steps for this level's arrows."), Level.allowDiagonals);
                if (diag != Level.allowDiagonals) SetDiagonals(diag);

                PaintColorPicker();

                PlaceArrowsButton();

                if (s_placing)
                    EditorGUILayout.HelpBox(
                        "Drag from an empty cell to draw, release to commit.\n" +
                        "Or click cells one by one; click the tip again / Enter to commit.\n" +
                        "Right-click or Backspace: remove tip. Right-click arrow: delete.\n" +
                        "R over an arrow: reverse it. C: give it the Paint Colour. Esc: cancel." +
                        (Level.allowDiagonals ? "\nDiagonals on: drag through cell centres for 45-degree steps." : ""), MessageType.None);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Scan Level")) { Rescan(); Debug.Log("[GridScanner] " + s_report.Summary()); }
                s_autoScan = GUILayout.Toggle(s_autoScan, "Auto-scan", GUILayout.Width(80));
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                s_genSeed = EditorGUILayout.IntField("Seed", s_genSeed);
                if (GUILayout.Button("Generate Solvable")) Generate();
                EditorGUILayout.EndHorizontal();

                if (GUILayout.Button("Clear All Arrows") && EditorUtility.DisplayDialog("Clear arrows", "Remove every arrow from this level?", "Clear", "Cancel"))
                {
                    Undo.RecordObject(Level, "Clear Arrows");
                    Level.arrows.Clear();
                    Changed();
                }
            }

            // Arrows that break the current rules (e.g. hairpins drawn before they were disallowed) are ignored
            // by the game; offer to clean them up.
            BuildGrid(out var valid);
            int invalid = Level.arrows.Count - valid.Count;
            if (invalid > 0)
            {
                EditorGUILayout.HelpBox($"{invalid} arrow(s) break the placement rules (e.g. a turn sharper than 90°) " +
                                        "and are ignored in game. See the Console when the level loads.", MessageType.Warning);
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                    if (GUILayout.Button("Remove Invalid Arrows")) RemoveInvalid(valid);
            }
            if (!string.IsNullOrEmpty(s_status)) EditorGUILayout.HelpBox(s_status, MessageType.None);
            if (s_report != null)
                EditorGUILayout.HelpBox(s_report.Summary(), s_report.IsSolvable ? MessageType.Info : MessageType.Error);
        }

        // ================================================================== scene view

        void OnSceneGUI()
        {
            if (Level == null || Application.isPlaying) return;
            var grid = BuildGrid(out var idToIndex);
            DrawBoard(grid);

            if (!s_placing) return;

            var e = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(control);

            bool hasCell = MouseCell(e, out var cell);
            var placer = ReplayPlacer(grid);

            DrawPlacement(grid, placer, hasCell ? cell : (Vector2Int?)null);

            switch (e.GetTypeForControl(control))
            {
                case EventType.MouseDown when e.button == 0 && hasCell:
                    GUIUtility.hotControl = control;
                    s_dragging = true;
                    s_dragMoved = false;
                    if (!placer.IsActive) Report(placer.Begin(cell));
                    else if (cell == placer.Tip && placer.CanCommit) Commit(placer);
                    else Report(placer.TryAdd(cell));
                    Store(placer);
                    e.Use();
                    break;

                case EventType.MouseDrag when e.button == 0 && s_dragging:
                    // With diagonals, a diagonal drag crosses the corner where 4 cells meet; only accept a
                    // cell once the cursor is near its centre so that corner doesn't add a stray sideways step.
                    if (hasCell && placer.IsActive && cell != placer.Tip && (!Level.allowDiagonals || NearCellCentre(e, DragDeadZone)))
                    {
                        s_dragMoved = true;
                        Report(placer.TryExtendTowards(cell));
                        Store(placer);
                    }
                    e.Use();
                    break;

                case EventType.MouseUp when e.button == 0 && s_dragging:
                    GUIUtility.hotControl = 0;
                    s_dragging = false;
                    if (s_dragMoved && placer.CanCommit) Commit(placer);
                    e.Use();
                    break;

                case EventType.MouseDown when e.button == 1:
                    if (placer.IsActive) { placer.RemoveLast(); Store(placer); s_status = "Removed tip"; }
                    else if (hasCell && grid.GetArrowAt(cell) != ArrowGrid.Empty) DeleteArrow(idToIndex[grid.GetArrowAt(cell)]);
                    e.Use();
                    break;

                case EventType.KeyDown:
                    if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { Commit(placer); e.Use(); }
                    else if (e.keyCode == KeyCode.Escape) { s_points.Clear(); s_status = "Cancelled"; e.Use(); }
                    else if (e.keyCode == KeyCode.Backspace) { placer.RemoveLast(); Store(placer); e.Use(); }
                    else if (e.keyCode == KeyCode.R && hasCell && grid.GetArrowAt(cell) != ArrowGrid.Empty)
                    { ReverseArrow(idToIndex[grid.GetArrowAt(cell)]); e.Use(); }
                    else if (e.keyCode == KeyCode.C && hasCell && grid.GetArrowAt(cell) != ArrowGrid.Empty)
                    { RecolourArrow(idToIndex[grid.GetArrowAt(cell)]); e.Use(); }
                    break;

                case EventType.MouseMove:
                    SceneView.RepaintAll();
                    break;
            }
        }

        // ------------------------------------------------------------------ drawing

        void DrawBoard(ArrowGrid grid)
        {
            var b = Board;
            Handles.color = new Color(1, 1, 1, 0.08f);
            for (int x = 0; x <= grid.Width; x++)
                Handles.DrawLine(b.CellToWorld(new Vector2(x - 0.5f, -0.5f)), b.CellToWorld(new Vector2(x - 0.5f, grid.Height - 0.5f)));
            for (int y = 0; y <= grid.Height; y++)
                Handles.DrawLine(b.CellToWorld(new Vector2(-0.5f, y - 0.5f)), b.CellToWorld(new Vector2(grid.Width - 0.5f, y - 0.5f)));

            var stuck = s_report != null ? new HashSet<int>(s_report.Stuck) : new HashSet<int>();
            var cycle = s_report != null ? new HashSet<int>(s_report.StuckInCycle.Concat(s_report.SelfBlocked)) : new HashSet<int>();

            foreach (var id in grid.ArrowIds)
            {
                var a = grid.GetArrow(id);
                var color = b.ColorFor(id, a);
                if (cycle.Contains(id)) DrawArrow(a.cells, new Color(1f, 0.1f, 0.6f, 0.9f), 14f);
                else if (stuck.Contains(id)) DrawArrow(a.cells, new Color(1f, 0.3f, 0.2f, 0.6f), 12f);
                DrawArrow(a.cells, color, 6f);
                Handles.Label(b.CellToWorld(a.Head) + new Vector3(0.15f, 0.35f) * b.cellSize, "#" + id, EditorStyles.miniBoldLabel);
            }
        }

        void DrawPlacement(ArrowGrid grid, ArrowPlacer placer, Vector2Int? hover)
        {
            var b = Board;
            if (hover.HasValue && grid.InBounds(hover.Value))
            {
                var r = placer.IsActive ? ArrowRules.CanAppend(grid, placer.Points, hover.Value) : ArrowRules.CanAppend(grid, new List<Vector2Int>(), hover.Value);
                bool backtrack = placer.Length >= 2 && hover.Value == placer.Points[placer.Length - 2];
                bool ok = r == PlacementResult.Ok || backtrack || (placer.IsActive && hover.Value == placer.Tip);
                var c = ok ? new Color(0.3f, 1f, 0.4f, 0.25f) : new Color(1f, 0.25f, 0.25f, 0.25f);
                DrawCell(hover.Value, c);
                if (!ok) Handles.Label(b.CellToWorld(hover.Value) + new Vector3(-0.45f, -0.3f) * b.cellSize, ArrowRules.Describe(r), EditorStyles.whiteMiniLabel);
            }

            if (!placer.IsActive) return;
            foreach (var p in placer.Points) DrawCell(p, new Color(1f, 0.85f, 0.2f, 0.2f));
            var col = placer.CanCommit ? new Color(1f, 0.8f, 0.1f) : new Color(1f, 0.8f, 0.1f, 0.6f);
            if (placer.Length == 1) Handles.DrawSolidDisc(b.CellToWorld(placer.Tip), Vector3.forward, 0.12f * b.cellSize);
            else DrawArrow(placer.Points, col, 7f);
            var info = placer.CanCommit ? $"len {placer.Length}  {GridDirections.FromVector(placer.TipDirection)}" : "len 1 (needs 2)";
            Handles.Label(b.CellToWorld(placer.Tip) + new Vector3(0.2f, -0.2f) * b.cellSize, info, EditorStyles.boldLabel);
        }

        void DrawArrow(IReadOnlyList<Vector2Int> cells, Color color, float width)
        {
            var b = Board;
            var raw = cells.Select(c => (Vector2)b.CellToWorld(c)).ToList();
            var smooth = new List<Vector2>();
            ArrowSpline.RoundCorners(raw, b.cornerRadius * b.cellSize, 6, smooth);
            Handles.color = color;
            Handles.DrawAAPolyLine(width, smooth.Select(p => (Vector3)p).ToArray());
            if (cells.Count < 2) return;
            var tip = raw[raw.Count - 1];
            var dir = (raw[raw.Count - 1] - raw[raw.Count - 2]).normalized * b.cellSize;
            var side = new Vector2(-dir.y, dir.x);
            Handles.DrawAAConvexPolygon((Vector3)(tip + dir * 0.34f), (Vector3)(tip - dir * 0.06f + side * 0.24f), (Vector3)(tip - dir * 0.06f - side * 0.24f));
        }

        void DrawCell(Vector2Int c, Color color)
        {
            var b = Board;
            var p = b.CellToWorld(c);
            float h = b.cellSize * 0.5f;
            Handles.DrawSolidRectangleWithOutline(new[]
            {
                p + new Vector3(-h, -h), p + new Vector3(-h, h), p + new Vector3(h, h), p + new Vector3(h, -h)
            }, color, Color.clear);
        }

        // ------------------------------------------------------------------ editing

        ArrowGrid BuildGrid(out Dictionary<int, int> idToIndex)
        {
            idToIndex = new Dictionary<int, int>();
            var grid = new ArrowGrid(Level.width, Level.height, Level.allowDiagonals);
            for (int i = 0; i < Level.arrows.Count; i++)
                if (grid.TryAddArrow(Level.arrows[i].Clone(), out int id) == PlacementResult.Ok)
                    idToIndex[id] = i;
            return grid;
        }

        static ArrowPlacer ReplayPlacer(ArrowGrid grid)
        {
            var placer = new ArrowPlacer(grid);
            for (int i = 0; i < s_points.Count; i++)
            {
                var r = i == 0 ? placer.Begin(s_points[i]) : placer.TryAdd(s_points[i]);
                if (r != PlacementResult.Ok) break;  // the level changed underneath (undo); keep the valid prefix
            }
            return placer;
        }

        static void Store(ArrowPlacer placer)
        {
            s_points.Clear();
            s_points.AddRange(placer.Points);
        }

        static void Report(PlacementResult r)
        {
            if (r == PlacementResult.Unchanged) return;
            s_status = r == PlacementResult.Ok ? "" : ArrowRules.Describe(r);
        }

        void Commit(ArrowPlacer placer)
        {
            if (!placer.IsActive) return;
            var arrow = placer.Peek();
            var r = placer.Commit(out _);
            Report(r);
            if (r != PlacementResult.Ok) return;
            Undo.RecordObject(Level, "Place Arrow");
            arrow.colorSlot = s_paintSlot;
            Level.arrows.Add(arrow);
            s_points.Clear();
            s_status = $"Placed arrow (len {arrow.Length}, {arrow.Facing})";
            Changed();
        }

        void RemoveInvalid(Dictionary<int, int> validIdToIndex)
        {
            var keep = new HashSet<int>(validIdToIndex.Values);
            Undo.RecordObject(Level, "Remove Invalid Arrows");
            int before = Level.arrows.Count;
            var kept = new List<ArrowData>();
            for (int i = 0; i < Level.arrows.Count; i++) if (keep.Contains(i)) kept.Add(Level.arrows[i]);
            Level.arrows = kept;
            s_status = $"Removed {before - kept.Count} invalid arrow(s)";
            Changed();
        }

        void DeleteArrow(int index)
        {
            Undo.RecordObject(Level, "Delete Arrow");
            Level.arrows.RemoveAt(index);
            s_status = "Deleted arrow";
            Changed();
        }

        void RecolourArrow(int index)
        {
            Undo.RecordObject(Level, "Recolour Arrow");
            Level.arrows[index].colorSlot = s_paintSlot;
            s_status = $"Arrow set to colour {s_paintSlot + 1}";
            Changed();
        }

        void ReverseArrow(int index)
        {
            Undo.RecordObject(Level, "Reverse Arrow");
            Level.arrows[index].cells.Reverse();
            s_status = "Reversed arrow";
            Changed();
        }

        void Resize(int w, int h)
        {
            Undo.RecordObject(Level, "Resize Level");
            Level.width = w;
            Level.height = h;
            int before = Level.arrows.Count;
            Level.arrows.RemoveAll(a => a.cells.Any(c => c.x >= w || c.y >= h));
            if (Level.arrows.Count != before) s_status = $"Removed {before - Level.arrows.Count} arrow(s) outside the new size";
            s_points.Clear();
            Changed();
        }

        void Generate()
        {
            Undo.RecordObject(Level, "Generate Level");
            var settings = LevelGenerator.Settings.Default(Level.width, Level.height, s_genSeed,
                Level.allowDiagonals, ArrowEscapeSettings.Instance.generatedDiagonalChance);
            settings.colorSlots = Board.palette != null && Board.palette.Length > 0 ? Board.palette.Length : 1;
            var grid = LevelGenerator.Generate(settings);
            Level.CopyFrom(grid);
            s_status = $"Generated {Level.arrows.Count} arrows (seed {s_genSeed})";
            s_genSeed++;
            Changed();
        }

        void Changed()
        {
            EditorUtility.SetDirty(Level);
            if (s_autoScan) Rescan();
            SceneView.RepaintAll();
            Repaint();
        }

        void Rescan()
        {
            if (target == null || Level == null) { s_report = null; return; }
            s_report = GridScanner.Scan(BuildGrid(out _));
        }

        /// <summary>Half-size (in cells) of the square around a cell centre that registers a drag.</summary>
        const float DragDeadZone = 0.35f;

        bool NearCellCentre(Event e, float halfSize)
        {
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var plane = new Plane(Vector3.forward, Board.transform.position);
            if (!plane.Raycast(ray, out float d)) return false;
            var p = ray.GetPoint(d);
            var centre = Board.CellToWorld(Board.WorldToCell(p));
            float limit = halfSize * Board.cellSize;
            return Mathf.Abs(p.x - centre.x) <= limit && Mathf.Abs(p.y - centre.y) <= limit;
        }

        void SetDiagonals(bool on)
        {
            if (!on)
            {
                int n = Level.CountDiagonalArrows();
                if (n > 0 && !EditorUtility.DisplayDialog("Turn off diagonals",
                        $"{n} arrow(s) in this level use diagonal steps and will be removed.", "Remove them", "Cancel"))
                    return;
                Undo.RecordObject(Level, "Disable Diagonals");
                Level.allowDiagonals = false;
                Level.arrows.RemoveAll(a => a.HasDiagonalStep);
                s_status = n > 0 ? $"Diagonals off; removed {n} diagonal arrow(s)" : "Diagonals off";
            }
            else
            {
                Undo.RecordObject(Level, "Enable Diagonals");
                Level.allowDiagonals = true;
                s_status = "Diagonals on";
            }
            s_points.Clear();
            Changed();
        }

        // ================================================================== paint colour / placing toggle

        void PlaceArrowsButton()
        {
            var col = GUI.backgroundColor;
            GUI.backgroundColor = s_placing ? new Color(0.5f, 1f, 0.6f) : col;
            if (GUILayout.Button(s_placing ? "Placing Arrows (click to stop)" : "Place Arrows", GUILayout.Height(28)))
            {
                s_placing = !s_placing;
                s_points.Clear();
                if (s_placing) Tools.current = Tool.None;
                SceneView.RepaintAll();
            }
            GUI.backgroundColor = col;
        }

        void PaintColorPicker()
        {
            var palette = Board.palette;
            if (palette == null || palette.Length == 0)
            {
                EditorGUILayout.HelpBox("Add colours to the board's Palette to paint arrows.", MessageType.Warning);
                return;
            }
            s_paintSlot = Mathf.Clamp(s_paintSlot, 0, palette.Length - 1);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("Paint Colour", "Colour for new arrows. C over an arrow applies it."));
            var bg = GUI.backgroundColor;
            for (int i = 0; i < palette.Length; i++)
            {
                GUI.backgroundColor = palette[i];
                if (GUILayout.Toggle(s_paintSlot == i, (i + 1).ToString(), "Button", GUILayout.Width(28), GUILayout.Height(20)))
                    s_paintSlot = i;
            }
            GUI.backgroundColor = bg;
            EditorGUILayout.EndHorizontal();
        }

        bool MouseCell(Event e, out Vector2Int cell)
        {
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var plane = new Plane(Vector3.forward, Board.transform.position);
            cell = default;
            if (!plane.Raycast(ray, out float d)) return false;
            cell = Board.WorldToCell(ray.GetPoint(d));
            return cell.x >= 0 && cell.y >= 0 && cell.x < Level.width && cell.y < Level.height;
        }

        void CreateLevelAsset()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Arrow Level", "ArrowLevel", "asset", "Save level");
            if (string.IsNullOrEmpty(path)) return;
            var lvl = CreateInstance<ArrowLevel>();
            lvl.allowDiagonals = ArrowEscapeSettings.Instance.newLevelsAllowDiagonals;
            AssetDatabase.CreateAsset(lvl, path);
            AssetDatabase.SaveAssets();
            Undo.RecordObject(Board, "Assign Level");
            Board.level = lvl;
            EditorUtility.SetDirty(Board);
        }
    }
}

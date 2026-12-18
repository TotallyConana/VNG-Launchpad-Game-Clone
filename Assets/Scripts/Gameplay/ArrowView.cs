using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// Draws one arrow as a curved line (LineRenderer) plus a triangular head, and animates it sliding
    /// along its own body like a snake. The arrow's "track" is its cell centres followed by a straight run
    /// out of the board; the visible body is the window [offset, offset + bodyLength] of that track.
    /// </summary>
    public class ArrowView : MonoBehaviour
    {
        public int Id { get; private set; }
        public bool IsAnimating { get; private set; }

        GridBoard _board;
        LineRenderer _line;
        Transform _head;
        MeshRenderer _headRenderer;
        LineRenderer _outlineLine;   // optional, drawn behind the body
        Transform _outlineHead;
        MeshRenderer _outlineHeadRenderer;
        Color _outlineColor;
        Color _color;
        Coroutine _colorFx;
        float _offset;           // distance travelled along the track (grid steps × cellSize)
        float _bodyLength;       // (Length-1) * cellSize
        readonly List<Vector2> _track = new List<Vector2>();
        readonly List<float> _trackSteps = new List<float>();   // per-segment length in grid steps (× cellSize)
        readonly List<Vector2> _slice = new List<Vector2>();
        readonly List<Vector2> _smooth = new List<Vector2>();
        Vector3[] _positions = new Vector3[0];

        public void Init(GridBoard board, int id, ArrowData data, Color color)
        {
            _board = board;
            Id = id;
            _color = color;

            // track: body cells, then straight on far beyond the board edge
            _track.Clear();
            foreach (var c in data.cells) _track.Add(board.CellToWorld(c));
            var dir = data.Direction;
            int extra = board.Width + board.Height + data.Length + 4;
            _track.Add(board.CellToWorld(data.Head + dir * extra));
            ArrowSpline.StepLengths(_track, _trackSteps);
            _bodyLength = (data.Length - 1) * board.cellSize;

            _line = CreateLine(gameObject, board.lineWidth * board.cellSize, 10);
            _headRenderer = CreateHead("Head", HeadMesh(), 11);
            _head = _headRenderer.transform;

            // Outline: a wider line and a grown head in the outline colour, one sorting step below the body.
            // All outlines sit below all bodies, so neighbouring arrows never get an outline drawn over them.
            if (board.outline && board.outlineWidth > 0)
            {
                var lineObj = new GameObject("Outline");
                lineObj.transform.SetParent(transform, false);
                _outlineLine = CreateLine(lineObj, (board.lineWidth + 2 * board.outlineWidth) * board.cellSize, 9);
                _outlineColor = board.outlineColor;
                _outlineLine.startColor = _outlineLine.endColor = board.outlineColor;
                var headR = CreateHead("OutlineHead", OutlineHeadMesh(board.outlineWidth), 9);
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_Color", board.outlineColor);
                headR.SetPropertyBlock(mpb);
                _outlineHead = headR.transform;
                _outlineHeadRenderer = headR;
            }

            SetColor(color);
            SetOffset(0);
        }

        static LineRenderer CreateLine(GameObject go, float width, int order)
        {
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = GridBoard.SharedMaterial;
            line.widthMultiplier = width;
            line.numCapVertices = 6;
            line.numCornerVertices = 4;
            line.alignment = LineAlignment.TransformZ;
            line.sortingOrder = order;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        MeshRenderer CreateHead(string name, Mesh mesh, int order)
        {
            var head = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            head.transform.SetParent(transform, false);
            head.transform.localScale = Vector3.one * _board.cellSize;
            head.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = head.GetComponent<MeshRenderer>();
            r.sharedMaterial = GridBoard.SharedMaterial;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public void SetColor(Color c)
        {
            _line.startColor = _line.endColor = c;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Color", c);
            _headRenderer.SetPropertyBlock(mpb);
        }

        /// <summary>Moves the arrow <paramref name="offset"/> (grid steps × cellSize) forward along its track and redraws.</summary>
        public void SetOffset(float offset)
        {
            _offset = offset;
            ArrowSpline.Slice(_track, _trackSteps, offset, offset + _bodyLength, _slice);

            switch (_board.curveStyle)
            {
                case ArrowCurveStyle.RoundedCorners:
                    ArrowSpline.RoundCorners(_slice, _board.cornerRadius * _board.cellSize, 8, _smooth); break;
                case ArrowCurveStyle.CatmullRom:
                    ArrowSpline.CatmullRom(_slice, 8, _smooth); break;
                default:
                    _smooth.Clear(); _smooth.AddRange(_slice); break;
            }

            if (_positions.Length != _smooth.Count) _positions = new Vector3[_smooth.Count];
            for (int i = 0; i < _smooth.Count; i++) _positions[i] = _smooth[i];
            _line.positionCount = _positions.Length;
            _line.SetPositions(_positions);

            var tip = _smooth[_smooth.Count - 1];
            var tangent = ArrowSpline.EndTangent(_smooth);
            _head.position = new Vector3(tip.x, tip.y, 0);
            _head.rotation = Quaternion.Euler(0, 0, GridDirections.Angle(tangent));

            if (_outlineLine != null)
            {
                _outlineLine.positionCount = _positions.Length;
                _outlineLine.SetPositions(_positions);
                _outlineHead.SetPositionAndRotation(_head.position, _head.rotation);
            }
        }

        // ------------------------------------------------------------------ colour effects

        /// <summary>Tints the arrow with <paramref name="c"/> and fades back (used to show the blocker).</summary>
        public void Flash(Color c, float duration) => PlayColorFx(Pulse(c, duration));

        /// <summary>Hint: flips the arrow to its inverted colour and back, <paramref name="count"/> times.</summary>
        public void HintPulse(int count, float pulseDuration) => PlayColorFx(InvertPulse(count, pulseDuration));

        /// <summary>Fades the arrow (and its outline) in from transparent, e.g. when it spawns during play.</summary>
        public void FadeIn(float duration) => PlayColorFx(FadeInRoutine(duration));

        /// <summary>Stops any running colour effect and restores the arrow's own colour.</summary>
        public void StopColorFx()
        {
            if (_colorFx != null) StopCoroutine(_colorFx);
            _colorFx = null;
            SetColor(_color);
            SetOutlineAlpha(1f);
        }

        void SetOutlineAlpha(float a)
        {
            if (_outlineLine == null) return;
            var c = _outlineColor;
            c.a *= a;
            _outlineLine.startColor = _outlineLine.endColor = c;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Color", c);
            _outlineHeadRenderer.SetPropertyBlock(mpb);
        }

        IEnumerator FadeInRoutine(float duration)
        {
            duration = Mathf.Max(0.01f, duration);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float a = t / duration;
                var c = _color;
                c.a *= a;
                SetColor(c);
                SetOutlineAlpha(a);
                yield return null;
            }
            SetColor(_color);
            SetOutlineAlpha(1f);
        }

        void PlayColorFx(IEnumerator routine)
        {
            StopColorFx();
            _colorFx = StartCoroutine(RunColorFx(routine));
        }

        IEnumerator RunColorFx(IEnumerator routine)
        {
            yield return routine;
            _colorFx = null;
        }

        public static Color Invert(Color c) => new Color(1f - c.r, 1f - c.g, 1f - c.b, c.a);

        IEnumerator InvertPulse(int count, float pulseDuration)
        {
            var inverted = Invert(_color);
            pulseDuration = Mathf.Max(0.02f, pulseDuration);
            for (int i = 0; i < count; i++)
            {
                for (float t = 0; t < pulseDuration; t += Time.deltaTime)
                {
                    // 0 -> 1 -> 0 over one pulse
                    SetColor(Color.Lerp(_color, inverted, Mathf.Sin(Mathf.PI * t / pulseDuration)));
                    yield return null;
                }
                SetColor(_color);
            }
        }

        /// <summary>Slides the arrow off the board, then calls <paramref name="onDone"/>.</summary>
        public IEnumerator Escape(float speed, float acceleration, Action onDone)
        {
            IsAnimating = true;
            StopColorFx();
            float travel = (_board.Width + _board.Height + 2) * _board.cellSize + _bodyLength;
            float v = speed * _board.cellSize;
            while (_offset < travel)
            {
                v += acceleration * _board.cellSize * Time.deltaTime;
                SetOffset(_offset + v * Time.deltaTime);
                yield return null;
            }
            IsAnimating = false;
            onDone?.Invoke();
        }

        /// <summary>Moves toward the blocker, taps it, comes back and flashes.</summary>
        public IEnumerator Bump(int stepsToBlocker, float speed, Color flash, Action onDone)
        {
            IsAnimating = true;
            StopColorFx();
            float reach = (stepsToBlocker - 1 + 0.3f) * _board.cellSize;
            float duration = Mathf.Max(0.08f, reach / (speed * _board.cellSize));
            for (float t = 0; t < duration; t += Time.deltaTime) { SetOffset(Mathf.Lerp(0, reach, EaseOut(t / duration))); yield return null; }
            SetColor(flash);
            for (float t = 0; t < duration; t += Time.deltaTime) { SetOffset(Mathf.Lerp(reach, 0, EaseOut(t / duration))); yield return null; }
            SetOffset(0);
            yield return Pulse(flash, 0.25f);
            IsAnimating = false;
            onDone?.Invoke();
        }

        /// <summary>Briefly tints the arrow and fades back to its own colour.</summary>
        public IEnumerator Pulse(Color c, float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                SetColor(Color.Lerp(c, _color, t / duration));
                yield return null;
            }
            SetColor(_color);
        }

        static float EaseOut(float t) => 1 - (1 - t) * (1 - t);

        static Mesh s_headMesh;
        static Mesh HeadMesh()
        {
            if (s_headMesh != null) return s_headMesh;
            s_headMesh = new Mesh { name = "ArrowHead" };
            // modelled pointing +Y, base slightly behind the tip cell centre
            s_headMesh.vertices = new[] { new Vector3(0, 0.34f), new Vector3(0.24f, -0.06f), new Vector3(-0.24f, -0.06f) };
            s_headMesh.colors = new[] { Color.white, Color.white, Color.white };
            s_headMesh.triangles = new[] { 0, 1, 2 };
            return s_headMesh;
        }

        static readonly Dictionary<float, Mesh> s_outlineHeads = new Dictionary<float, Mesh>();

        /// <summary>The head triangle grown by <paramref name="width"/> (cells) on every side: scaled about its incentre.</summary>
        static Mesh OutlineHeadMesh(float width)
        {
            if (s_outlineHeads.TryGetValue(width, out var cached) && cached != null) return cached;
            var v = HeadMesh().vertices;
            float a = Vector3.Distance(v[1], v[2]), b = Vector3.Distance(v[0], v[2]), c = Vector3.Distance(v[0], v[1]);
            var incentre = (a * v[0] + b * v[1] + c * v[2]) / (a + b + c);
            float s = (a + b + c) / 2f;
            float inradius = Mathf.Sqrt(s * (s - a) * (s - b) * (s - c)) / s;
            float k = 1f + width / inradius;
            var mesh = new Mesh { name = "ArrowHeadOutline" };
            mesh.vertices = new[] { incentre + (v[0] - incentre) * k, incentre + (v[1] - incentre) * k, incentre + (v[2] - incentre) * k };
            mesh.colors = new[] { Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2 };
            s_outlineHeads[width] = mesh;
            return mesh;
        }
    }
}

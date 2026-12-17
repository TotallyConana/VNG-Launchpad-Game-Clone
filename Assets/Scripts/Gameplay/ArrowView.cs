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
        Color _color;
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

            _line = gameObject.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.sharedMaterial = GridBoard.SharedMaterial;
            _line.widthMultiplier = board.lineWidth * board.cellSize;
            _line.numCapVertices = 6;
            _line.numCornerVertices = 4;
            _line.alignment = LineAlignment.TransformZ;
            _line.sortingOrder = 10;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;

            var head = new GameObject("Head", typeof(MeshFilter), typeof(MeshRenderer));
            head.transform.SetParent(transform, false);
            head.GetComponent<MeshFilter>().sharedMesh = HeadMesh();
            _headRenderer = head.GetComponent<MeshRenderer>();
            _headRenderer.sharedMaterial = GridBoard.SharedMaterial;
            _headRenderer.sortingOrder = 11;
            _head = head.transform;
            _head.localScale = Vector3.one * board.cellSize;

            SetColor(color);
            SetOffset(0);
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
        }

        /// <summary>Slides the arrow off the board, then calls <paramref name="onDone"/>.</summary>
        public IEnumerator Escape(float speed, float acceleration, Action onDone)
        {
            IsAnimating = true;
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

        /// <summary>Briefly tints the arrow (used for hints and to show the blocker).</summary>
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
    }
}

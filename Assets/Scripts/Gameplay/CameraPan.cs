using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ArrowEscape
{
    /// <summary>
    /// Hold the right mouse button and drag to move the orthographic camera; the point you grabbed stays under the cursor.
    /// The view is kept inside <see cref="boundsObject"/> (e.g. your background plane, quad or sprite): its world
    /// bounds come from its Renderer, or its Collider2D / Collider if it has no renderer. The camera never shows
    /// anything outside it. If the view is bigger than the bounds on an axis, it's centred on that axis.
    ///
    /// Works together with <see cref="CameraZoom"/> on the same camera: panning moves the zoom target too, and zooming
    /// is kept inside the same bounds.
    ///
    /// Why not a Cinemachine 2D Confiner: that only works when a CinemachineCamera drives the camera, but this game
    /// sets the camera directly (the controller fits it to each level and CameraZoom changes its size), which the
    /// Cinemachine Brain would overwrite every frame. Clamping the view to the object's bounds gives the same result.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(100)]   // clamp after other scripts moved the camera this frame
    public class CameraPan : MonoBehaviour
    {
        [Tooltip("The background object whose area the camera must stay inside.")]
        public GameObject boundsObject;
        [Tooltip("Shrinks the allowed area on every side, in world units.")]
        [Min(0f)] public float edgePadding = 0f;

        [Header("Dragging")]
        public bool enablePanning = true;
        [Tooltip("Don't start a drag when the right-click lands on UI.")]
        public bool ignoreDragStartOverUI = true;

        Camera _cam;
        CameraZoom _zoom;
        bool _dragging;
        Vector3 _grabWorld;
        bool _warnedNoBounds;
        readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

        public bool IsDragging => _dragging;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            TryGetComponent(out _zoom);
        }

        void Start()
        {
            if (!TryGetBounds(out _) && !_warnedNoBounds)
            {
                _warnedNoBounds = true;
                Debug.LogWarning("[CameraPan] No Bounds Object (with a Renderer or Collider) assigned: the camera can pan anywhere.", this);
            }
        }

        void Update()
        {
            if (!enablePanning || !_cam.orthographic) { _dragging = false; return; }
            if (!TryReadRightButton(out bool pressedNow, out bool held, out Vector2 screen)) { _dragging = false; return; }

            if (pressedNow)
            {
                _dragging = !(ignoreDragStartOverUI && IsOverUI(screen));
                _grabWorld = ScreenToWorld(screen);
            }
            if (!held) { _dragging = false; return; }
            if (!_dragging) return;

            // move the camera so the grabbed world point is back under the cursor
            var delta = _grabWorld - ScreenToWorld(screen);
            delta.z = 0f;
            if (delta.sqrMagnitude < 1e-10f) return;
            if (_zoom != null && _zoom.isActiveAndEnabled) _zoom.Pan(delta);
            else transform.position += delta;
        }

        void LateUpdate()
        {
            if (_cam.orthographic && TryGetBounds(out var b))
                transform.position = ClampToBounds(transform.position, _cam.orthographicSize, b);
        }

        /// <summary>World-space area the view must stay in (the bounds object's bounds minus the padding).</summary>
        public bool TryGetBounds(out Bounds bounds)
        {
            bounds = default;
            if (boundsObject == null) return false;
            if (boundsObject.TryGetComponent<Renderer>(out var r)) bounds = r.bounds;
            else if (boundsObject.TryGetComponent<Collider2D>(out var c2)) bounds = c2.bounds;
            else if (boundsObject.TryGetComponent<Collider>(out var c3)) bounds = c3.bounds;
            else return false;
            if (edgePadding > 0f) bounds.Expand(new Vector3(-2f * edgePadding, -2f * edgePadding, 0f));
            return true;
        }

        /// <summary>Camera position whose view (half height <paramref name="orthoSize"/>) stays inside <paramref name="b"/>.</summary>
        public Vector3 ClampToBounds(Vector3 pos, float orthoSize, Bounds b)
        {
            float halfH = orthoSize, halfW = orthoSize * _cam.aspect;
            pos.x = ClampAxis(pos.x, halfW, b.min.x, b.max.x);
            pos.y = ClampAxis(pos.y, halfH, b.min.y, b.max.y);
            return pos;
        }

        static float ClampAxis(float v, float half, float min, float max)
        {
            if (max - min <= 2f * half) return (min + max) * 0.5f;   // view wider than the area: centre it
            return Mathf.Clamp(v, min + half, max - half);
        }

        Vector3 ScreenToWorld(Vector2 screen)
        {
            var w = _cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, Mathf.Abs(transform.position.z)));
            w.z = 0f;
            return w;
        }

        static bool TryReadRightButton(out bool pressedNow, out bool held, out Vector2 screen)
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null) { pressedNow = held = false; screen = default; return false; }
            pressedNow = mouse.rightButton.wasPressedThisFrame;
            held = mouse.rightButton.isPressed;
            screen = mouse.position.ReadValue();
#else
            pressedNow = Input.GetMouseButtonDown(1);
            held = Input.GetMouseButton(1);
            screen = Input.mousePosition;
#endif
            return true;
        }

        bool IsOverUI(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            _uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screen }, _uiHits);
            return _uiHits.Count > 0;
        }

        void OnDrawGizmosSelected()
        {
            if (!TryGetBounds(out var b)) return;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(b.center, new Vector3(b.size.x, b.size.y, 0f));
        }
    }
}

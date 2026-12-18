using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ArrowEscape
{
    /// <summary>
    /// Scroll-wheel zoom for the orthographic game camera. Put it on the camera.
    /// Scrolling in zooms toward the point under the cursor, up to <see cref="maxZoom"/>.
    /// Scrolling out zooms back and, at the same time, pulls the camera back toward its home view, so at 1x zoom
    /// it is exactly where it started. Home is the camera as set up in the scene, or as the controller fitted it
    /// to the board when the level loaded. The view never leaves the home view's area, or, with a
    /// <see cref="CameraPan"/> on the camera, the pan bounds.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraZoom : MonoBehaviour
    {
        [Tooltip("Optional. Used to re-read the home view whenever a level loads (after the camera is fitted).")]
        public ArrowGameController controller;

        [Tooltip("Largest zoom-in, as a multiple of the home view (2 = things look twice as big).")]
        [Min(1f)] public float maxZoom = 2f;
        [Tooltip("Zoom change per scroll-wheel notch (0.15 = 15%).")]
        [Range(0.01f, 1f)] public float zoomPerNotch = 0.15f;
        [Tooltip("Seconds the camera takes to settle on its target. 0 = no smoothing.")]
        [Range(0f, 0.5f)] public float smoothTime = 0.1f;
        [Tooltip("Ignore the scroll wheel while the cursor is over UI.")]
        public bool ignoreOverUI = true;

        Camera _cam;
        CameraPan _pan;
        Vector3 _homePos;
        float _homeSize;
        float _zoom = 1f;          // target zoom factor (1 = home)
        Vector3 _targetPos;
        readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

        public float Zoom => _zoom;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            TryGetComponent(out _pan);
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();
        }

        void OnEnable() { if (controller != null) controller.LevelStarted += OnLevelStarted; }
        void OnDisable() { if (controller != null) controller.LevelStarted -= OnLevelStarted; }

        void Start() => CaptureHome();

        // The controller re-fits the camera on every load, so that becomes the new home (at 1x).
        void OnLevelStarted(int _) => CaptureHome();

        /// <summary>Takes the camera's current view as home and resets to 1x.</summary>
        public void CaptureHome()
        {
            if (!_cam.orthographic)
                Debug.LogWarning("[CameraZoom] Only orthographic cameras are supported.", this);
            _homePos = _targetPos = transform.position;
            _homeSize = _cam.orthographicSize;
            _zoom = 1f;
        }

        /// <summary>Smoothly returns to the home view.</summary>
        public void ResetZoom()
        {
            _zoom = 1f;
            _targetPos = _homePos;
        }

        /// <summary>Moves the camera (and its zoom target) by a world offset; used by <see cref="CameraPan"/>.</summary>
        public void Pan(Vector3 delta)
        {
            delta.z = 0f;
            transform.position += delta;
            _targetPos = ClampView(_targetPos + delta, _homeSize / _zoom);
        }

        void Update()
        {
            if (!_cam.orthographic || _homeSize <= 0f) return;

            if (TryReadScroll(out float notches, out Vector2 screen) && !(ignoreOverUI && IsOverUI(screen)))
                ZoomAt(screen, notches);

            // ease the camera toward the target
            float targetSize = _homeSize / _zoom;
            if (smoothTime <= 0f)
            {
                _cam.orthographicSize = targetSize;
                transform.position = _targetPos;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothTime);
                _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, targetSize, k);
                transform.position = Vector3.Lerp(transform.position, _targetPos, k);
            }
        }

        /// <summary>Zooms by <paramref name="notches"/> wheel notches (positive = in) about a screen point.</summary>
        public void ZoomAt(Vector2 screen, float notches)
        {
            float oldZoom = _zoom;
            float newZoom = Mathf.Clamp(oldZoom * Mathf.Pow(1f + zoomPerNotch, notches), 1f, maxZoom);
            if (Mathf.Approximately(newZoom, oldZoom)) return;

            Vector3 pos;
            if (newZoom > oldZoom)
            {
                // keep the world point under the cursor fixed (measured on the target view, so it stays stable while smoothing)
                float oldSize = _homeSize / oldZoom, newSize = _homeSize / newZoom;
                var viewport = _cam.ScreenToViewportPoint(screen);
                var offset = new Vector3((viewport.x - 0.5f) * 2f * oldSize * _cam.aspect, (viewport.y - 0.5f) * 2f * oldSize, 0f);
                var world = _targetPos + offset;
                pos = world - offset * (newSize / oldSize);
            }
            else
            {
                // zooming out: slide back toward home in step with the zoom, reaching it exactly at 1x
                float t = oldZoom > 1f ? (newZoom - 1f) / (oldZoom - 1f) : 0f;
                pos = _homePos + (_targetPos - _homePos) * t;
            }

            _zoom = newZoom;
            _targetPos = ClampView(pos, _homeSize / newZoom);
        }

        /// <summary>
        /// With a <see cref="CameraPan"/> that has bounds, keeps the view inside those bounds.
        /// Otherwise keeps the zoomed view inside the home view's rectangle.
        /// </summary>
        Vector3 ClampView(Vector3 pos, float size)
        {
            if (_pan != null && _pan.isActiveAndEnabled && _pan.TryGetBounds(out var b))
            {
                pos = _pan.ClampToBounds(pos, size, b);
                pos.z = _homePos.z;
                return pos;
            }
            float maxY = Mathf.Max(0f, _homeSize - size);
            float maxX = maxY * _cam.aspect;
            pos.x = Mathf.Clamp(pos.x, _homePos.x - maxX, _homePos.x + maxX);
            pos.y = Mathf.Clamp(pos.y, _homePos.y - maxY, _homePos.y + maxY);
            pos.z = _homePos.z;
            return pos;
        }

        static bool TryReadScroll(out float notches, out Vector2 screen)
        {
            float y = 0f;
            screen = default;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null) { notches = 0; return false; }
            y = mouse.scroll.ReadValue().y;
            screen = mouse.position.ReadValue();
#else
            y = Input.mouseScrollDelta.y;
            screen = Input.mousePosition;
#endif
            // Some platforms report 120 per notch, others 1; trackpads send small fractions.
            notches = Mathf.Abs(y) >= 20f ? y / 120f : y;
            notches = Mathf.Clamp(notches, -3f, 3f);
            return Mathf.Abs(notches) > 0.001f;
        }

        bool IsOverUI(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            _uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screen }, _uiHits);
            return _uiHits.Count > 0;
        }
    }
}

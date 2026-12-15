using UnityEngine;
using UnityEngine.EventSystems;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Desktop camera controls for the procedural board.
    /// Right mouse: orbit. Middle mouse: pan. Wheel: zoom. Home: reset.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class CommonspolyCameraController : MonoBehaviour
    {
        [SerializeField] private float rotationDegreesPerPixel = 3.2f;
        [SerializeField, Range(20f, 80f)] private float minPitch = 24f;
        [SerializeField, Range(20f, 89f)] private float maxPitch = 76f;
        [SerializeField] private float mousePanSensitivity = 0.003f;
        [SerializeField] private float keyboardPanSpeed = 9f;
        [SerializeField] private float zoomSensitivity = 0.12f;
        [SerializeField] private float minOrthographicSize = 7f;
        [SerializeField] private float maxOrthographicSize = 29f;
        [SerializeField] private float minPerspectiveDistance = 12f;
        [SerializeField] private float maxPerspectiveDistance = 70f;
        [SerializeField] private KeyCode resetKey = KeyCode.Home;

        private Camera _camera;
        private Vector3 _focusPoint;
        private Vector3 _defaultFocusPoint;
        private float _yaw;
        private float _pitch;
        private float _distance;
        private float _defaultYaw;
        private float _defaultPitch;
        private float _defaultDistance;
        private float _defaultOrthographicSize;
        private Bounds _boardBounds;
        private bool _hasBoardBounds;
        private bool _hasInitialBoardFrame;
        private bool _initialized;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (_camera == null)
            {
                enabled = false;
                return;
            }

            _focusPoint = Vector3.zero;
            var offset = transform.position - _focusPoint;
            _distance = Mathf.Max(0.01f, offset.magnitude);
            _yaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            _pitch = Mathf.Asin(Mathf.Clamp(offset.y / _distance, -1f, 1f)) * Mathf.Rad2Deg;
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);

            _defaultYaw = _yaw;
            _defaultPitch = _pitch;
            _defaultDistance = _distance;
            _defaultOrthographicSize = _camera.orthographicSize;
            _defaultFocusPoint = _focusPoint;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized) return;

            if (Input.GetKeyDown(resetKey))
                ResetView();

            HandleTouchInput();

            var pointerOverUi = EventSystem.current != null &&
                                EventSystem.current.IsPointerOverGameObject();
            if (!pointerOverUi)
            {
                if (Input.GetMouseButton(1))
                {
                    _yaw += Input.GetAxis("Mouse X") * rotationDegreesPerPixel;
                    _pitch -= Input.GetAxis("Mouse Y") * rotationDegreesPerPixel;
                    _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
                }

                if (Input.GetMouseButton(2))
                    PanWithMouse();

                Zoom(Input.GetAxis("Mouse ScrollWheel"));
            }

            PanWithKeyboard();
            ClampFocusPointToBoard();
        }

        private void HandleTouchInput()
        {
            if (Input.touchCount == 0) return;

            var first = Input.GetTouch(0);
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject(first.fingerId))
                return;

            if (Input.touchCount == 1)
            {
                if (first.phase == TouchPhase.Moved)
                {
                    _yaw += first.deltaPosition.x * rotationDegreesPerPixel * 0.45f;
                    _pitch -= first.deltaPosition.y * rotationDegreesPerPixel * 0.45f;
                    _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
                }
                return;
            }

            var second = Input.GetTouch(1);
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject(second.fingerId))
                return;

            if (first.phase == TouchPhase.Moved || second.phase == TouchPhase.Moved)
            {
                var previousDistance = (first.position - first.deltaPosition -
                                        (second.position - second.deltaPosition)).magnitude;
                var currentDistance = (first.position - second.position).magnitude;
                if (previousDistance > 0.01f)
                {
                    var pinch = (currentDistance - previousDistance) /
                                Mathf.Max(1f, Screen.dpi > 0f ? Screen.dpi : 160f);
                    Zoom(pinch * 0.08f);
                }

                var midpointDelta = (first.deltaPosition + second.deltaPosition) * 0.5f;
                PanByScreenDelta(midpointDelta);
            }
        }

        private void PanByScreenDelta(Vector2 delta)
        {
            var movementScale = _camera.orthographic
                ? _camera.orthographicSize
                : _distance * 0.5f;
            var yawRotation = Quaternion.Euler(0f, _yaw, 0f);
            var right = yawRotation * Vector3.right;
            var forward = yawRotation * Vector3.forward;
            var pixels = Mathf.Max(1f, Screen.height);
            _focusPoint += (-right * delta.x + forward * delta.y) *
                           (movementScale * 1.8f / pixels);
        }

        private void LateUpdate()
        {
            if (!_initialized) return;

            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.SetPositionAndRotation(
                _focusPoint + rotation * Vector3.back * _distance,
                rotation);
        }

        private void PanWithMouse()
        {
            var horizontal = Input.GetAxis("Mouse X");
            var vertical = Input.GetAxis("Mouse Y");
            var movementScale = _camera.orthographic
                ? _camera.orthographicSize
                : _distance * 0.5f;
            var yawRotation = Quaternion.Euler(0f, _yaw, 0f);
            var right = yawRotation * Vector3.right;
            var forward = yawRotation * Vector3.forward;

            _focusPoint += (-right * horizontal - forward * vertical) *
                           (mousePanSensitivity * movementScale);
        }

        private void PanWithKeyboard()
        {
            var horizontal = 0f;
            var vertical = 0f;

            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) horizontal -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) horizontal += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) vertical += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) vertical -= 1f;

            var movement = new Vector2(horizontal, vertical);
            if (movement.sqrMagnitude < 0.001f) return;

            movement = Vector2.ClampMagnitude(movement, 1f);
            var yawRotation = Quaternion.Euler(0f, _yaw, 0f);
            var right = yawRotation * Vector3.right;
            var forward = yawRotation * Vector3.forward;
            var zoomScale = _camera.orthographic
                ? _camera.orthographicSize / 15f
                : _distance / 30f;

            _focusPoint += (right * movement.x + forward * movement.y) *
                           (keyboardPanSpeed * zoomScale * Time.unscaledDeltaTime);
        }

        private void Zoom(float scroll)
        {
            if (Mathf.Abs(scroll) < 0.001f) return;

            if (_camera.orthographic)
            {
                _camera.orthographicSize = Mathf.Clamp(
                    _camera.orthographicSize * (1f - scroll * zoomSensitivity * 4f),
                    minOrthographicSize,
                    maxOrthographicSize);
            }
            else
            {
                _distance = Mathf.Clamp(
                    _distance * (1f - scroll * zoomSensitivity),
                    minPerspectiveDistance,
                    maxPerspectiveDistance);
            }
        }

        private void ResetView()
        {
            _yaw = _defaultYaw;
            _pitch = _defaultPitch;
            _distance = _defaultDistance;
            _camera.orthographicSize = _defaultOrthographicSize;
            _focusPoint = _hasBoardBounds ? _boardBounds.center : _defaultFocusPoint;
            ClampFocusPointToBoard();
        }

        /// <summary>Sets the playable board area and optionally frames it on first use.</summary>
        public void SetBoardBounds(Bounds bounds, bool frameOnFirstUse = true)
        {
            _boardBounds = bounds;
            _hasBoardBounds = true;
            if (!frameOnFirstUse || _hasInitialBoardFrame) return;

            _focusPoint = bounds.center;
            var aspect = Mathf.Max(0.1f, _camera.aspect);
            var halfWidth = Mathf.Max(1f, bounds.extents.x);
            var halfDepth = Mathf.Max(1f, bounds.extents.z);
            if (_camera.orthographic)
            {
                _camera.orthographicSize = Mathf.Clamp(
                    Mathf.Max(halfDepth, halfWidth / aspect) * 1.18f,
                    minOrthographicSize, maxOrthographicSize);
                _defaultOrthographicSize = _camera.orthographicSize;
            }
            else
            {
                var radius = Mathf.Max(halfWidth, halfDepth);
                var halfFov = Mathf.Max(1f, _camera.fieldOfView * 0.5f) * Mathf.Deg2Rad;
                _distance = Mathf.Clamp(radius / Mathf.Tan(halfFov) * 1.25f,
                    minPerspectiveDistance, maxPerspectiveDistance);
                _defaultDistance = _distance;
            }

            _defaultYaw = _yaw;
            _defaultPitch = _pitch;
            _defaultFocusPoint = _focusPoint;
            _hasInitialBoardFrame = true;
            ClampFocusPointToBoard();
        }

        /// <summary>Moves the camera focus toward a world-space point on the board.</summary>
        public void FocusOn(Vector3 worldPosition)
        {
            _focusPoint = worldPosition;
            ClampFocusPointToBoard();
        }

        private void ClampFocusPointToBoard()
        {
            if (!_hasBoardBounds) return;
            var margin = Mathf.Max(2f, Mathf.Max(_boardBounds.extents.x, _boardBounds.extents.z) * 0.25f);
            _focusPoint.x = Mathf.Clamp(_focusPoint.x,
                _boardBounds.min.x - margin, _boardBounds.max.x + margin);
            _focusPoint.z = Mathf.Clamp(_focusPoint.z,
                _boardBounds.min.z - margin, _boardBounds.max.z + margin);
        }
    }
}

using UnityEngine;\nusing UnityEngine.EventSystems;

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
        private float _yaw;
        private float _pitch;
        private float _distance;
        private float _defaultYaw;
        private float _defaultPitch;
        private float _defaultDistance;
        private float _defaultOrthographicSize;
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
            _focusPoint = Vector3.zero;
        }
    }
}

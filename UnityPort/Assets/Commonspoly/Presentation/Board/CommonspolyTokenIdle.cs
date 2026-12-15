using UnityEngine;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Subtle visual-only idle motion. A child transform keeps it independent from turn movement.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyTokenIdle : MonoBehaviour
    {
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _bobAmplitude = 0.015f;
        private float _bobSpeed = 1.5f;
        private float _yawSpeed = 6f;
        private float _phase;

        public void Configure(float bobAmplitude, float bobSpeed, float yawSpeed, float phase)
        {
            _bobAmplitude = Mathf.Max(0f, bobAmplitude);
            _bobSpeed = Mathf.Max(0f, bobSpeed);
            _yawSpeed = yawSpeed;
            _phase = phase;
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
        }

        private void Awake()
        {
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
        }

        private void Update()
        {
            var time = Time.unscaledTime;
            var bob = Mathf.Sin(time * _bobSpeed + _phase) * _bobAmplitude;
            transform.localPosition = _basePosition + Vector3.up * bob;
            transform.localRotation = _baseRotation *
                Quaternion.Euler(0f, Mathf.Sin(time * 0.55f + _phase) * _yawSpeed, 0f);
        }
    }
}

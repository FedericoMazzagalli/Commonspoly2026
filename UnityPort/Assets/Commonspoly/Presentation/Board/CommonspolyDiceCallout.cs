using UnityEngine;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Short-lived, visual-only dice result label. It never changes game state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyDiceCallout : MonoBehaviour
    {
        [SerializeField, Min(0.2f)] private float lifetime = 1.15f;
        [SerializeField, Min(0f)] private float riseHeight = 0.48f;

        private TextMesh _label;
        private Vector3 _origin;
        private float _elapsed;

        private void Awake()
        {
            _label = GetComponent<TextMesh>();
            _origin = transform.localPosition;
            transform.localScale = Vector3.one * 0.72f;
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            var progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.2f, lifetime));
            var eased = progress * progress * (3f - 2f * progress);
            transform.localPosition = _origin + Vector3.up * (riseHeight * eased);
            var scale = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(progress * 5f));
            transform.localScale = Vector3.one * scale;

            if (_label != null)
            {
                var color = _label.color;
                color.a = 1f - Mathf.SmoothStep(0.58f, 1f, progress);
                _label.color = color;
            }

            if (_elapsed >= lifetime)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }
    }
}

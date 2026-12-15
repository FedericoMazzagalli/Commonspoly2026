using UnityEngine;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Brief animated presentation for a situation or global card.
    /// Purely visual: it does not resolve or modify game rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyCardRevealEffect : MonoBehaviour
    {
        [SerializeField, Min(0.3f)] private float lifetime = 2f;
        [SerializeField, Min(0f)] private float riseHeight = 0.24f;

        private TextMesh[] _labels;
        private Vector3 _origin;
        private Vector3 _targetScale;
        private float _elapsed;

        public void Configure(TextMesh[] labels, float duration)
        {
            _labels = labels;
            lifetime = Mathf.Max(0.3f, duration);
        }

        private void Awake()
        {
            _origin = transform.localPosition;
            _targetScale = transform.localScale;
            transform.localScale = _targetScale * 0.72f;
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            var progress = Mathf.Clamp01(_elapsed / lifetime);
            var eased = progress * progress * (3f - 2f * progress);
            transform.localPosition = _origin + Vector3.up * (riseHeight * eased);
            var entrance = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 5f));
            transform.localScale = _targetScale * Mathf.Lerp(0.72f, 1f, entrance);

            var fade = 1f - Mathf.SmoothStep(0.76f, 1f, progress);
            if (_labels != null)
            {
                for (var i = 0; i < _labels.Length; i++)
                {
                    var label = _labels[i];
                    if (label == null) continue;
                    var color = label.color;
                    color.a = fade;
                    label.color = color;
                }
            }

            if (_elapsed >= lifetime)
                Destroy(gameObject);
        }
    }
}

using System.Collections;
using UnityEngine;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Brief floating readout for a player-stat change. Presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyStatChangeCallout : MonoBehaviour
    {
        private Coroutine _animation;
        private TextMesh _label;

        public void Configure(float duration, float riseDistance)
        {
            _label = GetComponent<TextMesh>();
            if (_animation != null)
                StopCoroutine(_animation);
            _animation = StartCoroutine(Animate(
                Mathf.Max(0.2f, duration), Mathf.Max(0.05f, riseDistance)));
        }

        private IEnumerator Animate(float duration, float riseDistance)
        {
            var start = transform.localPosition;
            var end = start + Vector3.up * riseDistance;
            var initialScale = transform.localScale;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var progress = Mathf.Clamp01(elapsed / duration);
                var eased = 1f - (1f - progress) * (1f - progress);
                transform.localPosition = Vector3.LerpUnclamped(start, end, eased);
                var scale = Mathf.Lerp(0.88f, 1f, Mathf.Clamp01(progress * 5f));
                transform.localScale = initialScale * scale;
                if (_label != null)
                {
                    var color = _label.color;
                    color.a = 1f - progress;
                    _label.color = color;
                }
                yield return null;
            }

            Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (_animation == null) return;
            StopCoroutine(_animation);
            _animation = null;
        }
    }
}
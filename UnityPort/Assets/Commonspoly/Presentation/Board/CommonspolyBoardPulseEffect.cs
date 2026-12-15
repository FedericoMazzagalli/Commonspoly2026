using System.Collections;
using UnityEngine;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Short-lived, visual-only pulse used to make board events readable.
    /// It never changes a tile, player, or game rule.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyBoardPulseEffect : MonoBehaviour
    {
        private Coroutine _animation;

        public void Play(float duration, float targetDiameter)
        {
            if (!Application.isPlaying)
            {
                Destroy(gameObject);
                return;
            }

            if (_animation != null)
                StopCoroutine(_animation);

            _animation = StartCoroutine(Animate(
                Mathf.Max(0.12f, duration), Mathf.Max(0.18f, targetDiameter)));
        }

        private IEnumerator Animate(float duration, float targetDiameter)
        {
            var initialScale = transform.localScale;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var progress = Mathf.Clamp01(elapsed / duration);
                var eased = 1f - (1f - progress) * (1f - progress);
                var diameter = Mathf.Lerp(initialScale.x, targetDiameter, eased);
                transform.localScale = new Vector3(diameter, initialScale.y, diameter);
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

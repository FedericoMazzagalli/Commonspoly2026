using System.Collections;
using UnityEngine;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Smooth local-space movement used by player markers after a turn changes position.
    /// The game state is not modified by this visual-only component.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyTokenMotion : MonoBehaviour
    {
        private Coroutine _movement;

        public void Play(Vector3 targetLocalPosition, float duration, float arcHeight)
        {
            if (!Application.isPlaying)
            {
                transform.localPosition = targetLocalPosition;
                return;
            }

            if (_movement != null)
                StopCoroutine(_movement);

            _movement = StartCoroutine(
                AnimateTo(targetLocalPosition, Mathf.Max(0.05f, duration), Mathf.Max(0f, arcHeight)));
        }

        private IEnumerator AnimateTo(Vector3 target, float duration, float arcHeight)
        {
            var start = transform.localPosition;
            var elapsed = 0f;
            var originalScale = transform.localScale;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var progress = Mathf.Clamp01(elapsed / duration);
                var eased = progress * progress * (3f - 2f * progress);
                var position = Vector3.LerpUnclamped(start, target, eased);
                position.y += Mathf.Sin(progress * Mathf.PI) * arcHeight;
                transform.localPosition = position;

                var pulse = 1f + Mathf.Sin(progress * Mathf.PI) * 0.10f;
                transform.localScale = originalScale * pulse;
                yield return null;
            }

            transform.localPosition = target;
            transform.localScale = originalScale;
            _movement = null;
        }

        private void OnDisable()
        {
            if (_movement != null)
            {
                StopCoroutine(_movement);
                _movement = null;
            }
        }
    }
}

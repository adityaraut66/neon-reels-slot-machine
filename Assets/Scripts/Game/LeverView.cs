using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.Game
{
    /// <summary>
    /// Animates the slot machine's lever with two sprites of the supplied art:
    /// slot-machine2.png (knob up) slides down when pulled, cross-fading into
    /// slot-machine3.png (knob resting at the bottom). Releasing eases the lever back up with a
    /// small springy overshoot. Both sprites are children of a RectMask clipped to the machine
    /// art rect, so the sliding rod never shows below the cabinet.
    /// </summary>
    public sealed class LeverView : MonoBehaviour
    {
        [Header("Wiring")]
        public RectTransform leverUp;     // slot-machine2: knob at the top
        public Image leverUpImage;
        public RectTransform leverDown;   // slot-machine3: knob at the bottom
        public Image leverDownImage;

        [Header("Motion (art units, 1 art px = 1 unit)")]
        public float travel = 268f;
        public float pullDuration = 0.15f;
        public float releaseDuration = 0.36f;
        public float releaseOvershoot = 1.35f;

        private Vector2 _upRest;
        private Vector2 _downRest;
        private float _position; // 0 = at rest (up), 1 = fully pulled (down)
        private Coroutine _routine;

        private void Awake()
        {
            if (leverUp != null) _upRest = leverUp.anchoredPosition;
            if (leverDown != null) _downRest = leverDown.anchoredPosition;
            Apply(_position);
        }

        /// <summary>Pulls the lever down (call when a spin starts).</summary>
        public void Pull()
        {
            AnimateTo(1f, pullDuration, false);
        }

        /// <summary>Lets the lever spring back up (call when the reels have landed).</summary>
        public void Release()
        {
            AnimateTo(0f, releaseDuration, true);
        }

        /// <summary>Jumps straight to the up position without animating (used on reset).</summary>
        public void SnapUp()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            _position = 0f;
            Apply(_position);
        }

        private void AnimateTo(float target, float duration, bool overshoot)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            if (!isActiveAndEnabled)
            {
                _position = target;
                Apply(_position);
                return;
            }

            _routine = StartCoroutine(AnimateRoutine(target, Mathf.Max(0.01f, duration), overshoot));
        }

        private IEnumerator AnimateRoutine(float target, float duration, bool overshoot)
        {
            float start = _position;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                // Pull: quick ease-out (snaps down). Release: ease-out back (springs past rest slightly).
                float eased = overshoot ? EaseOutBack(u, releaseOvershoot) : 1f - (1f - u) * (1f - u);
                _position = Mathf.LerpUnclamped(start, target, eased);
                Apply(_position);
                yield return null;
            }

            _position = target;
            Apply(_position);
            _routine = null;
        }

        private void Apply(float t)
        {
            if (leverUp != null)
            {
                // anchoredPosition y grows upward, so pulling down subtracts from y.
                leverUp.anchoredPosition = _upRest + new Vector2(0f, -travel * t);
            }

            if (leverDown != null)
            {
                leverDown.anchoredPosition = _downRest;
            }

            // Cross-fade the two poses near the bottom of the stroke so the knob never jumps.
            float upAlpha = 1f - Mathf.Clamp01(Mathf.InverseLerp(0.6f, 0.96f, t));
            float downAlpha = Mathf.Clamp01(Mathf.InverseLerp(0.66f, 1f, t));
            SetAlpha(leverUpImage, upAlpha);
            SetAlpha(leverDownImage, downAlpha);
        }

        private static void SetAlpha(Image image, float alpha)
        {
            if (image == null) return;
            Color c = image.color;
            c.a = alpha;
            image.color = c;
            image.enabled = alpha > 0.001f;
        }

        private static float EaseOutBack(float u, float overshoot)
        {
            float x = u - 1f;
            return 1f + x * x * ((overshoot + 1f) * x + overshoot);
        }
    }
}

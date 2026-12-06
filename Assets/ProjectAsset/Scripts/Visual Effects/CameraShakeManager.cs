using PrimeTween;
using UnityEngine;

namespace ProjectTimeline.VisualEffects
{
    /// <summary>
    /// Manager responsible for camera shake / screen juice during impact events, clashes, and critical hits.
    /// Safely captures initial camera position to prevent drifting. Provided by GameLifetimeScope.
    /// </summary>
    public class CameraShakeManager : MonoBehaviour
    {
        [Header("Target Camera")]
        [SerializeField] private Camera targetCamera;

        private Vector3 _initialPosition;
        private Tween _activeShakeTween;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (targetCamera != null)
            {
                _initialPosition = targetCamera.transform.localPosition;
            }
        }

        private void OnDestroy()
        {
            _activeShakeTween.Stop();
            if (targetCamera != null)
            {
                targetCamera.transform.localPosition = _initialPosition;
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Public API
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Light camera shake for normal attacks or shield hits.
        /// </summary>
        public void ShakeLight(float duration = 0.15f, float strength = 0.12f, int vibrato = 12)
        {
            TriggerShake(duration, strength, vibrato, 90f);
        }

        /// <summary>
        /// Medium camera shake for heavier attacks or combo hits.
        /// </summary>
        public void ShakeMedium(float duration = 0.22f, float strength = 0.25f, int vibrato = 16)
        {
            TriggerShake(duration, strength, vibrato, 90f);
        }

        /// <summary>
        /// Heavy camera shake for Clash resolutions and lethal blows.
        /// </summary>
        public void ShakeHeavy(float duration = 0.35f, float strength = 0.45f, int vibrato = 22)
        {
            TriggerShake(duration, strength, vibrato, 90f);
        }

        /// <summary>
        /// Custom parameterized shake.
        /// </summary>
        public void ShakeCustom(float duration, float strength, int vibrato = 15, float randomness = 90f)
        {
            TriggerShake(duration, strength, vibrato, randomness);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Internal Shake Execution
        // ─────────────────────────────────────────────────────────────────────

        private void TriggerShake(float duration, float strength, int vibrato, float randomness)
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
                _initialPosition = targetCamera.transform.localPosition;
            }

            // Kill any currently active shake and immediately restore original position
            if (_activeShakeTween.isAlive)
            {
                _activeShakeTween.Stop();
                targetCamera.transform.localPosition = _initialPosition;
            }
            else
            {
                // Capture clean position before shake if not already shaking
                _initialPosition = targetCamera.transform.localPosition;
            }

            // DOTween 'vibrato' = total shakes over the duration; PrimeTween 'frequency' = shakes per second.
            // 'randomness' has no direct PrimeTween equivalent and is kept only for API compatibility.
            float frequency = duration > 0f ? vibrato / duration : vibrato;
            var strengthVec = new Vector3(strength, strength, 0f); // 2D: never shake along Z

            _activeShakeTween = Tween.ShakeLocalPosition(targetCamera.transform, strengthVec, duration, frequency, enableFalloff: true)
                .OnComplete(this, self =>
                {
                    if (self.targetCamera != null)
                    {
                        self.targetCamera.transform.localPosition = self._initialPosition;
                    }
                });
        }
    }
}

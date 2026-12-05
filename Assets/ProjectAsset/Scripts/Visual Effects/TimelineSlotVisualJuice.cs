using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectTimeline.VisualEffects
{
    /// <summary>
    /// Adds tactile visual feedback (hover scale, execution pulse, glow tint) to timeline slots.
    /// </summary>
    public class TimelineSlotVisualJuice : MonoBehaviour
    {
        [Header("Slot Index")]
        [Range(0, 4)]
        public int slotIndex;

        [Header("Pulse Animation")]
        [SerializeField] private float pulseScale = 1.12f;
        [SerializeField] private float pulseDuration = 0.25f;

        [Header("Glow / Highlight (Optional)")]
        [SerializeField] private Image slotBackground;
        [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.15f);
        [SerializeField] private Color hoverValidColor = new Color(0.2f, 1f, 0.4f, 0.4f);
        [SerializeField] private Color hoverInvalidColor = new Color(1f, 0.2f, 0.2f, 0.4f);

        private Vector3 _originalScale;
        private Tween _activeTween;

        private void Awake()
        {
            _originalScale = transform.localScale;
            if (slotBackground == null)
            {
                slotBackground = GetComponent<Image>();
            }
        }

        private void OnDestroy()
        {
            _activeTween.Stop();
        }

        /// <summary>
        /// Triggered when the playhead lands on this slot during the execution phase.
        /// </summary>
        public void TriggerExecutionPulse()
        {
            _activeTween.Stop();
            transform.localScale = _originalScale;

            // DOTween vibrato 4 over pulseDuration -> PrimeTween frequency (shakes per second)
            float frequency = pulseDuration > 0f ? 4f / pulseDuration : 4f;
            _activeTween = Tween.PunchScale(transform, Vector3.one * (pulseScale - 1f), pulseDuration, frequency)
                .OnComplete(this, self => self.transform.localScale = self._originalScale);
        }

        /// <summary>
        /// Sets hover highlight color when a card is dragged over this slot.
        /// </summary>
        public void SetHoverState(bool isHovering, bool canAfford = true)
        {
            if (slotBackground == null) return;

            if (isHovering)
            {
                slotBackground.color = canAfford ? hoverValidColor : hoverInvalidColor;
            }
            else
            {
                slotBackground.color = normalColor;
            }
        }
    }
}

using System;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace ProjectTimeline.VisualEffects
{
    /// <summary>
    /// Represents the style and categorization of combat floating text.
    /// </summary>
    public enum CombatTextStyle
    {
        NormalDamage,
        CriticalDamage,
        ShieldGain,
        ShieldBlock,
        Clash,
        Heal,
        StatusEffect,
        ComboBonus,
        Custom
    }

    /// <summary>
    /// Component attached to floating combat text instances.
    /// Animates text using Punch Scale, parabolic float motion, and alpha fading via PrimeTween.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class FloatingCombatText : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private TMP_Text textMesh;

        [Header("Animation Settings")]
        [SerializeField] private float defaultDuration = 0.85f;
        [SerializeField] private float floatDistance = 1.2f;
        [SerializeField] private Ease moveEase = Ease.OutQuad;

        [Header("Color Palette")]
        [SerializeField] private Color normalDamageColor = new Color(1f, 0.3f, 0.3f, 1f);       // Soft Red
        [SerializeField] private Color critDamageColor = new Color(1f, 0.8f, 0.1f, 1f);         // Bright Gold
        [SerializeField] private Color shieldColor = new Color(0.3f, 0.75f, 1f, 1f);            // Cyan / Blue
        [SerializeField] private Color clashColor = new Color(1f, 0.55f, 0.1f, 1f);             // Fire Orange
        [SerializeField] private Color healColor = new Color(0.3f, 1f, 0.4f, 1f);               // Emerald Green
        [SerializeField] private Color statusDefaultColor = new Color(0.85f, 0.6f, 1f, 1f);     // Purple

        private Sequence _activeSequence;

        private void Awake()
        {
            if (textMesh == null)
            {
                textMesh = GetComponent<TMP_Text>();
            }
        }

        private void OnDestroy()
        {
            _activeSequence.Stop();
        }

        /// <summary>
        /// Configures and launches a floating text animation with custom parameters.
        /// </summary>
        public void Setup(string content, Color color, float scaleMultiplier = 1f, float duration = -1f)
        {
            if (textMesh == null) textMesh = GetComponent<TMP_Text>();

            textMesh.text = content;
            textMesh.color = color;
            transform.localScale = Vector3.one * scaleMultiplier;

            float animDuration = duration > 0 ? duration : defaultDuration;
            AnimateFloatingText(animDuration, scaleMultiplier);
        }

        /// <summary>
        /// Convenience setup for damage values.
        /// </summary>
        public void SetupDamage(int amount, bool isCrit = false)
        {
            string content = isCrit ? $"<size=120%>💥 {amount}!</size>" : $"{amount}";
            Color color = isCrit ? critDamageColor : normalDamageColor;
            float scale = isCrit ? 1.4f : 1.0f;
            Setup(content, color, scale);
        }

        /// <summary>
        /// Convenience setup for shield gain or block.
        /// </summary>
        public void SetupShield(int amount)
        {
            string content = $"+{amount} 🛡️";
            Setup(content, shieldColor, 1.05f);
        }

        /// <summary>
        /// Convenience setup for Clash events.
        /// </summary>
        public void SetupClash(int offsetAmount = 0)
        {
            string content = offsetAmount > 0 
                ? $"<size=125%>⚔️ CLASH!</size>\n<size=80%>(-{offsetAmount})</size>" 
                : "<size=125%>⚔️ CLASH!</size>";
            Setup(content, clashColor, 1.35f, defaultDuration * 1.15f);
        }

        /// <summary>
        /// Convenience setup for heal values.
        /// </summary>
        public void SetupHeal(int amount)
        {
            string content = $"+{amount} 💚";
            Setup(content, healColor, 1.1f);
        }

        /// <summary>
        /// Convenience setup for status effect triggers.
        /// </summary>
        public void SetupStatus(string statusName, Color? customColor = null)
        {
            Color color = customColor ?? statusDefaultColor;
            Setup($"✨ {statusName}", color, 1.1f);
        }

        /// <summary>
        /// Drives the juicy punch, float, and fade animation.
        /// </summary>
        private void AnimateFloatingText(float duration, float targetScale)
        {
            _activeSequence.Stop();

            Vector3 startPos = transform.position;
            Vector3 targetPos = startPos + new Vector3(
                UnityEngine.Random.Range(-0.35f, 0.35f),
                floatDistance,
                0f
            );

            // Start slightly smaller, punch scale up
            transform.localScale = Vector3.one * (targetScale * 0.6f);

            // 3. Fade out during the latter half of the animation
            float fadeStartTime = duration * 0.45f;
            float fadeDuration = duration - fadeStartTime;

            _activeSequence = Sequence.Create()
                // 1. Punch scale effect on entrance
                .Group(Tween.Scale(transform, targetScale, 0.15f, Ease.OutBack))
                // 2. Float upwards smoothly
                .Group(Tween.Position(transform, targetPos, duration, moveEase))
                // 3. Fade out
                .Insert(fadeStartTime, Tween.Alpha(textMesh, 0f, fadeDuration, Ease.InQuad))
                // 4. Destroy on completion
                .OnComplete(this, self => Destroy(self.gameObject));
        }
    }
}

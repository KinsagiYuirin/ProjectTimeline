using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectTimeline.Timeline
{
    /// <summary>HP / shield texts and bars plus status icons for both combatants.</summary>
    [Serializable]
    public class CharacterHudView
    {
        public TMP_Text playerHpText;
        public TMP_Text playerShieldText;
        public Image playerHpFill;
        public Image playerShieldFill;
        [Space]
        public TMP_Text enemyHpText;
        public TMP_Text enemyShieldText;
        public Image enemyHpFill;
        public Image enemyShieldFill;

        [Header("Status Icons")]
        [Tooltip("Prefab of the status effect icon displaying the sprite and duration.")]
        public GameObject statusIconPrefab;
        public Transform playerStatusContainer;
        public Transform enemyStatusContainer;

        public void Render(Dictionary<CharacterID, CharacterData> characters)
        {
            if (characters.TryGetValue(CharacterID.Player, out var player))
                RenderOne(player, playerHpText, playerShieldText, playerHpFill, playerShieldFill, playerStatusContainer);

            if (characters.TryGetValue(CharacterID.Enemy, out var enemy))
                RenderOne(enemy, enemyHpText, enemyShieldText, enemyHpFill, enemyShieldFill, enemyStatusContainer);
        }

        private void RenderOne(CharacterData c, TMP_Text hpText, TMP_Text shieldText, Image hpFill, Image shieldFill, Transform statusContainer)
        {
            if (hpText != null) hpText.text = $"HP: {c.currentHp} / {c.maxHp}";
            if (shieldText != null) shieldText.text = $"Shield: {c.shield}";
            if (hpFill != null) hpFill.fillAmount = c.maxHp > 0 ? (float)c.currentHp / c.maxHp : 0f;
            if (shieldFill != null) shieldFill.fillAmount = c.maxHp > 0 ? Mathf.Clamp01((float)c.shield / c.maxHp) : 0f;
            RefreshStatusIcons(statusContainer, c.statusEffects);
        }

        private void RefreshStatusIcons(Transform container, List<StatusEffectInstance> statuses)
        {
            if (container == null) return;

            // Clear old icons (works in Edit Mode and Play Mode)
            var children = new List<Transform>();
            foreach (Transform child in container) if (child != null) children.Add(child);
            foreach (var child in children)
            {
                if (Application.isPlaying) Object.Destroy(child.gameObject);
                else Object.DestroyImmediate(child.gameObject);
            }

            if (statusIconPrefab == null || statuses == null) return;

            foreach (var status in statuses)
            {
                if (status == null || status.duration <= 0) continue;
                var icon = Object.Instantiate(statusIconPrefab, container).GetComponent<StatusEffectIconUI>();
                if (icon != null) icon.Setup(status);
            }
        }
    }
}

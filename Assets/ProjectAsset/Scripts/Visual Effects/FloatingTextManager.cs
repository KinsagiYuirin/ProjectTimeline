using System;
using TMPro;
using UnityEngine;

namespace ProjectTimeline.VisualEffects
{
    /// <summary>
    /// Central manager for spawning floating combat texts across the battlefield.
    /// Provided by GameLifetimeScope (auto-created when not placed in the scene).
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        [Header("Prefab Reference")]
        [SerializeField]
        [Tooltip("Prefab containing a TMP_Text and FloatingCombatText component. If null, a dynamic instance is generated.")]
        private GameObject floatingTextPrefab;

        [Header("Default Font Asset (Optional Fallback)")]
        [SerializeField] private TMP_FontAsset defaultFont;

        // ─────────────────────────────────────────────────────────────────────
        //  Public Spawning API
        // ─────────────────────────────────────────────────────────────────────

        public void SpawnDamage(Vector3 worldPos, int amount, bool isCrit = false)
        {
            var instance = CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupDamage(amount, isCrit);
            }
        }

        public void SpawnShield(Vector3 worldPos, int amount)
        {
            var instance = CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupShield(amount);
            }
        }

        public void SpawnClash(Vector3 worldPos, int offsetAmount = 0)
        {
            var instance = CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupClash(offsetAmount);
            }
        }

        public void SpawnHeal(Vector3 worldPos, int amount)
        {
            var instance = CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupHeal(amount);
            }
        }

        public void SpawnStatus(Vector3 worldPos, string statusName, Color? customColor = null)
        {
            var instance = CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupStatus(statusName, customColor);
            }
        }

        public void SpawnCustom(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            var instance = CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.Setup(text, color, scale);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Internal Instance Factory
        // ─────────────────────────────────────────────────────────────────────

        private FloatingCombatText CreateTextInstance(Vector3 worldPos)
        {
            GameObject textObj;

            if (floatingTextPrefab != null)
            {
                textObj = Instantiate(floatingTextPrefab, worldPos, Quaternion.identity);
            }
            else
            {
                // Dynamic Fallback generation if no prefab was assigned in Inspector
                textObj = new GameObject("DynamicFloatingCombatText");
                textObj.transform.position = worldPos;

                var tmp = textObj.AddComponent<TextMeshPro>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 6f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.sortingOrder = 100; // Always render in front of sprites

                if (defaultFont != null)
                {
                    tmp.font = defaultFont;
                }
            }

            var combatText = textObj.GetComponent<FloatingCombatText>();
            if (combatText == null)
            {
                combatText = textObj.AddComponent<FloatingCombatText>();
            }

            return combatText;
        }
    }
}

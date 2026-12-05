using System;
using TMPro;
using UnityEngine;

namespace ProjectTimeline.VisualEffects
{
    /// <summary>
    /// Central manager for spawning floating combat texts across the battlefield.
    /// Works as a scene Singleton with automatic fallback instantiation.
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        public static FloatingTextManager Instance { get; private set; }

        [Header("Prefab Reference")]
        [SerializeField]
        [Tooltip("Prefab containing a TMP_Text and FloatingCombatText component. If null, a dynamic instance is generated.")]
        private GameObject floatingTextPrefab;

        [Header("Default Font Asset (Optional Fallback)")]
        [SerializeField] private TMP_FontAsset defaultFont;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Ensures an instance exists in the scene so static calls never fail.
        /// </summary>
        private static FloatingTextManager GetOrCreateInstance()
        {
            if (Instance != null) return Instance;

#if UNITY_2023_1_OR_NEWER || UNITY_6000_0_OR_NEWER
            Instance = FindFirstObjectByType<FloatingTextManager>();
#else
            Instance = FindObjectOfType<FloatingTextManager>();
#endif

            if (Instance == null)
            {
                GameObject host = new GameObject("[FloatingTextManager_AutoCreated]");
                Instance = host.AddComponent<FloatingTextManager>();
            }

            return Instance;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Public Spawning API
        // ─────────────────────────────────────────────────────────────────────

        public static void SpawnDamage(Vector3 worldPos, int amount, bool isCrit = false)
        {
            var manager = GetOrCreateInstance();
            var instance = manager.CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupDamage(amount, isCrit);
            }
        }

        public static void SpawnShield(Vector3 worldPos, int amount)
        {
            var manager = GetOrCreateInstance();
            var instance = manager.CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupShield(amount);
            }
        }

        public static void SpawnClash(Vector3 worldPos, int offsetAmount = 0)
        {
            var manager = GetOrCreateInstance();
            var instance = manager.CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupClash(offsetAmount);
            }
        }

        public static void SpawnHeal(Vector3 worldPos, int amount)
        {
            var manager = GetOrCreateInstance();
            var instance = manager.CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupHeal(amount);
            }
        }

        public static void SpawnStatus(Vector3 worldPos, string statusName, Color? customColor = null)
        {
            var manager = GetOrCreateInstance();
            var instance = manager.CreateTextInstance(worldPos);
            if (instance != null)
            {
                instance.SetupStatus(statusName, customColor);
            }
        }

        public static void SpawnCustom(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            var manager = GetOrCreateInstance();
            var instance = manager.CreateTextInstance(worldPos);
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

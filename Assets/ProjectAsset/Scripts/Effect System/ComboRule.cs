using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Card-level combo condition. When the card sits at chain position &gt;= requiredComboCount,
    /// entries marked scaleWithCombo are scaled, the energy cost is discounted and extra effects are added.
    /// </summary>
    [Serializable]
    public class ComboRule
    {
        [Tooltip("Minimum position in the consecutive player-card chain (e.g. 3 = must be the 3rd card in a row).")]
        public int requiredComboCount = 3;

        [Tooltip("Multiplier applied to entries marked 'Scale With Combo'.")]
        public float valueMultiplier = 1f;

        [Tooltip("Flat bonus added after the multiplier to entries marked 'Scale With Combo'.")]
        public int valueBonus = 0;

        [Tooltip("Energy cost reduction when the condition is met (cost never goes below 0).")]
        public int energyCostDiscount = 0;

        [Tooltip("Entries added to the card when the condition is met. Not scaled by the multiplier.")]
        public List<EffectEntry> extraEffects = new List<EffectEntry>();

        [TextArea(1, 3)]
        public string designNote;

        public bool IsMet(int chainIndex) => chainIndex >= requiredComboCount;

        public int ScaleValue(int value) => Mathf.RoundToInt(value * valueMultiplier) + valueBonus;

        public int ApplyCostDiscount(int baseCost) => Mathf.Max(0, baseCost - energyCostDiscount);
    }

    /// <summary>
    /// Single source of truth for combo chain position.
    /// Position = 1 + number of consecutive occupied player slots directly before <c>slot</c>,
    /// based on start slots (delays do not break or extend a chain).
    /// </summary>
    public static class ComboChain
    {
        public static int GetIndex(int slot, ICollection<int> playerStartSlots)
        {
            int index = 1;
            if (playerStartSlots == null) return index;

            int checkSlot = slot - 1;
            while (checkSlot >= 0 && playerStartSlots.Contains(checkSlot))
            {
                index++;
                checkSlot--;
            }
            return index;
        }

        public static int GetIndex(int slot, IEnumerable<ActionNodeData> placedActions)
        {
            var slots = new HashSet<int>();
            if (placedActions != null)
            {
                foreach (var a in placedActions)
                {
                    if (a != null) slots.Add(a.startSlot);
                }
            }
            return GetIndex(slot, slots);
        }
    }
}

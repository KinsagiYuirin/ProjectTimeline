using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>Everything a card condition may look at.</summary>
    public struct ConditionContext
    {
        /// <summary>1-based position of the card in its owner's consecutive chain.</summary>
        public int comboChainIndex;
        public CharacterID sourceId;
        /// <summary>Timeline model; conditions read its start-of-turn state (baselineCharacters). May be null.</summary>
        public TimelineModel model;
    }

    /// <summary>
    /// A condition a card can check before its effects run.
    /// Add new kinds (HP below %, target has status, cards in hand, ...) by subclassing — no data migration needed.
    /// </summary>
    [Serializable]
    public abstract class CardCondition
    {
        public abstract bool IsMet(in ConditionContext ctx);
        public abstract string Describe();
    }

    /// <summary>Met when the card is at least the Nth card in a consecutive chain.</summary>
    [Serializable]
    public class ComboCountCondition : CardCondition
    {
        [Min(1)] public int requiredComboCount = 2;

        public override bool IsMet(in ConditionContext ctx) => ctx.comboChainIndex >= requiredComboCount;
        public override string Describe() => $"Combo >= {requiredComboCount}";
    }

    /// <summary>
    /// "When [condition] -> [scale / discount / extra effects]".
    /// A card may have several rules (e.g. combo tiers). Rules are checked top to bottom;
    /// every met rule applies, unless a met rule has stopIfMet, which skips the rules below it.
    /// </summary>
    [Serializable]
    public class ConditionalRule
    {
        [SerializeReference, SubclassSelector]
        public CardCondition condition = new ComboCountCondition();

        [Tooltip("Multiplier applied to entries marked 'Scale With Rules'.")]
        public float valueMultiplier = 1f;

        [Tooltip("Flat bonus added after the multiplier to entries marked 'Scale With Rules'.")]
        public int valueBonus = 0;

        [Tooltip("Energy cost reduction when met (cost never goes below 0).")]
        public int energyCostDiscount = 0;

        [Tooltip("Entries added to the card when met. Never scaled by any rule.")]
        public List<EffectEntry> extraEffects = new List<EffectEntry>();

        [Tooltip("If this rule is met, ignore the rules below it. Put the highest tier first and tick this to make tiers exclusive.")]
        public bool stopIfMet = false;

        [TextArea(1, 3)]
        public string designNote;

        public bool IsMet(in ConditionContext ctx) => condition != null && condition.IsMet(ctx);

        public int ScaleValue(int value) => Mathf.RoundToInt(value * valueMultiplier) + valueBonus;

        public int ApplyCostDiscount(int baseCost) => Mathf.Max(0, baseCost - energyCostDiscount);

        /// <summary>Collects the rules that apply, honouring stopIfMet.</summary>
        public static void CollectMet(List<ConditionalRule> rules, in ConditionContext ctx, List<ConditionalRule> results)
        {
            if (rules == null) return;
            foreach (var rule in rules)
            {
                if (rule == null || !rule.IsMet(ctx)) continue;
                results.Add(rule);
                if (rule.stopIfMet) break;
            }
        }
    }

    /// <summary>
    /// Single source of truth for combo chain position.
    /// Position = 1 + number of consecutive occupied slots (same owner) directly before <c>slot</c>,
    /// based on start slots (delays do not break or extend a chain).
    /// </summary>
    public static class ComboChain
    {
        public static int GetIndex(int slot, ICollection<int> ownerStartSlots)
        {
            int index = 1;
            if (ownerStartSlots == null) return index;

            int checkSlot = slot - 1;
            while (checkSlot >= 0 && ownerStartSlots.Contains(checkSlot))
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

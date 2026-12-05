using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Model representation of a timeline action (one played card).
    /// Each <see cref="EffectEntry"/> carries its own value and target.
    /// </summary>
    [Serializable]
    public class ActionNodeData
    {
        public string id;
        public CharacterID sourceId;
        public int startSlot;
        public int effectiveSlot;
        public bool isExclusive;
        public int energyCost;

        [Header("Effects")]
        public List<EffectEntry> effects = new List<EffectEntry>();

        [Header("Rules (When condition -> scale / discount / extra effects)")]
        public List<ConditionalRule> rules = new List<ConditionalRule>();

        [Header("Speed/Priority Settings")]
        public CardSpeed cardSpeed = CardSpeed.Normal;

        /// <summary>Runtime only: damage values were already Weak/Vulnerable-modified (set by Clash).</summary>
        [NonSerialized] public bool damageIsFinal;

        public CardType CardType
        {
            get
            {
                if (rules != null)
                {
                    foreach (var r in rules)
                    {
                        if (r?.condition is ComboCountCondition) return CardType.Combo;
                    }
                }
                return CardType.Normal;
            }
        }

        /// <summary>True when a delay pushed this action past the last slot (it will not execute).</summary>
        public bool IsCancelled => effectiveSlot >= TimelineModel.TIMELINE_SLOTS;

        /// <summary>Category of the action, from the first Damage/Shield/Delay entry (defaults to Attack).</summary>
        public ActionType actionType
        {
            get
            {
                if (effects != null)
                {
                    foreach (var entry in effects)
                    {
                        var effect = entry?.effect;
                        if (effect is DamageEffect) return ActionType.Attack;
                        if (effect is ShieldEffect) return ActionType.Defend;
                        if (effect is DelayEffect) return ActionType.Delay;
                    }
                }
                return ActionType.Attack;
            }
        }

        public bool HasEffect<T>() where T : CombatEffect
        {
            return effects != null && effects.Exists(e => e != null && e.effect is T);
        }

        /// <summary>Sum of values of every entry whose effect is <typeparamref name="T"/>.</summary>
        public int SumValues<T>() where T : CombatEffect
        {
            int total = 0;
            if (effects == null) return total;
            foreach (var e in effects)
            {
                if (e != null && e.effect is T) total += e.value;
            }
            return total;
        }

        /// <summary>Value of the first valid entry — for compact UI labels.</summary>
        public int PrimaryValue
        {
            get
            {
                if (effects == null) return 0;
                foreach (var e in effects)
                {
                    if (e != null && e.effect != null) return e.value;
                }
                return 0;
            }
        }

        public ActionNodeData() { }

        /// <summary>Copy with independent entry list (safe to mutate entry values on the clone).</summary>
        public ActionNodeData Clone()
        {
            var cloned = new ActionNodeData
            {
                id = this.id,
                sourceId = this.sourceId,
                startSlot = this.startSlot,
                effectiveSlot = this.effectiveSlot,
                isExclusive = this.isExclusive,
                energyCost = this.energyCost,
                rules = this.rules, // read-only config, shared
                cardSpeed = this.cardSpeed
            };

            cloned.effects = new List<EffectEntry>();
            if (this.effects != null)
            {
                foreach (var e in this.effects)
                {
                    cloned.effects.Add(e?.Clone());
                }
            }
            return cloned;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Model representation of a timeline action segment.
    /// Stripped of bloated combo parameters to maximize modularity and performance.
    /// </summary>
    [Serializable]
    public class ActionNodeData
    {
        public string id;
        public CharacterID sourceId;
        public CharacterID targetId;
        public int startSlot; 
        public int effectiveSlot; 
        public bool isExclusive; 
        public int value;
        public int energyCost;

        [Header("Modular Action Effects")]
        public List<CombatEffect> effects = new List<CombatEffect>();

        [Header("Speed/Priority Settings")]
        public CardSpeed cardSpeed = CardSpeed.Normal;

        [Header("Identity Flags (Auto-Detected)")]
        public CardType CardType
        {
            get
            {
                if (effects != null && effects.Exists(e => e is ComboConditionEffect))
                {
                    return CardType.Combo;
                }

                return CardType.Normal;
            }
        }

        public ActionType actionType
        {
            get
            {
                if (effects != null && effects.Count > 0)
                {
                    foreach (var effect in effects)
                    {
                        if (effect is DamageEffect) return ActionType.Attack;
                        if (effect is ShieldEffect) return ActionType.Defend;
                        if (effect is DelayEffect) return ActionType.Delay;
                    }
                }
                return ActionType.Attack; 
            }
        }

        public ActionNodeData() { }

        public ActionNodeData(string id, CharacterID sourceId, CharacterID targetId, int startSlot, ActionType legacyType, int value, bool isExclusive = true)
        {
            this.id = id;
            this.sourceId = sourceId;
            this.targetId = targetId;
            this.startSlot = startSlot;
            this.effectiveSlot = startSlot;
            this.isExclusive = isExclusive;
            this.value = value;
            this.cardSpeed = CardSpeed.Normal;

            switch (legacyType)
            {
                case ActionType.Attack:
                    effects.Add(ScriptableObject.CreateInstance<DamageEffect>());
                    break;
                case ActionType.Defend:
                    effects.Add(ScriptableObject.CreateInstance<ShieldEffect>());
                    break;
                case ActionType.Delay:
                    var delayEffect = ScriptableObject.CreateInstance<DelayEffect>();
                    delayEffect.isTargetedDelay = false;
                    effects.Add(delayEffect);
                    break;
            }
        }
        
        public ActionNodeData Clone()
        {
            var cloned = new ActionNodeData
            {
                id = this.id,
                sourceId = this.sourceId,
                targetId = this.targetId,
                startSlot = this.startSlot,
                effectiveSlot = this.effectiveSlot,
                isExclusive = this.isExclusive,
                value = this.value,
                energyCost = this.energyCost,
                cardSpeed = this.cardSpeed
            };
            if (this.effects != null)
            {
                cloned.effects = new List<CombatEffect>(this.effects);
            }
            return cloned;
        }
    }
}
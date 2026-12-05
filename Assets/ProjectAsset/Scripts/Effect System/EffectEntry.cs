using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// One line of a card: what happens (effect), to whom (target), how much (value),
    /// and whether met card rules (e.g. combo) scale it.
    /// </summary>
    [Serializable]
    public class EffectEntry
    {
        [SerializeReference, SubclassSelector]
        public CombatEffect effect;

        [SerializeReference, SubclassSelector]
        public TargetRule target = new OpponentTarget();

        public int value;

        [Tooltip("When a card rule is met, apply its multiplier/bonus to this entry's value.")]
        [FormerlySerializedAs("scaleWithCombo")]
        public bool scaleWithRules = true;

        public EffectEntry() { }

        public EffectEntry(CombatEffect effect, TargetRule target, int value, bool scaleWithRules = true)
        {
            this.effect = effect;
            this.target = target;
            this.value = value;
            this.scaleWithRules = scaleWithRules;
        }

        /// <summary>
        /// Copies the entry. Effect and target instances are stateless config and are shared on purpose;
        /// only <see cref="value"/> is mutated during simulation.
        /// </summary>
        public EffectEntry Clone()
        {
            return new EffectEntry(effect, target, value, scaleWithRules);
        }

        /// <summary>Resolves targets, defaulting to the opponent when no rule is set.</summary>
        public void ResolveTargets(CharacterID sourceId, TimelineModel model, List<CharacterID> results)
        {
            if (target != null) target.Resolve(sourceId, model, results);
            else results.Add(TargetRule.OpponentOf(sourceId));
        }
    }
}

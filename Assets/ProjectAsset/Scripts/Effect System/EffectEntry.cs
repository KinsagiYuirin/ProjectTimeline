using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// One line of a card: what happens (effect), to whom (target), how much (value),
    /// and whether a successful combo scales it.
    /// </summary>
    [Serializable]
    public class EffectEntry
    {
        [SerializeReference, SubclassSelector]
        public CombatEffect effect;

        [SerializeReference, SubclassSelector]
        public TargetRule target = new OpponentTarget();

        public int value;

        [Tooltip("If the card's combo condition is met, multiply/bonus this entry's value.")]
        public bool scaleWithCombo = true;

        public EffectEntry() { }

        public EffectEntry(CombatEffect effect, TargetRule target, int value, bool scaleWithCombo = true)
        {
            this.effect = effect;
            this.target = target;
            this.value = value;
            this.scaleWithCombo = scaleWithCombo;
        }

        /// <summary>
        /// Copies the entry. Effect and target instances are stateless config and are shared on purpose;
        /// only <see cref="value"/> is mutated during simulation.
        /// </summary>
        public EffectEntry Clone()
        {
            return new EffectEntry(effect, target, value, scaleWithCombo);
        }

        /// <summary>Resolves targets, defaulting to the opponent when no rule is set.</summary>
        public void ResolveTargets(CharacterID sourceId, TimelineModel model, List<CharacterID> results)
        {
            if (target != null) target.Resolve(sourceId, model, results);
            else results.Add(TargetRule.OpponentOf(sourceId));
        }
    }
}

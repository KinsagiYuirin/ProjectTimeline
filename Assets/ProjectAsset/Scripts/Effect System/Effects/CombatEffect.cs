using System;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    public enum EffectPhase
    {
        Delay,      // First phase: delays, speed changes, timeline manipulation
        Defense,    // Second phase: shields, blocks, defensive buffs
        Attack,     // Third phase: damage, offensive hits
        Utility     // Fourth phase: healing, card draws, custom effects
    }

    /// <summary>
    /// Base class for modular combat effects. Stored inline on each card via [SerializeReference]
    /// (see <see cref="EffectEntry"/>), so every card owns its own effect configuration.
    /// The numeric amount and the target come from the owning EffectEntry, not from the effect itself.
    /// </summary>
    [Serializable]
    public abstract class CombatEffect
    {
        /// <summary>The phase of execution when this effect should run during the slot simulation.</summary>
        public abstract EffectPhase Phase { get; }

        /// <summary>
        /// Executes the effect once per resolved target.
        /// </summary>
        /// <param name="value">The owning entry's value (after combo scaling / clash resolution).</param>
        public abstract void Execute(
            CharacterID sourceId,
            CharacterID targetId,
            int value,
            TimelineModel model,
            int slot,
            ActionNodeData node,
            List<string> logs
        );
    }
}

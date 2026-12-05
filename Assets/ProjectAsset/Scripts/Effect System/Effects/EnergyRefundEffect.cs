using System;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Gives the entry's value as bonus energy at the start of the Player's next turn
    /// (cards resolve after planning, so the energy can only be spent next turn). May exceed max energy.
    /// </summary>
    [Serializable]
    public class EnergyRefundEffect : CombatEffect
    {
        public override EffectPhase Phase => EffectPhase.Utility;

        public override void Execute(
            CharacterID sourceId,
            CharacterID targetId,
            int value,
            TimelineModel model,
            int slot,
            ActionNodeData node,
            List<string> logs
        )
        {
            // Only the Player has an energy pool
            if (targetId != CharacterID.Player || value <= 0) return;

            model.bonusEnergyNextTurn += value;
            logs.Add($"  -> [ENERGY REFUND] Player gains {value} bonus energy next turn.");
        }
    }
}

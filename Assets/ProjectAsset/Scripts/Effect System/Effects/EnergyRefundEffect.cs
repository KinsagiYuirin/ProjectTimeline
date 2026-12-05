using System;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// WIP: refunds the entry's value as energy. Currently only logs — energy refund is not implemented yet.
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
            logs.Add($"     * [Energy Refund] {node.id} gives back {value} energy (not implemented yet)");
        }
    }
}

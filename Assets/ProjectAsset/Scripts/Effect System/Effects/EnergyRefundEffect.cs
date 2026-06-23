// ตัวอย่างแนวคิดสคริปต์ใหม่: EnergyRefundEffect.cs
using UnityEngine;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    [CreateAssetMenu(fileName = "New Energy Refund Effect", menuName = "Combat/Effects/Energy Refund")]
    public class EnergyRefundEffect : CombatEffect
    {
        public int refundAmount = 1;

        public override EffectPhase Phase => EffectPhase.Utility;
        public override void Execute(CharacterID source, CharacterID target, int baseValue, TimelineModel model, int slot, ActionNodeData action, List<string> logs)
        {
            logs.Add($"     * [Combo Effect] {action.id} Gift back {refundAmount} Cost");
        }
    }
}
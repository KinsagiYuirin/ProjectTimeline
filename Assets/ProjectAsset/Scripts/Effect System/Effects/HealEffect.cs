using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>Restores the entry's value as HP to each target, capped at maxHp.</summary>
    [Serializable]
    public class HealEffect : CombatEffect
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
            if (model.simulatedCharacters.TryGetValue(targetId, out CharacterData tgt))
            {
                int oldHp = tgt.currentHp;
                tgt.currentHp = Mathf.Min(tgt.maxHp, tgt.currentHp + value);
                logs.Add($"  -> [HEAL EFFECT] {tgt.name} is healed for {value} HP. (HP: {oldHp}->{tgt.currentHp})");
            }
        }
    }
}

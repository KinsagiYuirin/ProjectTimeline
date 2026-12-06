using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Deals the entry's value as damage. Applies Weak (source) / Vulnerable (target) multipliers.
    /// </summary>
    [Serializable]
    public class DamageEffect : CombatEffect
    {
        public override EffectPhase Phase => EffectPhase.Attack;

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
            if (model.simulatedCharacters.TryGetValue(sourceId, out CharacterData src) &&
                model.simulatedCharacters.TryGetValue(targetId, out CharacterData tgt))
            {
                int oldHp = tgt.currentHp;
                int oldShield = tgt.shield;
                int dmg;

                if (node.damageIsFinal)
                {
                    // Clash already applied Weak/Vulnerable before offsetting
                    dmg = value;
                    model.RecordBarrier(slot, targetId, tgt.TakeFinalDamage(dmg), logs);
                }
                else
                {
                    dmg = DamageRules.Modify(src, tgt, value);
                    if (dmg != value) logs.Add($"     * Weak/Vulnerable modify damage: {value} -> {dmg}");
                    model.RecordBarrier(slot, targetId, tgt.TakeFinalDamage(dmg), logs);
                }

                logs.Add($"  -> [DAMAGE EFFECT] {src.name} attacks {tgt.name} for {dmg} dmg. (Shield: {oldShield}->{tgt.shield}, HP: {oldHp}->{tgt.currentHp})");
            }
        }
    }
}

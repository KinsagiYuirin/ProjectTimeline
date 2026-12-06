using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>Applies a status (buff/debuff) to each target.</summary>
    [Serializable]
    public class ApplyStatusEffect : CombatEffect
    {
        public override EffectPhase Phase => EffectPhase.Utility;

        [Header("Status Configuration")]
        [Tooltip("The Status Effect asset definition.")]
        public StatusEffectSO status;

        public int duration = 2;
        public int intensity = 1;

        [Tooltip("If true, uses the entry's value as the intensity instead of the field above.")]
        public bool useEntryValueAsIntensity = false;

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
            if (status == null) return;

            if (ShelvedMechanics.IsShelved(status.effectType))
            {
                logs.Add($"  -> [SHELVED] {status.displayName} is shelved; not applied.");
                return;
            }

            if (model.simulatedCharacters.TryGetValue(targetId, out CharacterData tgt))
            {
                int finalIntensity = useEntryValueAsIntensity ? value : intensity;
                tgt.ApplyStatus(status, duration, finalIntensity);
                logs.Add($"  -> [STATUS EFFECT] Applied {status.displayName} (Dur: {duration}, Value: {finalIntensity}) to {tgt.name}");
            }
        }
    }
}

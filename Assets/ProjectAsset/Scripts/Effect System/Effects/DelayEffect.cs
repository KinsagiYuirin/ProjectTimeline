using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Shifts the target's scheduled actions on the timeline.
    /// Non-targeted: shifts every future action of the target by the entry's value.
    /// Targeted: shifts only the target's actions in the current slot by 1 (filtered by mode).
    /// </summary>
    [Serializable]
    [HideInSubclassMenu("Shelved: Delay is removed from the game for now. Code kept so it can return.")]
    public class DelayEffect : CombatEffect
    {
        public override EffectPhase Phase => EffectPhase.Delay;

        [Header("Delay Settings")]
        public bool isTargetedDelay;
        public ActionType targetActionType;
        public DelayTargetMode delayTargetMode = DelayTargetMode.ByActionType;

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
            model.ApplyDelay(sourceId, targetId, slot, value, isTargetedDelay, targetActionType, delayTargetMode, logs);
        }
    }
}

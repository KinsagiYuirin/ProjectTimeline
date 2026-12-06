using System;
using System.Collections.Generic;
using ProjectTimeline.VisualEffects;

namespace ProjectTimeline.Timeline
{
    /// <summary>The timeline slot visualizers for each side (one per slot, assigned in the scene).</summary>
    [Serializable]
    public class TimelineSlotVisualizerSet
    {
        public List<TimelineSlotVisualizer> playerSlotVisualizers = new List<TimelineSlotVisualizer>();
        public List<TimelineSlotVisualizer> enemySlotVisualizers = new List<TimelineSlotVisualizer>();

        /// <summary>Redraws every slot from the latest simulation.</summary>
        public void Refresh(TimelineViewModel viewModel, List<TimelineActionSetup> setups)
        {
            if (viewModel == null) return;

            foreach (var vis in playerSlotVisualizers)
            {
                if (vis == null) continue;
                vis.RefreshSlot(viewModel.GetSimulatedActionsForSlot(vis.slotIndex, CharacterID.Player, exactMatch: true), setups);
            }

            foreach (var vis in enemySlotVisualizers)
            {
                if (vis == null) continue;
                vis.RefreshSlot(viewModel.GetSimulatedActionsForSlot(vis.slotIndex, CharacterID.Player, exactMatch: false), setups);
            }
        }

        /// <summary>Plays the execution pulse on the player slot being resolved.</summary>
        public void Pulse(int slot)
        {
            foreach (var vis in playerSlotVisualizers)
            {
                if (vis == null || vis.slotIndex != slot) continue;
                var juice = vis.GetComponent<TimelineSlotVisualJuice>();
                if (juice != null) juice.TriggerExecutionPulse();
            }
        }
    }
}

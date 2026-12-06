using System;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Shared, read-mostly turn state (phase + turn number).
    /// Written by TurnManager / TurnCommitService, read by AI and UI without depending on TurnManager.
    /// </summary>
    public class TurnState
    {
        public TurnPhase Phase { get; private set; } = TurnPhase.Planning;
        public int TurnNumber { get; private set; } = 1;

        public bool IsPlanning => Phase == TurnPhase.Planning;

        public event Action<TurnPhase> PhaseChanged;

        public void SetPhase(TurnPhase phase)
        {
            if (Phase == phase) return;
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        public void AdvanceTurn() => TurnNumber++;
    }
}

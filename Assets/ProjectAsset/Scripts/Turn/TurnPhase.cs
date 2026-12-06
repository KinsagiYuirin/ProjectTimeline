namespace ProjectTimeline.Timeline
{
    /// <summary>Where the turn loop currently sits.</summary>
    public enum TurnPhase
    {
        /// <summary>Player is freely planning (drag / drop cards, scrub slider).</summary>
        Planning,

        /// <summary>The playhead is being animated slot-by-slot.</summary>
        Executing,

        /// <summary>Enemy HP reached zero.</summary>
        Victory,

        /// <summary>Player HP reached zero.</summary>
        Defeat,
    }
}

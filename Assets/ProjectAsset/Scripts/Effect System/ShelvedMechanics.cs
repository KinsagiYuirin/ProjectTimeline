namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Mechanics that are temporarily removed from the game. Their code stays so they can return.
    /// Delay: DelayEffect is hidden from the type picker ([HideInSubclassMenu]).
    /// Freeze: the status is ignored when applied and never shifts or skips actions.
    /// To bring one back, remove it here (and the attribute for Delay).
    /// </summary>
    public static class ShelvedMechanics
    {
        public static bool IsShelved(StatusEffectType type) => type == StatusEffectType.Freeze;
    }
}

using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>A card placed on the timeline, as configured in the Inspector or added at runtime.</summary>
    [System.Serializable]
    public class TimelineActionSetup
    {
        public CardDataBlueprint cardBlueprint;
        [Range(0, 4)] public int startSlot;
        [HideInInspector] public string runtimeInstanceId; // retains runtime IDs
    }
}

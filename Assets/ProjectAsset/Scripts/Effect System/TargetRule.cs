using System;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Decides who an effect entry hits, relative to the acting character.
    /// Extend with new subclasses (AllOpponents, RandomOpponents, ChosenTarget, ...) without touching card data.
    /// </summary>
    [Serializable]
    public abstract class TargetRule
    {
        /// <summary>Adds every resolved target to <paramref name="results"/>.</summary>
        public abstract void Resolve(CharacterID sourceId, TimelineModel model, List<CharacterID> results);

        /// <summary>Short label for UI / logs.</summary>
        public abstract string Describe();

        public static CharacterID OpponentOf(CharacterID id)
        {
            return id == CharacterID.Player ? CharacterID.Enemy : CharacterID.Player;
        }
    }

    /// <summary>Targets the character performing the action.</summary>
    [Serializable]
    public class SelfTarget : TargetRule
    {
        public override void Resolve(CharacterID sourceId, TimelineModel model, List<CharacterID> results) => results.Add(sourceId);
        public override string Describe() => "Self";
    }

    /// <summary>Targets the opposing side (currently the single opponent).</summary>
    [Serializable]
    public class OpponentTarget : TargetRule
    {
        public override void Resolve(CharacterID sourceId, TimelineModel model, List<CharacterID> results) => results.Add(OpponentOf(sourceId));
        public override string Describe() => "Opponent";
    }
}

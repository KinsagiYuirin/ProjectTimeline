using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>Whose state a condition reads, relative to the card's owner.</summary>
    public enum ConditionSubject { Self, Opponent }

    public enum Comparison { AtMost, AtLeast }

    /// <summary>
    /// Base for conditions that read a combatant. All of them read the START-OF-TURN state
    /// (model.baselineCharacters), so previews, cost and execution always agree.
    /// </summary>
    [Serializable]
    public abstract class CharacterCondition : CardCondition
    {
        public ConditionSubject subject = ConditionSubject.Opponent;

        protected CharacterData Read(in ConditionContext ctx)
        {
            if (ctx.model == null) return null;
            CharacterID id = subject == ConditionSubject.Self ? ctx.sourceId : TargetRule.OpponentOf(ctx.sourceId);
            return ctx.model.baselineCharacters.TryGetValue(id, out var c) ? c : null;
        }

        protected static bool Compare(float value, Comparison cmp, float threshold)
            => cmp == Comparison.AtMost ? value <= threshold : value >= threshold;

        protected static string Op(Comparison cmp) => cmp == Comparison.AtMost ? "≤" : "≥";
    }

    /// <summary>Subject's HP is at most / at least a percentage of max HP.</summary>
    [Serializable]
    public class HpPercentCondition : CharacterCondition
    {
        public Comparison comparison = Comparison.AtMost;
        [Range(0, 100)] public int percent = 50;

        public override bool IsMet(in ConditionContext ctx)
        {
            var c = Read(ctx);
            return c != null && c.maxHp > 0 && Compare(c.currentHp * 100f / c.maxHp, comparison, percent);
        }

        public override string Describe() => $"{subject} HP {Op(comparison)} {percent}%";
    }

    /// <summary>Subject's shield is at most / at least an amount.</summary>
    [Serializable]
    public class ShieldCondition : CharacterCondition
    {
        public Comparison comparison = Comparison.AtLeast;
        [Min(0)] public int amount = 1;

        public override bool IsMet(in ConditionContext ctx)
        {
            var c = Read(ctx);
            return c != null && Compare(c.shield, comparison, amount);
        }

        public override string Describe() => $"{subject} Shield {Op(comparison)} {amount}";
    }

    /// <summary>Subject has (or does not have) an active status.</summary>
    [Serializable]
    public class StatusCondition : CharacterCondition
    {
        public StatusEffectType status = StatusEffectType.Weak;
        [Tooltip("Off = met when the status is NOT active.")]
        public bool mustHave = true;

        public override bool IsMet(in ConditionContext ctx)
        {
            var c = Read(ctx);
            if (c == null) return false;
            bool has = c.statusEffects != null && c.statusEffects.Exists(s => s.effectType == status && s.duration > 0);
            return has == mustHave;
        }

        public override string Describe() => $"{subject} {(mustHave ? "has" : "lacks")} {status}";
    }

    /// <summary>Met when every inner condition is met (empty = never).</summary>
    [Serializable]
    public class AllOfCondition : CardCondition
    {
        [SerializeReference, SubclassSelector]
        public List<CardCondition> conditions = new List<CardCondition>();

        public override bool IsMet(in ConditionContext ctx)
        {
            if (conditions == null || conditions.Count == 0) return false;
            foreach (var c in conditions)
            {
                if (c == null || !c.IsMet(ctx)) return false;
            }
            return true;
        }

        public override string Describe()
        {
            var parts = new List<string>();
            if (conditions != null) foreach (var c in conditions) parts.Add(c != null ? c.Describe() : "(empty)");
            return parts.Count == 0 ? "(no conditions)" : string.Join(" AND ", parts);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    [System.Serializable]
    public class AICondition
    {
        public enum ConditionType
        {
            Always,
            SelfHPLessThanOrEqual,
            PlayerHPLessThanOrEqual,
            TurnNumberEqual,
            PlayerLastActionsPassive,
            PlayerLastActionsAggressive,
            SelfHasStatus,
            TargetHasStatus
        }

        [Tooltip("The category of condition to evaluate.")]
        public ConditionType type = ConditionType.Always;

        [Tooltip("Value used for HP ratio (e.g., 0.35 for 35%), turn number, or action thresholds.")]
        public float thresholdValue;

        [Tooltip("The specific status type to check for status-based conditions.")]
        public StatusEffectType statusToCheck = StatusEffectType.None;
    }

    [System.Serializable]
    public class AIActionDecision
    {
        public enum SlotStrategy
        {
            RandomEmpty,
            FixedSlot,
            ClashPlayerAttack,
            CounterPlayerDefend
        }

        [Header("Card Selection")]
        [Tooltip("If assigned, triggers this specific card. Otherwise, picks from the pool below.")]
        public CardDataBlueprint specificCard;

        [Tooltip("Pool of cards to select randomly from if specificCard is not assigned.")]
        public List<CardDataBlueprint> cardPool = new List<CardDataBlueprint>();

        [Header("Slot Strategy")]
        [Tooltip("How the slot is selected for this action.")]
        public SlotStrategy slotStrategy = SlotStrategy.RandomEmpty;

        [Range(0, 4)]
        [Tooltip("Target slot index if FixedSlot is selected.")]
        public int fixedSlotIndex = 0;
    }

    [System.Serializable]
    public class AIRule
    {
        public string ruleName;
        public AICondition condition;
        public List<AIActionDecision> decisions = new List<AIActionDecision>();
    }

    /// <summary>
    /// ScriptableObject defining an enemy combat behavior profile.
    /// Lists prioritized behavior rules evaluated chronologically from top to bottom.
    /// </summary>
    [CreateAssetMenu(fileName = "NewEnemyAIProfile", menuName = "Project Timeline/Enemy AI Profile")]
    public class EnemyAIProfileSO : ScriptableObject
    {
        [Tooltip("Ordered rules evaluated during combat setup. The first rule to pass all conditions runs.")]
        public List<AIRule> rules = new List<AIRule>();

        [Tooltip("Fallback card pool if no rules match their conditions.")]
        public List<CardDataBlueprint> fallbackCardPool = new List<CardDataBlueprint>();

        [Header("Boss Phases")]
        [Tooltip("Name shown for the base phase (before any phase below is entered).")]
        public string basePhaseName = "Phase 1";

        [Tooltip("Ordered from highest to lowest HP threshold. Rules/fallback above are the base phase.")]
        public List<BossPhase> phases = new List<BossPhase>();

        /// <summary>Rules for a phase index (-1 = base). Phases with no rules inherit from the phase before.</summary>
        public List<AIRule> GetRules(int phaseIndex)
        {
            for (int i = Mathf.Min(phaseIndex, phases.Count - 1); i >= 0; i--)
                if (phases[i] != null && phases[i].rules != null && phases[i].rules.Count > 0) return phases[i].rules;
            return rules;
        }

        public string GetPhaseName(int phaseIndex)
            => phaseIndex >= 0 && phaseIndex < phases.Count && phases[phaseIndex] != null ? phases[phaseIndex].phaseName : basePhaseName;

        /// <summary>Fallback pool for a phase index (-1 = base), inheriting like <see cref="GetRules"/>.</summary>
        public List<CardDataBlueprint> GetFallback(int phaseIndex)
        {
            for (int i = Mathf.Min(phaseIndex, phases.Count - 1); i >= 0; i--)
                if (phases[i] != null && phases[i].fallbackCardPool != null && phases[i].fallbackCardPool.Count > 0) return phases[i].fallbackCardPool;
            return fallbackCardPool;
        }

        private void OnValidate()
        {
            for (int i = 1; i < phases.Count; i++)
            {
                if (phases[i] != null && phases[i - 1] != null && phases[i].enterAtHpRatio > phases[i - 1].enterAtHpRatio)
                    Debug.LogWarning($"[{name}] Boss phases must be ordered from highest to lowest HP threshold ('{phases[i].phaseName}').", this);
            }

            foreach (var issue in FindRuleIssues()) Debug.LogWarning($"[{name}] {issue}", this);
        }

        /// <summary>Common setup mistakes: HP thresholds written as percent, rules that schedule nothing.</summary>
        public List<string> FindRuleIssues()
        {
            var issues = new List<string>();
            CheckRules(rules, basePhaseName, issues);
            foreach (var phase in phases) if (phase != null) CheckRules(phase.rules, phase.phaseName, issues);
            return issues;
        }

        private static void CheckRules(List<AIRule> list, string phaseName, List<string> issues)
        {
            if (list == null) return;
            foreach (var rule in list)
            {
                if (rule == null) continue;
                string label = $"Phase '{phaseName}' rule '{rule.ruleName}'";
                var type = rule.condition != null ? rule.condition.type : AICondition.ConditionType.Always;
                bool isHpRatio = type == AICondition.ConditionType.SelfHPLessThanOrEqual || type == AICondition.ConditionType.PlayerHPLessThanOrEqual;
                if (isHpRatio && rule.condition.thresholdValue > 1f)
                    issues.Add($"{label}: HP threshold {rule.condition.thresholdValue} is a ratio (0-1), e.g. 0.3 = 30%.");
                if (rule.decisions == null || rule.decisions.Count == 0)
                    issues.Add($"{label}: no decisions - when it matches the boss schedules nothing (fallback is not used).");
            }
        }
    }
}

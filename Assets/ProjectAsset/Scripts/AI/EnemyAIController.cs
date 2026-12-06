using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Controller managing enemy combat decisions and action scheduling.
    /// Analyzes the current game state to decide which actions the enemy should perform next turn.
    /// Uses modular ScriptableObject profiles to evaluate rules and run slot strategies.
    /// </summary>
    public class EnemyAIController : MonoBehaviour
    {
        [Header("AI Behavior Setup")]
        [SerializeField]
        [Tooltip("The ScriptableObject profile containing behavior rules for this enemy.")]
        private EnemyAIProfileSO aiProfile;

        [Header("Events")]
        [Tooltip("Raised with the phase name when the boss enters a new phase.")]
        public UnityEngine.Events.UnityEvent<string> OnPhaseEntered;

        private TimelineInspectorBridge timelineBridge;
        private TurnState turnState;
        private readonly BossPhaseTracker phaseTracker = new BossPhaseTracker();

        /// <summary>-1 = base behaviour, otherwise index into the profile's phases.</summary>
        public int CurrentPhaseIndex => phaseTracker.CurrentIndex;

        /// <summary>True when the profile defines at least one phase besides the base one.</summary>
        public bool HasPhases => aiProfile != null && aiProfile.phases != null && aiProfile.phases.Count > 0;

        /// <summary>Total phases including the base one.</summary>
        public int PhaseCount => HasPhases ? aiProfile.phases.Count + 1 : 1;

        /// <summary>1-based number of the current phase.</summary>
        public int CurrentPhaseNumber => phaseTracker.CurrentIndex + 2;

        public string CurrentPhaseName => aiProfile == null ? "" : aiProfile.GetPhaseName(phaseTracker.CurrentIndex);

        /// <summary>Raised after the boss enters a phase (C# side, for UI).</summary>
        public event Action PhaseChanged;

        [Inject]
        public void Construct(TimelineInspectorBridge timelineBridge, TurnState turnState)
        {
            this.timelineBridge = timelineBridge;
            this.turnState = turnState;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Public API
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Analyzes combat state and schedules telegraph intentions for the next turn.
        /// Evaluates a reactive decision tree configured via ScriptableObjects.
        /// </summary>
        public void CalculateNextTurnActions()
        {
            if (timelineBridge == null)
            {
                Debug.LogWarning("[EnemyAIController] Cannot calculate next turn actions: TimelineInspectorBridge is null.");
                return;
            }

            TimelineModel model = timelineBridge.Model;
            if (model == null)
            {
                Debug.LogWarning("[EnemyAIController] Cannot calculate next turn actions: TimelineModel is null.");
                return;
            }

            if (aiProfile == null)
            {
                Debug.LogWarning("[EnemyAIController] Cannot calculate next turn actions: EnemyAIProfileSO is null.");
                return;
            }

            // 1. Gather player actions from the turn being committed (before they are cleared)
            int lastPlayerAttacks = 0;
            int lastPlayerDefends = 0;
            if (model.playerActions != null)
            {
                foreach (var action in model.playerActions)
                {
                    if (action != null)
                    {
                        if (action.actionType == ActionType.Attack) lastPlayerAttacks++;
                        else if (action.actionType == ActionType.Defend) lastPlayerDefends++;
                    }
                }
            }

            // Clean up existing enemy actions in the bridge and simulation
            model.enemyActions.Clear();

            if (timelineBridge.initialTimelineActions != null)
            {
                timelineBridge.initialTimelineActions.RemoveAll(setup => 
                    setup == null ||
                    (setup.cardBlueprint != null && setup.cardBlueprint.actionBlueprint != null && setup.cardBlueprint.actionBlueprint.sourceId == CharacterID.Enemy) ||
                    (!string.IsNullOrEmpty(setup.runtimeInstanceId) && setup.runtimeInstanceId.StartsWith("enemy_ai_"))
                );
            }

            // Gather combatant baseline stats
            model.baselineCharacters.TryGetValue(CharacterID.Enemy, out CharacterData selfData);
            model.baselineCharacters.TryGetValue(CharacterID.Player, out CharacterData targetData);
            int currentTurn = turnState != null ? turnState.TurnNumber : 1;

            EnterReachedPhases(model, selfData);
            model.baselineCharacters.TryGetValue(CharacterID.Enemy, out selfData);
            model.hpFloors[CharacterID.Enemy] = selfData != null ? phaseTracker.NextBarrierHp(aiProfile, selfData.maxHp) : 0;

            Debug.Log($"[EnemyAIController] Evaluating behavior profile '{aiProfile.name}' (Turn: {currentTurn}, Self HP: {(selfData != null ? selfData.currentHp : 0)}, Player HP: {(targetData != null ? targetData.currentHp : 0)})");

            // 2. Evaluate Rule Tree sequentially
            bool ruleMatched = false;
            foreach (var rule in aiProfile.GetRules(phaseTracker.CurrentIndex))
            {
                if (rule == null) continue;

                if (EvaluateCondition(rule.condition, selfData, targetData, currentTurn, lastPlayerAttacks, lastPlayerDefends))
                {
                    Debug.Log($"[EnemyAIController] ★ Behavior rule matching: '{rule.ruleName}'");
                    ExecuteRuleDecisions(rule.decisions, model);
                    ruleMatched = true;
                    break;
                }
            }

            // 3. Fallback if no rules matched
            if (!ruleMatched)
            {
                Debug.Log("[EnemyAIController] ⚠️ No behavior rules matched. Scheduling default fallback actions.");
                ExecuteFallback(model);
            }

            timelineBridge.SyncAndRunSimulation();
        }

        /// <summary>
        /// Enters every boss phase whose HP threshold is reached and applies its entry buffs to the
        /// boss's start-of-turn stats (model + the bridge's baseline list, which feeds the next simulation).
        /// </summary>
        private void EnterReachedPhases(TimelineModel model, CharacterData boss)
        {
            var entered = phaseTracker.Advance(aiProfile, boss);
            if (entered.Count == 0) return;

            CharacterData persistent = FindBaselineEntry(CharacterID.Enemy);
            foreach (var phase in entered)
            {
                string buffs = phase.ApplyOnEnter(persistent ?? boss);
                Debug.Log($"[EnemyAIController] Boss enters '{phase.phaseName}'{(buffs.Length > 0 ? $" ({buffs})" : "")}");
                timelineBridge.Announce(CharacterID.Enemy, phase.phaseName);
                OnPhaseEntered?.Invoke(phase.phaseName);
            }
            PhaseChanged?.Invoke();

            if (persistent != null) model.baselineCharacters[CharacterID.Enemy] = persistent.Clone();
        }

        private CharacterData FindBaselineEntry(CharacterID id)
        {
            foreach (var c in timelineBridge.baselineCharacters)
            {
                if (c != null && Enum.TryParse(c.id, true, out CharacterID parsed) && parsed == id) return c;
            }
            return null;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  AI Decisions & Placement Resolvers
        // ─────────────────────────────────────────────────────────────────────

        private bool EvaluateCondition(AICondition cond, CharacterData self, CharacterData target, int currentTurn, int playerAttacks, int playerDefends)
        {
            if (cond == null) return true;

            switch (cond.type)
            {
                case AICondition.ConditionType.Always:
                    return true;

                case AICondition.ConditionType.SelfHPLessThanOrEqual:
                    if (self == null || self.maxHp <= 0) return false;
                    return ((float)self.currentHp / self.maxHp) <= cond.thresholdValue;

                case AICondition.ConditionType.PlayerHPLessThanOrEqual:
                    if (target == null || target.maxHp <= 0) return false;
                    return ((float)target.currentHp / target.maxHp) <= cond.thresholdValue;

                case AICondition.ConditionType.TurnNumberEqual:
                    return currentTurn == Mathf.RoundToInt(cond.thresholdValue);

                case AICondition.ConditionType.PlayerLastActionsPassive:
                    return playerAttacks == 0;

                case AICondition.ConditionType.PlayerLastActionsAggressive:
                    return playerAttacks >= Mathf.RoundToInt(cond.thresholdValue);

                case AICondition.ConditionType.SelfHasStatus:
                    if (self == null || self.statusEffects == null) return false;
                    return self.statusEffects.Exists(s => s.effectType == cond.statusToCheck && s.duration > 0);

                case AICondition.ConditionType.TargetHasStatus:
                    if (target == null || target.statusEffects == null) return false;
                    return target.statusEffects.Exists(s => s.effectType == cond.statusToCheck && s.duration > 0);

                default:
                    return true;
            }
        }

        private void ExecuteRuleDecisions(List<AIActionDecision> decisions, TimelineModel model)
        {
            HashSet<int> occupiedSlots = new HashSet<int>();

            foreach (var dec in decisions)
            {
                if (dec == null) continue;

                // Resolve card choice
                CardDataBlueprint chosenCard = dec.specificCard;
                if (chosenCard == null)
                {
                    chosenCard = GetRandomCardFromPool(dec.cardPool);
                }
                if (chosenCard == null || chosenCard.actionBlueprint == null) continue;

                // Resolve slot placement
                int slot = ResolveSlot(dec.slotStrategy, dec.fixedSlotIndex, model.playerActions, occupiedSlots);
                if (slot >= 0)
                {
                    occupiedSlots.Add(slot);
                    ScheduleAction(chosenCard, slot, model);
                }
            }
        }

        private void ExecuteFallback(TimelineModel model)
        {
            var fallbackPool = aiProfile.GetFallback(phaseTracker.CurrentIndex);
            if (fallbackPool == null || fallbackPool.Count == 0) return;

            HashSet<int> occupiedSlots = new HashSet<int>();
            // Schedule 2 fallback actions in random slots
            for (int i = 0; i < 2; i++)
            {
                CardDataBlueprint card = GetRandomCardFromPool(fallbackPool);
                if (card != null)
                {
                    int slot = ResolveSlot(AIActionDecision.SlotStrategy.RandomEmpty, 0, model.playerActions, occupiedSlots);
                    if (slot >= 0)
                    {
                        occupiedSlots.Add(slot);
                        ScheduleAction(card, slot, model);
                    }
                }
            }
        }

        private int ResolveSlot(AIActionDecision.SlotStrategy strategy, int fixedSlot, List<ActionNodeData> playerLastActions, HashSet<int> occupiedSlots)
        {
            switch (strategy)
            {
                case AIActionDecision.SlotStrategy.FixedSlot:
                    if (!occupiedSlots.Contains(fixedSlot))
                    {
                        return fixedSlot;
                    }
                    break; // Fallback to random empty if occupied

                case AIActionDecision.SlotStrategy.ClashPlayerAttack:
                    if (playerLastActions != null)
                    {
                        foreach (var act in playerLastActions)
                        {
                            if (act != null && act.actionType == ActionType.Attack && !occupiedSlots.Contains(act.startSlot))
                            {
                                return act.startSlot;
                            }
                        }
                    }
                    break; // Fallback to random empty if no player attack or slot occupied

                case AIActionDecision.SlotStrategy.CounterPlayerDefend:
                    if (playerLastActions != null)
                    {
                        foreach (var act in playerLastActions)
                        {
                            if (act != null && act.actionType == ActionType.Defend && !occupiedSlots.Contains(act.startSlot))
                            {
                                return act.startSlot;
                            }
                        }
                    }
                    break; // Fallback to random empty if no player defense or slot occupied
            }

            // Fallback: Pick any random empty slot
            List<int> freeSlots = new List<int>();
            for (int i = 0; i < TimelineModel.TIMELINE_SLOTS; i++)
            {
                if (!occupiedSlots.Contains(i))
                {
                    freeSlots.Add(i);
                }
            }

            if (freeSlots.Count > 0)
            {
                int index = UnityEngine.Random.Range(0, freeSlots.Count);
                return freeSlots[index];
            }

            return -1; // No slots left
        }

        private CardDataBlueprint GetRandomCardFromPool(List<CardDataBlueprint> pool)
        {
            if (pool == null || pool.Count == 0) return null;
            int index = UnityEngine.Random.Range(0, pool.Count);
            return pool[index];
        }

        private void ScheduleAction(CardDataBlueprint cardBlueprint, int slot, TimelineModel model)
        {
            if (cardBlueprint == null || cardBlueprint.actionBlueprint == null) return;

            // Deep copy/clone the action node directly from the provided card asset
            ActionNodeData node = cardBlueprint.actionBlueprint.Clone();

            // Inject the dynamic runtime properties into the cloned node
            node.id = $"enemy_ai_{node.actionType.ToString().ToLower()}_{slot}_{Guid.NewGuid().ToString().Substring(0, 8)}";
            node.startSlot = slot;
            node.effectiveSlot = slot;
            node.sourceId = CharacterID.Enemy;
            node.cardSpeed = cardBlueprint.cardSpeed; // Keep cardSpeed synchronized!

            // Push the fully prepped node into model.enemyActions
            model.enemyActions.Add(node);

            // Create TimelineActionSetup using the original card blueprint asset reference directly
            TimelineActionSetup setup = new TimelineActionSetup
            {
                cardBlueprint = cardBlueprint,
                startSlot = slot,
                runtimeInstanceId = node.id
            };

            // Add to timeline bridge list
            if (timelineBridge.initialTimelineActions == null)
            {
                timelineBridge.initialTimelineActions = new List<TimelineActionSetup>();
            }
            timelineBridge.initialTimelineActions.Add(setup);

            Debug.Log($"[EnemyAIController] Scheduled action {node.actionType} from Card Blueprint '{cardBlueprint.cardName}' on Slot {slot} (ID: {node.id})");
        }
    }
}

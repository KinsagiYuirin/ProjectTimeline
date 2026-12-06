using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Represents the core action types supported on the timeline model.
    /// </summary>
    public enum ActionType
    {
        Attack,
        Defend,
        Delay
    }

    public enum CharacterID
    {
        Player,
        Enemy
    }

    public enum DelayTargetMode
    {
        ByActionType,     // Original: Delays only the matching ActionType (e.g. Attack only)
        AllActionsInSlot   // New Option: Delays every action belonging to the target in that slot
    }

    public enum StatusEffectType
    {
        None,
        Poison,
        Burn,
        Weak,
        Vulnerable,
        Stun,
        Freeze
    }

    public enum CardType
    {
        Normal,
        Combo
    }

    public enum CardSpeed
    {
        Slow = -1,
        Normal = 0,
        Fast = 1,
        Instant = 2
    }

    /// <summary>
    /// Pure C# Model that implements the Instant Recalculation pattern.
    /// Evaluates the combat outcomes for timeline slots from 0 to upToSlot.
    /// </summary>
    public class TimelineModel
    {
        public const int TIMELINE_SLOTS = 5;

        // Rewards scheduled for the next turn. Recomputed from scratch on every SimulateUpTo,
        // so they always reflect the slots simulated so far (never accumulate across previews).
        public int bonusDrawNextTurn = 0;
        public int bonusEnergyNextTurn = 0;

        /// <summary>Per-character HP floor for this turn (boss phase barrier). Set by the enemy AI when it plans.</summary>
        public Dictionary<CharacterID, int> hpFloors = new Dictionary<CharacterID, int>();

        /// <summary>Slots where a phase barrier blocked damage in the last simulation (for feedback).</summary>
        public List<BarrierEvent> barrierEvents = new List<BarrierEvent>();

        public struct BarrierEvent
        {
            public int slot;
            public CharacterID target;
            public int prevented;
        }

        /// <summary>Called by damage effects when the HP floor absorbed damage.</summary>
        public void RecordBarrier(int slot, CharacterID target, int prevented, List<string> logs)
        {
            if (prevented <= 0) return;
            barrierEvents.Add(new BarrierEvent { slot = slot, target = target, prevented = prevented });
            logs?.Add($"     * [PHASE BARRIER] {GetName(target)} cannot drop below {simulatedCharacters[target].hpFloor} HP this turn ({prevented} dmg blocked).");
        }

        // Baseline (start-of-turn) snapshot of combatants
        public Dictionary<CharacterID, CharacterData> baselineCharacters = new Dictionary<CharacterID, CharacterData>();
        
        // Computed preview state at the playhead position
        public Dictionary<CharacterID, CharacterData> simulatedCharacters = new Dictionary<CharacterID, CharacterData>();

        // Lists of telegraphed actions and player played cards
        public List<ActionNodeData> enemyActions = new List<ActionNodeData>();
        public List<ActionNodeData> playerActions = new List<ActionNodeData>();

        // Cache of the actions representing their simulated state (e.g. final effective slot positions)
        public List<ActionNodeData> simulatedActions = new List<ActionNodeData>();

        // Execution history for UI/Console output
        public List<string> simulationLog = new List<string>();
        


        private class SimulatedNode
        {
            public ActionNodeData node;
            public int effectiveSlot;
            public bool processed;

            public SimulatedNode(ActionNodeData source)
            {
                node = source;
                effectiveSlot = source.startSlot;
                node.effectiveSlot = source.startSlot;
                processed = false;
            }
        }

        // Temporary reference to the active simulation nodes during simulation run
        private List<SimulatedNode> activeSimNodes;

        /// <summary>
        /// Simulates all actions slot-by-slot chronologically in a single frame.
        /// </summary>
        public void SimulateUpTo(int upToSlot)
        {
            // Clamp slot index to valid bounds
            upToSlot = Math.Min(TIMELINE_SLOTS - 1, Math.Max(0, upToSlot));

            // 1. Wipe simulated characters and restore to turn-start baseline clones
            simulatedCharacters.Clear();
            foreach (var kvp in baselineCharacters)
            {
                var sim = kvp.Value.Clone();
                sim.hpFloor = hpFloors.TryGetValue(kvp.Key, out int floor) ? floor : 0;
                simulatedCharacters[kvp.Key] = sim;
            }
            barrierEvents.Clear();

            bonusDrawNextTurn = 0;
            bonusEnergyNextTurn = 0;

            simulationLog.Clear();
            simulationLog.Add($"--- MVVM SIMULATION START (Scrub Slot {upToSlot}) ---");

            // 2. Queue all active actions for simulation
            List<SimulatedNode> simNodes = new List<SimulatedNode>();
            foreach (var act in enemyActions) simNodes.Add(new SimulatedNode(act.Clone()));
            foreach (var act in playerActions) simNodes.Add(new SimulatedNode(act.Clone()));

            activeSimNodes = simNodes;

            // Evaluate card rules (combo etc.) before chronological slot evaluation
            ProcessCardRules(simulationLog);

            // 3. Chronological slot evaluation loop
            for (int slot = 0; slot <= upToSlot; slot++)
            {
                simulationLog.Add($"[Slot {slot}] Processing actions...");

                // Tick Status Effects at start of slot for active characters
                foreach (var character in simulatedCharacters.Values)
                {
                    character.TickStatusEffects(simulationLog);
                }

                // FREEZE SHIFT PHASE
                // If a character has a "Freeze" status effect in this slot, it delays all their future actions by 1 slot
                foreach (var characterKvp in simulatedCharacters)
                {
                    var charId = characterKvp.Key;
                    var charData = characterKvp.Value;
                    var freeze = ShelvedMechanics.IsShelved(StatusEffectType.Freeze) ? null : charData.statusEffects.Find(s => s.effectType == StatusEffectType.Freeze);
                    if (freeze != null && freeze.duration > 0)
                    {
                        simulationLog.Add($"     * [FROZEN] {charData.name} is Frozen! Shifting all future actions by 1 slot.");
                        ApplyDelay(charId, charId, slot, 1, false, ActionType.Attack, DelayTargetMode.AllActionsInSlot, simulationLog);
                    }
                }

                // Process Phase: Delay (always resolve delays first to compute shifts correctly)
                ProcessPhase(slot, EffectPhase.Delay, simulationLog);

                // Check for conflicts: multiple exclusive actions on the same character at the same slot
                CheckSlotConflicts(slot, simulationLog);

                // Resolve Attack Clash (offsetting player and enemy damage values in the same slot)
                ResolveAttackClashes(slot, simulationLog);

                // Gather active actions in this slot that are not processed
                List<SimulatedNode> slotNodes = activeSimNodes.FindAll(n => 
                    !n.processed && n.effectiveSlot == slot
                );

                // Sort actions by Global Slot Priority (Speed descending, then Type order, then Player first)
                slotNodes.Sort((a, b) => {
                    // 1. Priority (Speed) - descending
                    int comparePriority = ((int)b.node.cardSpeed).CompareTo((int)a.node.cardSpeed);
                    if (comparePriority != 0) return comparePriority;

                    // 2. Type order (Delay < Defend < Attack < Utility) - ascending
                    int aOrder = GetPhaseOrder(a.node.actionType);
                    int bOrder = GetPhaseOrder(b.node.actionType);
                    int compareType = aOrder.CompareTo(bOrder);
                    if (compareType != 0) return compareType;

                    // 3. Source ID (Player < Enemy) - ascending
                    return a.node.sourceId.CompareTo(b.node.sourceId);
                });

                // Execute sorted actions one by one
                foreach (var nodeWrapper in slotNodes)
                {
                    var action = nodeWrapper.node;

                    // Check if the source character is Stunned or Frozen (skips action execution in this slot)
                    if (simulatedCharacters.TryGetValue(action.sourceId, out var srcData))
                    {
                        var stun = srcData.statusEffects.Find(s => s.effectType == StatusEffectType.Stun);
                        var freeze = ShelvedMechanics.IsShelved(StatusEffectType.Freeze) ? null : srcData.statusEffects.Find(s => s.effectType == StatusEffectType.Freeze);
                        if ((stun != null && stun.duration > 0) || (freeze != null && freeze.duration > 0))
                        {
                            string reason = stun != null ? "Stunned" : "Frozen";
                            simulationLog.Add($"     * [{reason.ToUpper()}] {srcData.name} is {reason}! Skipping action.");
                            nodeWrapper.processed = true;
                            continue;
                        }
                    }

                    // Execute all remaining effects of the card (excluding Delay which ran first)
                    if (action.effects != null)
                    {
                        foreach (var entry in action.effects)
                        {
                            if (entry?.effect == null || entry.effect.Phase == EffectPhase.Delay) continue;
                            ExecuteEntry(action, entry, slot, simulationLog);
                        }
                    }

                    nodeWrapper.processed = true;
                }
            }

            simulationLog.Add($"--- MVVM SIMULATION END ---");

            // 4. Cache final simulated action states for View/ViewModel queries
            simulatedActions.Clear();
            foreach (var simNode in simNodes)
            {
                simulatedActions.Add(simNode.node);
            }

            activeSimNodes = null; // Clean up active reference
        }

        private int GetPhaseOrder(ActionType type)
        {
            switch (type)
            {
                case ActionType.Delay: return 0;
                case ActionType.Defend: return 1;
                case ActionType.Attack: return 2;
                default: return 3;
            }
        }

        private void ProcessPhase(int slot, EffectPhase phase, List<string> logs)
        {
            if (activeSimNodes == null) return;

            // Find nodes executing in this slot that are not processed
            List<SimulatedNode> phaseNodes = activeSimNodes.FindAll(n => 
                !n.processed && n.effectiveSlot == slot
            );

            foreach (var nodeWrapper in phaseNodes)
            {
                var action = nodeWrapper.node;

                // Check if the source character is Stunned or Frozen (skips action execution in this slot)
                if (simulatedCharacters.TryGetValue(action.sourceId, out var srcData))
                {
                    var stun = srcData.statusEffects.Find(s => s.effectType == StatusEffectType.Stun);
                    var freeze = ShelvedMechanics.IsShelved(StatusEffectType.Freeze) ? null : srcData.statusEffects.Find(s => s.effectType == StatusEffectType.Freeze);
                    if ((stun != null && stun.duration > 0) || (freeze != null && freeze.duration > 0))
                    {
                        string reason = stun != null ? "Stunned" : "Frozen";
                        logs.Add($"     * [{reason.ToUpper()}] {srcData.name} is {reason}! Skipping action.");
                        nodeWrapper.processed = true; // Skip executing any other phase of this action
                        continue;
                    }
                }

                if (action.effects != null)
                {
                    // Execute all entries whose effect matches the phase
                    foreach (var entry in action.effects)
                    {
                        if (entry?.effect == null || entry.effect.Phase != phase) continue;
                        ExecuteEntry(action, entry, slot, logs);
                    }
                }
            }
        }

        /// <summary>Resolves an entry's targets and executes its effect once per target with the entry's value.</summary>
        private void ExecuteEntry(ActionNodeData action, EffectEntry entry, int slot, List<string> logs)
        {
            var targets = new List<CharacterID>(1);
            entry.ResolveTargets(action.sourceId, this, targets);
            foreach (var targetId in targets)
            {
                entry.effect.Execute(action.sourceId, targetId, entry.value, this, slot, action, logs);
            }
        }

        private void CheckSlotConflicts(int slot, List<string> logs)
        {
            if (activeSimNodes == null) return;

            List<SimulatedNode> slotActions = activeSimNodes.FindAll(n => !n.processed && n.effectiveSlot == slot);
            HashSet<CharacterID> exclusiveUsers = new HashSet<CharacterID>();
            HashSet<CharacterID> flaggedUsers = new HashSet<CharacterID>();
            foreach (var wrapper in slotActions)
            {
                if (wrapper.node.isExclusive)
                {
                    if (!exclusiveUsers.Add(wrapper.node.sourceId))
                    {
                        if (flaggedUsers.Add(wrapper.node.sourceId))
                        {
                            string sourceName = GetName(wrapper.node.sourceId);
                            logs.Add($"[Conflict Slot {slot}] {sourceName} cannot execute multiple exclusive actions!");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// API for modular effects to delay targets on the timeline.
        /// </summary>
        public void ApplyDelay(
            CharacterID sourceId, 
            CharacterID targetId, 
            int slot, 
            int value, 
            bool isTargetedDelay, 
            ActionType targetActionType, 
            DelayTargetMode delayTargetMode, 
            List<string> logs
        )
        {
            if (activeSimNodes == null) return;

            string src = GetName(sourceId);
            string tgt = GetName(targetId);

            if (isTargetedDelay)
            {
                logs.Add($"  -> [TARGETED DELAY] {src} targeted delay resolved at slot {slot} (Mode: {delayTargetMode}, targets CharacterID.{targetId}).");

                foreach (var other in activeSimNodes)
                {
                    if (!other.processed && 
                        other.effectiveSlot == slot && 
                        other.node.sourceId == targetId)
                    {
                        if (delayTargetMode == DelayTargetMode.ByActionType)
                        {
                            if (other.node.actionType == targetActionType)
                            {
                                ShiftAction(other, 1, logs);
                            }
                        }
                        else if (delayTargetMode == DelayTargetMode.AllActionsInSlot)
                        {
                            ShiftAction(other, 1, logs);
                        }
                    }
                }
            }
            else
            {
                logs.Add($"  -> [DELAY] {src} delays {tgt} by {value} slots.");

                foreach (var other in activeSimNodes)
                {
                    if (!other.processed && 
                        other.node.sourceId == targetId && 
                        other.effectiveSlot >= slot &&
                        other.effectiveSlot < TIMELINE_SLOTS)
                    {
                        ShiftAction(other, value, logs);
                    }
                }
            }
        }

        /// <summary>
        /// Moves an action later. Pushed past the last slot = cancelled (effectiveSlot == TIMELINE_SLOTS, never executes).
        /// </summary>
        private void ShiftAction(SimulatedNode other, int amount, List<string> logs)
        {
            if (amount <= 0) return;

            int oldSlot = other.effectiveSlot;
            other.effectiveSlot = Math.Min(TIMELINE_SLOTS, other.effectiveSlot + amount);
            other.node.effectiveSlot = other.effectiveSlot;

            if (other.effectiveSlot >= TIMELINE_SLOTS)
                logs.Add($"     * Action '{other.node.actionType}' ({GetName(other.node.sourceId)}) pushed off the timeline from Slot {oldSlot} -> CANCELLED");
            else
                logs.Add($"     * Action '{other.node.actionType}' shifted: Slot {oldSlot} -> Slot {other.effectiveSlot}");
        }

        private void ResolveAttackClashes(int slot, List<string> logs)
        {
            if (activeSimNodes == null) return;

            var slotNodes = activeSimNodes.FindAll(n => !n.processed && n.effectiveSlot == slot);
            
            var playerAttacks = slotNodes.FindAll(n => n.node.sourceId == CharacterID.Player && n.node.HasEffect<DamageEffect>());
            var enemyAttacks = slotNodes.FindAll(n => n.node.sourceId == CharacterID.Enemy && n.node.HasEffect<DamageEffect>());

            if (playerAttacks.Count > 0 && enemyAttacks.Count > 0)
            {
                // Weak/Vulnerable are applied BEFORE offsetting; the remainder is dealt as final damage
                int playerTotal = SumModifiedDamage(playerAttacks);
                int enemyTotal = SumModifiedDamage(enemyAttacks);
                foreach (var a in playerAttacks) a.node.damageIsFinal = true;
                foreach (var a in enemyAttacks) a.node.damageIsFinal = true;

                if (playerTotal == enemyTotal)
                {
                    SetRemainingDamage(playerAttacks, 0);
                    SetRemainingDamage(enemyAttacks, 0);
                    logs.Add($"⚔️ [CLASH] Player Attack ({playerTotal} dmg) meets Enemy Attack ({enemyTotal} dmg). Both offset completely!");
                }
                else if (playerTotal > enemyTotal)
                {
                    int remaining = playerTotal - enemyTotal;
                    SetRemainingDamage(enemyAttacks, 0);
                    SetRemainingDamage(playerAttacks, remaining);
                    logs.Add($"⚔️ [CLASH] Player Attack ({playerTotal} dmg) vs Enemy Attack ({enemyTotal} dmg). Player wins! Remaining dmg: {remaining}");
                }
                else
                {
                    int remaining = enemyTotal - playerTotal;
                    SetRemainingDamage(playerAttacks, 0);
                    SetRemainingDamage(enemyAttacks, remaining);
                    logs.Add($"⚔️ [CLASH] Enemy Attack ({enemyTotal} dmg) vs Player Attack ({playerTotal} dmg). Enemy wins! Remaining dmg: {remaining}");
                }
            }
        }

        /// <summary>Total damage of the given attacks after Weak (attacker) and Vulnerable (each resolved target).</summary>
        private int SumModifiedDamage(List<SimulatedNode> attacks)
        {
            int total = 0;
            var targets = new List<CharacterID>(1);
            foreach (var a in attacks)
            {
                simulatedCharacters.TryGetValue(a.node.sourceId, out var src);
                foreach (var entry in a.node.effects)
                {
                    if (entry == null || !(entry.effect is DamageEffect)) continue;
                    targets.Clear();
                    entry.ResolveTargets(a.node.sourceId, this, targets);
                    foreach (var t in targets)
                    {
                        simulatedCharacters.TryGetValue(t, out var tgt);
                        total += DamageRules.Modify(src, tgt, entry.value);
                    }
                }
            }
            return total;
        }

        /// <summary>Puts all remaining clash damage on the first Damage entry and zeroes every other Damage entry.</summary>
        private static void SetRemainingDamage(List<SimulatedNode> attacks, int remaining)
        {
            bool assigned = false;
            foreach (var a in attacks)
            {
                foreach (var entry in a.node.effects)
                {
                    if (entry == null || !(entry.effect is DamageEffect)) continue;
                    entry.value = assigned ? 0 : remaining;
                    assigned = true;
                }
            }
        }
        
        /// <summary>
        /// Evaluates each card's ConditionalRules before the slot loop:
        /// scales flagged entries by every met rule (in order), then appends the met rules' extra effects.
        /// Combo chains are counted per owner from start slots.
        /// </summary>
        private void ProcessCardRules(List<string> logs)
        {
            if (activeSimNodes == null) return;

            var startSlotsByOwner = new Dictionary<CharacterID, HashSet<int>>();
            foreach (var n in activeSimNodes)
            {
                if (!startSlotsByOwner.TryGetValue(n.node.sourceId, out var set))
                {
                    set = new HashSet<int>();
                    startSlotsByOwner[n.node.sourceId] = set;
                }
                set.Add(n.node.startSlot);
            }

            var metRules = new List<ConditionalRule>();
            foreach (var wrapper in activeSimNodes)
            {
                var node = wrapper.node;
                if (node.rules == null || node.rules.Count == 0) continue;

                var ctx = new ConditionContext
                {
                    comboChainIndex = ComboChain.GetIndex(node.startSlot, startSlotsByOwner[node.sourceId]),
                    sourceId = node.sourceId,
                    model = this
                };

                metRules.Clear();
                ConditionalRule.CollectMet(node.rules, ctx, metRules);

                if (metRules.Count == 0)
                {
                    logs.Add($"⚠️ [RULES UNMET] Card '{node.id}' (chain position {ctx.comboChainIndex}): no rule met.");
                    continue;
                }

                // node is a simulation clone with its own entry copies -> safe to mutate values
                int originalCount = node.effects.Count;
                for (int i = 0; i < originalCount; i++)
                {
                    var entry = node.effects[i];
                    if (entry == null || !entry.scaleWithRules) continue;
                    int oldValue = entry.value;
                    foreach (var rule in metRules) entry.value = rule.ScaleValue(entry.value);
                    if (entry.value != oldValue)
                        logs.Add($"✨ [RULE] '{node.id}' {entry.effect?.GetType().Name}: {oldValue} -> {entry.value}");
                }

                foreach (var rule in metRules)
                {
                    if (rule.extraEffects == null) continue;
                    foreach (var extra in rule.extraEffects)
                    {
                        if (extra != null) node.effects.Add(extra.Clone());
                    }
                }

                var names = new List<string>();
                foreach (var r in metRules) names.Add(r.condition.Describe());
                logs.Add($"✨ [RULES MET] Card '{node.id}' at chain position {ctx.comboChainIndex}: {string.Join(", ", names)}");
            }
        }

        private string GetName(CharacterID id)
        {
            if (baselineCharacters.TryGetValue(id, out var character))
            {
                return character.name;
            }
            return id.ToString();
        }
    }
}

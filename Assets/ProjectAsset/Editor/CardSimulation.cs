using System;
using System.Collections.Generic;
using ProjectTimeline.Timeline;
using UnityEngine;

namespace ProjectTimeline.EditorTools
{
    /// <summary>
    /// Single-card sandbox for the Card Library. Builds a throwaway TimelineModel around one card
    /// and runs the real SimulateUpTo, so results match the game.
    /// </summary>
    public static class CardSimulation
    {
        /// <summary>Statuses in the sandbox last the whole turn.</summary>
        private const int SandboxStatusDuration = 99;
        private const string CardId = "sim_card";

        [Serializable]
        public class FighterSetup
        {
            public int hp = 50;
            public int shield = 0;
            public bool weak;
            public bool vulnerable;
        }

        [Serializable]
        public class Settings
        {
            [Range(0, TimelineModel.TIMELINE_SLOTS - 1)] public int slot = 0;
            [Tooltip("This card is the Nth card in a row (1 = no chain). Empty filler cards are placed before it.")]
            [Range(1, TimelineModel.TIMELINE_SLOTS)] public int comboPosition = 1;
            [Tooltip("Damage the opposing side deals in the same slot (0 = no Clash).")]
            [Min(0)] public int opponentAttackSameSlot = 0;
            public FighterSetup owner = new FighterSetup();
            public FighterSetup opponent = new FighterSetup();
        }

        public struct EntryResult
        {
            public string label;      // e.g. "Damage → Opponent"
            public int baseValue;     // value on the card (extras: their own value)
            public int finalValue;    // after rules and clash
            public bool isExtra;      // added by a rule
        }

        public class Result
        {
            public int slot;
            public int comboPosition;
            public int baseCost;
            public int finalCost;
            public List<string> rulesMet = new List<string>();
            public List<EntryResult> entries = new List<EntryResult>();
            public CharacterData ownerBefore, ownerAfter, opponentBefore, opponentAfter;
            public bool cancelled;
            public string clash;
            public int bonusDraw;
            public int bonusEnergy;
            public List<string> log = new List<string>();

            public int DamageToOpponent => Math.Max(0, opponentBefore.currentHp - opponentAfter.currentHp)
                                         + Math.Max(0, opponentBefore.shield - opponentAfter.shield);
        }

        /// <summary>Card position is clamped so the chain fits: slot >= comboPosition - 1.</summary>
        public static int EffectiveSlot(Settings s) => Mathf.Clamp(Mathf.Max(s.slot, s.comboPosition - 1), 0, TimelineModel.TIMELINE_SLOTS - 1);

        public static int EffectiveComboPosition(Settings s) => Mathf.Clamp(s.comboPosition, 1, TimelineModel.TIMELINE_SLOTS);

        public static Result Run(CardDataBlueprint card, Settings s)
        {
            if (card == null || card.actionBlueprint == null) return null;
            s = s ?? new Settings();

            int comboPos = EffectiveComboPosition(s);
            int slot = EffectiveSlot(s);
            CharacterID owner = card.actionBlueprint.sourceId;
            CharacterID opponent = TargetRule.OpponentOf(owner);

            var model = new TimelineModel();
            model.baselineCharacters[owner] = MakeFighter(owner, s.owner);
            model.baselineCharacters[opponent] = MakeFighter(opponent, s.opponent);

            // Empty filler cards before the card build the combo chain
            var ownerActions = new List<ActionNodeData>();
            for (int i = 1; i < comboPos; i++)
            {
                ownerActions.Add(new ActionNodeData
                {
                    id = $"sim_filler_{i}",
                    sourceId = owner,
                    startSlot = slot - i,
                    effectiveSlot = slot - i,
                    effects = new List<EffectEntry>(),
                    rules = new List<ConditionalRule>()
                });
            }

            var action = card.actionBlueprint.Clone();
            action.id = CardId;
            action.sourceId = owner;
            action.startSlot = action.effectiveSlot = slot;

            var opponentActions = new List<ActionNodeData>();
            if (s.opponentAttackSameSlot > 0)
            {
                opponentActions.Add(new ActionNodeData
                {
                    id = "sim_opponent_attack",
                    sourceId = opponent,
                    startSlot = slot,
                    effectiveSlot = slot,
                    effects = new List<EffectEntry> { new EffectEntry(new DamageEffect(), new OpponentTarget(), s.opponentAttackSameSlot, false) },
                    rules = new List<ConditionalRule>()
                });
            }

            foreach (var a in ownerActions) AddTo(model, a);
            AddTo(model, action);
            foreach (var a in opponentActions) AddTo(model, a);

            var result = new Result
            {
                slot = slot,
                comboPosition = comboPos,
                baseCost = card.energyCost,
                ownerBefore = model.baselineCharacters[owner].Clone(),
                opponentBefore = model.baselineCharacters[opponent].Clone()
            };

            // Cost uses the same chain logic as the game (presenter)
            result.finalCost = new CardTimelinePresenter().CalculateBlueprintRuntimeCost(card, slot, ownerActions, model);

            // Rules met
            var ctx = new ConditionContext { comboChainIndex = comboPos, sourceId = owner, model = model };
            var met = new List<ConditionalRule>();
            ConditionalRule.CollectMet(card.actionBlueprint.rules, ctx, met);
            foreach (var r in met) result.rulesMet.Add(CardLibraryUtil.DescribeRule(r));

            model.SimulateUpTo(TimelineModel.TIMELINE_SLOTS - 1);

            result.ownerAfter = model.simulatedCharacters[owner].Clone();
            result.opponentAfter = model.simulatedCharacters[opponent].Clone();
            result.bonusDraw = model.bonusDrawNextTurn;
            result.bonusEnergy = model.bonusEnergyNextTurn;
            result.log.AddRange(model.simulationLog);
            result.clash = model.simulationLog.Find(l => l.Contains("[CLASH]"));

            var simulated = model.simulatedActions.Find(a => a.id == CardId);
            result.cancelled = simulated != null && simulated.IsCancelled;

            int originalCount = card.actionBlueprint.effects != null ? card.actionBlueprint.effects.Count : 0;
            var finalEntries = simulated != null ? simulated.effects : new List<EffectEntry>();
            int extraIndex = 0;
            var extras = new List<EffectEntry>();
            foreach (var r in met)
                if (r.extraEffects != null) foreach (var e in r.extraEffects) if (e != null) extras.Add(e);

            for (int i = 0; i < finalEntries.Count; i++)
            {
                var fin = finalEntries[i];
                if (fin == null) continue;
                bool isExtra = i >= originalCount;
                int baseValue = isExtra
                    ? (extraIndex < extras.Count ? extras[extraIndex++].value : fin.value)
                    : card.actionBlueprint.effects[i]?.value ?? 0;

                result.entries.Add(new EntryResult
                {
                    label = $"{CardLibraryUtil.EffectName(fin.effect)} → {(fin.target != null ? fin.target.Describe() : "(no target)")}",
                    baseValue = baseValue,
                    finalValue = fin.value,
                    isExtra = isExtra
                });
            }

            return result;
        }

        /// <summary>The same scenario at every combo position (card placed at slot position-1).</summary>
        public static List<Result> RunAllComboPositions(CardDataBlueprint card, Settings s)
        {
            var list = new List<Result>();
            if (card == null) return list;
            for (int pos = 1; pos <= TimelineModel.TIMELINE_SLOTS; pos++)
            {
                var copy = Copy(s ?? new Settings());
                copy.comboPosition = pos;
                copy.slot = pos - 1;
                var r = Run(card, copy);
                if (r != null) list.Add(r);
            }
            return list;
        }

        private static Settings Copy(Settings s) => JsonUtility.FromJson<Settings>(JsonUtility.ToJson(s));

        private static CharacterData MakeFighter(CharacterID id, FighterSetup f)
        {
            f = f ?? new FighterSetup();
            int hp = Mathf.Max(1, f.hp);
            var c = new CharacterData(id.ToString(), id.ToString(), hp, hp, Mathf.Max(0, f.shield));
            if (f.weak) c.ApplyStatus(StatusEffectType.Weak, SandboxStatusDuration, 1);
            if (f.vulnerable) c.ApplyStatus(StatusEffectType.Vulnerable, SandboxStatusDuration, 1);
            return c;
        }

        private static void AddTo(TimelineModel model, ActionNodeData a)
        {
            if (a.sourceId == CharacterID.Player) model.playerActions.Add(a);
            else model.enemyActions.Add(a);
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using ProjectTimeline.Timeline;
using UnityEngine;

namespace ProjectTimeline.Tests
{
    /// <summary>
    /// Shared builders for EditMode tests. Creates characters, effects and actions in code
    /// (no SO assets) so data-structure changes only need updating here.
    /// </summary>
    public abstract class TestFixtureBase
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void DestroyCreatedObjects()
        {
            foreach (var obj in createdObjects)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            createdObjects.Clear();
        }

        protected T CreateSO<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            createdObjects.Add(so);
            return so;
        }

        protected static CharacterData MakeCharacter(CharacterID id, int hp = 50, int shield = 0)
        {
            return new CharacterData(id.ToString(), id.ToString(), hp, hp, shield);
        }

        protected static EffectEntry Entry(CombatEffect effect, int value, bool self = false, bool scaleWithRules = true)
        {
            return new EffectEntry(effect, self ? (TargetRule)new SelfTarget() : new OpponentTarget(), value, scaleWithRules);
        }

        private int actionCounter;

        protected ActionNodeData MakeAction(CharacterID source, int slot, params EffectEntry[] entries)
        {
            return new ActionNodeData
            {
                id = $"{source}_{slot}_{actionCounter++}",
                sourceId = source,
                startSlot = slot,
                effectiveSlot = slot,
                isExclusive = true,
                effects = new List<EffectEntry>(entries)
            };
        }

        protected ActionNodeData MakeAttack(CharacterID source, int slot, int damage)
            => MakeAction(source, slot, Entry(new DamageEffect(), damage));

        protected ActionNodeData MakeShield(CharacterID source, int slot, int amount)
            => MakeAction(source, slot, Entry(new ShieldEffect(), amount, self: true));

        protected ActionNodeData MakeHeal(CharacterID source, int slot, int amount)
            => MakeAction(source, slot, Entry(new HealEffect(), amount, self: true));

        protected ActionNodeData MakeDelay(CharacterID source, int slot, int slots)
            => MakeAction(source, slot, Entry(new DelayEffect { isTargetedDelay = false }, slots));

        /// <summary>Adds a combo rule (appends, so calling twice creates tiers).</summary>
        protected static ConditionalRule SetCombo(ActionNodeData action, int requiredCount, float multiplier, int bonus, int costDiscount = 0, params EffectEntry[] extraEffects)
        {
            var rule = new ConditionalRule
            {
                condition = new ComboCountCondition { requiredComboCount = requiredCount },
                valueMultiplier = multiplier,
                valueBonus = bonus,
                energyCostDiscount = costDiscount,
                extraEffects = new List<EffectEntry>(extraEffects)
            };
            if (action.rules == null) action.rules = new List<ConditionalRule>();
            action.rules.Add(rule);
            return rule;
        }

        protected static void AddStatus(TimelineModel model, CharacterID id, StatusEffectType type, int duration = 5)
        {
            model.baselineCharacters[id].ApplyStatus(type, duration, 1);
        }

        protected static TimelineModel MakeModel(int playerHp = 50, int enemyHp = 50)
        {
            var model = new TimelineModel();
            model.baselineCharacters[CharacterID.Player] = MakeCharacter(CharacterID.Player, playerHp);
            model.baselineCharacters[CharacterID.Enemy] = MakeCharacter(CharacterID.Enemy, enemyHp);
            return model;
        }

        protected static void AddAction(TimelineModel model, ActionNodeData action)
        {
            if (action.sourceId == CharacterID.Player) model.playerActions.Add(action);
            else model.enemyActions.Add(action);
        }
    }
}

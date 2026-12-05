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

        protected static CharacterID Opponent(CharacterID id)
        {
            return id == CharacterID.Player ? CharacterID.Enemy : CharacterID.Player;
        }

        private int actionCounter;

        protected ActionNodeData MakeAction(CharacterID source, CharacterID target, int slot, int value, params CombatEffect[] effects)
        {
            return new ActionNodeData
            {
                id = $"{source}_{slot}_{actionCounter++}",
                sourceId = source,
                targetId = target,
                startSlot = slot,
                effectiveSlot = slot,
                value = value,
                isExclusive = true,
                effects = new List<CombatEffect>(effects)
            };
        }

        protected ActionNodeData MakeAttack(CharacterID source, int slot, int damage)
            => MakeAction(source, Opponent(source), slot, damage, CreateSO<DamageEffect>());

        protected ActionNodeData MakeShield(CharacterID source, int slot, int amount)
            => MakeAction(source, source, slot, amount, CreateSO<ShieldEffect>());

        protected ActionNodeData MakeHeal(CharacterID source, int slot, int amount)
            => MakeAction(source, source, slot, amount, CreateSO<HealEffect>());

        protected ActionNodeData MakeDelay(CharacterID source, int slot, int slots)
        {
            var delay = CreateSO<DelayEffect>();
            delay.isTargetedDelay = false;
            return MakeAction(source, Opponent(source), slot, slots, delay);
        }

        protected ComboConditionEffect MakeComboCondition(int requiredCount, float multiplier, int bonus, params CombatEffect[] extraEffects)
        {
            var combo = CreateSO<ComboConditionEffect>();
            combo.requiredComboCount = requiredCount;
            combo.valueMultiplier = multiplier;
            combo.valueBonus = bonus;
            combo.extraEffects = new List<CombatEffect>(extraEffects);
            return combo;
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

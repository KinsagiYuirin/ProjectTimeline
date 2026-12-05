using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    /// <summary>
    /// Invariants of TimelineModel.SimulateUpTo that must hold regardless of game-design tuning.
    /// Avoids exact balance numbers and log text on purpose.
    /// </summary>
    public class TimelineModelInvariantTests : TestFixtureBase
    {
        private const int LastSlot = TimelineModel.TIMELINE_SLOTS - 1;

        /// Builds a timeline that touches most systems: combo, clash, delay, shield, status.
        private TimelineModel MakeBusyModel()
        {
            var model = MakeModel();
            model.baselineCharacters[CharacterID.Enemy].shield = 3;
            model.baselineCharacters[CharacterID.Enemy].ApplyStatus(StatusEffectType.Poison, 3, 1);

            AddAction(model, MakeDelay(CharacterID.Player, 0, 1));
            AddAction(model, MakeAttack(CharacterID.Player, 1, 6));
            var comboCard = MakeAction(CharacterID.Player, 2,
                Entry(new DamageEffect(), 4),
                Entry(new ShieldEffect(), 2, self: true, scaleWithCombo: false));
            SetCombo(comboCard, 2, 2f, 1, 1, Entry(new ShieldEffect(), 3, self: true));
            AddAction(model, comboCard);

            AddAction(model, MakeAttack(CharacterID.Enemy, 1, 5));   // clashes with player slot 1
            AddAction(model, MakeAttack(CharacterID.Enemy, 2, 7));   // gets delayed by player's delay
            AddAction(model, MakeShield(CharacterID.Enemy, 3, 4));
            return model;
        }

        private struct ActionSnapshot
        {
            public string id; public int value; public int startSlot; public int effectiveSlot; public int effectCount;
        }

        private static List<ActionSnapshot> Snapshot(IEnumerable<ActionNodeData> actions)
        {
            return actions.Select(a => new ActionSnapshot
            {
                id = a.id, value = a.effects.Sum(e => e?.value ?? 0), startSlot = a.startSlot,
                effectiveSlot = a.effectiveSlot, effectCount = a.effects.Count
            }).OrderBy(s => s.id).ToList();
        }

        [Test]
        public void EmptyTimeline_SimulatedCharactersMatchBaseline()
        {
            var model = MakeModel();

            model.SimulateUpTo(LastSlot);

            foreach (var kvp in model.baselineCharacters)
            {
                var sim = model.simulatedCharacters[kvp.Key];
                Assert.AreEqual(kvp.Value.currentHp, sim.currentHp);
                Assert.AreEqual(kvp.Value.shield, sim.shield);
            }
        }

        [TestCase(-1)]
        [TestCase(99)]
        public void OutOfRangeSlot_DoesNotThrow(int slot)
        {
            var model = MakeBusyModel();
            Assert.DoesNotThrow(() => model.SimulateUpTo(slot));
        }

        [Test]
        public void Simulate_DoesNotMutateBaselineCharacters()
        {
            var model = MakeBusyModel();
            var enemy = model.baselineCharacters[CharacterID.Enemy];
            var player = model.baselineCharacters[CharacterID.Player];
            int enemyHp = enemy.currentHp, enemyShield = enemy.shield, playerHp = player.currentHp;
            int poisonDuration = enemy.statusEffects[0].duration;

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(enemyHp, enemy.currentHp);
            Assert.AreEqual(enemyShield, enemy.shield);
            Assert.AreEqual(playerHp, player.currentHp);
            Assert.AreEqual(1, enemy.statusEffects.Count);
            Assert.AreEqual(poisonDuration, enemy.statusEffects[0].duration);
            Assert.AreNotSame(enemy, model.simulatedCharacters[CharacterID.Enemy]);
        }

        [Test]
        public void Simulate_DoesNotMutateScheduledActions()
        {
            var model = MakeBusyModel();
            var before = Snapshot(model.playerActions.Concat(model.enemyActions));

            model.SimulateUpTo(LastSlot);

            var after = Snapshot(model.playerActions.Concat(model.enemyActions));
            CollectionAssert.AreEqual(before.Select(s => (s.id, s.value, s.startSlot, s.effectiveSlot, s.effectCount)).ToList(),
                                      after.Select(s => (s.id, s.value, s.startSlot, s.effectiveSlot, s.effectCount)).ToList());
        }

        [Test]
        public void Simulate_CalledRepeatedly_ProducesSameResult()
        {
            var model = MakeBusyModel();

            model.SimulateUpTo(LastSlot);
            int playerHp = model.simulatedCharacters[CharacterID.Player].currentHp;
            int enemyHp = model.simulatedCharacters[CharacterID.Enemy].currentHp;
            int enemyShield = model.simulatedCharacters[CharacterID.Enemy].shield;
            var actions = Snapshot(model.simulatedActions);

            for (int i = 0; i < 3; i++)
            {
                model.SimulateUpTo(LastSlot);
                Assert.AreEqual(playerHp, model.simulatedCharacters[CharacterID.Player].currentHp, $"run {i + 2}");
                Assert.AreEqual(enemyHp, model.simulatedCharacters[CharacterID.Enemy].currentHp, $"run {i + 2}");
                Assert.AreEqual(enemyShield, model.simulatedCharacters[CharacterID.Enemy].shield, $"run {i + 2}");
                var again = Snapshot(model.simulatedActions);
                CollectionAssert.AreEqual(actions.Select(s => (s.id, s.value, s.effectiveSlot, s.effectCount)).ToList(),
                                          again.Select(s => (s.id, s.value, s.effectiveSlot, s.effectCount)).ToList(), $"run {i + 2}");
            }
        }

        [Test]
        public void Scrubbing_BackAndForth_MatchesFreshSimulation()
        {
            var scrubbed = MakeBusyModel();
            scrubbed.SimulateUpTo(LastSlot);
            scrubbed.SimulateUpTo(1);

            var fresh = MakeBusyModel();
            fresh.SimulateUpTo(1);

            Assert.AreEqual(fresh.simulatedCharacters[CharacterID.Enemy].currentHp, scrubbed.simulatedCharacters[CharacterID.Enemy].currentHp);
            Assert.AreEqual(fresh.simulatedCharacters[CharacterID.Player].currentHp, scrubbed.simulatedCharacters[CharacterID.Player].currentHp);
        }

        [Test]
        public void ActionsAfterPlayhead_AreNotExecuted()
        {
            var model = MakeModel();
            AddAction(model, MakeAttack(CharacterID.Player, 3, 10));

            model.SimulateUpTo(2);
            Assert.AreEqual(50, model.simulatedCharacters[CharacterID.Enemy].currentHp, "slot 3 must not run when playhead is at 2");

            model.SimulateUpTo(3);
            Assert.Less(model.simulatedCharacters[CharacterID.Enemy].currentHp, 50, "slot 3 must run when playhead reaches 3");
        }

        [Test]
        public void SimulatedActions_ContainsEveryScheduledAction()
        {
            var model = MakeBusyModel();

            model.SimulateUpTo(LastSlot);

            var scheduledIds = model.playerActions.Concat(model.enemyActions).Select(a => a.id).OrderBy(x => x);
            var simulatedIds = model.simulatedActions.Select(a => a.id).OrderBy(x => x);
            CollectionAssert.AreEqual(scheduledIds, simulatedIds);
        }

        [Test]
        public void ActionTargetingMissingCharacter_DoesNotThrow()
        {
            var model = new TimelineModel();
            model.baselineCharacters[CharacterID.Player] = MakeCharacter(CharacterID.Player);
            AddAction(model, MakeAttack(CharacterID.Player, 0, 5));
            AddAction(model, MakeHeal(CharacterID.Enemy, 1, 5));

            Assert.DoesNotThrow(() => model.SimulateUpTo(LastSlot));
        }

        [Test]
        public void NullEffectEntry_DoesNotThrow()
        {
            var model = MakeModel();
            var action = MakeAttack(CharacterID.Player, 0, 5);
            action.effects.Insert(0, null);                       // null element
            action.effects.Insert(0, new EffectEntry());          // entry with no effect picked yet
            action.effects.Add(new EffectEntry(new DamageEffect(), null, 3)); // entry with no target rule
            AddAction(model, action);

            Assert.DoesNotThrow(() => model.SimulateUpTo(LastSlot));
        }

        [Test]
        public void LethalDamage_HpNeverBelowZero()
        {
            var model = MakeModel();
            AddAction(model, MakeAttack(CharacterID.Player, 0, 999));
            AddAction(model, MakeAttack(CharacterID.Player, 1, 999));

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(0, model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        [Test]
        public void Heal_NeverExceedsMaxHp()
        {
            var model = MakeModel();
            model.baselineCharacters[CharacterID.Player].currentHp = 45;
            AddAction(model, MakeHeal(CharacterID.Player, 0, 20));

            model.SimulateUpTo(LastSlot);

            var player = model.simulatedCharacters[CharacterID.Player];
            Assert.AreEqual(player.maxHp, player.currentHp);
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    /// <summary>
    /// Rules decided for the per-entry effect model:
    /// each entry has its own value + target; combo scales only entries marked scaleWithRules;
    /// combo chain position is computed in one place (ComboChain) for both simulation and cost.
    /// </summary>
    public class EffectEntryTests : TestFixtureBase
    {
        private const int LastSlot = TimelineModel.TIMELINE_SLOTS - 1;

        [Test]
        public void Entries_UseTheirOwnValueAndTarget()
        {
            var model = MakeModel();
            AddAction(model, MakeAction(CharacterID.Player, 0,
                Entry(new DamageEffect(), 6),
                Entry(new ShieldEffect(), 3, self: true)));

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(44, model.simulatedCharacters[CharacterID.Enemy].currentHp, "damage hits the opponent with its own value");
            Assert.AreEqual(3, model.simulatedCharacters[CharacterID.Player].shield, "shield goes to self with its own value");
            Assert.AreEqual(0, model.simulatedCharacters[CharacterID.Enemy].shield, "opponent must not receive the shield");
        }

        [Test]
        public void TargetRules_AreRelativeToSource()
        {
            var results = new List<CharacterID>();
            new OpponentTarget().Resolve(CharacterID.Enemy, null, results);
            new SelfTarget().Resolve(CharacterID.Enemy, null, results);
            CollectionAssert.AreEqual(new[] { CharacterID.Player, CharacterID.Enemy }, results);
        }

        [Test]
        public void Combo_ScalesOnlyEntriesMarkedScaleWithCombo()
        {
            var model = MakeModel();
            AddAction(model, MakeAttack(CharacterID.Player, 0, 1));
            var comboCard = MakeAction(CharacterID.Player, 1,
                Entry(new DamageEffect(), 4, scaleWithRules: true),
                Entry(new ShieldEffect(), 3, self: true, scaleWithRules: false));
            SetCombo(comboCard, 2, 2f, 0);
            AddAction(model, comboCard);

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(50 - 1 - 8, model.simulatedCharacters[CharacterID.Enemy].currentHp, "damage entry scaled x2");
            Assert.AreEqual(3, model.simulatedCharacters[CharacterID.Player].shield, "shield entry not scaled");
        }

        [Test]
        public void Combo_NotMet_LeavesValuesUnchanged()
        {
            var model = MakeModel();
            var comboCard = MakeAttack(CharacterID.Player, 0, 4);
            SetCombo(comboCard, 2, 3f, 5);
            AddAction(model, comboCard);

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(46, model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        [Test]
        public void Combo_ExtraEffects_UseOwnValueAndTarget_AndAreNotScaled()
        {
            var model = MakeModel();
            AddAction(model, MakeAttack(CharacterID.Player, 0, 1));
            var comboCard = MakeAttack(CharacterID.Player, 1, 2);
            SetCombo(comboCard, 2, 10f, 0, 0, Entry(new ShieldEffect(), 4, self: true));
            AddAction(model, comboCard);

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(4, model.simulatedCharacters[CharacterID.Player].shield);
        }

        [TestCase(0, new int[0], 1)]
        [TestCase(3, new[] { 0, 1, 2 }, 4)]
        [TestCase(3, new[] { 0, 2 }, 2)]
        [TestCase(2, new[] { 0, 2, 3 }, 1)]
        public void ComboChain_CountsConsecutivePrecedingSlots(int slot, int[] occupied, int expected)
        {
            Assert.AreEqual(expected, ComboChain.GetIndex(slot, new HashSet<int>(occupied)));
        }

        [Test]
        public void CostDiscount_UsesSameChainAsSimulation()
        {
            var presenter = new CardTimelinePresenter();
            var blueprint = CreateSO<CardDataBlueprint>();
            blueprint.energyCost = 2;
            blueprint.actionBlueprint = MakeAttack(CharacterID.Player, 0, 5);
            SetCombo(blueprint.actionBlueprint, 3, 1f, 0, costDiscount: 1);

            var placed = new List<ActionNodeData> { MakeAttack(CharacterID.Player, 0, 1), MakeAttack(CharacterID.Player, 1, 1) };

            Assert.AreEqual(1, presenter.CalculateBlueprintRuntimeCost(blueprint, 2, placed), "3rd in chain -> discounted");
            Assert.AreEqual(2, presenter.CalculateBlueprintRuntimeCost(blueprint, 3, placed), "gap breaks chain -> full cost");
            Assert.AreEqual(ComboChain.GetIndex(2, placed), 3);
        }

        [Test]
        public void Clone_HasIndependentEntryValues()
        {
            var original = MakeAction(CharacterID.Player, 0, Entry(new DamageEffect(), 5));
            var clone = original.Clone();
            clone.effects[0].value = 99;
            Assert.AreEqual(5, original.effects[0].value);
        }
    }
}

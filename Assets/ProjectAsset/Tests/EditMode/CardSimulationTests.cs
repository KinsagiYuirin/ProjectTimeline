using NUnit.Framework;
using ProjectTimeline.EditorTools;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    public class CardSimulationTests : TestFixtureBase
    {
        private CardDataBlueprint FinishCombo()
        {
            var c = CreateSO<CardDataBlueprint>();
            c.cardName = "Finish";
            c.energyCost = 3;
            c.actionBlueprint = MakeAttack(CharacterID.Player, 0, 6);
            SetCombo(c.actionBlueprint, 4, 2f, 0, costDiscount: 2, Entry(new ShieldEffect(), 3, self: true));
            return c;
        }

        [Test]
        public void ComboMet_ScalesDamage_DiscountsCost_AddsExtra()
        {
            var r = CardSimulation.Run(FinishCombo(), new CardSimulation.Settings { comboPosition = 4 });

            Assert.AreEqual(3, r.slot, "slot clamped so the chain fits");
            Assert.AreEqual(1, r.finalCost);
            Assert.AreEqual(1, r.rulesMet.Count);
            Assert.AreEqual(12, r.entries[0].finalValue);
            Assert.AreEqual(6, r.entries[0].baseValue);
            Assert.IsTrue(r.entries[1].isExtra);
            Assert.AreEqual(38, r.opponentAfter.currentHp);
            Assert.AreEqual(3, r.ownerAfter.shield);
        }

        [Test]
        public void ComboNotMet_KeepsBaseValues()
        {
            var r = CardSimulation.Run(FinishCombo(), new CardSimulation.Settings { comboPosition = 2 });

            Assert.AreEqual(3, r.finalCost);
            Assert.IsEmpty(r.rulesMet);
            Assert.AreEqual(1, r.entries.Count);
            Assert.AreEqual(44, r.opponentAfter.currentHp);
        }

        [Test]
        public void Clash_AndStatuses_AreApplied()
        {
            var s = new CardSimulation.Settings { comboPosition = 4, opponentAttackSameSlot = 10 };
            s.opponent.vulnerable = true;               // 12 x1.5 = 18 vs 10 -> 8
            var r = CardSimulation.Run(FinishCombo(), s);

            Assert.IsNotNull(r.clash);
            Assert.AreEqual(50 - 8, r.opponentAfter.currentHp);
            Assert.AreEqual(50, r.ownerAfter.currentHp);
        }

        [Test]
        public void EnemyCard_TargetsPlayer()
        {
            var c = CreateSO<CardDataBlueprint>();
            c.actionBlueprint = MakeAttack(CharacterID.Enemy, 0, 7);
            var r = CardSimulation.Run(c, new CardSimulation.Settings());

            Assert.AreEqual(43, r.opponentAfter.currentHp);
            Assert.AreEqual("Player", r.opponentAfter.id);
        }

        [Test]
        public void ComboTable_HasEveryPosition_AndDoesNotTouchCard()
        {
            var card = FinishCombo();
            var table = CardSimulation.RunAllComboPositions(card, new CardSimulation.Settings());

            Assert.AreEqual(TimelineModel.TIMELINE_SLOTS, table.Count);
            Assert.AreEqual(6, table[2].DamageToOpponent);
            Assert.AreEqual(12, table[3].DamageToOpponent);
            Assert.AreEqual(6, card.actionBlueprint.effects[0].value, "card asset unchanged");
            Assert.AreEqual(1, card.actionBlueprint.effects.Count);
        }
    }
}

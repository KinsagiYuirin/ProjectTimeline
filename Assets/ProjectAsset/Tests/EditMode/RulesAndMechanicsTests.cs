using System.Collections.Generic;
using NUnit.Framework;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    /// <summary>
    /// Rules decided by the designer:
    /// - Card rules: several per card, all met rules apply in order, stopIfMet makes tiers exclusive.
    /// - Delay past the last slot cancels the action.
    /// - Clash offsets damage AFTER Weak/Vulnerable; the remainder is dealt without re-applying them.
    /// - Energy Refund / Draw are next-turn rewards and must not accumulate across re-simulations.
    /// </summary>
    public class RulesAndMechanicsTests : TestFixtureBase
    {
        private const int LastSlot = TimelineModel.TIMELINE_SLOTS - 1;

        // ── Conditional rules ───────────────────────────────────────────

        private TimelineModel ChainOf(int count, ActionNodeData last)
        {
            var model = MakeModel(enemyHp: 200);
            for (int s = 0; s < count - 1; s++) AddAction(model, MakeAttack(CharacterID.Player, s, 0));
            last.startSlot = last.effectiveSlot = count - 1;
            AddAction(model, last);
            return model;
        }

        [Test]
        public void Rules_AllMetRulesStack_InOrder()
        {
            var card = MakeAttack(CharacterID.Player, 0, 10);
            SetCombo(card, 2, 2f, 0);   // x2
            SetCombo(card, 3, 1f, 5);   // +5
            var model = ChainOf(3, card);

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(200 - 25, model.simulatedCharacters[CharacterID.Enemy].currentHp, "(10 x2) +5");
        }

        [Test]
        public void Rules_StopIfMet_MakesTiersExclusive()
        {
            var card = MakeAttack(CharacterID.Player, 0, 10);
            SetCombo(card, 4, 3f, 0).stopIfMet = true;  // tier 2 (checked first)
            SetCombo(card, 2, 2f, 0).stopIfMet = true;  // tier 1

            var atTier1 = ChainOf(2, card.Clone());
            atTier1.SimulateUpTo(LastSlot);
            Assert.AreEqual(200 - 20, atTier1.simulatedCharacters[CharacterID.Enemy].currentHp);

            var atTier2 = ChainOf(4, card.Clone());
            atTier2.SimulateUpTo(LastSlot);
            Assert.AreEqual(200 - 30, atTier2.simulatedCharacters[CharacterID.Enemy].currentHp, "only x3, not x3*x2");
        }

        [Test]
        public void Rules_CostDiscounts_StackLikeValues()
        {
            var presenter = new CardTimelinePresenter();
            var blueprint = CreateSO<CardDataBlueprint>();
            blueprint.energyCost = 3;
            blueprint.actionBlueprint = MakeAttack(CharacterID.Player, 0, 1);
            SetCombo(blueprint.actionBlueprint, 2, 1f, 0, costDiscount: 1);
            SetCombo(blueprint.actionBlueprint, 3, 1f, 0, costDiscount: 5);

            var placed = new List<ActionNodeData> { MakeAttack(CharacterID.Player, 0, 1), MakeAttack(CharacterID.Player, 1, 1) };

            Assert.AreEqual(2, presenter.CalculateBlueprintRuntimeCost(blueprint, 1, placed), "chain 2 -> -1");
            Assert.AreEqual(0, presenter.CalculateBlueprintRuntimeCost(blueprint, 2, placed), "chain 3 -> -1 -5, floored at 0");
        }

        [Test]
        public void Rules_ConditionlessRule_IsIgnored()
        {
            var card = MakeAttack(CharacterID.Player, 0, 10);
            SetCombo(card, 1, 5f, 0).condition = null;
            var model = MakeModel();
            AddAction(model, card);

            Assert.DoesNotThrow(() => model.SimulateUpTo(LastSlot));
            Assert.AreEqual(40, model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        [Test]
        public void Combo_IsCountedPerOwner()
        {
            var model = MakeModel();
            AddAction(model, MakeAttack(CharacterID.Enemy, 0, 0));
            var card = MakeAttack(CharacterID.Player, 1, 10);
            SetCombo(card, 2, 2f, 0);
            AddAction(model, card);

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(40, model.simulatedCharacters[CharacterID.Enemy].currentHp, "enemy card must not extend the player's chain");
        }

        // ── Delay past last slot ────────────────────────────────────────

        [Test]
        public void Delay_PastLastSlot_CancelsAction()
        {
            var model = MakeModel();
            AddAction(model, MakeDelay(CharacterID.Player, LastSlot, 1));
            var enemyHit = MakeAttack(CharacterID.Enemy, LastSlot, 9);
            AddAction(model, enemyHit);

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(50, model.simulatedCharacters[CharacterID.Player].currentHp);
            var sim = model.simulatedActions.Find(a => a.id == enemyHit.id);
            Assert.IsTrue(sim.IsCancelled);
        }

        [Test]
        public void TargetedDelay_PastLastSlot_CancelsAction()
        {
            var model = MakeModel();
            AddAction(model, MakeAction(CharacterID.Player, LastSlot,
                Entry(new DelayEffect { isTargetedDelay = true, delayTargetMode = DelayTargetMode.AllActionsInSlot }, 1)));
            AddAction(model, MakeAttack(CharacterID.Enemy, LastSlot, 9));

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(50, model.simulatedCharacters[CharacterID.Player].currentHp);
        }

        [Test]
        public void Delay_WithinTimeline_StillShifts()
        {
            var model = MakeModel();
            AddAction(model, MakeDelay(CharacterID.Player, 1, 2));
            var enemyHit = MakeAttack(CharacterID.Enemy, 2, 9);
            AddAction(model, enemyHit);

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(4, model.simulatedActions.Find(a => a.id == enemyHit.id).effectiveSlot);
            Assert.AreEqual(41, model.simulatedCharacters[CharacterID.Player].currentHp);
        }

        // ── Clash after Weak / Vulnerable ───────────────────────────────

        [Test]
        public void Clash_UsesWeakenedDamage()
        {
            var model = MakeModel();
            AddStatus(model, CharacterID.Player, StatusEffectType.Weak);
            AddAction(model, MakeAttack(CharacterID.Player, 0, 12)); // 12 * 0.75 = 9
            AddAction(model, MakeAttack(CharacterID.Enemy, 0, 10));

            model.SimulateUpTo(0);

            Assert.AreEqual(50 - 1, model.simulatedCharacters[CharacterID.Player].currentHp, "enemy wins 10 vs 9 -> 1");
            Assert.AreEqual(50, model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        [Test]
        public void Clash_UsesVulnerable_AndRemainderIsNotModifiedAgain()
        {
            var model = MakeModel();
            AddStatus(model, CharacterID.Enemy, StatusEffectType.Vulnerable);
            AddAction(model, MakeAttack(CharacterID.Player, 0, 10)); // 10 * 1.5 = 15 into a vulnerable enemy
            AddAction(model, MakeAttack(CharacterID.Enemy, 0, 11));

            model.SimulateUpTo(0);

            Assert.AreEqual(50 - 4, model.simulatedCharacters[CharacterID.Enemy].currentHp, "15 - 11 = 4, not 4 x1.5");
            Assert.AreEqual(50, model.simulatedCharacters[CharacterID.Player].currentHp);
        }

        [Test]
        public void NoClash_StillAppliesWeakAndVulnerable()
        {
            var model = MakeModel();
            AddStatus(model, CharacterID.Player, StatusEffectType.Weak);
            AddStatus(model, CharacterID.Enemy, StatusEffectType.Vulnerable);
            AddAction(model, MakeAttack(CharacterID.Player, 0, 8)); // 8 -> 6 -> 9

            model.SimulateUpTo(0);

            Assert.AreEqual(41, model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        // ── Next-turn rewards ───────────────────────────────────────────

        [Test]
        public void EnergyRefund_SchedulesBonusEnergy_ForPlayerOnly()
        {
            var model = MakeModel();
            AddAction(model, MakeAction(CharacterID.Player, 0, Entry(new EnergyRefundEffect(), 2, self: true)));
            AddAction(model, MakeAction(CharacterID.Enemy, 1, Entry(new EnergyRefundEffect(), 5, self: true)));

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(2, model.bonusEnergyNextTurn);
        }

        [Test]
        public void NextTurnRewards_DoNotAccumulateAcrossSimulations()
        {
            var model = MakeModel();
            AddAction(model, MakeAction(CharacterID.Player, 0,
                Entry(new EnergyRefundEffect(), 1, self: true),
                Entry(new DrawCardEffect(), 2, self: true)));

            for (int slot = 0; slot <= LastSlot; slot++) model.SimulateUpTo(slot);
            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(1, model.bonusEnergyNextTurn);
            Assert.AreEqual(2, model.bonusDrawNextTurn);
        }

        [Test]
        public void Presenter_BonusEnergy_SurvivesCostRecalculation_AndClearsOnReset()
        {
            var presenter = new CardTimelinePresenter(new CardCollectionModel(), 3);
            presenter.GrantBonusEnergy(2);
            Assert.AreEqual(5, presenter.CurrentEnergy);

            var timeline = new TimelineModel();
            var played = MakeAttack(CharacterID.Player, 0, 1);
            played.energyCost = 1;
            timeline.playerActions.Add(played);
            presenter.SyncEnergyState(timeline);
            Assert.AreEqual(4, presenter.CurrentEnergy, "3 + 2 bonus - 1");

            presenter.ResetEnergy();
            Assert.AreEqual(3, presenter.CurrentEnergy);
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    public class BossPhaseAndConditionTests : TestFixtureBase
    {
        private const int LastSlot = TimelineModel.TIMELINE_SLOTS - 1;

        // ── Boss phases ─────────────────────────────────────────────────

        private EnemyAIProfileSO Profile(params BossPhase[] phases)
        {
            var p = CreateSO<EnemyAIProfileSO>();
            p.rules = new List<AIRule> { new AIRule { ruleName = "base" } };
            p.phases = new List<BossPhase>(phases);
            return p;
        }

        private static CharacterData Boss(int hp, int max = 100) => new CharacterData("enemy", "Boss", max, hp, 0);

        [Test]
        public void Phase_EnteredAtThreshold_AndNeverReverts()
        {
            var profile = Profile(new BossPhase { phaseName = "P2", enterAtHpRatio = 0.5f });
            var tracker = new BossPhaseTracker();

            Assert.IsEmpty(tracker.Advance(profile, Boss(51)));
            Assert.AreEqual(-1, tracker.CurrentIndex);

            Assert.AreEqual("P2", tracker.Advance(profile, Boss(50))[0].phaseName);
            Assert.AreEqual(0, tracker.CurrentIndex);

            Assert.IsEmpty(tracker.Advance(profile, Boss(100)), "healing does not revert or re-enter");
            Assert.AreEqual(0, tracker.CurrentIndex);
        }

        [Test]
        public void Phase_BigHitSkipsIntoDeepestPhase_EnteringEachOnce()
        {
            var profile = Profile(
                new BossPhase { phaseName = "P2", enterAtHpRatio = 0.6f },
                new BossPhase { phaseName = "P3", enterAtHpRatio = 0.3f });
            var tracker = new BossPhaseTracker();

            var entered = tracker.Advance(profile, Boss(20));

            CollectionAssert.AreEqual(new[] { "P2", "P3" }, entered.ConvertAll(p => p.phaseName));
            Assert.AreEqual(1, tracker.CurrentIndex);
        }

        [Test]
        public void Phase_OnEnterBuffs_Apply_AndSkipShelvedStatus()
        {
            var weak = CreateSO<StatusEffectSO>(); weak.effectType = StatusEffectType.Vulnerable; weak.displayName = "Vuln";
            var freeze = CreateSO<StatusEffectSO>(); freeze.effectType = StatusEffectType.Freeze; freeze.displayName = "Freeze";
            var phase = new BossPhase
            {
                gainShield = 10, heal = 30,
                selfStatuses = new List<StatusGrant> { new StatusGrant { status = weak }, new StatusGrant { status = freeze } }
            };
            var boss = Boss(80);

            phase.ApplyOnEnter(boss);

            Assert.AreEqual(10, boss.shield);
            Assert.AreEqual(100, boss.currentHp, "heal capped at max");
            Assert.IsTrue(boss.statusEffects.Exists(s => s.effectType == StatusEffectType.Vulnerable));
            Assert.IsFalse(boss.statusEffects.Exists(s => s.effectType == StatusEffectType.Freeze));
        }

        [Test]
        public void Profile_RulesAndFallback_InheritFromEarlierPhases()
        {
            var p2Rules = new List<AIRule> { new AIRule { ruleName = "p2" } };
            var profile = Profile(
                new BossPhase { enterAtHpRatio = 0.6f, rules = p2Rules },
                new BossPhase { enterAtHpRatio = 0.3f });  // no rules -> inherits P2

            Assert.AreEqual("base", profile.GetRules(-1)[0].ruleName);
            Assert.AreSame(p2Rules, profile.GetRules(0));
            Assert.AreSame(p2Rules, profile.GetRules(1));
            Assert.AreSame(profile.fallbackCardPool, profile.GetFallback(1));
        }

        [Test]
        public void Barrier_IsNextBarrierPhaseThreshold_SkippingNonBarrierAndEntered()
        {
            var profile = Profile(
                new BossPhase { enterAtHpRatio = 0.6f, hpBarrier = false },
                new BossPhase { enterAtHpRatio = 0.3f },
                new BossPhase { enterAtHpRatio = 0.1f });
            var tracker = new BossPhaseTracker();

            Assert.AreEqual(30, tracker.NextBarrierHp(profile, 100), "0.6 has no barrier -> next is 0.3");
            tracker.Advance(profile, Boss(30));
            Assert.AreEqual(10, tracker.NextBarrierHp(profile, 100));
            tracker.Advance(profile, Boss(10));
            Assert.AreEqual(0, tracker.NextBarrierHp(profile, 100), "last phase entered -> boss can die");
        }

        [Test]
        public void Barrier_ThresholdHp_MatchesEntry()
        {
            var phase = new BossPhase { enterAtHpRatio = 0.3f };
            var profile = Profile(phase);
            int floor = phase.ThresholdHp(70);   // 21

            Assert.AreEqual(21, floor);
            Assert.AreEqual(1, new BossPhaseTracker().Advance(profile, Boss(floor, 70)).Count, "sitting on the barrier enters the phase next turn");
            Assert.AreEqual(1, new BossPhase { enterAtHpRatio = 0f }.ThresholdHp(70), "never 0 -> boss survives the barrier");
        }

        [Test]
        public void Barrier_BlocksLethalDamage_ForTheTurn_AndIsRecorded()
        {
            var model = MakeModel(enemyHp: 100);
            model.hpFloors[CharacterID.Enemy] = 50;
            AddAction(model, MakeAttack(CharacterID.Player, 1, 40));
            AddAction(model, MakeAttack(CharacterID.Player, 3, 40));

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(50, model.simulatedCharacters[CharacterID.Enemy].currentHp);
            Assert.AreEqual(1, model.barrierEvents.Count);
            Assert.AreEqual(3, model.barrierEvents[0].slot);
            Assert.AreEqual(30, model.barrierEvents[0].prevented);
            Assert.AreEqual(100, model.baselineCharacters[CharacterID.Enemy].currentHp, "baseline untouched");
        }

        [Test]
        public void Barrier_AppliesAfterClash_AndToPoison()
        {
            var model = MakeModel(enemyHp: 100);
            model.baselineCharacters[CharacterID.Enemy].currentHp = 55;
            model.hpFloors[CharacterID.Enemy] = 50;
            AddStatus(model, CharacterID.Enemy, StatusEffectType.Poison);  // 1/slot
            AddAction(model, MakeAttack(CharacterID.Player, 0, 30));
            AddAction(model, MakeAttack(CharacterID.Enemy, 0, 5));         // clash -> 25 gets through

            model.SimulateUpTo(LastSlot);

            Assert.AreEqual(50, model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        [Test]
        public void NoFloor_BossCanDie()
        {
            var model = MakeModel(enemyHp: 10);
            AddAction(model, MakeAttack(CharacterID.Player, 0, 99));
            model.SimulateUpTo(LastSlot);
            Assert.AreEqual(0, model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        [Test]
        public void RuleIssues_FlagPercentThreshold_AndEmptyDecisions()
        {
            var profile = Profile(new BossPhase
            {
                phaseName = "P2",
                rules = { new AIRule { ruleName = "bad", condition = new AICondition { type = AICondition.ConditionType.SelfHPLessThanOrEqual, thresholdValue = 30 } } }
            });

            var issues = profile.FindRuleIssues();

            Assert.That(issues, Has.Some.Contains("is a ratio"));
            Assert.That(issues, Has.Some.Contains("no decisions"));
        }

        [Test]
        public void PhaseNames_AndLabelFormat()
        {
            var profile = Profile(new BossPhase { phaseName = "Enraged", enterAtHpRatio = 0.5f });
            profile.basePhaseName = "Calm";

            Assert.AreEqual("Calm", profile.GetPhaseName(-1));
            Assert.AreEqual("Enraged", profile.GetPhaseName(0));
            Assert.AreEqual("Enraged (2/2)", BossPhaseLabel.Format("{2} ({0}/{1})", 2, 2, "Enraged"));
        }

        // ── Rule conditions ─────────────────────────────────────────────

        private TimelineModel ModelWithCard(CardCondition condition, out ActionNodeData card, int enemyHp = 50)
        {
            var model = MakeModel(enemyHp: 100);
            model.baselineCharacters[CharacterID.Enemy].currentHp = enemyHp;
            card = MakeAttack(CharacterID.Player, 0, 10);
            SetCombo(card, 1, 2f, 0).condition = condition;
            AddAction(model, card);
            return model;
        }

        [TestCase(50, 30, true)]
        [TestCase(50, 50, true)]
        [TestCase(50, 51, false)]
        public void HpPercent_AtMost(int percent, int enemyHp, bool met)
        {
            var model = ModelWithCard(new HpPercentCondition { subject = ConditionSubject.Opponent, comparison = Comparison.AtMost, percent = percent }, out _, enemyHp);
            model.SimulateUpTo(LastSlot);
            Assert.AreEqual(enemyHp - (met ? 20 : 10), model.simulatedCharacters[CharacterID.Enemy].currentHp);
        }

        [Test]
        public void Shield_AndStatus_ReadStartOfTurnState()
        {
            var model = MakeModel();
            model.baselineCharacters[CharacterID.Enemy].shield = 3;
            AddStatus(model, CharacterID.Player, StatusEffectType.Weak);

            var ctx = new ConditionContext { sourceId = CharacterID.Player, model = model };
            Assert.IsTrue(new ShieldCondition { subject = ConditionSubject.Opponent, comparison = Comparison.AtLeast, amount = 3 }.IsMet(ctx));
            Assert.IsFalse(new ShieldCondition { subject = ConditionSubject.Self, comparison = Comparison.AtLeast, amount = 1 }.IsMet(ctx));
            Assert.IsTrue(new StatusCondition { subject = ConditionSubject.Self, status = StatusEffectType.Weak }.IsMet(ctx));
            Assert.IsTrue(new StatusCondition { subject = ConditionSubject.Opponent, status = StatusEffectType.Weak, mustHave = false }.IsMet(ctx));
        }

        [Test]
        public void AllOf_RequiresEveryCondition()
        {
            var model = MakeModel();
            model.baselineCharacters[CharacterID.Enemy].currentHp = 20;
            var ctx = new ConditionContext { sourceId = CharacterID.Player, model = model, comboChainIndex = 2 };

            var both = new AllOfCondition { conditions = { new ComboCountCondition { requiredComboCount = 2 }, new HpPercentCondition { percent = 50 } } };
            var failing = new AllOfCondition { conditions = { new ComboCountCondition { requiredComboCount = 3 }, new HpPercentCondition { percent = 50 } } };

            Assert.IsTrue(both.IsMet(ctx));
            Assert.IsFalse(failing.IsMet(ctx));
            Assert.IsFalse(new AllOfCondition().IsMet(ctx), "empty = never");
            Assert.AreEqual("Combo >= 2 AND Opponent HP ≤ 50%", both.Describe());
        }

        [Test]
        public void EnemyCard_SubjectsAreRelativeToOwner()
        {
            var model = MakeModel();
            model.baselineCharacters[CharacterID.Player].currentHp = 10;
            var ctx = new ConditionContext { sourceId = CharacterID.Enemy, model = model };
            Assert.IsTrue(new HpPercentCondition { subject = ConditionSubject.Opponent, percent = 25 }.IsMet(ctx));
        }

        [Test]
        public void CostDiscount_UsesConditions_WhenModelGiven()
        {
            var model = MakeModel(enemyHp: 100);
            model.baselineCharacters[CharacterID.Enemy].currentHp = 30;
            var presenter = new CardTimelinePresenter();
            var blueprint = CreateSO<CardDataBlueprint>();
            blueprint.energyCost = 3;
            blueprint.actionBlueprint = MakeAttack(CharacterID.Player, 0, 5);
            SetCombo(blueprint.actionBlueprint, 1, 1f, 0, costDiscount: 2).condition = new HpPercentCondition { percent = 50 };

            Assert.AreEqual(1, presenter.CalculateBlueprintRuntimeCost(blueprint, 0, new List<ActionNodeData>(), model));
            Assert.AreEqual(3, presenter.CalculateBlueprintRuntimeCost(blueprint, 0, new List<ActionNodeData>(), null), "no model -> condition can't be read -> no discount");
        }
    }
}

using NUnit.Framework;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    public class ShelvedMechanicsTests : TestFixtureBase
    {
        [Test]
        public void Freeze_IsNotApplied_AndDoesNotShiftOrSkip()
        {
            var freeze = CreateSO<StatusEffectSO>();
            freeze.effectType = StatusEffectType.Freeze;
            freeze.displayName = "Freeze";

            var model = MakeModel();
            AddAction(model, MakeAction(CharacterID.Player, 0, Entry(new ApplyStatusEffect { status = freeze, duration = 3 }, 1)));
            var enemyHit = MakeAttack(CharacterID.Enemy, 1, 5);
            AddAction(model, enemyHit);

            model.SimulateUpTo(TimelineModel.TIMELINE_SLOTS - 1);

            Assert.IsFalse(model.simulatedCharacters[CharacterID.Enemy].statusEffects.Exists(s => s.effectType == StatusEffectType.Freeze));
            Assert.AreEqual(1, model.simulatedActions.Find(a => a.id == enemyHit.id).effectiveSlot);
            Assert.AreEqual(45, model.simulatedCharacters[CharacterID.Player].currentHp);
        }

        [Test]
        public void FreezeAlreadyOnCharacter_IsIgnored()
        {
            var model = MakeModel();
            AddStatus(model, CharacterID.Enemy, StatusEffectType.Freeze);
            AddAction(model, MakeAttack(CharacterID.Enemy, 0, 5));

            model.SimulateUpTo(TimelineModel.TIMELINE_SLOTS - 1);

            Assert.AreEqual(45, model.simulatedCharacters[CharacterID.Player].currentHp);
        }
    }
}

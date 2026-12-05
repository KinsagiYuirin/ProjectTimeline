using System.Collections.Generic;
using NUnit.Framework;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    public class CharacterDataTests : TestFixtureBase
    {
        [Test]
        public void Clone_IsDeepCopy()
        {
            var original = MakeCharacter(CharacterID.Enemy, 40, 5);
            original.ApplyStatus(StatusEffectType.Poison, 3, 2);

            var clone = original.Clone();
            clone.currentHp = 1;
            clone.shield = 0;
            clone.statusEffects[0].duration = 0;
            clone.statusEffects.Add(new StatusEffectInstance(StatusEffectType.Weak, 1, 1));

            Assert.AreEqual(40, original.currentHp);
            Assert.AreEqual(5, original.shield);
            Assert.AreEqual(1, original.statusEffects.Count);
            Assert.AreEqual(3, original.statusEffects[0].duration);
            Assert.AreNotSame(original.statusEffects[0], clone.statusEffects[0]);
        }

        [Test]
        public void TakeDamage_ShieldAbsorbsBeforeHp()
        {
            var c = MakeCharacter(CharacterID.Player, 50, 5);

            c.TakeDamage(3);
            Assert.AreEqual(50, c.currentHp, "damage below shield must not touch HP");
            Assert.AreEqual(2, c.shield);

            c.TakeDamage(5);
            Assert.AreEqual(0, c.shield);
            Assert.AreEqual(47, c.currentHp, "overflow beyond shield goes to HP");
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void TakeDamage_NonPositive_ChangesNothing(int amount)
        {
            var c = MakeCharacter(CharacterID.Player, 50, 5);
            c.TakeDamage(amount);
            Assert.AreEqual(50, c.currentHp);
            Assert.AreEqual(5, c.shield);
        }

        [Test]
        public void TakeDamage_HpNeverBelowZero()
        {
            var c = MakeCharacter(CharacterID.Player, 10);
            c.ApplyStatus(StatusEffectType.Vulnerable, 2, 1);
            c.TakeDamage(1000);
            Assert.AreEqual(0, c.currentHp);
        }

        [TestCase(0)]
        [TestCase(-3)]
        public void AddShield_NonPositive_Ignored(int amount)
        {
            var c = MakeCharacter(CharacterID.Player, 50, 2);
            c.AddShield(amount);
            Assert.AreEqual(2, c.shield);
        }

        [Test]
        public void ApplyStatus_SameTypeTwice_KeepsSingleEntry()
        {
            var c = MakeCharacter(CharacterID.Player);
            c.ApplyStatus(StatusEffectType.Weak, 1, 1);
            c.ApplyStatus(StatusEffectType.Weak, 3, 2);
            Assert.AreEqual(1, c.statusEffects.FindAll(s => s.effectType == StatusEffectType.Weak).Count);
        }

        [Test]
        public void ApplyStatus_None_IsIgnored()
        {
            var c = MakeCharacter(CharacterID.Player);
            c.ApplyStatus(StatusEffectType.None, 3, 1);
            Assert.AreEqual(0, c.statusEffects.Count);
        }

        [Test]
        public void TickStatusEffects_DecrementsAndRemovesExpired()
        {
            var c = MakeCharacter(CharacterID.Player);
            c.ApplyStatus(StatusEffectType.Weak, 1, 1);
            c.ApplyStatus(StatusEffectType.Vulnerable, 2, 1);

            c.TickStatusEffects(new List<string>());

            Assert.IsNull(c.statusEffects.Find(s => s.effectType == StatusEffectType.Weak), "duration 1 must expire after one tick");
            var vul = c.statusEffects.Find(s => s.effectType == StatusEffectType.Vulnerable);
            Assert.IsNotNull(vul);
            Assert.AreEqual(1, vul.duration);
        }

        [Test]
        public void TickStatusEffects_NeverLeavesNonPositiveDurations()
        {
            var c = MakeCharacter(CharacterID.Player);
            c.statusEffects.Add(new StatusEffectInstance(StatusEffectType.Poison, 0, 1));
            c.ApplyStatus(StatusEffectType.Burn, 1, 1);

            c.TickStatusEffects(new List<string>());

            Assert.IsTrue(c.statusEffects.TrueForAll(s => s.duration > 0));
        }
    }
}

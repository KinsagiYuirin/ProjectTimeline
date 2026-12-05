using System.Collections.Generic;
using NUnit.Framework;
using ProjectTimeline.EditorTools;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    public class CardLibraryUtilTests : TestFixtureBase
    {
        private CardDataBlueprint Card(string id, CharacterID owner, params EffectEntry[] effects)
        {
            var c = CreateSO<CardDataBlueprint>();
            c.cardId = id;
            c.cardName = "Card " + id;
            c.actionBlueprint = MakeAction(owner, 0, effects);
            return c;
        }

        [Test]
        public void NextId_IsPerOwner_AndIgnoresNonNumeric()
        {
            var cards = new List<CardDataBlueprint>
            {
                Card("3", CharacterID.Player), Card("12", CharacterID.Player), Card("abc", CharacterID.Player),
                Card("101", CharacterID.Enemy)
            };
            Assert.AreEqual(13, CardLibraryUtil.NextId(cards, CharacterID.Player));
            Assert.AreEqual(102, CardLibraryUtil.NextId(cards, CharacterID.Enemy));
            Assert.AreEqual(CardLibraryUtil.FirstEnemyId, CardLibraryUtil.NextId(new List<CardDataBlueprint>(), CharacterID.Enemy));
        }

        [Test]
        public void Summaries_AreReadable()
        {
            var c = Card("1", CharacterID.Player, Entry(new DamageEffect(), 6), Entry(new ShieldEffect(), 3, self: true));
            SetCombo(c.actionBlueprint, 4, 2f, 0, costDiscount: 2).stopIfMet = true;

            Assert.AreEqual("Damage 6 → Opponent, Shield 3 → Self", CardLibraryUtil.DescribeEffects(c));
            Assert.AreEqual("Combo≥4: x2, cost -2 ⏹", CardLibraryUtil.DescribeRules(c));
        }

        [Test]
        public void Validate_FlagsDuplicatesMissingPiecesAndShelvedEffects()
        {
            var a = Card("5", CharacterID.Player, Entry(new DamageEffect(), 0), new EffectEntry());
            var b = Card("5", CharacterID.Player, Entry(new DelayEffect(), 1));
            SetCombo(b.actionBlueprint, 2, 1f, 0).condition = null;
            var dups = CardLibraryUtil.FindDuplicateIds(new[] { a, b });

            var ia = CardLibraryUtil.Validate(a, dups);
            var ib = CardLibraryUtil.Validate(b, dups);

            Assert.That(ia, Has.Some.Contains("Duplicate card id"));
            Assert.That(ia, Has.Some.Contains("Damage value is 0"));
            Assert.That(ia, Has.Some.Contains("no effect type picked"));
            Assert.That(ib, Has.Some.Contains("shelved effect 'Delay'"));
            Assert.That(ib, Has.Some.Contains("Rule #1 has no condition"));
        }

        [Test]
        public void Validate_CleanCard_HasNoIssues()
        {
            var c = Card("7", CharacterID.Enemy, Entry(new DamageEffect(), 10));
            CollectionAssert.IsEmpty(CardLibraryUtil.Validate(c, new HashSet<string>()));
        }
    }
}

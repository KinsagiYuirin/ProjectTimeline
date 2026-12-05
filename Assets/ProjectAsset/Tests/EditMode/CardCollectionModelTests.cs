using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectTimeline.Timeline;

namespace ProjectTimeline.Tests
{
    public class CardCollectionModelTests : TestFixtureBase
    {
        private List<CardDataBlueprint> MakePool(int count)
        {
            var pool = new List<CardDataBlueprint>();
            for (int i = 0; i < count; i++)
            {
                var bp = CreateSO<CardDataBlueprint>();
                bp.cardId = $"card_{i}";
                pool.Add(bp);
            }
            return pool;
        }

        private static int Total(CardCollectionModel m) => m.Deck.Count + m.Hand.Count + m.DiscardPile.Count;

        private static IEnumerable<RuntimeCardInstance> All(CardCollectionModel m) => m.Deck.Concat(m.Hand).Concat(m.DiscardPile);

        [Test]
        public void InitializeDeck_PutsEveryCardInDeck()
        {
            var m = new CardCollectionModel();
            m.InitializeDeck(MakePool(8));
            Assert.AreEqual(8, m.Deck.Count);
            Assert.AreEqual(0, m.Hand.Count);
            Assert.AreEqual(0, m.DiscardPile.Count);
        }

        [Test]
        public void InitializeDeck_Null_LeavesAllPilesEmpty()
        {
            var m = new CardCollectionModel();
            m.InitializeDeck(MakePool(3));
            m.InitializeDeck(null);
            Assert.AreEqual(0, Total(m));
        }

        [Test]
        public void TotalCardCount_PreservedAcrossOperations()
        {
            const int n = 7;
            var m = new CardCollectionModel();
            m.InitializeDeck(MakePool(n));
            var ids = new HashSet<string>(All(m).Select(c => c.instanceId));

            m.DrawCards(3);                         Assert.AreEqual(n, Total(m), "after draw");
            m.MoveToDiscard(m.Hand[0]);             Assert.AreEqual(n, Total(m), "after play");
            m.DiscardHand();                        Assert.AreEqual(n, Total(m), "after discard hand");
            m.DrawCards(n + 3);                     Assert.AreEqual(n, Total(m), "after draw with recycle");
            m.DiscardHand();
            m.MoveToHand(m.DiscardPile[0]);         Assert.AreEqual(n, Total(m), "after recall");

            CollectionAssert.AreEquivalent(ids, All(m).Select(c => c.instanceId), "no card may be lost or duplicated");
        }

        [Test]
        public void DrawCards_MoreThanAvailable_DrawsEverythingWithoutThrowing()
        {
            var m = new CardCollectionModel();
            m.InitializeDeck(MakePool(4));
            Assert.DoesNotThrow(() => m.DrawCards(10));
            Assert.AreEqual(4, m.Hand.Count);
            Assert.AreEqual(0, m.Deck.Count);
        }

        [Test]
        public void DrawCards_EmptyDeck_RecyclesDiscardPile()
        {
            var m = new CardCollectionModel();
            m.InitializeDeck(MakePool(5));
            m.DrawCards(5);
            m.DiscardHand();
            Assert.AreEqual(0, m.Deck.Count);

            m.DrawCards(2);

            Assert.AreEqual(2, m.Hand.Count);
            Assert.AreEqual(3, m.Deck.Count);
            Assert.AreEqual(0, m.DiscardPile.Count);
        }

        [Test]
        public void MoveToHand_CardNotInDiscard_ReturnsFalseAndChangesNothing()
        {
            var m = new CardCollectionModel();
            m.InitializeDeck(MakePool(3));
            m.DrawCards(1);
            var inHand = m.Hand[0];

            Assert.IsFalse(m.MoveToHand(inHand));
            Assert.IsFalse(m.MoveToHand(null));
            Assert.AreEqual(1, m.Hand.Count);
            Assert.AreEqual(3, Total(m));
        }

        [Test]
        public void InstanceIds_AreUnique_EvenForSameBlueprint()
        {
            var bp = MakePool(1)[0];
            var m = new CardCollectionModel();
            m.InitializeDeck(new List<CardDataBlueprint> { bp, bp, bp, bp });

            var ids = m.Deck.Select(c => c.instanceId).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
        }
    }
}

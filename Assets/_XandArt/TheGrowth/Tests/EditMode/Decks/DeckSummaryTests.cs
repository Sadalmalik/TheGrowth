using NUnit.Framework;
using TheGrowth.EditorTools.Decks;
using TheGrowth.Model.Decks;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Graphs;
using UnityEditor;

namespace TheGrowth.Tests.EditMode.Decks
{
    // Итоги колоды: сумма строк и состояния локации. Поле CardTestKit: 10 клеток, a1 - PlayerSpawn, под карты - 9
    public sealed class DeckSummaryTests
    {
        private CardTestKit m_Kit;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
        }

        [TearDown]
        public void TearDown()
        {
            m_Kit.Dispose();
        }

        [Test]
        public void Count_ByKeepInDeck_SkipsRowsThatAreNotDealt()
        {
            var deck = m_Kit.Deck(
                new DeckEntry(m_Kit.Herb, 12),
                new DeckEntry(m_Kit.Monster, 6),
                new DeckEntry(m_Kit.Herb, 4, keepInDeck: true),
                new DeckEntry(null, 100),
                new DeckEntry(m_Kit.Plain, 0),
                new DeckEntry(m_Kit.Plain, -5, keepInDeck: true));

            Assert.AreEqual(18, DeckSummaryTool.CountCards(deck, keepInDeck: false));
            Assert.AreEqual(4, DeckSummaryTool.CountCards(deck, keepInDeck: true));
            Assert.AreEqual(12, DeckSummaryTool.CountCards(deck, keepInDeck: false, m_Kit.Herb));
        }

        [Test]
        public void Count_Huge_NoOverflow()
        {
            var deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb, int.MaxValue), new DeckEntry(m_Kit.Herb, int.MaxValue));

            Assert.AreEqual(2L * int.MaxValue, DeckSummaryTool.CountCards(deck, keepInDeck: false));
        }

        [Test]
        public void DescribeCount_OnFieldAndInDeck()
        {
            var deck = m_Kit.Deck(
                new DeckEntry(m_Kit.Herb, 10),
                new DeckEntry(m_Kit.Herb, 2),
                new DeckEntry(m_Kit.Herb, 4, keepInDeck: true),
                new DeckEntry(m_Kit.Monster, 6),
                new DeckEntry(m_Kit.Exit, 3, keepInDeck: true));

            Assert.AreEqual("12 + 4", DeckSummaryTool.DescribeCount(deck, m_Kit.Herb));
            Assert.AreEqual("6", DeckSummaryTool.DescribeCount(deck, m_Kit.Monster));
            Assert.AreEqual("0 + 3", DeckSummaryTool.DescribeCount(deck, m_Kit.Exit));
            Assert.IsNull(DeckSummaryTool.DescribeCount(deck, m_Kit.Plain));
        }

        [TestCase(2, true, DeckLocationState.Filled, "7 filled with Plain")]
        [TestCase(2, false, DeckLocationState.EmptyCells, "7 empty")]
        [TestCase(9, true, DeckLocationState.Full, "full")]
        [TestCase(9, false, DeckLocationState.Full, "full")]
        [TestCase(10, true, DeckLocationState.CardsLeft, "1 card stays in deck")]
        [TestCase(52, false, DeckLocationState.CardsLeft, "43 cards stay in deck")]
        public void Location_ByCardCount(int cards, bool hasFiller, DeckLocationState state, string result)
        {
            var deck = m_Kit.Deck(
                new DeckEntry(m_Kit.Herb, cards),
                new DeckEntry(m_Kit.Herb, 30, keepInDeck: true));
            deck.SetFillerCard(hasFiller ? m_Kit.Plain : null);

            var info = DeckSummaryTool.Describe(m_Kit.Location);

            Assert.AreEqual(state, info.State);
            Assert.AreEqual("9 cells for cards", info.Cells);
            Assert.AreEqual(result, info.Result);
            StringAssert.StartsWith("10 cells in the graph, 1 tagged PlayerSpawn", info.Details);
        }

        [Test]
        public void Location_AllPlayerSpawnCells_NotForCards()
        {
            m_Kit.Graph.FindSlot("b2").TagList.Add(DealSystem.PlayerSpawnTag);
            m_Kit.Deck(new DeckEntry(m_Kit.Herb, 8));

            Assert.AreEqual(DeckLocationState.Full, DeckSummaryTool.Describe(m_Kit.Location).State);
        }

        [Test]
        public void Location_NoPlayerSpawn_CantDeal()
        {
            m_Kit.Graph.FindSlot("a1").TagList.Clear();
            m_Kit.Deck(new DeckEntry(m_Kit.Herb));

            var info = DeckSummaryTool.Describe(m_Kit.Location);

            Assert.AreEqual(DeckLocationState.NoPlayerSpawn, info.State);
            Assert.AreEqual("no PlayerSpawn cell", info.Cells);
            Assert.AreEqual("can't deal", info.Result);
        }

        [Test]
        public void Location_NoGraph_CantDeal()
        {
            var deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb));
            var location = GraphTestKit.Location(m_Kit.Content, "Village", "Village", null);
            var serialized = new SerializedObject(location);
            serialized.FindProperty("m_Deck").objectReferenceValue = deck;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var info = DeckSummaryTool.Describe(location);

            Assert.AreEqual(DeckLocationState.NoGraph, info.State);
            Assert.AreEqual("Graph is not set", info.Cells);
            Assert.AreEqual("can't deal", info.Result);
        }
    }
}

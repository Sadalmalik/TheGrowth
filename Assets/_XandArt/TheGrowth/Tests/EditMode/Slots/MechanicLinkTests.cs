using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Entities;
using TheGrowth.EditorTools.Graphs;
using TheGrowth.Tests.EditMode.Cards;

namespace TheGrowth.Tests.EditMode.Slots
{
    /// <summary>
    /// Объекты механики на связях (E03, шаг 8): раскладка ставит объекты связей графа, загрузка их не повторяет; связь с
    /// объектом с тегом <c>Obstacle</c> непроходима для близости по графу (<c>within</c>, <c>nearest</c>), соседство - структурное.
    /// Поле 3 * 3 (a1..c3, связи крестом), стена - на связи a1-a2.
    /// </summary>
    public sealed class MechanicLinkTests
    {
        private CardTestKit m_Kit;
        private EntityModel m_Wall;
        private EntityModel m_Gate;
        private CardSession m_Cards;
        private CardSession m_Loaded;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            m_Wall = Mechanic("Wall", "Obstacle");
            m_Gate = Mechanic("Gate");
            m_Kit.Graph.FindLink("a1", "a2").Mechanic = m_Wall;
            m_Kit.Graph.FindLink("a2", "a3").Mechanic = m_Gate;
            m_Cards = new CardSession(m_Kit);
        }

        [TearDown]
        public void TearDown()
        {
            m_Loaded?.Dispose();
            m_Loaded = null;
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        private EntityModel Mechanic(string id, params string[] tags)
        {
            var model = m_Kit.Content.Asset<EntityModel>(id);
            EntityModelEditing.SetKind(model, EntityKind.Mechanic);
            model.TagList.AddRange(tags);
            return m_Kit.Add(model);
        }

        private void Deal()
        {
            var hero = m_Cards.Slots.Create(m_Kit.Hero, m_Cards.Slots.Inventory);
            CardSession.Complete(m_Cards.Dealer.Deal(hero));
        }

        [Test]
        public void Deal_PlacesLinkMechanics_LoadDoesNotRepeat()
        {
            Deal();

            var field = m_Cards.Slots.Expedition.Field;
            Assert.That(
                field.GetLinkBetween(m_Cards.Cell("a1"), m_Cards.Cell("a2")).Entities.Select(entity => entity.Model),
                Is.EqualTo(new[] { m_Wall }));
            Assert.That(
                field.GetLinkBetween(m_Cards.Cell("a2"), m_Cards.Cell("a3")).Entities.Select(entity => entity.Model),
                Is.EqualTo(new[] { m_Gate }));
            Assert.AreEqual(2, field.Links.Count(link => !link.IsEmpty), "only the links with a mechanic in the graph");

            m_Loaded = new CardSession(m_Kit, m_Kit.Reload(m_Cards.Session));

            var loaded = m_Loaded.Slots.Expedition.Field;
            Assert.AreEqual(
                2,
                loaded.Links.Count(link => !link.IsEmpty),
                "the load restores the objects, the graph is not dealt again");
            Assert.AreEqual(1, loaded.GetLinkBetween(m_Loaded.Cell("a1"), m_Loaded.Cell("a2")).Count);
        }

        [Test]
        public void ObstacleLink_NotPassable_NeighboursStructural()
        {
            Deal();
            var field = m_Cards.Slots.Expedition.Field;
            var a1 = m_Cards.Cell("a1");
            var a2 = m_Cards.Cell("a2");

            Assert.IsFalse(field.IsPassable(field.GetLinkBetween(a1, a2)), "a wall with the Obstacle tag");
            Assert.IsTrue(field.IsPassable(field.GetLinkBetween(a2, m_Cards.Cell("a3"))), "a mechanic without the tag");
            Assert.That(field.GetNeighbours(a1), Does.Contain(a2), "the neighbourhood is structural");

            var distances = field.GetDistances(a1);
            Assert.AreEqual(3, distances[a2], "around the wall: a1 - b1 - b2 - a2");
            Assert.AreEqual(4, distances[m_Cards.Cell("a3")]);
        }

        [Test]
        public void WithinAndNearest_GoAroundTheWall()
        {
            Deal();
            var hero = m_Cards.Slots.Expedition.Hero;
            Assert.AreSame(m_Cards.Cell("a1"), m_Cards.Slots.GetSlot(hero), "the hero on PlayerSpawn");

            var trace = m_Cards.RunTrace(
                hero,
                "trace slots [slots around [active card] within 1]",
                "trace slots [slots around [active card] within 3]",
                "trace slot [nearest of [[field slots] except [slot of [active card]]] to [active card]]");

            Assert.That(trace, Is.EqualTo(new[]
            {
                "slots: b1",
                "slots: a2,b1,b2,b3,c1,c2",
                "slot: b1",
            }));
        }

        [Test]
        public void ModelKindChecks_LinkHoldsOnlyMechanic()
        {
            Assert.IsEmpty(ModelKindChecks.Check(m_Kit.Graph), "a wall and a gate are mechanics");

            m_Kit.Graph.FindLink("b1", "b2").Mechanic = m_Kit.Plain;

            var errors = ModelKindChecks.Check(m_Kit.Graph);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("m_Mechanic", errors[0].PropertyPath);
            Assert.IsEmpty(GraphChecks.Check(m_Kit.Graph), "the kind is not a graph integrity error");
        }
    }
}

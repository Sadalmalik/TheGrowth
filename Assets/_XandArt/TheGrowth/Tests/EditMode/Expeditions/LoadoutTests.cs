using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Saves;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Locations;
using TheGrowth.Tests.EditMode.Saves;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Expeditions
{
    /// <summary>
    /// Выбор для экспедиции (<see cref="LoadoutSystem"/>) без сцены: назначение героя и способностей (проверки, одна карта - одна
    /// позиция), смена героя, уничтожение карты, проверка старта, сейв; выбор переживает экспедицию; выбор кликом с
    /// вытеснением, заполнение пустых позиций, выбор локации, команда <c>start expedition</c> без локации. Герои и способности -
    /// контента (Lucia, Stefan, Vision - Lucia, Revolver - Stefan, Talisman и Teleport - игрока), рука - 3 позиции.
    /// </summary>
    public sealed class LoadoutTests
    {
        private CardTestKit m_Kit;
        private EntityModel m_Lucia;
        private EntityModel m_Stefan;
        private EntityModel m_Vision;
        private EntityModel m_Revolver;
        private EntityModel m_Talisman;
        private EntityModel m_Teleport;
        private LocationModel m_Cave;
        private CardSession m_Cards;
        private CardSession m_Loaded;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            m_Lucia = m_Kit.ContentModel("Entities/Heroes/Lucia.asset");
            m_Stefan = m_Kit.ContentModel("Entities/Heroes/Stefan.asset");
            m_Vision = m_Kit.ContentModel("Entities/Abilities/Vision.asset");
            m_Revolver = m_Kit.ContentModel("Entities/Abilities/Revolver.asset");
            m_Talisman = m_Kit.ContentModel("Entities/Abilities/Talisman.asset");
            m_Teleport = m_Kit.ContentModel("Entities/Abilities/Teleport.asset");
            m_Kit.Deck(new DeckEntry(m_Kit.Herb, 1, true));
            var location = new SerializedObject(m_Kit.Location);
            location.FindProperty("m_Type").enumValueIndex = (int)LocationType.Expedition;
            location.ApplyModifiedPropertiesWithoutUndo();
            m_Cave = m_Kit.Add(LocationTestKit.Location(m_Kit.Content, "Cave", "Cave", LocationType.Expedition));
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(CardTestKit.DefaultSeed, false));
        }

        [TearDown]
        public void TearDown()
        {
            m_Loaded?.Dispose();
            m_Loaded = null;
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        private LoadoutSystem Loadout => m_Cards.Session.Get<LoadoutSystem>();

        private SlotSystem Slots => m_Cards.Slots;

        private OpenLocationsSystem OpenLocations => m_Cards.Session.Get<OpenLocationsSystem>();

        private Entity Card(EntityModel model)
        {
            return Slots.Create(model, Slots.Inventory);
        }

        private static string[] Names(LoadoutSystem loadout)
        {
            return loadout.Hand.Select(card => card?.Model.Id ?? "-").ToArray();
        }

        [Test]
        public void New_Empty_HandPositionsByCapacity()
        {
            Assert.IsNull(Loadout.Hero);
            Assert.AreEqual(3, Loadout.HandCapacity);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "-", "-", "-" }));
            Assert.IsEmpty(Loadout.Abilities);
            Assert.IsFalse(Loadout.CanStartExpedition(m_Kit.Location, out var reason));
            Assert.AreEqual("no hero is selected", reason);
        }

        [Test]
        public void Select_HeroAndAbilities_CardsStayInInventory()
        {
            var lucia = Card(m_Lucia);
            var vision = Card(m_Vision);
            var talisman = Card(m_Talisman);

            Loadout.SetHero(lucia);
            Loadout.SetHand(2, vision);
            Loadout.SetHand(0, talisman);

            Assert.AreSame(lucia, Loadout.Hero);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Talisman", "-", "Vision" }));
            Assert.That(Loadout.Abilities, Is.EqualTo(new[] { talisman, vision }), "in the order of positions");
            Assert.That(
                new[] { lucia, vision, talisman }.Select(Slots.GetSlot),
                Has.All.SameAs(Slots.Inventory),
                "the selection does not move cards");
            Assert.IsTrue(Loadout.CanStartExpedition(m_Kit.Location, out var reason), reason);

            Loadout.SetHand(2, null);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Talisman", "-", "-" }), "null clears the position");
            Loadout.SetHand(0, talisman);
            Assert.That(
                Names(Loadout),
                Is.EqualTo(new[] { "Talisman", "-", "-" }),
                "the same card on its own position");
        }

        [Test]
        public void Select_Checks_NothingChanged()
        {
            var lucia = Card(m_Lucia);
            var stefan = Card(m_Stefan);
            var vision = Card(m_Vision);
            var revolver = Card(m_Revolver);
            var talisman = Card(m_Talisman);
            var herb = Card(m_Kit.Herb);

            void AssertRefused(Action select, string message)
            {
                var hero = Loadout.Hero;
                var hand = Names(Loadout);
                var exception = Assert.Throws<InvalidOperationException>(() => select());
                StringAssert.Contains(message, exception.Message);
                Assert.AreSame(hero, Loadout.Hero);
                Assert.That(Names(Loadout), Is.EqualTo(hand));
            }

            AssertRefused(() => Loadout.SetHero(vision), "is not a hero card");
            AssertRefused(() => Loadout.SetHand(0, vision), "no hero is selected (only player abilities fit)");
            Loadout.SetHand(0, talisman);
            Assert.That(
                Names(Loadout),
                Is.EqualTo(new[] { "Talisman", "-", "-" }),
                "a player ability fits without a hero");

            Loadout.SetHero(lucia);
            AssertRefused(() => Loadout.SetHand(1, revolver), "does not fit the hero");
            AssertRefused(() => Loadout.SetHand(1, herb), "is not an ability card");
            AssertRefused(() => Loadout.SetHand(1, stefan), "is not an ability card");
            AssertRefused(() => Loadout.SetHand(1, talisman), "is already selected at hand[0]");

            m_Cards.Entities.Destroy(herb);
            AssertRefused(() => Loadout.SetHand(1, herb), "is destroyed or not from this session");
            AssertRefused(() => Loadout.SetHero(herb), "is destroyed or not from this session");

            Assert.Throws<ArgumentOutOfRangeException>(() => Loadout.SetHand(3, vision));
            Assert.Throws<ArgumentOutOfRangeException>(() => Loadout.SetHand(-1, vision));
            Assert.IsFalse(Loadout.CanSetHand(1, revolver, out var reason));
            StringAssert.Contains("does not fit the hero", reason);
            Assert.IsFalse(
                Loadout.CanSetHand(3, vision, out reason),
                "a position beyond the hand is a refusal, not an exception");
            StringAssert.Contains("the position is beyond the hand capacity 3", reason);
        }

        [Test]
        public void ChangeHero_RemovesAbilitiesThatDoNotFit()
        {
            var lucia = Card(m_Lucia);
            var stefan = Card(m_Stefan);
            Loadout.SetHero(lucia);
            Loadout.SetHand(0, Card(m_Vision));
            Loadout.SetHand(1, Card(m_Talisman));
            Loadout.SetHand(2, Card(m_Teleport));

            Loadout.SetHero(stefan);

            Assert.AreSame(stefan, Loadout.Hero);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "-", "Talisman", "Teleport" }), "Vision is Lucia's ability");

            Loadout.SetHand(0, Card(m_Revolver));
            Loadout.SetHero(null);
            Assert.IsNull(Loadout.Hero);
            Assert.That(
                Names(Loadout),
                Is.EqualTo(new[] { "-", "Talisman", "Teleport" }),
                "without a hero only player abilities stay");
        }

        [Test]
        public void DestroyedCard_PositionEmpties()
        {
            var lucia = Card(m_Lucia);
            var vision = Card(m_Vision);
            Loadout.SetHero(lucia);
            Loadout.SetHand(1, vision);

            m_Cards.Entities.Destroy(vision);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "-", "-", "-" }));

            m_Cards.Entities.Destroy(lucia);
            Assert.IsNull(Loadout.Hero);
        }

        [Test]
        public void DestroyedHero_AbilitiesRemoved_FillFitsNewHero()
        {
            var lucia = Card(m_Lucia);
            Loadout.SetHero(lucia);
            Loadout.SetHand(0, Card(m_Vision));
            Loadout.SetHand(1, Card(m_Talisman));

            Assert.AreEqual(1, CountChanges(() => m_Cards.Entities.Destroy(lucia)));

            Assert.IsNull(Loadout.Hero);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "-", "Talisman", "-" }), "Vision is Lucia's ability");

            var stefan = Card(m_Stefan);
            Card(m_Revolver);
            Assert.AreEqual(1, CountChanges(Loadout.Fill));

            Assert.AreSame(stefan, Loadout.Hero);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Revolver", "Talisman", "-" }));
            Assert.IsTrue(Loadout.CanStartExpedition(m_Kit.Location, out string reason), reason);
            CardSession.Complete(Loadout.StartExpedition(m_Kit.Location));
            Assert.IsTrue(m_Cards.Expedition.IsActive);
        }

        [Test]
        public void CanStart_CardsMustBeInInventory()
        {
            var lucia = Card(m_Lucia);
            var vision = Card(m_Vision);
            Loadout.SetHero(lucia);
            Loadout.SetHand(0, vision);
            Slots.CreateExpedition(m_Kit.Location);

            Slots.Move(vision, Slots.Expedition.Backpack);
            Assert.IsFalse(Loadout.CanStartExpedition(m_Kit.Location, out var reason));
            StringAssert.Contains("is not in the inventory (exp/backpack)", reason);

            Slots.Move(vision, Slots.Inventory);
            Slots.Move(lucia, m_Cards.Cell("b2"));
            Assert.IsFalse(Loadout.CanStartExpedition(m_Kit.Location, out reason));
            StringAssert.Contains("is not in the inventory (exp/field/b2)", reason);

            Slots.Move(lucia, Slots.Inventory);
            Assert.IsFalse(Loadout.CanStartExpedition(m_Kit.Location, out reason));
            StringAssert.Contains("expedition slots of", reason);

            Slots.DestroyExpedition();
            Assert.IsTrue(Loadout.CanStartExpedition(m_Kit.Location, out reason), reason);
        }

        [Test]
        public void Expedition_StartAndEnd_SelectionUnchanged_CardsBackInInventory()
        {
            var lucia = Card(m_Lucia);
            var vision = Card(m_Vision);
            var talisman = Card(m_Talisman);
            Loadout.SetHero(lucia);
            Loadout.SetHand(0, vision);
            Loadout.SetHand(2, talisman);

            CardSession.Complete(m_Cards.Expedition.Start(m_Kit.Location, Loadout.Hero, Loadout.Abilities));

            Assert.AreSame(Slots.Expedition.Hand, Slots.GetSlot(vision), "the start moves the cards");
            Assert.AreSame(Slots.Expedition.Hand, Slots.GetSlot(talisman));
            Assert.AreSame(lucia, Loadout.Hero, "the selection is unchanged during the expedition");
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Vision", "-", "Talisman" }));
            Assert.IsFalse(Loadout.CanStartExpedition(m_Kit.Location, out _), "the cards are not in the inventory");

            m_Cards.Place(m_Kit.Exit, "a2");
            Assert.IsTrue(Play(lucia, "a2"));

            Assert.IsFalse(m_Cards.Expedition.IsActive);
            Assert.That(new[] { lucia, vision, talisman }.Select(Slots.GetSlot), Has.All.SameAs(Slots.Inventory));
            Assert.AreSame(lucia, Loadout.Hero, "the selection is unchanged after the expedition");
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Vision", "-", "Talisman" }));
            Assert.IsTrue(Loadout.CanStartExpedition(m_Kit.Location, out var reason), reason);
        }

        [Test]
        public void SaveAndLoad_ReferencesByInstanceId()
        {
            var lucia = Card(m_Lucia);
            Card(m_Stefan);
            var vision = Card(m_Vision);
            var teleport = Card(m_Teleport);
            Loadout.SetHero(lucia);
            Loadout.SetHand(0, teleport);
            Loadout.SetHand(2, vision);

            var save = m_Cards.Session.Capture().GetSection(LoadoutSystem.Key).Get<LoadoutSave>(1);
            Assert.AreEqual(lucia.InstanceId, save.Hero);
            Assert.That(save.Hand, Is.EqualTo(new int?[] { teleport.InstanceId, null, vision.InstanceId }));

            m_Loaded = new CardSession(m_Kit, m_Kit.Reload(m_Cards.Session));
            var loadout = m_Loaded.Session.Get<LoadoutSystem>();

            Assert.AreEqual(lucia.InstanceId, loadout.Hero.InstanceId);
            Assert.AreNotSame(lucia, loadout.Hero, "an entity of the loaded session");
            Assert.That(Names(loadout), Is.EqualTo(new[] { "Teleport", "-", "Vision" }));
            Assert.That(loadout.Abilities.Select(m_Loaded.Slots.GetSlot), Has.All.SameAs(m_Loaded.Slots.Inventory));
        }

        [Test]
        public void Load_InvalidReferences_Warnings_PositionsEmpty()
        {
            var lucia = Card(m_Lucia);
            var vision = Card(m_Vision);
            var revolver = Card(m_Revolver);
            var herb = Card(m_Kit.Herb);
            var talisman = Card(m_Talisman);
            var section = new LoadoutSave { Hero = lucia.InstanceId };
            section.Hand.AddRange(
                new int?[] { revolver.InstanceId, herb.InstanceId, 999, vision.InstanceId, talisman.InstanceId });

            LogAssert.Expect(LogType.Warning, new Regex(@"'loadout': hand\[0\]: .*Revolver.* does not fit the hero"));
            LogAssert.Expect(LogType.Warning, new Regex(@"'loadout': hand\[1\]: .*Herb.* is not an ability card"));
            LogAssert.Expect(LogType.Warning, new Regex(@"'loadout': hand\[2\]: entity 999 is not restored"));
            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"'loadout': hand\[3\]: the position is beyond the hand capacity 3"));
            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"'loadout': hand\[4\]: the position is beyond the hand capacity 3"));
            m_Loaded = new CardSession(m_Kit, m_Kit.Load(CaptureWith(section)));
            var loadout = m_Loaded.Session.Get<LoadoutSystem>();

            Assert.AreEqual("Lucia", loadout.Hero.Model.Id);
            Assert.That(Names(loadout), Is.EqualTo(new[] { "-", "-", "-" }));

            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"'loadout': hero .*Vision.* is not a hero card, the hero is not selected"));
            var other = new CardSession(m_Kit, m_Kit.Load(CaptureWith(new LoadoutSave { Hero = vision.InstanceId })));
            Assert.IsNull(other.Session.Get<LoadoutSystem>().Hero);
            other.Dispose();
        }

        // Сколько раз действие вызвало Changed
        private int CountChanges(Action action)
        {
            var count = 0;
            void Count() => count++;
            Loadout.Changed += Count;
            action();
            Loadout.Changed -= Count;
            return count;
        }

        [Test]
        public void PickAbility_LastInHand_ExtraFirstIsReplaced()
        {
            var vision = Card(m_Vision);
            var talisman = Card(m_Talisman);
            var teleport = Card(m_Teleport);
            var second = Card(m_Talisman);
            Loadout.SetHero(Card(m_Lucia));
            Loadout.SetHand(1, vision);

            Assert.AreEqual(1, CountChanges(() => Loadout.PickAbility(talisman)));
            Assert.That(Loadout.Hand, Is.EqualTo(new[] { vision, talisman, null }), "no empty positions between");

            Loadout.PickAbility(teleport);
            Assert.AreEqual(1, CountChanges(() => Loadout.PickAbility(second)));
            Assert.That(Loadout.Hand, Is.EqualTo(new[] { talisman, teleport, second }), "the first one is replaced");

            Assert.AreEqual(1, CountChanges(() => Loadout.PickAbility(talisman)));
            Assert.That(Loadout.Hand, Is.EqualTo(new[] { teleport, second, talisman }), "a selected card moves to the end");

            Assert.AreEqual(0, CountChanges(() => Loadout.PickAbility(talisman)), "the last card stays");
        }

        [Test]
        public void PickAbility_DoesNotFit_Throws_NothingChanged()
        {
            var talisman = Card(m_Talisman);
            var revolver = Card(m_Revolver);
            Loadout.SetHero(Card(m_Lucia));
            Loadout.PickAbility(talisman);

            var count = CountChanges(() => Assert.Throws<InvalidOperationException>(() => Loadout.PickAbility(revolver)));
            Assert.AreEqual(0, count);
            Assert.Throws<InvalidOperationException>(() => Loadout.PickAbility(null));
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Talisman", "-", "-" }));
        }

        [Test]
        public void Fill_EmptyPositions_InInventoryOrder()
        {
            Card(m_Kit.Herb);
            var talisman = Card(m_Talisman);
            Card(m_Revolver);
            Card(m_Lucia);
            Card(m_Stefan);
            var teleport = Card(m_Teleport);
            Card(m_Vision);
            Loadout.SetHand(1, teleport);

            Assert.AreEqual(1, CountChanges(Loadout.Fill));

            Assert.AreEqual("Lucia", Loadout.Hero.Model.Id, "the first hero of the inventory");
            Assert.That(
                Names(Loadout),
                Is.EqualTo(new[] { "Talisman", "Teleport", "Vision" }),
                "the selected card keeps its position, Revolver does not fit Lucia");
            Assert.AreSame(talisman, Loadout.Hand[0]);
            Assert.AreEqual(0, CountChanges(Loadout.Fill), "nothing to fill");
        }

        [Test]
        public void Fill_EmptyInventory_NothingSelected()
        {
            Assert.AreEqual(0, CountChanges(Loadout.Fill));

            Assert.IsNull(Loadout.Hero);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "-", "-", "-" }));
        }

        [Test]
        public void PickHero_PositionsFilled_OneChange()
        {
            var lucia = Card(m_Lucia);
            var stefan = Card(m_Stefan);
            Card(m_Vision);
            Card(m_Talisman);
            Card(m_Teleport);
            Card(m_Revolver);
            Loadout.PickHero(lucia);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Vision", "Talisman", "Teleport" }));

            Assert.AreEqual(1, CountChanges(() => Loadout.PickHero(stefan)));

            Assert.AreSame(stefan, Loadout.Hero);
            Assert.That(Names(Loadout), Is.EqualTo(new[] { "Revolver", "Talisman", "Teleport" }));
            Assert.AreEqual(0, CountChanges(() => Loadout.PickHero(stefan)));
        }

        [Test]
        public void Changed_OncePerOperation_NotWithoutChange()
        {
            var lucia = Card(m_Lucia);
            var stefan = Card(m_Stefan);
            var vision = Card(m_Vision);

            Assert.AreEqual(1, CountChanges(() => Loadout.SetHero(lucia)));
            Assert.AreEqual(0, CountChanges(() => Loadout.SetHero(lucia)));
            Assert.AreEqual(1, CountChanges(() => Loadout.SetHand(0, vision)));
            Assert.AreEqual(0, CountChanges(() => Loadout.SetHand(0, vision)));
            Assert.AreEqual(1, CountChanges(() => Loadout.SetHero(stefan)), "the hero and the removed ability");
            Assert.AreEqual(0, CountChanges(() => m_Cards.Entities.Destroy(vision)), "the card is not selected");
            Assert.AreEqual(1, CountChanges(() => m_Cards.Entities.Destroy(stefan)));
        }

        [Test]
        public void Location_OnlyOpen_ClosedIsDeselected()
        {
            Assert.IsFalse(Loadout.CanSetLocation(m_Kit.Location, out string reason));
            StringAssert.Contains("is not open", reason);
            Assert.Throws<InvalidOperationException>(() => Loadout.SetLocation(m_Kit.Location));

            OpenLocations.Open(m_Kit.Location);
            OpenLocations.Open(m_Cave);
            Assert.IsNull(Loadout.Location, "an open location is not selected by itself");
            Assert.AreEqual(1, CountChanges(() => Loadout.SetLocation(m_Kit.Location)));
            Assert.AreEqual(0, CountChanges(() => Loadout.SetLocation(m_Kit.Location)));

            Assert.AreEqual(0, CountChanges(() => OpenLocations.Close(m_Cave)));
            Assert.AreSame(m_Kit.Location, Loadout.Location);
            Assert.AreEqual(1, CountChanges(() => OpenLocations.Close(m_Kit.Location)));
            Assert.IsNull(Loadout.Location);
        }

        [Test]
        public void CanStart_NeedsLocation()
        {
            Loadout.SetHero(Card(m_Lucia));
            OpenLocations.Open(m_Kit.Location);

            Assert.IsFalse(Loadout.CanStartExpedition(out string reason));
            Assert.AreEqual("no location is selected", reason);

            Loadout.SetLocation(m_Kit.Location);
            Assert.IsTrue(Loadout.CanStartExpedition(out reason), reason);

            Loadout.SetHero(null);
            Assert.IsFalse(Loadout.CanStartExpedition(out reason));
            Assert.AreEqual("no hero is selected", reason);
        }

        [Test]
        public void Command_CantStart_Warning_ScriptContinues()
        {
            LogAssert.Expect(LogType.Warning, new Regex("start expedition: no location is selected"));

            m_Cards.Run(null, "start expedition", "open location Cave");

            Assert.That(OpenLocations.Locations, Is.EqualTo(new[] { m_Cave }));
        }

        [Test]
        public void SaveAndLoad_Location()
        {
            OpenLocations.Open(m_Cave);
            Loadout.SetLocation(m_Cave);

            m_Loaded = new CardSession(m_Kit, m_Kit.Reload(m_Cards.Session));

            Assert.AreSame(m_Cave, m_Loaded.Session.Get<LoadoutSystem>().Location);
        }

        [TestCase("Removed", "location 'Removed' is not in the content")]
        [TestCase("Cave", "location: .*Cave.* is not open")]
        [TestCase(null, null)]
        public void Load_LocationNotAvailable_NotSelected(string id, string warning)
        {
            OpenLocations.Open(m_Kit.Location);
            if (warning != null)
                LogAssert.Expect(LogType.Warning, new Regex("'loadout': " + warning));

            m_Loaded = new CardSession(m_Kit, m_Kit.Load(CaptureWith(new LoadoutSave { Location = id })));

            Assert.IsNull(m_Loaded.Session.Get<LoadoutSystem>().Location);
            LogAssert.NoUnexpectedReceived();
        }

        // Действие игрока завершилось синхронно (анимаций нет): принято ли оно
        private bool Play(Entity card, string cell)
        {
            var awaiter = m_Cards.Expedition.Play(card, m_Cards.Cell(cell)).GetAwaiter();
            Assert.IsTrue(awaiter.IsCompleted, "the action is not completed synchronously");
            return awaiter.GetResult();
        }

        // Снимок сессии с секцией выбора loadout вместо ее собственной, через архив
        private SaveGame CaptureWith(LoadoutSave loadout)
        {
            var save = new SaveGame();
            foreach (var section in m_Cards.Session.Capture().Sections)
            {
                if (section.Key != LoadoutSystem.Key)
                    save.AddSection(section);
            }

            save.AddSection(SaveSection.FromObject(LoadoutSystem.Key, 1, loadout));
            return SaveTestKit.Unpack(SaveTestKit.Pack(save));
        }
    }
}

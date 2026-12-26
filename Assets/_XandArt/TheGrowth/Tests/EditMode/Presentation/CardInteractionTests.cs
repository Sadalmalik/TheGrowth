using System.Linq;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Действия игрока с картами на сцене (<see cref="CardInteraction"/>): наведение, взять, вести, положить, отмена,
    /// недоступность; выделение тапом.
    /// </summary>
    public sealed class CardInteractionTests
    {
        private const float Step = 1f / 60f;

        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private CardInteraction m_Interaction;
        private Entity m_Hero;
        private Entity m_Vision;

        private CardView HeroView => m_Scene.Presenter.FindCard(m_Hero);

        // Экспедиция идет: герой на a1, рядом с ним карты, на остальном поле пусто, в руке Vision
        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            LocationTestScene.AddConfig(m_Kit);
            var lucia = m_Kit.ContentModel("Entities/Heroes/Lucia.asset");
            var vision = m_Kit.ContentModel("Entities/Abilities/Vision.asset");
            m_Kit.Deck(new DeckEntry(m_Kit.Herb, 1, keepInDeck: true));
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            var inventory = m_Cards.Slots.Inventory;
            m_Hero = m_Cards.Slots.Create(lucia, inventory);
            m_Vision = m_Cards.Slots.Create(vision, inventory);
            CardSession.Complete(m_Cards.Expedition.Start(m_Kit.Location, m_Hero, new[] { m_Vision }));
            m_Cards.Place(m_Kit.Plain, "a2");
            m_Cards.Place(m_Kit.Plain, "b1");
            m_Scene = new LocationTestScene(m_Cards);
            m_Interaction = m_Scene.Scope.Get<CardInteraction>();
        }

        [TearDown]
        public void TearDown()
        {
            m_Scene.Dispose();
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        [Test]
        public void Point_OnlyCardsThatCanBeTaken()
        {
            m_Interaction.Point(m_Hero);
            Assert.AreSame(m_Hero, m_Interaction.Hovered);

            m_Interaction.Point(m_Cards.Cell("a2").Entities.Single());
            Assert.IsNull(m_Interaction.Hovered);
        }

        [Test]
        public void Take_EmptyAllowedSlotsHighlighted_UntilCancel()
        {
            var empty = View("b2");

            Assert.IsTrue(m_Interaction.TryTake(m_Vision));
            Assert.IsTrue(empty.IsHighlighted);
            Assert.IsFalse(View("a2").IsHighlighted, "a card of the slot reacts instead");

            m_Interaction.Cancel();

            Assert.IsFalse(empty.IsHighlighted);
        }

        [Test]
        public void Cancel_CardReturns_ModelUnchanged()
        {
            var home = HeroView.transform.position;
            m_Interaction.TryTake(m_Hero);
            m_Interaction.Update(Above("b1"), Step);
            Assert.AreNotEqual(home, HeroView.transform.position);

            m_Interaction.Cancel();

            Assert.IsNull(m_Interaction.Held);
            AssertHeroAt("a1");
            Assert.AreEqual(home, HeroView.transform.position);
        }

        // Без длительностей долета нет
        [Test]
        public void Held_ExactlyUnderPointer()
        {
            var height = Vector3.up * new CardDragSettings().Height;
            m_Interaction.TryTake(m_Hero);
            foreach (var cell in new[] { "b1", "c3" })
            {
                m_Interaction.Update(Above(cell), Step);

                var expected = View(cell).transform.position + height;
                Assert.Less(Vector3.Distance(expected, HeroView.transform.position), 0.001f, cell);
            }
        }

        // Комната: карта движется перед ней, лицом к зрителю
        [Test]
        public void Held_StandingArea_InItsPlane()
        {
            var area = m_Scene.Scope.Get<LocationAreas>().Current.transform;
            area.SetPositionAndRotation(new Vector3(0f, 0f, 5f), Quaternion.Euler(-90f, 0f, 0f));
            m_Interaction.TryTake(m_Hero);

            m_Interaction.Update(new Ray(new Vector3(2f, 3f, -10f), Vector3.forward), Step);

            var expected = new Vector3(2f, 3f, 5f - new CardDragSettings().Height);
            Assert.Less(Vector3.Distance(expected, HeroView.transform.position), 0.001f);
            Assert.Less(Vector3.Angle(Vector3.back, HeroView.transform.up), 0.1f, "the face");
            Assert.Less(Vector3.Angle(Vector3.up, HeroView.transform.forward), 0.1f, "the top of the picture");

            m_Interaction.Cancel();
            Assert.Less(Vector3.Angle(Vector3.up, HeroView.transform.up), 0.1f, "lies in its slot again");
        }

        // Объекты экрана в хабе меньше, чем в экспедиции: карта над столом - обычного размера, в руке - снова мелкая
        [Test]
        public void Held_FromSmallHand_FullSizeInStandingArea()
        {
            var area = m_Scene.Scope.Get<LocationAreas>().Current.transform;
            area.rotation = Quaternion.Euler(-90f, 0f, 0f);
            m_Scene.Presenter.FindSlot(SlotIds.Hand).transform.localScale = Vector3.one * 0.26f;
            var view = m_Scene.Presenter.FindCard(m_Vision).transform;
            m_Interaction.TryTake(m_Vision);

            m_Interaction.Update(new Ray(new Vector3(2f, 3f, -10f), Vector3.forward), Step);
            Assert.Less(Vector3.Distance(Vector3.one, view.lossyScale), 0.001f);

            m_Interaction.Cancel();
            Assert.AreEqual(Vector3.one, view.localScale);
        }

        [Test]
        public void Drop_OnAllowedSlot_Plays()
        {
            m_Interaction.TryTake(m_Hero);

            Assert.IsTrue(m_Interaction.Drop(Above("b1")));

            Assert.IsNull(m_Interaction.Held);
            AssertHeroAt("b1");
        }

        [Test]
        public void Drop_Elsewhere_CardReturns()
        {
            m_Interaction.TryTake(m_Hero);

            Assert.IsFalse(m_Interaction.Drop(Above("c3")), "not an allowed slot");

            AssertHeroAt("a1");
        }

        // Взятая карта из веера уходит, остальные смыкаются
        [Test]
        public void TakeFromHand_OthersCloseGap()
        {
            var other = m_Cards.Place(m_Kit.Plain, m_Cards.Slots.Expedition.Hand);
            var view = m_Scene.Presenter.FindCard(other);
            Assert.Greater(view.transform.localPosition.x, 0.1f);

            m_Interaction.TryTake(m_Vision);
            Assert.AreEqual(0f, view.transform.localPosition.x, 0.001f);

            m_Interaction.Cancel();
            Assert.Greater(view.transform.localPosition.x, 0.1f);
        }

        [Test]
        public void InputBlocked_HeldCardReturns_CannotTake()
        {
            m_Interaction.TryTake(m_Hero);
            using (m_Scene.Scope.Get<InputService>().Block(this))
            {
                m_Interaction.Update(Above("b1"), Step);

                Assert.IsNull(m_Interaction.Held);
                Assert.IsFalse(m_Interaction.TryTake(m_Hero));
            }

            Assert.IsTrue(m_Interaction.TryTake(m_Hero));
        }

        [Test]
        public void HeldCardMoved_LetGo_StaysAtNewSlot()
        {
            m_Interaction.TryTake(m_Hero);

            m_Cards.Slots.Move(m_Hero, m_Cards.Cell("c3"));
            m_Interaction.Update(Above("b1"), Step);

            Assert.IsNull(m_Interaction.Held);
            AssertHeroAt("c3");
            Assert.Less(HeroView.transform.localPosition.magnitude, 0.1f, "not above the field");
        }

        [Test]
        public void HeldCardMoved_Drop_NotAccepted()
        {
            m_Interaction.TryTake(m_Hero);

            m_Cards.Slots.Move(m_Hero, m_Cards.Cell("c3"));

            Assert.IsFalse(m_Interaction.Drop(Above("b1")));
            AssertHeroAt("c3");
        }

        [Test]
        public void HeldCardReordered_LetGo()
        {
            var hand = m_Cards.Slots.Expedition.Hand;
            m_Cards.Place(m_Kit.Plain, hand);
            m_Interaction.TryTake(m_Vision);

            m_Cards.Slots.Move(m_Vision, hand, 1);
            m_Interaction.Update(Above("b1"), Step);

            Assert.IsNull(m_Interaction.Held);
            Assert.Greater(m_Scene.Presenter.FindCard(m_Vision).transform.localPosition.x, 0.1f);
        }

        [Test]
        public void HeldCardDestroyed_Drop_NotAccepted()
        {
            m_Interaction.TryTake(m_Vision);

            m_Cards.Entities.Destroy(m_Vision);

            Assert.IsFalse(m_Interaction.Drop(Above("b2")));
            Assert.IsNull(m_Interaction.Held);
            Assert.IsFalse(View("b2").IsHighlighted);
        }

        [Test]
        public void LocationClosed_WhileHeld()
        {
            m_Interaction.TryTake(m_Hero);

            Assert.DoesNotThrow(() => m_Scene.Scope.Dispose());

            Assert.IsNull(m_Interaction.Held);
        }

        [Test]
        public void Tap_Selects_TapAgain_Deselects()
        {
            TapCard(m_Vision);
            Assert.AreSame(m_Vision, m_Interaction.Selected);
            Assert.IsNull(m_Interaction.Held);
            Assert.IsTrue(View("b2").IsHighlighted);
            Assert.IsFalse(View("a2").IsHighlighted, "a card of the slot reacts instead");

            TapCard(m_Vision);
            Assert.IsNull(m_Interaction.Selected);
            Assert.IsFalse(View("b2").IsHighlighted);
        }

        [Test]
        public void Tap_CardThatCannotBeTaken_NotSelected()
        {
            TapCard(m_Cards.Cell("a2").Entities.Single());

            Assert.IsNull(m_Interaction.Selected);
        }

        [Test]
        public void Tap_CardOnAllowedSlot_Plays()
        {
            TapCard(m_Hero);

            TapCard(m_Cards.Cell("b1").Entities.Single());

            AssertHeroAt("b1");
            Assert.IsNull(m_Interaction.Selected);
        }

        [Test]
        public void Tap_EmptyAllowedSlot_Plays()
        {
            var charges = m_Cards.Charges(m_Vision);
            TapCard(m_Vision);

            Assert.IsTrue(m_Interaction.Tap(null, Above("b2")));

            Assert.AreEqual(charges - 1, m_Cards.Charges(m_Vision), "the ability is used");
            Assert.IsNull(m_Interaction.Selected);
            Assert.IsFalse(View("b2").IsHighlighted);
        }

        [Test]
        public void Tap_OtherCard_MovesSelection()
        {
            TapCard(m_Hero);

            TapCard(m_Vision);

            Assert.AreSame(m_Vision, m_Interaction.Selected);
            Assert.IsTrue(View("b2").IsHighlighted);
            AssertHeroAt("a1");
        }

        // Карта руки закрывает допустимую клетку, тап попадает в карту
        [Test]
        public void Tap_CardAboveAllowedSlot_NotPlayed()
        {
            TapCard(m_Vision);

            m_Interaction.Tap(m_Vision, Above("b2"));

            Assert.IsNull(m_Interaction.Selected);
            Assert.AreSame(m_Cards.Slots.Expedition.Hand, m_Cards.Slots.GetSlot(m_Vision));
        }

        [Test]
        public void Tap_Elsewhere_SelectionStays()
        {
            var other = m_Cards.Place(m_Kit.Plain, "c3");
            TapCard(m_Hero);

            Assert.IsFalse(m_Interaction.Tap(null, Above("b3")), "a scene object can take the tap");
            TapCard(other);

            Assert.AreSame(m_Hero, m_Interaction.Selected);
            AssertHeroAt("a1");
        }

        [Test]
        public void SelectedCardMovedOrDestroyed_Deselected()
        {
            TapCard(m_Hero);
            m_Cards.Slots.Move(m_Hero, m_Cards.Cell("c3"));
            m_Interaction.CheckSelection();
            Assert.IsNull(m_Interaction.Selected);

            TapCard(m_Vision);
            Assert.AreSame(m_Vision, m_Interaction.Selected);
            m_Cards.Entities.Destroy(m_Vision);
            m_Interaction.CheckSelection();
            Assert.IsNull(m_Interaction.Selected);
            var slots = m_Cards.Slots.Expedition.Field.Cells.Select(cell => m_Scene.Presenter.FindSlot(cell.Id));
            Assert.IsFalse(slots.Any(slot => slot.IsHighlighted));
        }

        [Test]
        public void InputBlocked_Deselected_CannotSelect()
        {
            TapCard(m_Vision);
            using (m_Scene.Scope.Get<InputService>().Block(this))
            {
                m_Interaction.CheckSelection();
                Assert.IsNull(m_Interaction.Selected);
                Assert.IsFalse(View("b2").IsHighlighted);

                TapCard(m_Vision);
                Assert.IsNull(m_Interaction.Selected);
            }
        }

        // Ход завершился в том же кадре
        [Test]
        public void TurnSkipped_Deselected()
        {
            TapCard(m_Vision);

            CardSession.Complete(m_Cards.Expedition.SkipTurn());
            Assert.IsTrue(m_Interaction.IsActive);
            m_Interaction.CheckSelection();

            Assert.IsNull(m_Interaction.Selected);
            Assert.IsFalse(View("b2").IsHighlighted);
        }

        [Test]
        public void Point_Deselects_ClearHoveredDoesNot()
        {
            m_Interaction.Point(m_Hero);
            TapCard(m_Vision);

            m_Interaction.ClearHovered();
            Assert.AreSame(m_Vision, m_Interaction.Selected);

            m_Interaction.Point(m_Hero);
            Assert.IsNull(m_Interaction.Selected);
            Assert.AreSame(m_Hero, m_Interaction.Hovered);
        }

        [Test]
        public void Take_ReplacesSelection()
        {
            TapCard(m_Vision);

            m_Interaction.TryTake(m_Hero);

            Assert.IsNull(m_Interaction.Selected);
            Assert.IsFalse(View("b2").IsHighlighted);
        }

        [Test]
        public void LocationClosed_WhileSelected()
        {
            TapCard(m_Hero);

            Assert.DoesNotThrow(() => m_Scene.Scope.Dispose());

            Assert.IsNull(m_Interaction.Selected);
        }

        private void TapCard(Entity card)
        {
            var position = m_Scene.Presenter.FindCard(card).transform.position;
            m_Interaction.Tap(card, new Ray(position + Vector3.up * 10f, Vector3.down));
        }

        private SlotView View(string cell)
        {
            return m_Scene.Presenter.FindSlot(SlotIds.Field(cell));
        }

        private Ray Above(string cell)
        {
            return new Ray(View(cell).transform.position + Vector3.up * 10f, Vector3.down);
        }

        private void AssertHeroAt(string cell)
        {
            Assert.AreSame(m_Cards.Cell(cell), m_Cards.Slots.GetSlot(m_Hero));
            Assert.AreSame(View(cell).transform, HeroView.transform.parent);
        }
    }
}

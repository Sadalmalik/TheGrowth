using System.Linq;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Инвентарь на экране хаба (<see cref="InventoryHand"/>, <see cref="InventoryLayout"/>) из префаба проекта: свёрнут и
    /// развёрнут, прокрутка, карты можно взять и осмотреть только развёрнутые, модель не меняется.
    /// </summary>
    public sealed class InventoryHandTests
    {
        private const int Many = 40;
        private const float Step = 1f / 60f;

        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private InventoryHand m_Inventory;
        private CardInteraction m_Interaction;

        private Slot Slot => m_Cards.Slots.Inventory;
        private Camera Camera => m_Scene.Scope.Get<LocationAreas>().Camera.Camera;
        private InventoryLayout Layout => (InventoryLayout)m_Scene.Presenter.FindSlot(SlotIds.Inventory).Layout;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            LocationTestScene.AddConfig(m_Kit, hasInventory: true);
        }

        [TearDown]
        public void TearDown()
        {
            m_Scene.Dispose();
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        private void Enter(int count)
        {
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            for (var i = 0; i < count; i++)
                m_Cards.Slots.Create(m_Kit.Plain, Slot);

            m_Scene = new LocationTestScene(m_Cards);
            m_Inventory = m_Scene.Scope.Get<InventoryHand>();
            m_Interaction = m_Scene.Scope.Get<CardInteraction>();

            // В EditMode анимации не идут
            JsonUtility.FromJsonOverwrite("{\"m_FoldTime\":0}", Layout);
        }

        private Vector3 GetPosition(Entity card)
        {
            return m_Scene.Presenter.FindCard(card).transform.position;
        }

        // Видна сторона с лицом
        private bool IsFaceShown(Entity card)
        {
            return Vector3.Dot(m_Scene.Presenter.FindCard(card).Flip.up, Camera.transform.forward) < 0f;
        }

        private Vector2 GetViewport(Entity card)
        {
            return Camera.WorldToViewportPoint(GetPosition(card));
        }

        private Ray GetRay(Vector2 viewport)
        {
            return Camera.ViewportPointToRay(viewport);
        }

#region Open and close

        [Test]
        public void Enter_ClosedDeck_FaceDown_InCorner()
        {
            Enter(3);

            Assert.IsFalse(m_Inventory.IsOpen);
            foreach (var card in Slot.Entities)
            {
                Assert.IsFalse(IsFaceShown(card));
                Assert.IsTrue(CardSession.IsFaceUp(card), "the model does not change");
                var point = GetViewport(card);
                Assert.That(point.x, Is.InRange(0.75f, 1f));
                Assert.That(point.y, Is.InRange(0f, 0.25f));
            }
        }

        [Test]
        public void Toggle_RowFaceUp_AndBack()
        {
            Enter(3);

            m_Inventory.Toggle();

            Assert.IsTrue(m_Inventory.IsOpen);
            Assert.IsTrue(Slot.Entities.All(IsFaceShown));
            var points = Slot.Entities.Select(card => GetViewport(card).x).ToArray();
            Assert.That(points, Is.Ordered);
            Assert.IsFalse(m_Inventory.CanScroll);

            m_Inventory.Toggle();

            Assert.IsFalse(m_Inventory.IsOpen);
            Assert.IsFalse(Slot.Entities.Any(IsFaceShown));
            Assert.AreEqual(3, Slot.Count);
        }

        // В модели рубашкой вверх: в колоде - как остальные, в ряду - как в модели
        [Test]
        public void FaceDownInModel_DeckShowsBack()
        {
            Enter(1);
            var card = m_Cards.Place(m_Kit.Plain, Slot, faceUp: false);
            m_Inventory.Toggle();
            Assert.IsFalse(IsFaceShown(card));

            m_Inventory.Toggle();
            Assert.IsFalse(IsFaceShown(card));
        }

        // Скрипт перевернул карту в колоде: видна рубашка, в ряду - сторона из модели
        [Test]
        public void TurnedInDeck_ShowsBack_RowAsInModel([Values] bool faceUp)
        {
            Enter(1);
            var card = m_Cards.Place(m_Kit.Plain, Slot, faceUp: !faceUp);

            CardSession.Complete(m_Cards.Cards.SetFaceUp(card, faceUp));
            Assert.AreEqual(faceUp, CardSession.IsFaceUp(card));
            Assert.IsFalse(IsFaceShown(card));

            m_Inventory.Toggle();
            Assert.AreEqual(faceUp, IsFaceShown(card));

            CardSession.Complete(m_Cards.Cards.SetFaceUp(card, !faceUp));
            Assert.AreEqual(!faceUp, IsFaceShown(card));

            m_Inventory.Toggle();
            Assert.IsFalse(IsFaceShown(card));
        }

        // Немного карт - обычная пауза, много - вся очередь не дольше, чем у них
        [Test]
        public void FoldInterval_ManyCards_Shorter()
        {
            Enter(0);
            JsonUtility.FromJsonOverwrite("{\"m_FoldTime\":0.2,\"m_MaxFoldInterval\":0.02}", Layout);

            Assert.AreEqual(0.02f, Layout.GetFoldInterval(0));
            Assert.AreEqual(0.02f, Layout.GetFoldInterval(5));
            Assert.AreEqual(0.005f, Layout.GetFoldInterval(Many), 0.0001f);
        }

        // Места в ряду считаются по показанным картам
        [Test]
        public void CardWithoutView_SkippedInRow()
        {
            var broken = new GameObject("Broken").AddComponent<CardView>();
            try
            {
                m_Kit.Gamma.ComponentList.Add(new CardVisualSettings(null, null, null, prefab: broken));
                Enter(1);
                LogAssert.Expect(LogType.Exception, new Regex("'Broken' has empty animation nodes"));
                var hidden = m_Cards.Slots.Create(m_Kit.Gamma, Slot);
                var last = m_Cards.Slots.Create(m_Kit.Plain, Slot);
                m_Inventory.Toggle();

                CollectionAssert.AreEqual(new[] { Slot.Entities[0], last }, m_Inventory.VisibleCards);
                Assert.AreSame(last, m_Inventory.SelectNext(Slot.Entities[0], 1));
                Assert.IsFalse(m_Inventory.Contains(hidden));
                Assert.IsNull(m_Inventory.SelectNext(hidden, 1));
            }
            finally
            {
                Object.DestroyImmediate(broken.gameObject);
            }
        }

#endregion


#region Scrolling

        [Test]
        public void ManyCards_HiddenBelowScreen_ScrollShowsLast()
        {
            Enter(Many);
            m_Inventory.Toggle();
            Assert.IsTrue(m_Inventory.CanScroll);
            AssertVisible(Slot.Entities[0]);

            m_Inventory.ScrollByWheel(-1000f);
            AssertVisible(Slot.Entities[Many - 1]);

            m_Inventory.ScrollByWheel(1000f);
            AssertVisible(Slot.Entities[0]);
        }

        // Карта видна, а все, кроме видимых, - ниже экрана
        private void AssertVisible(Entity expected)
        {
            var visible = m_Inventory.VisibleCards.ToList();
            Assert.Contains(expected, visible);
            Assert.Less(visible.Count, Many);
            foreach (var card in Slot.Entities)
            {
                var point = GetViewport(card);
                Assert.That(point.x, Is.InRange(0f, 1f));
                if (visible.Contains(card))
                    Assert.Greater(point.y, 0f);
            }

            var hidden = Slot.Entities.Where(card => GetViewport(card).y < -0.1f).ToList();
            Assert.GreaterOrEqual(hidden.Count, Many - visible.Count - 2, "one card at each end can be on its way down");
        }

        [Test]
        public void FewCards_ScrollDoesNothing()
        {
            Enter(3);
            m_Inventory.Toggle();
            var position = GetPosition(Slot.Entities[0]);

            m_Inventory.ScrollByWheel(-1f);
            m_Inventory.Drag(GetRay(new Vector2(0.5f, 0.1f)), GetRay(new Vector2(0.2f, 0.1f)));

            Assert.AreEqual(position, GetPosition(Slot.Entities[0]));
        }

        [Test]
        public void Drag_CardStaysUnderPointer()
        {
            Enter(Many);
            m_Inventory.Toggle();
            m_Inventory.ScrollByWheel(-5f);
            var card = m_Inventory.VisibleCards.ElementAt(3);
            var from = GetViewport(card);
            var to = from + Vector2.left * 0.05f;

            m_Inventory.Drag(GetRay(from), GetRay(to));

            Assert.That(GetViewport(card).x, Is.EqualTo(to.x).Within(0.01f));
        }

        [Test]
        public void SelectNext_ScrollsToCard_StopsAtEnds()
        {
            Enter(Many);
            m_Inventory.Toggle();
            var card = Slot.Entities[0];
            Assert.AreSame(card, m_Inventory.SelectNext(card, -1));

            for (var i = 1; i < Many; i++)
            {
                card = m_Inventory.SelectNext(card, 1);
                Assert.AreSame(Slot.Entities[i], card);
                Assert.Contains(card, m_Inventory.VisibleCards.ToList());
            }

            Assert.AreSame(card, m_Inventory.SelectNext(card, 1));
        }

#endregion


#region Interaction

        [Test]
        public void DeckPlace_StaysWhenOpen()
        {
            Enter(3);
            var deck = GetRay(GetViewport(Slot.Entities[0]));
            var center = GetRay(new Vector2(0.5f, 0.5f));
            Assert.IsTrue(m_Inventory.IsDeck(deck));
            Assert.IsFalse(m_Inventory.IsDeck(center));

            m_Inventory.Toggle();

            Assert.IsTrue(m_Inventory.IsDeck(deck));
            Assert.IsTrue(Layout.Deck.gameObject.activeInHierarchy);
            Assert.Less(GetViewport(Slot.Entities[2]).x, Camera.WorldToViewportPoint(Layout.Deck.position).x);
        }

        [Test]
        public void ClosedCard_NotTakenHoveredOrInspected()
        {
            Enter(3);
            var card = Slot.Entities[2];
            m_Interaction.Point(card);

            Assert.IsNull(m_Interaction.Focused);
            Assert.IsNull(m_Interaction.Hovered);
            Assert.IsFalse(m_Interaction.TryTake(card));
            Assert.IsFalse(m_Scene.Scope.Get<CardInspector>().TryOpen(card, Camera));
            Assert.IsEmpty(m_Interaction.GetTakeableCards());
        }

        [Test]
        public void Open_TakenCardReturns_ModelUnchanged()
        {
            Enter(3);
            m_Inventory.Toggle();
            var card = Slot.Entities[1];
            var home = GetPosition(card);
            m_Interaction.Point(card);
            Assert.AreSame(card, m_Interaction.Hovered);

            Assert.IsTrue(m_Interaction.TryTake(card));
            m_Interaction.Update(GetRay(new Vector2(0.5f, 0.6f)), Step);
            Assert.AreNotEqual(home, GetPosition(card));

            Assert.IsFalse(m_Interaction.Drop(GetRay(new Vector2(0.5f, 0.6f))));
            Assert.AreEqual(home, GetPosition(card));
            Assert.AreSame(card, Slot.Entities[1]);
        }

        // Выделение тапом нужно, чтобы выбрать место, а мест нет
        [Test]
        public void Open_Tap_DoesNotSelect()
        {
            Enter(3);
            m_Inventory.Toggle();

            m_Interaction.Tap(Slot.Entities[1], GetRay(GetViewport(Slot.Entities[1])));

            Assert.IsNull(m_Interaction.Selected);
        }

        [Test]
        public void Open_Inspected_Returns()
        {
            Enter(3);
            m_Inventory.Toggle();
            var card = Slot.Entities[1];
            var home = GetPosition(card);
            var inspector = m_Scene.Scope.Get<CardInspector>();

            Assert.IsTrue(inspector.TryOpen(card, Camera));
            m_Inventory.Toggle();
            Assert.IsTrue(m_Inventory.IsOpen, "not available during the inspection");

            inspector.Close();
            Assert.AreEqual(home, GetPosition(card));
        }

        // Отмена: сначала взятая карта, потом ряд
        [Test]
        public void TryCancel_HeldCard_ThenRow_ThenNothing()
        {
            Enter(3);
            m_Inventory.Toggle();
            m_Interaction.TryTake(Slot.Entities[0]);

            Assert.IsTrue(m_Interaction.TryCancel());
            Assert.IsNull(m_Interaction.Held);
            Assert.IsTrue(m_Inventory.IsOpen);

            Assert.IsTrue(m_Interaction.TryCancel());
            Assert.IsFalse(m_Inventory.IsOpen);

            Assert.IsFalse(m_Interaction.TryCancel());
        }

        // Наведенная карта, ушедшая в колоду, больше не приподнята
        [Test]
        public void Close_HoveredCard_Released()
        {
            Enter(3);
            m_Inventory.Toggle();
            m_Interaction.Point(Slot.Entities[1]);

            m_Inventory.Toggle();
            m_Interaction.Point(Slot.Entities[1]);

            Assert.IsNull(m_Interaction.Hovered);
            Assert.IsNull(m_Interaction.Focused);
        }

        [Test]
        public void ScriptRuns_RowAvailable_CardsNot()
        {
            Enter(Many);
            m_Cards.Runner.RunCode("test", own => m_Cards.Gate.Wait(own)).Forget();
            Assert.IsTrue(m_Cards.Runner.HasGameplayRuns);

            m_Inventory.Toggle();
            m_Inventory.ScrollByWheel(-1f);

            Assert.IsTrue(m_Inventory.IsOpen);
            Assert.Greater(Layout.Scroll, 0f);
            Assert.IsFalse(m_Interaction.TryTake(m_Inventory.VisibleCards.First()));

            m_Cards.Gate.Open();
            Assert.IsTrue(m_Interaction.TryTake(m_Inventory.VisibleCards.First()));
        }

        [Test]
        public void InputBlocked_NotToggledOrScrolled()
        {
            Enter(Many);
            m_Inventory.Toggle();
            using (m_Scene.Scope.Get<InputService>().Block(this))
            {
                m_Inventory.ScrollByWheel(-1f);
                Assert.AreEqual(0f, Layout.Scroll);

                m_Inventory.Toggle();
                Assert.IsTrue(m_Inventory.IsOpen);
            }
        }

#endregion


#region Layout changes

        [Test]
        public void CardAddedOrRemoved([Values] bool isOpen)
        {
            Enter(3);
            if (isOpen)
                m_Inventory.Toggle();

            var added = m_Cards.Slots.Create(m_Kit.Plain, Slot);
            Assert.AreEqual(isOpen, IsFaceShown(added));
            var points = Slot.Entities.Select(card => GetViewport(card).x).ToArray();
            if (isOpen)
                Assert.That(points, Is.Ordered);
            else
                Assert.That(points, Is.All.GreaterThan(0.7f));

            m_Cards.Entities.Destroy(Slot.Entities[0]);
            Assert.AreEqual(isOpen, IsFaceShown(added));
        }

        // Прокручено до конца, и карт стало меньше: пустого места в конце ряда нет
        [Test]
        public void CardsRemoved_ScrollFollowsEnd()
        {
            Enter(Many);
            m_Inventory.Toggle();
            m_Inventory.ScrollByWheel(-1000f);
            var end = GetViewport(Slot.Entities[Many - 1]).x;

            m_Cards.Entities.Destroy(Slot.Entities[Many - 1]);

            Assert.That(GetViewport(Slot.Entities[Many - 2]).x, Is.EqualTo(end).Within(0.001f));
        }

        [TestCase(1f)]
        [TestCase(1.78f)]
        [TestCase(2.4f)]
        public void ScreenSizeChanged_DeckInCorner_RowOnScreen(float aspect)
        {
            Enter(Many);
            m_Inventory.Toggle();
            Camera.aspect = aspect;

            m_Inventory.UpdateWidth();

            var deck = Camera.WorldToViewportPoint(Layout.Deck.position);
            Assert.That((1f - deck.x) * aspect, Is.InRange(0.1f, 0.2f), "the distance from the edge in screen heights");
            var visible = m_Inventory.VisibleCards.Select(card => GetViewport(card).x).ToArray();
            Assert.Greater(visible.Length, 2);
            Assert.That(visible, Is.All.InRange(0f, deck.x));
        }

        [Test]
        public void EmptyInventory()
        {
            Enter(0);

            m_Inventory.Toggle();
            m_Inventory.ScrollByWheel(-1f);

            Assert.IsEmpty(m_Inventory.VisibleCards);
            Assert.IsTrue(m_Interaction.TryCancel());
        }

#endregion
    }
}

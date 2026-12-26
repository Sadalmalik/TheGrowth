using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Slots;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Слоты на сцене (<see cref="SlotPresenter"/>): построение из состояния, перемещения, перевороты, создание и уничтожение,
    /// слот без вьюхи, загрузка сохранения, уничтожение области; раскладки.
    /// </summary>
    public sealed class SlotPresenterTests
    {
        private const float Thickness = 0.04f;

        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            LocationTestScene.AddConfig(m_Kit);
            m_Cards = new CardSession(m_Kit);
        }

        [TearDown]
        public void TearDown()
        {
            CloseLocation();
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        [Test]
        public void Init_ShowsCurrentState()
        {
            var low = m_Cards.Place(m_Kit.Plain, "b2");
            var high = m_Cards.Place(m_Kit.Alpha, "b2", faceUp: false);

            var presenter = OpenLocation();

            var cell = presenter.FindSlot(SlotIds.Field("b2"));
            Assert.AreSame(cell.transform, presenter.FindCard(low).transform.parent);
            Assert.AreSame(cell.transform, presenter.FindCard(high).transform.parent);
            Assert.Less(
                presenter.FindCard(low).transform.localPosition.y,
                presenter.FindCard(high).transform.localPosition.y,
                "the next card lies above");
            Assert.Less(presenter.FindCard(high).Flip.up.y, 0f, "face down");
        }

        [Test]
        public void Move_BothSlotsArranged()
        {
            var low = m_Cards.Place(m_Kit.Plain, "b2");
            var high = m_Cards.Place(m_Kit.Alpha, "b2");
            var presenter = OpenLocation();
            var bottom = presenter.FindCard(low).transform.localPosition;

            m_Cards.Slots.Move(low, m_Cards.Cell("a1"));

            var cell = presenter.FindSlot(SlotIds.Field("a1"));
            Assert.AreSame(cell.transform, presenter.FindCard(low).transform.parent);
            Assert.AreEqual(bottom, presenter.FindCard(low).transform.localPosition);
            Assert.AreEqual(bottom, presenter.FindCard(high).transform.localPosition, "the card above went down");
        }

        [Test]
        public void FaceChanged_ViewTurns()
        {
            var card = m_Cards.Place(m_Kit.Plain, "b2");
            var view = OpenLocation().FindCard(card);

            card.GetRequired<CardBrain>().SetFaceUp(false);

            Assert.Less(view.Flip.up.y, 0f);
        }

        [Test]
        public void SlotWithoutView_CardNotShown()
        {
            var card = m_Cards.Place(m_Kit.Plain, "b2");
            var presenter = OpenLocation();

            m_Cards.Slots.Move(card, m_Cards.Slots.Inventory);
            Assert.IsNull(presenter.FindCard(card));

            m_Cards.Slots.Move(card, m_Cards.Cell("a1"));
            Assert.IsNotNull(presenter.FindCard(card));
        }

        [Test]
        public void CreatedAndDestroyed()
        {
            var presenter = OpenLocation();
            var card = m_Cards.Place(m_Kit.Plain, "b2");
            Assert.IsNotNull(presenter.FindCard(card));

            m_Cards.Entities.Destroy(card);

            Assert.IsNull(presenter.FindCard(card));
            Assert.AreEqual(0, m_Scene.Scope.Get<CardViewPool>().CountActive);
        }

        // Ошибка вида карты не прерывает операции модели и показ остальных
        [Test]
        public void BrokenViewPrefab_ModelContinues()
        {
            var broken = new GameObject("Broken").AddComponent<CardView>();
            try
            {
                m_Kit.Gamma.ComponentList.Add(new CardVisualSettings(null, null, null, prefab: broken));
                var presenter = OpenLocation();
                LogAssert.Expect(LogType.Exception, new Regex("'Broken' has empty animation nodes"));
                var card = m_Cards.Slots.Create(m_Kit.Gamma, m_Cards.Cell("b2"));
                var other = m_Cards.Place(m_Kit.Plain, "b2");

                Assert.IsNull(presenter.FindCard(card));
                Assert.IsNotNull(presenter.FindCard(other));

                m_Cards.Entities.Destroy(card);
                Assert.AreEqual(1, m_Cards.Cell("b2").Count);
            }
            finally
            {
                Object.DestroyImmediate(broken.gameObject);
            }
        }

        // Старт из состояния после загрузки дает те же места, что и ход игры
        [Test]
        public void LoadedSave_SamePlacement()
        {
            var presenter = OpenLocation();
            var first = m_Cards.Place(m_Kit.Plain, "b2");
            var second = m_Cards.Place(m_Kit.Alpha, "b2", faceUp: false);
            m_Cards.Place(m_Kit.Beta, m_Cards.Slots.Expedition.Hand);
            m_Cards.Slots.Move(first, m_Cards.Cell("b2"));
            m_Cards.Slots.Move(second, m_Cards.Slots.Expedition.Deck);
            var before = Snapshot(presenter);

            CloseLocation();
            var loaded = m_Kit.Reload(m_Cards.Session);
            m_Cards.Dispose();
            m_Cards = new CardSession(m_Kit, loaded);

            var after = Snapshot(OpenLocation());
            Assert.That(after, Is.EquivalentTo(before));
        }

        [Test]
        public void LocationClosed_NoReaction()
        {
            var card = m_Cards.Place(m_Kit.Plain, "b2");
            OpenLocation();
            var pool = m_Scene.Scope.Get<CardViewPool>();

            CloseLocation();

            Assert.AreEqual(0, pool.CountActive, "the views are back in the pool");
            Assert.DoesNotThrow(() => m_Cards.Slots.Move(card, m_Cards.Cell("a1")));
        }

        [Test]
        public void Curve_CardsAroundMiddle()
        {
            var layout = new GameObject("Curve").AddComponent<CurveLayout>();
            try
            {
                Assert.AreEqual(0f, layout.GetPose(0, 1, Thickness).position.x, 0.0001f, "one card is in the middle");

                var left = layout.GetPose(0, 3, Thickness);
                var right = layout.GetPose(2, 3, Thickness);
                Assert.AreEqual(-right.position.x, left.position.x, 0.0001f);
                Assert.Less(left.position.x, 0f);
                Assert.Less((left.rotation * Vector3.forward).x, 0f, "the fan opens outwards");
                Assert.Greater((left.rotation * Vector3.up).y, 0.99f, "face to the viewer");
                Assert.Less(layout.GetSortingOrder(0), layout.GetSortingOrder(1));
                Assert.GreaterOrEqual(layout.GetPose(0, 20, Thickness).position.x, -3.0001f, "many cards stay on the curve");
            }
            finally
            {
                Object.DestroyImmediate(layout.gameObject);
            }
        }

        [Test]
        public void Curve_UprightColumn_AlignedToEnd()
        {
            var layout = new GameObject("Curve").AddComponent<CurveLayout>();
            try
            {
                JsonUtility.FromJsonOverwrite(
                    "{\"m_Start\":{\"x\":0,\"y\":0,\"z\":2},\"m_Pivot\":{\"x\":0,\"y\":0,\"z\":0}," +
                    "\"m_End\":{\"x\":0,\"y\":0,\"z\":-2},\"m_MaxStep\":0.25,\"m_Alignment\":1,\"m_Upright\":true}",
                    layout);

                foreach (int count in new[] { 1, 3, 20 })
                {
                    var last = layout.GetPose(count - 1, count, Thickness);
                    Assert.AreEqual(-2f, last.position.z, 0.0001f, "the last is at the end");
                }

                Assert.AreEqual(0f, layout.GetPose(0, 3, Thickness).position.z, 0.0001f, "two steps from the end");
                Assert.AreEqual(2f, layout.GetPose(0, 20, Thickness).position.z, 0.0001f, "many cards fill the curve");
                Assert.AreEqual(Quaternion.identity, layout.GetPose(0, 3, Thickness).rotation);
            }
            finally
            {
                Object.DestroyImmediate(layout.gameObject);
            }
        }

        // Карта: слот, место в слоте, сторона
        private Dictionary<int, string> Snapshot(SlotPresenter presenter)
        {
            return m_Cards.Slots.Slots
                .SelectMany(slot => slot.Entities)
                .Where(entity => presenter.FindCard(entity) != null)
                .ToDictionary(entity => entity.InstanceId, entity => Describe(presenter.FindCard(entity)));
        }

        private static string Describe(CardView view)
        {
            return $"{view.transform.parent.name} {view.transform.localPosition} {view.transform.localRotation} {view.Flip.up}";
        }

        private SlotPresenter OpenLocation()
        {
            m_Scene = new LocationTestScene(m_Cards);
            return m_Scene.Presenter;
        }

        private void CloseLocation()
        {
            m_Scene?.Dispose();
            m_Scene = null;
        }
    }
}

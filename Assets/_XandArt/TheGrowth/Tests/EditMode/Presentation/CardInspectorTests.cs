using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Cards;
using TheGrowth.Presentation.Cards;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Presentation
{
    // Осмотр карты: карта перед камерой, ввод заблокирован; возврат в слот, кто бы его ни закончил
    public sealed class CardInspectorTests
    {
        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private Camera m_Camera;
        private CardInspector m_Inspector;
        private Entity m_Hero;
        private Entity m_FaceDown;

        private CardInspection Inspection => m_Cards.Session.Get<CardInspection>();
        private bool IsInputBlocked => m_Scene.Scope.Get<InputService>().IsBlocked;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            LocationTestScene.AddConfig(m_Kit);
            m_Kit.Deck();
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            m_Hero = m_Cards.Slots.Create(m_Kit.Hero, m_Cards.Slots.Inventory);
            CardSession.Complete(m_Cards.Expedition.Start(m_Kit.Location, m_Hero));
            m_FaceDown = m_Cards.Place(m_Kit.Plain, "a2", faceUp: false);
            m_Scene = new LocationTestScene(m_Cards);
            m_Inspector = m_Scene.Scope.Get<CardInspector>();
            m_Camera = new GameObject("Camera").AddComponent<Camera>();
            m_Camera.transform.SetPositionAndRotation(new Vector3(0f, 10f, -2f), Quaternion.Euler(80f, 0f, 0f));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Camera.gameObject);
            m_Scene.Dispose();
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        [Test]
        public void Open_CardFacesCamera_FieldIsUnavailable()
        {
            Assert.IsTrue(m_Inspector.TryOpen(m_Hero, m_Camera));

            var card = m_Scene.Presenter.FindCard(m_Hero).transform;
            var viewport = m_Camera.WorldToViewportPoint(card.position);
            Assert.That(viewport.y, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(viewport.z, Is.GreaterThan(m_Camera.nearClipPlane));
            Assert.That(Vector3.Dot(card.up, m_Camera.transform.forward), Is.EqualTo(-1f).Within(0.001f));
            Assert.AreSame(m_Hero, Inspection.Card);
            Assert.IsTrue(IsInputBlocked);
            Assert.IsFalse(m_Scene.Scope.Get<CardInteraction>().TryTake(m_Hero));
        }

        [Test]
        public void Texts_FromCard_NoTitle_Id()
        {
            m_Kit.Alpha.ComponentList.Add(new CardTextsSettings("Title", "Description"));
            var card = m_Cards.Place(m_Kit.Alpha, "a3");

            Assert.AreEqual("Title", CardTexts.GetTitle(card));
            Assert.AreEqual("Description", CardTexts.GetDescription(card));
            Assert.AreEqual("Hero", CardTexts.GetTitle(m_Hero));
            Assert.IsNull(CardTexts.GetDescription(m_Hero));
        }

        [Test]
        public void FaceDownOrHeldCard_IsNotInspected()
        {
            Assert.IsFalse(m_Inspector.TryOpen(m_FaceDown, m_Camera));

            Assert.IsTrue(m_Scene.Scope.Get<CardInteraction>().TryTake(m_Hero));
            Assert.IsFalse(m_Inspector.TryOpen(m_Hero, m_Camera));
            Assert.IsFalse(IsInputBlocked);
        }

        [Test]
        public void Open_SelectedCard_Deselected()
        {
            var interaction = m_Scene.Scope.Get<CardInteraction>();
            interaction.Tap(m_Hero, new Ray(Vector3.up, Vector3.down));
            Assert.AreSame(m_Hero, interaction.Selected);

            Assert.IsTrue(m_Inspector.TryOpen(m_Hero, m_Camera));

            Assert.IsNull(interaction.Selected);
        }

        [Test]
        public void ClosedByUI_CardReturnsToSlot()
        {
            m_Inspector.TryOpen(m_Hero, m_Camera);
            m_Inspector.Rotate(new Vector2(0.2f, 0.1f));

            Inspection.Close();

            var view = m_Scene.Presenter.FindCard(m_Hero);
            var slot = m_Scene.Presenter.FindSlot(m_Cards.Slots.GetSlot(m_Hero).Id);
            Assert.IsFalse(m_Inspector.IsOpen);
            Assert.IsFalse(IsInputBlocked);
            Assert.That(Vector3.Distance(view.transform.position, slot.transform.position), Is.LessThan(0.1f));
            Assert.AreEqual(Quaternion.identity, view.Tilt.localRotation);
        }

        [Test]
        public void LocationClosed_InspectionEnds()
        {
            m_Inspector.TryOpen(m_Hero, m_Camera);
            var input = m_Scene.Scope.Get<InputService>();

            m_Scene.Scope.Dispose();

            Assert.IsNull(Inspection.Card);
            Assert.IsFalse(input.IsBlocked);
        }
    }
}

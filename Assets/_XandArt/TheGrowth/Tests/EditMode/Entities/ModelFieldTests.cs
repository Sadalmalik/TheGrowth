using System.Collections;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Model.Decks;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Entities
{
    // Поле конфига сущности на примере карты-заполнителя колоды: вид, Undo, перетаскивание, список вместо окна выбора Unity
    public sealed class ModelFieldTests
    {
        private static readonly ModelKindAttribute CardKind = new ModelKindAttribute(EntityKind.Card);

        private CardTestKit m_Kit;
        private DeckModel m_Deck;
        private SerializedObject m_Serialized;
        private ModelField m_Field;

        private ObjectField Input => m_Field.Q<ObjectField>();

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            m_Deck = m_Kit.Deck();
            m_Serialized = new SerializedObject(m_Deck);
            m_Field = new ModelField(m_Serialized.FindProperty("m_FillerCard"), CardKind, "Filler Card");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var popup in Resources.FindObjectsOfTypeAll<SearchPopup>())
                popup.Close();

            Undo.ClearUndo(m_Deck);
            m_Serialized.Dispose();
            m_Kit.Dispose();
        }

        [Test]
        public void Set_Card_Undo()
        {
            ControlsTestKit.Step(() => m_Field.SetModel(m_Kit.Herb));
            Assert.AreEqual(m_Kit.Herb, m_Deck.FillerCard);
            Assert.AreEqual(m_Kit.Herb, Input.value);

            Undo.PerformUndo();

            Assert.IsNull(m_Deck.FillerCard);
        }

        [Test]
        public void Set_OtherKind_KeepsValue()
        {
            m_Field.SetModel(m_Kit.Herb);

            m_Field.SetModel(m_Kit.Poison);

            Assert.AreEqual(m_Kit.Herb, m_Deck.FillerCard);
            Assert.AreEqual(m_Kit.Herb, Input.value);
        }

        [Test]
        public void OtherKindInAsset_Error()
        {
            m_Deck.SetFillerCard(m_Kit.Poison);
            m_Serialized.Update();
            m_Field.Refresh();

            Assert.IsTrue(ControlsTestKit.HasError(m_Field));
            Assert.AreEqual("'Poison' is a modifier, expected card", m_Field.tooltip);
            m_Field.SetModel(null);
            Assert.IsFalse(ControlsTestKit.HasError(m_Field));
        }

        [Test]
        public void Items_OnlyCards_NoteAndCurrent()
        {
            var card = ModelPicker.FindModels(CardKind)[0];

            var items = ModelPicker.CreateItems(CardKind, card, model => model == card ? "2" : null, canClear: true);

            Assert.IsNull(items[0].Value);
            Assert.AreEqual("None", items[0].Name);
            Assert.That(
                items.Skip(1).Select(item => ((EntityModel)item.Value).Kind),
                Is.All.EqualTo(EntityKind.Card));
            Assert.AreEqual(card, items.Single(item => item.IsCurrent).Value);
            Assert.AreEqual("2", items.Single(item => item.Note != null).Note);
        }

        // Перетаскивание: модификатор поле отклоняет, карту принимает
        [UnityTest]
        public IEnumerator Window_Drag_OnlyCard()
        {
            var window = ControlsTestKit.OpenWindow(m_Field);
            try
            {
                yield return null;
                Drag(m_Kit.Poison);
                Assert.AreEqual(DragAndDropVisualMode.Rejected, DragAndDrop.visualMode);
                Assert.IsNull(m_Deck.FillerCard);

                // Поле без сценовых объектов принимает только ассеты проекта
                var card = ModelPicker.FindModels(CardKind)[0];
                Drag(card);
                Assert.AreEqual(card, m_Deck.FillerCard);
            }
            finally
            {
                window.Close();
            }
        }

        // Кружок открывает список с поиском, а не окно выбора Unity
        [UnityTest]
        public IEnumerator Window_Selector_OpensSearchPopup()
        {
            var window = ControlsTestKit.OpenWindow(m_Field);
            try
            {
                for (var i = 0; i < 100 && !ControlsTestKit.IsLaidOut(m_Field); i++)
                    yield return null;

                ControlsTestKit.Click(m_Field.Q(className: ObjectField.selectorUssClassName));

                Assert.AreEqual(1, Resources.FindObjectsOfTypeAll<SearchPopup>().Length);
                var windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
                Assert.IsEmpty(windows.Where(item => item.GetType().Name == "ObjectSelector" && item.hasFocus));
            }
            finally
            {
                window.Close();
            }
        }

        private void Drag(Object asset)
        {
            var target = m_Field.Q(className: ObjectField.objectUssClassName);
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = new[] { asset };
            using (var evt = DragUpdatedEvent.GetPooled())
            {
                evt.target = target;
                target.SendEvent(evt);
            }

            using (var evt = DragPerformEvent.GetPooled())
            {
                evt.target = target;
                target.SendEvent(evt);
            }
        }
    }
}

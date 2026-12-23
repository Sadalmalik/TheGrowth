using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Decks;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Locations;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Decks
{
    // Инспектор колоды в окне: порядок полей, ошибки у своих ячеек, итог, добавление карты, Undo; список локаций
    public sealed class DeckInspectorTests
    {
        private const double WaitSeconds = 5;
        private const double TrackingDelay = 0.3;

        private CardTestKit m_Kit;
        private DeckModel m_Deck;
        private DeckModelEditor m_Editor;
        private EditorWindow m_Window;
        private VisualElement m_Root;

        private List<VisualElement> Cells => m_Root.Query(className: "growth-table__cell").ToList();

        private string Totals => m_Root.Q(className: "growth-table__footer").Q<Label>().text;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Window != null)
                m_Window.Close();

            if (m_Editor != null)
                Object.DestroyImmediate(m_Editor);

            Undo.ClearUndo(m_Kit.Location);
            Undo.ClearUndo(m_Kit.Graph);
            if (m_Deck != null)
                Undo.ClearUndo(m_Deck);

            m_Kit.Dispose();
        }

        private IEnumerator Open(params DeckEntry[] entries)
        {
            m_Deck = m_Kit.Deck(entries);
            m_Editor = (DeckModelEditor)UnityEditor.Editor.CreateEditor(m_Deck);
            m_Root = new InspectorElement(m_Editor);
            m_Window = ControlsTestKit.OpenWindow(m_Root);
            yield return Wait(() => m_Root.Query<IntegerField>().ToList().Count == entries.Length);

            // Правку до первого опроса объекта слежение не замечает
            var tracked = EditorApplication.timeSinceStartup + TrackingDelay;
            yield return Wait(() => EditorApplication.timeSinceStartup > tracked);
        }

        // Привязки обновляются по времени, а не по кадрам
        private static IEnumerator Wait(Func<bool> isDone)
        {
            var end = EditorApplication.timeSinceStartup + WaitSeconds;
            while (!isDone() && EditorApplication.timeSinceStartup < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator Filler_BeforeTable_Totals()
        {
            yield return Open(new DeckEntry(m_Kit.Herb, 19), new DeckEntry(m_Kit.Herb, 4, keepInDeck: true));

            var filler = m_Root.Q<ModelField>();
            Assert.AreEqual("Filler Card", filler.Q<ObjectField>().label);
            Assert.IsNull(filler.GetFirstAncestorOfType<PropertyTable>());
            Assert.Less(filler.parent.IndexOf(filler), filler.parent.IndexOf(m_Root.Q<PropertyTable>()));
            StringAssert.Contains("On field <b>19</b>", Totals);
            StringAssert.Contains("In deck 4", Totals);
        }

        // Количество 0 из ассета показано как есть и само не исправляется
        [UnityTest]
        public IEnumerator RowErrors_AtOwnFields()
        {
            yield return Open(new DeckEntry(null), new DeckEntry(m_Kit.Monster, 0), new DeckEntry(m_Kit.Herb));

            Assert.That(
                Cells.Select(cell => cell.tooltip),
                Is.EqualTo(new[]
                {
                    "no card config",
                    "",
                    "",
                    "",
                    "count is 0, at least 1 is expected",
                    "",
                    "",
                    "",
                    "",
                }));
            Assert.IsTrue(ControlsTestKit.HasError(Cells[0]));
            Assert.IsTrue(ControlsTestKit.HasError(Cells[4]));
            Assert.AreEqual(0, Cells[4].Q<IntegerField>().value);
            Assert.AreEqual(0, m_Deck.Entries[1].Count);

            Cells[4].Q<IntegerField>().value = 3;
            yield return Wait(() => !ControlsTestKit.HasError(Cells[4]));

            Assert.AreEqual(3, m_Deck.Entries[1].Count);
            Assert.IsFalse(ControlsTestKit.HasError(Cells[4]));
            StringAssert.Contains("<b>4</b>", Totals);
        }

        [UnityTest]
        public IEnumerator AddCard_NewRowWithCountOne_Undo()
        {
            yield return Open(new DeckEntry(m_Kit.Monster, 6, keepInDeck: true));

            ControlsTestKit.Step(() => m_Editor.AddCard(m_Kit.Herb));
            Assert.AreEqual("Herb x1", m_Deck.Entries[1].ToString());
            StringAssert.Contains("<b>1</b>", Totals);

            Undo.PerformUndo();
            yield return Wait(() => m_Root.Q<PropertyTable>().RowCount == 1);

            Assert.AreEqual(1, m_Deck.Entries.Count);
            Assert.AreEqual(1, m_Root.Q<PropertyTable>().RowCount);
            StringAssert.Contains("<b>0</b>", Totals);
        }

        // Каждая правка полей строки - шаг Undo, поля показывают отмену
        [UnityTest]
        public IEnumerator RowFields_Undo()
        {
            yield return Open(new DeckEntry(m_Kit.Monster, 6));

            ControlsTestKit.Step(() => Cells[0].Q<ModelField>().SetModel(m_Kit.Herb));
            ControlsTestKit.Step(() => Cells[1].Q<IntegerField>().value = 2);
            ControlsTestKit.Step(() => Cells[2].Q<Toggle>().value = true);
            yield return null;
            Assert.AreEqual("Herb x2, keep in deck", m_Deck.Entries[0].ToString());

            Undo.PerformUndo();
            Assert.AreEqual("Herb x2", m_Deck.Entries[0].ToString());
            Undo.PerformUndo();
            Assert.AreEqual("Herb x6", m_Deck.Entries[0].ToString());
            Undo.PerformUndo();
            Assert.AreEqual("Monster x6", m_Deck.Entries[0].ToString());
            yield return Wait(() => Cells[0].Q<ObjectField>().value == m_Kit.Monster);

            Assert.AreEqual(m_Kit.Monster, Cells[0].Q<ObjectField>().value);
            Assert.AreEqual(6, Cells[1].Q<IntegerField>().value);
            Assert.IsFalse(Cells[2].Q<Toggle>().value);
        }

        [UnityTest]
        public IEnumerator SeveralDecks_OnlyFiller()
        {
            m_Deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb));
            var other = m_Kit.Deck(new DeckEntry(m_Kit.Monster));
            other.SetFillerCard(m_Kit.Plain);
            m_Editor = (DeckModelEditor)UnityEditor.Editor.CreateEditor(new Object[] { m_Deck, other });
            m_Root = new InspectorElement(m_Editor);
            m_Window = ControlsTestKit.OpenWindow(m_Root);
            yield return null;

            Assert.IsTrue(m_Root.Q<ObjectField>().showMixedValue);
            Assert.AreEqual(0, m_Root.Q<PropertyTable>().RowCount);
            Assert.IsNull(m_Root.Q<DeckLocationList>());
            m_Root.Q<ModelField>().SetModel(m_Kit.Herb);
            Assert.AreEqual(m_Kit.Herb, m_Deck.FillerCard);
            Assert.AreEqual(m_Kit.Herb, other.FillerCard);
        }

#region Locations

        [UnityTest]
        public IEnumerator Locations_OnlyWithThisDeck()
        {
            m_Deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb, 2));
            var other = m_Kit.Content.Asset<DeckModel>("Other");

            var list = new DeckLocationList(m_Deck, () => new[] { m_Kit.Location });
            var unused = new DeckLocationList(other, () => new[] { m_Kit.Location });
            var root = new VisualElement();
            root.Add(list);
            root.Add(unused);
            m_Window = ControlsTestKit.OpenWindow(root);
            yield return null;

            Assert.That(
                list.Q(className: "growth-deck-location").Query<Label>().ToList().Select(label => label.text),
                Is.EqualTo(new[] { "Field", "9 cells for cards", "7 empty" }));
            Assert.IsNull(unused.Q(className: "growth-deck-location"));
            Assert.AreEqual("Not used by any location", unused.Q<Label>(className: "growth-table__empty").text);
        }

        // Граф и локацию правят в другом окне: список обновляется сам
        [UnityTest]
        public IEnumerator Locations_FollowGraphAndLocation()
        {
            m_Deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb, 2));
            var list = new DeckLocationList(m_Deck, () => new[] { m_Kit.Location });
            m_Window = ControlsTestKit.OpenWindow(list);
            yield return null;

            Undo.RecordObject(m_Kit.Graph, "Clear Tags");
            m_Kit.Graph.FindSlot("a1").TagList.Clear();
            Undo.FlushUndoRecordObjects();
            yield return Wait(() => Result(list) == "can't deal");
            Assert.AreEqual("can't deal", Result(list));

            Undo.PerformUndo();
            yield return Wait(() => Result(list) == "7 empty");
            Assert.AreEqual("7 empty", Result(list));

            var serialized = new SerializedObject(m_Kit.Location);
            serialized.FindProperty("m_Deck").objectReferenceValue = null;
            serialized.ApplyModifiedProperties();
            yield return Wait(() => Result(list) == null);
            Assert.IsNull(Result(list));
        }

        // Правки сцены и колоды (о ней сообщает инспектор) строки не пересоздают
        [UnityTest]
        public IEnumerator Locations_OtherChanges_KeepRows()
        {
            m_Deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb, 2));
            var list = new DeckLocationList(m_Deck, () => new[] { m_Kit.Location });
            m_Window = ControlsTestKit.OpenWindow(list);
            yield return null;
            var row = list.Q(className: "growth-deck-location");
            var published = 0;
            ObjectChangeEvents.ObjectChangeEventsHandler count = (ref ObjectChangeEventStream _) => published++;
            ObjectChangeEvents.changesPublished += count;
            var sceneObject = new GameObject("Changed");
            try
            {
                Undo.RegisterCreatedObjectUndo(sceneObject, "Create");
                Undo.RecordObject(m_Deck, "Change Count");
                m_Deck.EntryList[0] = new DeckEntry(m_Kit.Herb, 5);
                Undo.FlushUndoRecordObjects();
                yield return Wait(() => published > 0);
                yield return null;

                Assert.Greater(published, 0);
                Assert.AreSame(row, list.Q(className: "growth-deck-location"));
            }
            finally
            {
                ObjectChangeEvents.changesPublished -= count;
                Undo.ClearUndo(sceneObject);
                Object.DestroyImmediate(sceneObject);
            }
        }

        // Пока вкладку не видно, список не следит за правками
        [UnityTest]
        public IEnumerator Locations_BackToTab_Reloads()
        {
            m_Deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb, 2));
            var locations = new LocationModel[0];
            var list = new DeckLocationList(m_Deck, () => locations);
            m_Window = ControlsTestKit.OpenWindow(list);
            yield return null;
            Assert.IsNull(Result(list));

            list.RemoveFromHierarchy();
            locations = new[] { m_Kit.Location };
            m_Window.rootVisualElement.Add(list);
            yield return Wait(() => Result(list) != null);

            Assert.AreEqual("7 empty", Result(list));
        }

        [UnityTest]
        public IEnumerator Locations_Click_Selects()
        {
            m_Deck = m_Kit.Deck(new DeckEntry(m_Kit.Herb, 2));
            var list = new DeckLocationList(m_Deck, () => new[] { m_Kit.Location });
            m_Window = ControlsTestKit.OpenWindow(list);
            var selected = Selection.activeObject;
            try
            {
                yield return Wait(() => ControlsTestKit.IsLaidOut(list));
                ControlsTestKit.Click(list.Q(className: "growth-deck-location"));

                Assert.AreEqual(m_Kit.Location, Selection.activeObject);
            }
            finally
            {
                Selection.activeObject = selected;
            }
        }

        private static string Result(DeckLocationList list)
        {
            return list.Q<Label>(className: "growth-deck-location__result")?.text;
        }

#endregion
    }
}

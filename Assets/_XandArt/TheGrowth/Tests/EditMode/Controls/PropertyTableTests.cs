using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Controls;
using TheGrowth.Model.Decks;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Controls
{
    // Таблица: порядок, удаление, добавление, выбор строки, ошибки ячеек, слежение за объектом
    public sealed class PropertyTableTests
    {
        private ControlsTestKit m_Kit;

        private string Names => string.Concat(m_Kit.Model.Variables.Select(variable => variable.Name));

        [SetUp]
        public void SetUp()
        {
            m_Kit = new ControlsTestKit(
                null,
                new EntityVariable("a", "1"),
                new EntityVariable("b", "2"),
                new EntityVariable("c", "3"));
        }

        [TearDown]
        public void TearDown()
        {
            m_Kit.Dispose();
        }

        private PropertyTable Table(string title = null)
        {
            return new PropertyTable(
                m_Kit.VariablesProperty,
                "Rows",
                new PropertyTableColumn(title, 100f, row => new PropertyField(row.FindPropertyRelative("m_Name"), ""))
                {
                    GetError = (row, index) =>
                        row.FindPropertyRelative("m_Name").stringValue == "bad" ? $"row {index} is bad" : null,
                },
                new PropertyTableColumn(null, 0f, row => new PropertyField(row.FindPropertyRelative("m_Value"), "")));
        }

#region Reorder

        [TestCase(-5f, 0)]
        [TestCase(11f, 0)]
        [TestCase(13f, 1)]
        [TestCase(60f, 2)]
        [TestCase(500f, 3)]
        public void InsertIndex_ByRowMiddle(float pointer, int expected)
        {
            // Вторая строка раскрыта
            var rows = new List<Rect>
            {
                new Rect(0f, 0f, 100f, 24f),
                new Rect(0f, 24f, 100f, 60f),
                new Rect(0f, 84f, 100f, 24f),
            };

            Assert.AreEqual(expected, RowReorderTool.GetInsertIndex(rows, pointer));
        }

        [TestCase(1, 0, 0)]
        [TestCase(1, 1, 1)]
        [TestCase(1, 2, 1)]
        [TestCase(1, 3, 2)]
        public void TargetIndex_CountsMovedRow(int from, int insertIndex, int expected)
        {
            Assert.AreEqual(expected, RowReorderTool.GetTargetIndex(from, insertIndex));
        }

        [TestCase(0, 2, "bca")]
        [TestCase(2, 0, "cab")]
        [TestCase(1, 1, "abc")]
        public void Move_ReordersArray_SelectionFollows(int from, int to, string expected)
        {
            var table = Table();
            table.CreateDetails = _ => new Label("details");
            for (var selected = 0; selected < 3; selected++)
            {
                table.SelectedIndex = selected;
                var name = Names[selected];
                Undo.IncrementCurrentGroup();
                table.MoveRow(from, to);

                Assert.AreEqual(expected, Names);
                Assert.AreEqual(name, Names[table.SelectedIndex]);
                if (from == to)
                    continue;

                Undo.PerformUndo();
                Assert.AreEqual("abc", Names);
                table.Refresh();
            }
        }

#endregion


#region Rows

        [Test]
        public void Append_ClearsCopiedValues_Selects()
        {
            var table = Table();
            table.CreateDetails = row => new Label(row.FindPropertyRelative("m_Name").stringValue);

            ControlsTestKit.Step(() => table.AppendRow(row => row.FindPropertyRelative("m_Name").stringValue = "d"));

            Assert.AreEqual("d", m_Kit.Model.Variables[3].ToString());
            Assert.AreEqual(3, table.SelectedIndex);
            Assert.AreEqual("d", table.Q<Label>(className: "growth-table__details").text);
            Undo.PerformUndo();
            Assert.AreEqual("abc", Names);
        }

        [Test]
        public void Append_ClearsNestedLists()
        {
            var declarations = ScriptableObject.CreateInstance<VariableDeclarations>();
            try
            {
                var first = new VariableDeclaration("gold", VariableScope.Card, VariableType.String, "x", "text", "money");
                declarations.SetVariables(new[] { first });
                using (var serialized = new SerializedObject(declarations))
                {
                    var table = new PropertyTable(serialized.FindProperty("m_Variables"), "Variables");

                    table.AppendRow();

                    var added = declarations.Variables[1];
                    Assert.AreEqual("", added.Name + added.DefaultText + added.Description);
                    Assert.AreEqual(VariableScope.Game, added.Scope);
                    Assert.AreEqual(VariableType.Bool, added.Type);
                    Assert.IsEmpty(added.PreviousNames);
                    Assert.That(declarations.Variables[0].PreviousNames, Is.EqualTo(new[] { "money" }));
                }
            }
            finally
            {
                Undo.ClearUndo(declarations);
                Object.DestroyImmediate(declarations);
            }
        }

        // Новая строка - новый экземпляр: действуют начальные значения полей класса
        [Test]
        public void Append_UsesFieldInitializers()
        {
            var deck = ScriptableObject.CreateInstance<DeckModel>();
            try
            {
                deck.EntryList.Add(new DeckEntry(m_Kit.Model, 5, keepInDeck: true));
                using (var serialized = new SerializedObject(deck))
                {
                    var table = new PropertyTable(serialized.FindProperty("m_Entries"), "Entries");

                    table.AppendRow();

                    Assert.AreEqual("<none> x1", deck.Entries[1].ToString());
                    Assert.AreEqual(5, deck.Entries[0].Count);
                }
            }
            finally
            {
                Undo.ClearUndo(deck);
                Object.DestroyImmediate(deck);
            }
        }

        [Test]
        public void ErrorsUpdating_OncePerUpdate_BeforeCells()
        {
            var checks = 0;
            var table = new PropertyTable(
                m_Kit.VariablesProperty,
                "Rows",
                new PropertyTableColumn(null, 0f, _ => new Label()) { GetError = (_, index) => $"{checks}: {index}" });

            table.ErrorsUpdating = () => checks++;
            Assert.AreEqual(1, checks, "updated when set");
            table.Refresh();

            Assert.AreEqual(2, checks);
            Assert.That(
                table.Query(className: "growth-table__cell").ToList().Select(cell => cell.tooltip),
                Is.EqualTo(new[] { "2: 0", "2: 1", "2: 2" }));
        }

        [Test]
        public void MultipleObjects_Note_NoButtons()
        {
            using (var other = new ControlsTestKit(null, new EntityVariable("z")))
            using (var serialized = new SerializedObject(new Object[] { m_Kit.Model, other.Model }))
            {
                var table = new PropertyTable(serialized.FindProperty("m_Variables"), "Rows");
                table.Refresh();

                Assert.IsNull(table.Q<Button>());
                Assert.AreEqual(0, table.RowCount);
                Assert.IsNotNull(table.Query<Label>().Where(label => label.text.StartsWith("Multi-object")).First());
            }
        }

        [TestCase(0, 1, 0)]
        [TestCase(1, 1, -1)]
        [TestCase(2, 1, 1)]
        public void Remove_SelectionKeepsRow(int selected, int removed, int expected)
        {
            var table = Table();
            table.CreateDetails = _ => new Label("details");
            table.SelectedIndex = selected;

            table.RemoveRow(removed);

            Assert.AreEqual("ac", Names);
            Assert.AreEqual(expected, table.SelectedIndex);
            Assert.AreEqual(2, table.RowCount);
        }

        [Test]
        public void Select_OneRowWithDetails_NoDetailsNoSelection()
        {
            var table = Table();
            table.SelectedIndex = 1;
            Assert.AreEqual(-1, table.SelectedIndex);

            table.CreateDetails = _ => new Label("details");
            table.SelectedIndex = 0;
            table.SelectedIndex = 1;

            Assert.AreEqual(1, table.Query(className: "growth-table__details").ToList().Count);
            Assert.AreEqual(1, table.Query(className: "growth-table__row--selected").ToList().Count);
        }

        [Test]
        public void ColumnTitles_OnlyIfAnyTitle_OutsideScroll()
        {
            Assert.IsNull(Table().Q(className: "growth-table__column-title"));

            var title = Table("Name").Q(className: "growth-table__column-title");

            Assert.IsNotNull(title);
            Assert.IsNull(title.GetFirstAncestorOfType<ScrollView>(), "titles don't scroll");
        }

        [Test]
        public void Refresh_ErrorsAndRowCount()
        {
            var table = Table();
            var cell = table.Q(className: "growth-table__cell");
            Assert.IsFalse(ControlsTestKit.HasError(cell));

            m_Kit.VariablesProperty.GetArrayElementAtIndex(0).FindPropertyRelative("m_Name").stringValue = "bad";
            m_Kit.Serialized.ApplyModifiedProperties();
            table.Refresh();

            Assert.IsTrue(ControlsTestKit.HasError(cell), "the row is not recreated");
            Assert.AreEqual("row 0 is bad", cell.tooltip);
            m_Kit.VariablesProperty.ClearArray();
            m_Kit.Serialized.ApplyModifiedProperties();
            table.Refresh();
            Assert.AreEqual(0, table.RowCount);
            Assert.IsNotNull(table.Q(className: "growth-table__empty"));
        }

#endregion


#region Window

        // В окне: привязка полей, Undo и правки снаружи доходят до контролов сами
        [UnityTest]
        public IEnumerator Window_FollowsObject()
        {
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                var tags = new TagListField(m_Kit.TagsProperty, m_Kit.Tags, "Tags");
                var variables = new VariableListField(m_Kit.VariablesProperty, m_Kit.Variables, VariableScope.Card, "Variables");
                window.rootVisualElement.Add(tags);
                window.rootVisualElement.Add(variables);
                window.Show();
                yield return null;
                ControlsTestKit.Step(() => variables.Table.MoveRow(0, 2));
                Undo.PerformUndo();
                m_Kit.Model.TagList.Add("Hero");
                m_Kit.Model.VariableList[1] = new EntityVariable("charges", "7");
                for (var i = 0; i < 100 && tags.Q<TagChip>() == null; i++)
                    yield return null;

                yield return null;
                Assert.IsNotNull(tags.Q<TagChip>(), "tags");
                Assert.That(
                    variables.Query<Label>(className: "growth-variable__name").ToList().Select(label => label.text),
                    Is.EqualTo(new[] { "a", "charges", "c" }));
                Assert.That(
                    variables.Query<VariableValueField>().ToList().Select(field => field.Q<TextField>().value),
                    Is.EqualTo(new[] { "1", "7", "3" }));
                Assert.That(
                    variables.Query<Label>(className: "growth-variable__name").ToList()
                        .Select(label => ControlsTestKit.HasError(label.parent)),
                    Is.EqualTo(new[] { true, false, true }));
            }
            finally
            {
                window.Close();
            }
        }

        // Перетаскивание за ручку: указатель ниже середины последней строки
        [UnityTest]
        public IEnumerator Window_DragHandle_MovesRow()
        {
            var table = Table();
            var window = ControlsTestKit.OpenWindow(table);
            try
            {
                yield return WaitForLayout(table);
                var root = table.panel.visualTree;
                var handles = table.Query(className: "growth-handle").ToList();
                var end = handles[2].worldBound.center + Vector2.up * 6f;
                ControlsTestKit.SendPointer(root, EventType.MouseDown, handles[0].worldBound.center);
                ControlsTestKit.SendPointer(root, EventType.MouseDrag, end);
                Assert.IsNotNull(table.Q(className: "growth-table__drop-line"));
                Assert.AreEqual("abc", Names, "nothing moves before the release");
                ControlsTestKit.SendPointer(root, EventType.MouseUp, end);

                Assert.AreEqual("bca", Names);
                Assert.IsNull(table.Q(className: "growth-table__drop-line"));
            }
            finally
            {
                window.Close();
            }
        }

        // Раскрыта строка 0: нажатие ниже нее не сдвигает таблицу до отпускания
        [UnityTest]
        public IEnumerator Window_ClickBelowDetails_RemovesAndSelects()
        {
            var table = TableWithDetails();
            var window = ControlsTestKit.OpenWindow(table);
            try
            {
                table.SelectedIndex = 0;
                yield return WaitForLayout(table);
                ControlsTestKit.Click(table.Query(className: "growth-table__remove").ToList()[2]);
                Assert.AreEqual("ab", Names);
                Assert.AreEqual(0, table.SelectedIndex, "removing doesn't select");

                yield return WaitForLayout(table);
                ControlsTestKit.Click(table.Query(className: "growth-table__line").ToList()[1].Q<TextField>());
                Assert.AreEqual(1, table.SelectedIndex, "a click in a cell field selects the row");
            }
            finally
            {
                window.Close();
            }
        }

        // Меню выпадающего списка забирает отпускание: строка выбирается по нажатию
        [UnityTest]
        public IEnumerator Window_PressDropdown_SelectsRow()
        {
            var table = new PropertyTable(
                m_Kit.VariablesProperty,
                "Rows",
                new PropertyTableColumn(null, 0f, _ => new EnumField(VariableType.Int)),
                new PropertyTableColumn(null, 0f, _ => new PopupField<string>(new List<string> { "x" }, 0)));
            table.CreateDetails = _ => new Label("details");
            var window = ControlsTestKit.OpenWindow(table);
            try
            {
                yield return WaitForLayout(table);
                ControlsTestKit.PressDropdown(table.Query<EnumField>().ToList()[2]);
                yield return ControlsTestKit.WaitFor(() => table.SelectedIndex == 2);
                Assert.AreEqual(2, table.SelectedIndex);

                yield return WaitForLayout(table);
                ControlsTestKit.PressDropdown(table.Query<PopupField<string>>().ToList()[0]);
                yield return ControlsTestKit.WaitFor(() => table.SelectedIndex == 0);
                Assert.AreEqual(0, table.SelectedIndex);
            }
            finally
            {
                window.Close();
            }
        }

        [UnityTest]
        public IEnumerator Window_SelectLastVisibleRow_ScrollsToDetails()
        {
            var table = TableWithDetails();
            table.MaxHeight = 72f;
            var window = ControlsTestKit.OpenWindow(table);
            try
            {
                yield return WaitForLayout(table);
                table.SelectedIndex = 2;
                var scroll = table.Q<ScrollView>();
                yield return ControlsTestKit.WaitFor(() => scroll.verticalScroller.value > 0f);
                yield return null;

                var viewport = scroll.contentViewport.worldBound;
                var details = table.Q<Label>(className: "growth-table__details").worldBound;
                Assert.That(details.yMin, Is.GreaterThanOrEqualTo(viewport.yMin - 1f));
                Assert.That(details.yMax, Is.LessThanOrEqualTo(viewport.yMax + 1f));
            }
            finally
            {
                window.Close();
            }
        }

        [UnityTest]
        public IEnumerator Window_ClickHandle_WithoutMove_KeepsOrder()
        {
            var table = TableWithDetails();
            var window = ControlsTestKit.OpenWindow(table);
            try
            {
                for (var selected = 0; selected < 3; selected++)
                {
                    for (var clicked = 0; clicked < 3; clicked++)
                    {
                        table.SelectedIndex = selected;
                        yield return WaitForLayout(table);
                        var root = table.panel.visualTree;
                        var position = table.Query(className: "growth-handle").ToList()[clicked].worldBound.center;
                        ControlsTestKit.SendPointer(root, EventType.MouseDown, position);

                        // Раскладка успевает обновиться, как при настоящем нажатии
                        yield return null;
                        yield return null;
                        ControlsTestKit.SendPointer(root, EventType.MouseDrag, position + Vector2.up * 2f);
                        Assert.IsNull(table.Q(className: "growth-table__drop-line"), "2 px is not a drag");
                        ControlsTestKit.SendPointer(root, EventType.MouseUp, position + Vector2.up * 2f);

                        Assert.AreEqual("abc", Names, $"row {selected} is selected, handle {clicked} is clicked");
                    }
                }
            }
            finally
            {
                window.Close();
            }
        }

        private PropertyTable TableWithDetails()
        {
            var table = Table();
            table.CreateDetails = _ => new Label("details") { style = { height = 60f } };
            return table;
        }

        private static IEnumerator WaitForLayout(VisualElement element)
        {
            yield return null;
            for (var i = 0; i < 100 && !ControlsTestKit.IsLaidOut(element); i++)
                yield return null;
        }

#endregion
    }
}

using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Tags;
using TheGrowth.EditorTools.Controls;
using TheGrowth.Model.Graphs;
using TheGrowth.Presentation.Cards;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Controls
{
    // Поля тегов: чипы, цвет из реестра, ошибки, правка с Undo, выбор
    public sealed class TagFieldTests
    {
        private ControlsTestKit m_Kit;

        [TearDown]
        public void TearDown()
        {
            m_Kit?.Dispose();
            m_Kit = null;
        }

        [Test]
        public void List_Chips_ErrorsWithReason_AddAtEnd()
        {
            m_Kit = new ControlsTestKit(new[] { "Hero", "Boss", "Hero", "" });

            var field = new TagListField(m_Kit.TagsProperty, m_Kit.Tags, "Tags");

            var chips = field.Query<TagChip>().ToList();
            Assert.That(chips.Select(chip => chip.Text), Is.EqualTo(new[] { "Hero", "Boss", "Hero", "<empty>" }));
            Assert.That(
                chips.Select(chip => chip.tooltip),
                Is.EqualTo(new[] { "Hero card", "tag 'Boss' is not declared", "tag 'Hero' is set twice", "tag is empty" }));
            Assert.That(chips.Select(ControlsTestKit.HasError), Is.EqualTo(new[] { false, true, true, true }));
            var row = field.Q(className: "growth-chips");
            Assert.IsInstanceOf<Button>(row[row.childCount - 1]);
        }

        [Test]
        public void List_AppendAndRemove_UndoByStep()
        {
            m_Kit = new ControlsTestKit(new[] { "Hero" });
            var field = new TagListField(m_Kit.TagsProperty, m_Kit.Tags);

            ControlsTestKit.Step(() => field.AddTag("Exit"));
            ControlsTestKit.Step(() => field.RemoveTag(0));
            Assert.That(m_Kit.Model.Tags, Is.EqualTo(new[] { "Exit" }));
            Assert.AreEqual(1, field.Query<TagChip>().ToList().Count);

            Undo.PerformUndo();
            Assert.That(m_Kit.Model.Tags, Is.EqualTo(new[] { "Hero", "Exit" }));
            Undo.PerformUndo();
            Assert.That(m_Kit.Model.Tags, Is.EqualTo(new[] { "Hero" }));
        }

        [Test]
        public void List_SetCatalog_RebuildsChipsOnlyForNewErrors()
        {
            m_Kit = new ControlsTestKit(new[] { "Hero" });
            var field = new TagListField(m_Kit.TagsProperty, new TagCatalog(Array.Empty<TagDeclarations>()));
            Assert.IsTrue(ControlsTestKit.HasError(field.Q<TagChip>()));

            field.SetCatalog(m_Kit.Tags);
            var chip = field.Q<TagChip>();
            Assert.IsFalse(ControlsTestKit.HasError(chip));

            field.SetCatalog(m_Kit.Tags);
            Assert.AreSame(chip, field.Q<TagChip>());
        }

        [Test]
        public void Chip_ColorFromDeclaration_ReadableText()
        {
            m_Kit = new ControlsTestKit();

            var custom = new TagChip("Monster", m_Kit.Tags);
            var plain = new TagChip("Hero", m_Kit.Tags);

            Assert.AreEqual(Color.yellow, custom.style.backgroundColor.value);
            Assert.AreEqual(Color.black, custom.style.color.value);
            Assert.AreEqual(StyleKeyword.Null, plain.style.backgroundColor.keyword, "the default color is in the styles");
        }

        [Test]
        public void ChipColors_TextIsReadable_OnAnyBackground()
        {
            for (var i = 0; i < 216; i++)
            {
                var background = new Color(i % 6 / 5f, i / 6 % 6 / 5f, i / 36 / 5f);
                var text = ChipColorTool.GetText(background);

                Assert.GreaterOrEqual(ChipColorTool.GetContrast(background, text), 4.5f, background.ToString());
                Assert.GreaterOrEqual(ChipColorTool.GetContrast(ChipColorTool.GetHover(background), text), 4.5f, $"hover {background}");
            }
        }

        [Test]
        public void Single_ChipOrAddButton_ClearedToEmpty()
        {
            m_Kit = new ControlsTestKit(new[] { "Hero" });
            var field = new TagNameField(m_Kit.TagsProperty.GetArrayElementAtIndex(0), m_Kit.Tags);
            Assert.AreEqual("Hero", field.Q<TagChip>().Text);

            ControlsTestKit.Step(() => field.SetTag("Boss"));
            Assert.IsTrue(ControlsTestKit.HasError(field.Q<TagChip>()));
            ControlsTestKit.Step(() => field.SetTag(null));

            Assert.IsNull(field.Q<TagChip>());
            Assert.IsNotNull(field.Q<Button>());
            Undo.PerformUndo();
            Assert.That(m_Kit.Model.Tags, Is.EqualTo(new[] { "Boss" }));
        }

        // Два объекта: список не правится, одно поле показывает прочерк и пишет в оба
        [Test]
        public void MultipleObjects_ListNote_SingleDash()
        {
            m_Kit = new ControlsTestKit(new[] { "Hero", "Exit" });
            using (var other = new ControlsTestKit(new[] { "Monster" }))
            using (var serialized = new SerializedObject(new Object[] { m_Kit.Model, other.Model }))
            {
                var tags = serialized.FindProperty("m_Tags");
                var list = new TagListField(tags, m_Kit.Tags);
                Assert.IsNull(list.Q<Button>());
                Assert.IsNull(list.Q<TagChip>());
                StringAssert.StartsWith("Multi-object", list.Q<Label>().text);

                var single = new TagNameField(tags.GetArrayElementAtIndex(0), m_Kit.Tags);
                Assert.AreEqual("—", single.Q<Chip>().Text);
                single.SetTag("Exit");

                Assert.AreEqual("Exit", single.Q<Chip>().Text);
                Assert.That(m_Kit.Model.Tags, Is.EqualTo(new[] { "Exit", "Exit" }));
                Assert.That(other.Model.Tags, Is.EqualTo(new[] { "Exit" }));
            }
        }

        [Test]
        public void DeclaredColor_IsOpaque()
        {
            var color = new TagDeclaration("Hero", null, Color.clear).Color;

            Assert.AreEqual(Color.black, color);
        }

        [Test]
        public void Picker_PresentDisabled_CurrentMarked_NoneClears()
        {
            m_Kit = new ControlsTestKit();

            var items = TagPicker.CreateItems(m_Kit.Tags, "Exit", new[] { "Hero" }, canClear: true);

            Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "None", "Hero", "Monster", "Exit" }));
            Assert.IsNull(items[0].Value);
            Assert.AreEqual("already added", items[1].DisabledReason);
            Assert.AreEqual("Monster card", items[2].Description);
            Assert.IsTrue(items[3].IsCurrent && items[3].IsEnabled);
        }

        // Атрибут на полях конфигов: UI Toolkit рисует чипы, IMGUI-инспектор - обычное поле без ошибок
        [UnityTest]
        public IEnumerator Drawer_ByAttribute()
        {
            m_Kit = new ControlsTestKit(new[] { "Hero" });
            m_Kit.Model.ComponentList.Add(new CardVisualSettings());
            m_Kit.Serialized.Update();
            var graph = ScriptableObject.CreateInstance<GraphModel>();
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            var serialized = new SerializedObject(graph);
            try
            {
                var tags = CreateField(m_Kit.TagsProperty);
                var brushTag = CreateField(serialized.FindProperty("m_EditorSettings.m_BrushTag"));
                var visual = m_Kit.Serialized.FindProperty("m_Components").GetArrayElementAtIndex(0);
                var number = CreateField(visual.FindPropertyRelative("m_NumberVariable"));
                window.rootVisualElement.Add(tags);
                window.rootVisualElement.Add(number);
                window.rootVisualElement.Add(brushTag);
                window.Show();
                yield return null;

                Assert.IsNotNull(tags.Q<TagListField>(), "list");
                Assert.IsNotNull(brushTag.Q<TagNameField>(), "string");
                Assert.IsNotNull(number.Q<VariableField>(), "variable");
                Assert.GreaterOrEqual(
                    EditorGUI.GetPropertyHeight(m_Kit.TagsProperty, includeChildren: true),
                    EditorGUIUtility.singleLineHeight);
            }
            finally
            {
                window.Close();
                serialized.Dispose();
                Object.DestroyImmediate(graph);
            }
        }

        private static PropertyField CreateField(SerializedProperty property)
        {
            var field = new PropertyField(property);
            field.Bind(property.serializedObject);
            return field;
        }
    }
}

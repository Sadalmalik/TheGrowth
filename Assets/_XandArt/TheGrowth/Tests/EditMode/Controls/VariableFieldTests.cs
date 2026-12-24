using System;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Controls
{
    // Поля переменных: значение по типу, значение по умолчанию, ошибки, список, одна переменная
    public sealed class VariableFieldTests
    {
        private ControlsTestKit m_Kit;

        private string Stored => m_Kit.Model.Variables[0].Value;

        [TearDown]
        public void TearDown()
        {
            m_Kit?.Dispose();
            m_Kit = null;
        }

        private VariableValueField Value(VariableType? type, string text, object defaultValue = null, string note = null)
        {
            m_Kit?.Dispose();
            m_Kit = new ControlsTestKit(null, new EntityVariable("charges", text));
            var field = new VariableValueField(m_Kit.VariablesProperty.GetArrayElementAtIndex(0).FindPropertyRelative("m_Value"));
            field.SetType(type, defaultValue, note);
            return field;
        }

        private static bool IsShown(VisualElement element)
        {
            return !element.ClassListContains("growth-hidden");
        }

        [TestCase(VariableType.Int, "5", false)]
        [TestCase(VariableType.String, "text", false)]
        [TestCase(VariableType.Bool, "true", true)]
        public void Value_FieldByType(VariableType type, string text, bool isToggle)
        {
            var field = Value(type, text);

            Assert.AreEqual(isToggle, IsShown(field.Q<Toggle>()));
            Assert.AreEqual(!isToggle, IsShown(field.Q<TextField>()));
            Assert.IsNull(field.Error);
        }

        [Test]
        public void Value_Empty_ShowsDefault()
        {
            Assert.AreEqual("2 — default", Value(VariableType.Int, "", 2, "default").Q<TextField>().textEdition.placeholder);
            Assert.AreEqual("0", Value(VariableType.Int, "", 0).Q<TextField>().textEdition.placeholder);
            Assert.AreEqual("\"Door\"", Value(VariableType.String, "", "Door").Q<TextField>().textEdition.placeholder);

            var toggle = Value(VariableType.Bool, "", defaultValue: true).Q<Toggle>();
            Assert.IsTrue(toggle.value);
            Assert.IsTrue(toggle.ClassListContains("growth-value--default"));
            Assert.AreEqual("", Stored, "showing the default writes nothing");
        }

        [TestCase(VariableType.Int, " 07 ", "7")]
        [TestCase(VariableType.Int, "abc", "5")]
        [TestCase(VariableType.Int, "0", "0")]
        [TestCase(VariableType.Int, " ", "")]
        [TestCase(VariableType.String, " a b ", " a b ")]
        [TestCase(VariableType.Bool, "false", "false")]
        public void Value_SetText_NormalizedOrRejected(VariableType type, string text, string expected)
        {
            var field = Value(type, "5");

            field.SetText(text);

            Assert.AreEqual(expected, Stored);
        }

        [TestCase(VariableType.Int, "many")]
        [TestCase(VariableType.Bool, "1")]
        public void Value_NotOfType_ErrorWithReason_TextKept(VariableType type, string text)
        {
            var field = Value(type, text);

            StringAssert.Contains($"'{text}' is not a valid", field.Error);
            Assert.IsTrue(ControlsTestKit.HasError(field));
            Assert.AreEqual(field.Error, field.tooltip);
            Assert.AreEqual(text, field.Q<TextField>().value);
            Assert.AreEqual(text, Stored);
        }

        [Test]
        public void Value_ChangeType_SwitchesField_UndoValue()
        {
            var field = Value(VariableType.Int, "5");
            ControlsTestKit.Step(() => field.SetText("6"));

            field.SetType(VariableType.Bool, defaultValue: false);
            Assert.IsTrue(IsShown(field.Q<Toggle>()));
            Undo.PerformUndo();

            Assert.AreEqual("5", Stored);
        }

        [Test]
        public void List_Rows_NameTypeValue_Errors()
        {
            m_Kit = new ControlsTestKit(
                null,
                new EntityVariable("charges"),
                new EntityVariable("old_flag", "true"),
                new EntityVariable("coins"),
                new EntityVariable("charges", "3"));

            var field = new VariableListField(m_Kit.VariablesProperty, m_Kit.Variables, VariableScope.Card, "Variables");

            Assert.AreEqual("Variables", field.Q<Label>(className: "growth-table__title").text);
            Assert.That(
                field.Query<Label>(className: "growth-variable__type").ToList().Select(label => label.text),
                Is.EqualTo(new[] { "int", "?", "int", "int" }));
            var names = field.Query(className: "growth-variable__name").ToList().Select(label => label.parent).ToList();
            Assert.That(
                names.Select(cell => cell.tooltip),
                Is.EqualTo(new[]
                {
                    "",
                    "variable 'old_flag' is not declared",
                    "variable 'coins' has scope 'game', expected 'card'",
                    "variable 'charges' is listed twice",
                }));
            Assert.That(names.Select(ControlsTestKit.HasError), Is.EqualTo(new[] { false, true, true, true }));
            Assert.AreEqual(
                "2 — default",
                field.Q<VariableValueField>().Q<TextField>().textEdition.placeholder,
                "the default of the declaration");
        }

        [Test]
        public void List_SetCatalog_UpdatesErrorTypeAndDefault_KeepsRows()
        {
            m_Kit = new ControlsTestKit(null, new EntityVariable("charges"));
            var empty = new VariableCatalog(Array.Empty<VariableDeclarations>());
            var field = new VariableListField(m_Kit.VariablesProperty, empty, VariableScope.Card, "Variables");
            var window = ControlsTestKit.OpenWindow(field);
            var type = field.Q<Label>(className: "growth-variable__type");
            var name = field.Q(className: "growth-variable__name").parent;
            Assert.AreEqual("?", type.text);
            Assert.IsTrue(ControlsTestKit.HasError(name));

            field.SetCatalog(m_Kit.Variables);

            Assert.AreEqual("int", type.text);
            Assert.IsFalse(ControlsTestKit.HasError(name));
            var text = field.Q<TextField>();
            Assert.AreEqual("2 — default", text.textEdition.placeholder);
            Assert.AreSame(type, field.Q<Label>(className: "growth-variable__type"));
            window.Close();
        }

        [Test]
        public void List_Append_EmptyValue_NotCopiedFromLastRow()
        {
            m_Kit = new ControlsTestKit(null, new EntityVariable("charges", "3"));
            var field = new VariableListField(m_Kit.VariablesProperty, m_Kit.Variables, VariableScope.Card, "Variables");

            ControlsTestKit.Step(() => field.AddVariable("is_open"));

            Assert.That(
                m_Kit.Model.Variables.Select(variable => variable.ToString()),
                Is.EqualTo(new[] { "charges = 3", "is_open" }));
            Undo.PerformUndo();
            Assert.AreEqual(1, m_Kit.Model.Variables.Count);
        }

        [Test]
        public void Picker_ScopeOnly_NoteTypeAndDefault()
        {
            m_Kit = new ControlsTestKit();

            var items = VariablePicker.CreateItems(m_Kit.Variables, VariableScope.Card, present: new[] { "charges" });

            Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "charges", "is_open", "title" }));
            Assert.That(items.Select(item => item.Note), Is.EqualTo(new[] { "int · 2", "bool · true", "string · \"Door\"" }));
            Assert.IsFalse(items[0].IsEnabled);
            var all = VariablePicker.CreateItems(m_Kit.Variables, scope: null);
            Assert.That(all.Select(item => item.Group).Distinct(), Is.EqualTo(new[] { "game", "profile", "card" }));
            var bools = VariablePicker.CreateItems(m_Kit.Variables, null, filter: item => item.Type == VariableType.Bool);
            Assert.IsNotEmpty(bools);
            Assert.IsTrue(bools.All(item => item.Note.StartsWith("bool")));
        }

        [Test]
        public void MultipleObjects_DifferentValues_Dash()
        {
            m_Kit = new ControlsTestKit(null, new EntityVariable("charges", "3"));
            using (var other = new ControlsTestKit(null, new EntityVariable("title", "many")))
            using (var serialized = new SerializedObject(new UnityEngine.Object[] { m_Kit.Model, other.Model }))
            {
                var variable = serialized.FindProperty("m_Variables").GetArrayElementAtIndex(0);
                var name = new VariableField(variable.FindPropertyRelative("m_Name"), m_Kit.Variables);
                Assert.AreEqual("—", name.Q<Label>(className: "growth-variable__reference").text);
                var value = new VariableValueField(variable.FindPropertyRelative("m_Value"));
                value.SetType(VariableType.Int, 2);
                Assert.IsTrue(value.Q<TextField>().showMixedValue);
                Assert.IsNull(value.Error);

                value.SetText("4");

                Assert.IsFalse(value.Q<TextField>().showMixedValue);
                Assert.AreEqual("4", m_Kit.Model.Variables[0].Value);
                Assert.AreEqual("4", other.Model.Variables[0].Value);
            }
        }

        [Test]
        public void Single_Selector_ErrorAndUndo()
        {
            m_Kit = new ControlsTestKit(null, new EntityVariable("charges"));
            var name = m_Kit.VariablesProperty.GetArrayElementAtIndex(0).FindPropertyRelative("m_Name");
            var field = new VariableField(name, m_Kit.Variables, VariableScope.Card);
            Assert.AreEqual("int · card", field.Q<Label>(className: "growth-variable__note").text);

            ControlsTestKit.Step(() => field.SetVariable("coins"));
            Assert.IsTrue(ControlsTestKit.HasError(field.Q(className: "growth-variable")));
            ControlsTestKit.Step(() => field.SetVariable(null));

            Assert.IsNull(field.Q(className: "growth-variable"));
            Assert.IsNotNull(field.Q<Button>());
            Undo.PerformUndo();
            Assert.AreEqual("coins", m_Kit.Model.Variables[0].Name);
        }
    }
}

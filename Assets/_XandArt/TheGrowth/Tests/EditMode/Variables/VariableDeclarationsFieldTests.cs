using System.Collections;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Variables;
using TheGrowth.Tests.EditMode.Content;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Variables
{
    // Инспектор объявлений: переименование, смена типа, прежние имена, ошибки у полей, Undo
    public sealed class VariableDeclarationsFieldTests
    {
        private ContentTestKit m_Kit;
        private VariableDeclarations m_Config;
        private SerializedObject m_Serialized;
        private VariableDeclarationsField m_Field;
        private EditorWindow m_Window;

        private VariableDeclaration First => m_Config.Variables[0];

        [SetUp]
        public void SetUp()
        {
            m_Kit = new ContentTestKit();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Window != null)
                m_Window.Close();

            m_Window = null;
            m_Serialized?.Dispose();
            m_Serialized = null;
            if (m_Config != null)
                Undo.ClearUndo(m_Config);

            m_Kit.Dispose();
        }

        private void Create(params VariableDeclaration[] variables)
        {
            m_Config = VariableTestKit.Declarations(m_Kit, "Variables", variables);
            m_Serialized = new SerializedObject(m_Config);
            var other = VariableTestKit.Declarations(
                m_Kit,
                "Other",
                new VariableDeclaration("taken", VariableScope.Profile, VariableType.Bool));
            var errors = new VariableDeclarationErrors(m_Config, new[] { m_Config, other });
            m_Field = new VariableDeclarationsField(m_Serialized.FindProperty("m_Variables"), errors);
        }

        // События изменения и клавиш приходят только элементам в окне
        private IEnumerator Open(params VariableDeclaration[] variables)
        {
            Create(variables);
            m_Window = ControlsTestKit.OpenWindow(m_Field);
            yield return null;
            for (var i = 0; i < 100 && !ControlsTestKit.IsLaidOut(m_Field); i++)
                yield return null;
        }

        private static VariableDeclaration Variable(
            string name,
            VariableType type = VariableType.Int,
            string defaultValue = null,
            params string[] previousNames)
        {
            return new VariableDeclaration(name, VariableScope.Game, type, defaultValue, null, previousNames);
        }

        private VisualElement Cell(int row, int column)
        {
            return m_Field.Query(className: "growth-table__row").ToList()[row]
                .Query(className: "growth-table__cell").ToList()[column];
        }

        private void Rename(int row, string name)
        {
            ControlsTestKit.Step(() => Cell(row, 0).Q<TextField>().value = name);
            m_Field.Table.Refresh();
        }

        private void UndoStep()
        {
            Undo.PerformUndo();
            m_Serialized.Update();
            m_Field.Table.Refresh();
        }

#region Rename

        [UnityTest]
        public IEnumerator Rename_KeepsOldName_OneUndoStep()
        {
            yield return Open(Variable("coins", VariableType.Int, "5", "cash"));

            Rename(0, " gold ");
            Assert.AreEqual("gold", First.Name);
            Assert.AreEqual("gold", Cell(0, 0).Q<TextField>().value);
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "cash", "coins" }));

            UndoStep();
            Assert.AreEqual("coins", First.Name);
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "cash" }));
        }

        [UnityTest]
        public IEnumerator Rename_Back_NameLeavesPreviousNames()
        {
            yield return Open(Variable("coins"));

            Rename(0, "gold");
            Rename(0, "coins");

            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "gold" }));
        }

        // Имя с ошибкой в сейвы не попадало; повтор внутри конфига принадлежит первой строке
        [UnityTest]
        public IEnumerator Rename_ThroughEmptyInvalidTaken_KeepsOnlyOwnedName()
        {
            yield return Open(Variable("coins"), Variable("silver"));

            foreach (var name in new[] { "", "my coins", "taken", "silver", "gold" })
                Rename(0, name);

            Assert.AreEqual("gold", First.Name);
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "coins", "silver" }));
        }

        // Новую строку назвали так же, затем переименовали исходную: старое имя не теряется, конфликт виден на чипе
        [UnityTest]
        public IEnumerator Rename_RepeatedName_FirstRowKeepsIt()
        {
            yield return Open(Variable("coins"));
            ControlsTestKit.Step(() => m_Field.Table.AppendRow());
            Rename(1, "coins");

            Rename(0, "gold");
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "coins" }));
            m_Field.Table.SelectedIndex = 0;
            Assert.IsTrue(ControlsTestKit.HasError(m_Field.Q<Chip>()));

            Rename(1, "silver");
            Assert.IsEmpty(m_Config.Variables[1].PreviousNames);
            Assert.IsFalse(ControlsTestKit.HasError(m_Field.Q<Chip>()));
        }

        // Таблица сама узнает об изменении: Refresh не вызывается
        [UnityTest]
        public IEnumerator Rename_InvalidThenValid_TableFollowsItself()
        {
            yield return Open(Variable("coins"));

            ControlsTestKit.Step(() => Cell(0, 0).Q<TextField>().value = "my coins");
            yield return ControlsTestKit.WaitFor(() => ControlsTestKit.HasError(Cell(0, 0)));
            StringAssert.Contains("is not an identifier", Cell(0, 0).tooltip);
            ControlsTestKit.Step(() => Cell(0, 0).Q<TextField>().value = "gold");
            yield return ControlsTestKit.WaitFor(() => !ControlsTestKit.HasError(Cell(0, 0)));

            Assert.IsFalse(ControlsTestKit.HasError(Cell(0, 0)));
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "coins" }));
        }

        [UnityTest]
        public IEnumerator NewVariable_FirstName_NotPrevious()
        {
            yield return Open(Variable("coins", VariableType.Int, "5", "cash"));

            ControlsTestKit.Step(() => m_Field.Table.AppendRow());
            Assert.AreEqual("name is empty", Cell(1, 0).tooltip);
            Rename(1, "gold");

            Assert.AreEqual("gold", m_Config.Variables[1].Name);
            Assert.IsEmpty(m_Config.Variables[1].PreviousNames);
            Assert.IsFalse(ControlsTestKit.HasError(Cell(1, 0)));
        }

        // Прежнее имя равно текущему (ошибка): переименование его не теряет
        [UnityTest]
        public IEnumerator Rename_OldNameAlreadyPrevious_Kept()
        {
            yield return Open(Variable("coins", VariableType.Int, null, "coins"));

            Rename(0, "gold");

            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "coins" }));
        }

#endregion


#region Type and default

        [TestCase(VariableType.Int, "5", VariableType.Bool, "")]
        [TestCase(VariableType.Int, "5", VariableType.String, "5")]
        [TestCase(VariableType.String, "7", VariableType.Int, "7")]
        [TestCase(VariableType.String, "Ann", VariableType.Int, "")]
        [TestCase(VariableType.Bool, "true", VariableType.Int, "")]
        [TestCase(VariableType.Bool, "", VariableType.Int, "")]
        public void SetType_ClearsUnfitDefault_UndoReturnsBoth(
            VariableType from,
            string text,
            VariableType to,
            string expected)
        {
            Create(Variable("x", from, text));
            var declaration = m_Serialized.FindProperty("m_Variables").GetArrayElementAtIndex(0);

            ControlsTestKit.Step(() => VariableDeclarationEditing.SetType(declaration, to));

            Assert.AreEqual(to, First.Type);
            Assert.AreEqual(expected, First.DefaultText);
            Undo.PerformUndo();
            Assert.AreEqual(from, First.Type);
            Assert.AreEqual(text, First.DefaultText);
        }

        [UnityTest]
        public IEnumerator TypeField_SwitchesDefaultField_AndBackOnUndo()
        {
            yield return Open(Variable("x", VariableType.Int, "5"));

            ControlsTestKit.Step(() => Cell(0, 2).Q<EnumField>().value = VariableType.Bool);
            yield return ControlsTestKit.WaitFor(() => IsToggleShown());
            Assert.IsTrue(IsToggleShown());

            UndoStep();
            yield return ControlsTestKit.WaitFor(() => !IsToggleShown());
            Assert.IsFalse(IsToggleShown());
            Assert.AreEqual(VariableType.Int, Cell(0, 2).Q<EnumField>().value);
            Assert.AreEqual("5", Cell(0, 3).Q<TextField>().value);
        }

        [TestCase(VariableType.Int, "0")]
        [TestCase(VariableType.String, "\"\"")]
        public void EmptyDefault_ZeroValueAsPlaceholder(VariableType type, string expected)
        {
            Create(Variable("x", type));

            Assert.AreEqual(expected, Cell(0, 3).Q<TextField>().textEdition.placeholder);
        }

        private bool IsToggleShown()
        {
            return !Cell(0, 3).Q<Toggle>().ClassListContains("growth-hidden");
        }

#endregion


#region Previous names

        [UnityTest]
        public IEnumerator PreviousNames_AddByEnter_CancelByEscape_Remove()
        {
            yield return Open(Variable("coins", VariableType.Int, null, "cash"));
            m_Field.Table.SelectedIndex = 0;
            yield return null;
            yield return null;

            Assert.That(Chips(), Is.EqualTo(new[] { "cash" }));
            EnterPreviousName("lost", KeyCode.Escape);
            EnterPreviousName(" money ", KeyCode.Return);
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "cash", "money" }));
            Assert.That(Chips(), Is.EqualTo(new[] { "cash", "money" }));

            // ✕ виден только на чипе под курсором
            var remove = m_Field.Q(className: "growth-chip__remove");
            remove.style.visibility = Visibility.Visible;
            yield return null;
            ControlsTestKit.Step(() => ControlsTestKit.Click(remove));
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "money" }));
            UndoStep();
            Assert.That(Chips(), Is.EqualTo(new[] { "cash", "money" }));
            UndoStep();
            Assert.That(Chips(), Is.EqualTo(new[] { "cash" }));
        }

        // Набрано без Enter: имя добавляется к своей строке, хотя нажатие выбирает другую
        [UnityTest]
        public IEnumerator PreviousNames_PressDropdownOfOtherRow_AddsTypedName()
        {
            yield return Open(Variable("coins"), Variable("gold"));
            m_Field.Table.SelectedIndex = 0;
            yield return null;
            yield return null;
            var input = m_Field.Q<PreviousNamesField>().Q<TextField>();
            bool isFocused = false;
            input.RegisterCallback<FocusInEvent>(_ => isFocused = true);
            input.RegisterCallback<FocusOutEvent>(_ => isFocused = false);
            ControlsTestKit.Click(m_Field.Q<PreviousNamesField>().Q<Button>(className: "growth-add-button"));
            input.value = "cash";
            yield return null;
            Assert.IsTrue(isFocused, "+ focuses the input");

            ControlsTestKit.PressDropdown(Cell(1, 2).Q<EnumField>());
            yield return ControlsTestKit.WaitFor(() => m_Field.Table.SelectedIndex == 1);

            Assert.AreEqual(1, m_Field.Table.SelectedIndex);
            Assert.That(First.PreviousNames, Is.EqualTo(new[] { "cash" }));
            Assert.IsEmpty(m_Config.Variables[1].PreviousNames);
        }

        private void EnterPreviousName(string name, KeyCode key)
        {
            ControlsTestKit.Step(() =>
            {
                var names = m_Field.Q<PreviousNamesField>();
                ControlsTestKit.Click(names.Q<Button>(className: "growth-add-button"));
                var input = names.Q<TextField>();
                Assert.AreEqual(DisplayStyle.Flex, input.style.display.value, "+ opens the input");
                input.value = name;
                using (var evt = KeyDownEvent.GetPooled('\0', key, EventModifiers.None))
                {
                    evt.target = input;
                    input.SendEvent(evt);
                }

                Assert.AreEqual(DisplayStyle.None, input.style.display.value);
            });
        }

        private string[] Chips()
        {
            return m_Field.Query<Chip>().ToList().Select(chip => chip.Text).ToArray();
        }

#endregion


#region Errors

        [Test]
        public void Errors_AtTheirFields()
        {
            Create(
                Variable("coins", VariableType.Int, "many"),
                Variable("taken"),
                Variable("gold", VariableType.Int, null, "coins", "cash"),
                Variable("gold"),
                Variable("silver", (VariableType)99));

            StringAssert.Contains("is also a previous name of 'gold'", Cell(0, 0).tooltip);
            StringAssert.Contains("'many' is not a valid int", Cell(0, 3).Q<VariableValueField>().Error);
            Assert.AreEqual("is declared twice (also in 'Other')", Cell(1, 0).tooltip);
            Assert.AreEqual(Cell(3, 0).tooltip, Cell(2, 0).tooltip, "both rows with the same name");
            StringAssert.Contains("unknown scope or type", Cell(4, 2).tooltip);

            m_Field.Table.SelectedIndex = 2;
            Assert.That(m_Field.Query<Chip>().ToList().Select(ControlsTestKit.HasError), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void PreviousNameError_ShownAtNameWithoutDetails()
        {
            Create(Variable("gold", VariableType.Int, null, "taken"));

            StringAssert.Contains("previous name 'taken' is the name of a declared variable", Cell(0, 0).tooltip);
        }

        // Другая строка раскрыта: ее чипы обновляются вместе с ошибками таблицы
        [UnityTest]
        public IEnumerator RenameOtherRow_UpdatesChipErrors()
        {
            yield return Open(Variable("gold", VariableType.Int, null, "cash"), Variable("coins"));
            m_Field.Table.SelectedIndex = 0;
            Assert.IsFalse(ControlsTestKit.HasError(m_Field.Q<Chip>()));

            Rename(1, "cash");
            Assert.IsTrue(ControlsTestKit.HasError(m_Field.Q<Chip>()));

            UndoStep();
            Assert.IsFalse(ControlsTestKit.HasError(m_Field.Q<Chip>()));
        }

#endregion
    }
}

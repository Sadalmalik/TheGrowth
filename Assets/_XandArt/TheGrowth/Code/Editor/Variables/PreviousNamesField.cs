using System.Collections.Generic;
using System.Linq;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Variables
{
    /// <summary>
    /// Прежние имена переменной: чипы с <c>✕</c>, в конце <c>+</c> - на его месте открывается поле ввода. Enter и потеря
    /// фокуса добавляют имя, Escape - отмена. Имя с ошибкой - красное с причиной в подсказке. Обновляет владелец
    /// (<see cref="Refresh"/>) после проверки конфига.
    /// </summary>
    public sealed class PreviousNamesField : VisualElement
    {
        private readonly SerializedProperty m_Name;
        private readonly SerializedProperty m_PreviousNames;
        private readonly VariableDeclarationErrors m_Errors;
        private readonly VisualElement m_Content = new VisualElement();
        private readonly List<Chip> m_Chips = new List<Chip>();
        private readonly Button m_AddButton;
        private readonly TextField m_Input = new TextField();
        private bool m_IsInputOpen;

        public PreviousNamesField(SerializedProperty declaration, VariableDeclarationErrors errors)
        {
            m_Name = declaration.FindPropertyRelative(VariableDeclarationEditing.NameField);
            m_PreviousNames = declaration.FindPropertyRelative(VariableDeclarationEditing.PreviousNamesField);
            m_Errors = errors;
            EditorControlTool.AddStyles(this);
            m_Content.AddToClassList("growth-chips");

            // Внутри поля без фокуса (FieldRow) поле ввода тоже не принимает фокус
            Add(new FieldRow("Previous Names", m_Content) { focusable = true, tooltip = m_PreviousNames.tooltip });

            m_AddButton = EditorControlTool.CreateAddButton("Add previous name", _ => OpenInput());
            m_Content.Add(m_AddButton);
            m_Input.AddToClassList("growth-variable__new-name");
            m_Input.RegisterCallback<KeyDownEvent>(HandleInputKey, TrickleDown.TrickleDown);
            m_Input.RegisterCallback<FocusOutEvent>(_ => CloseInput(apply: true));
            m_Content.Add(m_Input);
            ShowInput(isOpen: false);
            Refresh();
        }

        // Чипы создаются заново только при изменении имен: иначе нажатый ✕ пропал бы до отпускания
        public void Refresh()
        {
            var names = EditorControlTool.GetStrings(m_PreviousNames);
            if (!names.Select(GetText).SequenceEqual(m_Chips.Select(chip => chip.Text)))
                CreateChips(names);

            for (var i = 0; i < names.Count; i++)
                EditorControlTool.SetError(m_Chips[i], m_Errors.GetPreviousName(m_Name.stringValue, names[i]));
        }

        private void CreateChips(List<string> names)
        {
            foreach (var chip in m_Chips)
                chip.RemoveFromHierarchy();

            m_Chips.Clear();
            for (var i = 0; i < names.Count; i++)
            {
                var index = i;
                var chip = new Chip(GetText(names[i])).OnRemove("Remove previous name", () => RemoveName(index));
                m_Chips.Add(chip);
                m_Content.Insert(i, chip);
            }
        }

        private void RemoveName(int index)
        {
            VariableDeclarationEditing.RemovePreviousName(m_PreviousNames, index);
            Refresh();
        }

        private static string GetText(string name)
        {
            return string.IsNullOrEmpty(name) ? "<empty>" : name;
        }

        private void OpenInput()
        {
            m_Input.SetValueWithoutNotify(string.Empty);
            ShowInput(isOpen: true);
            m_Input.Focus();
        }

        private void HandleInputKey(KeyDownEvent evt)
        {
            if (evt.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape))
                return;

            evt.StopPropagation();
            CloseInput(apply: evt.keyCode != KeyCode.Escape);
        }

        // Скрытое поле теряет фокус: повторный вызов ничего не делает
        private void CloseInput(bool apply)
        {
            if (!m_IsInputOpen)
                return;

            ShowInput(isOpen: false);
            var name = m_Input.value.Trim();
            if (!apply || name.Length == 0)
                return;

            VariableDeclarationEditing.AddPreviousName(m_PreviousNames, name);
            Refresh();
        }

        // Не классом: стиль класса применяется позже, а невидимый элемент фокус не принимает
        private void ShowInput(bool isOpen)
        {
            m_IsInputOpen = isOpen;
            m_Input.style.display = isOpen ? DisplayStyle.Flex : DisplayStyle.None;
            m_AddButton.style.display = isOpen ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}

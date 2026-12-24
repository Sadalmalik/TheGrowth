using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Список переменных (<c>List&lt;<see cref="EntityVariable"/>&gt;</c>) таблицей: имя, тип, значение; <c>+</c> открывает
    /// список объявленных переменных области. Необъявленная, другой области или повторная переменная - красная с причиной в
    /// подсказке. Пустое значение показывает значение по умолчанию из объявления.
    /// </summary>
    public sealed class VariableListField : VisualElement
    {
        private const string NameField = "m_Name";
        private const string ValueField = "m_Value";
        private const float NameWidth = 120f;
        private const float TypeWidth = 44f;

        private readonly SerializedProperty m_Variables;
        private readonly VariableScope m_Scope;
        private VariableCatalog m_Catalog;

        private event Action CatalogChanged;

        public VariableListField(
            SerializedProperty variables,
            VariableCatalog catalog,
            VariableScope scope,
            string title)
        {
            m_Variables = variables.Copy();
            m_Catalog = catalog;
            m_Scope = scope;
            Table = new PropertyTable(
                variables,
                title,
                new PropertyTableColumn(null, NameWidth, CreateName) { GetError = GetNameError },
                new PropertyTableColumn(null, TypeWidth, CreateType),
                new PropertyTableColumn(null, 0f, CreateValue))
            {
                AddRequested = OpenPicker,
            };
            Table.AddButton.tooltip = "Add variable";
            Add(Table);
        }

        public PropertyTable Table { get; }

        public void SetCatalog(VariableCatalog catalog)
        {
            m_Catalog = catalog;

            // Сначала таблица: ячейки удаленных строк отписываются
            Table.Refresh();
            CatalogChanged?.Invoke();
        }

        public void AddVariable(string name)
        {
            Table.AppendRow(variable => variable.FindPropertyRelative(NameField).stringValue = name);
        }

        private void OpenPicker(VisualElement anchor)
        {
            VariablePicker.Open(anchor, VariablePicker.CreateItems(m_Catalog, m_Scope, present: GetNames()), AddVariable);
        }

        private List<string> GetNames()
        {
            var names = new List<string>(m_Variables.arraySize);
            for (var i = 0; i < m_Variables.arraySize; i++)
                names.Add(GetName(m_Variables.GetArrayElementAtIndex(i)));

            return names;
        }

        private static string GetName(SerializedProperty variable)
        {
            return variable.FindPropertyRelative(NameField).stringValue;
        }

        // Имя строки меняется при отмене переноса и удаления: ячейки следят за ним
        private static VisualElement CreateName(SerializedProperty variable)
        {
            var label = new Label();
            label.AddToClassList("growth-variable__name");
            Follow(label, variable, name => label.text = string.IsNullOrEmpty(name) ? "<empty>" : name);
            return label;
        }

        private VisualElement CreateType(SerializedProperty variable)
        {
            var label = new Label();
            label.AddToClassList("growth-variable__type");
            FollowDeclaration(label, variable, declaration =>
            {
                label.text = declaration?.Type.ToText() ?? "?";
                label.tooltip = declaration?.Description;
            });
            return label;
        }

        private VisualElement CreateValue(SerializedProperty variable)
        {
            var field = new VariableValueField(variable.FindPropertyRelative(ValueField));
            FollowDeclaration(
                field,
                variable,
                declaration => field.SetType(declaration?.Type, declaration?.DefaultValue, "default"));
            return field;
        }

        private static void Follow(VisualElement cell, SerializedProperty variable, Action<string> changed)
        {
            var name = variable.FindPropertyRelative(NameField);
            changed(name.stringValue);
            cell.TrackPropertyValue(name, property => changed(property.stringValue));
        }

        // changed - объявление стало другим, null - не объявлена. Прежнее не повторяется: сбросился бы набираемый текст
        private void FollowDeclaration(
            VisualElement cell,
            SerializedProperty variable,
            Action<VariableDeclaration> changed)
        {
            string shown = null;
            Follow(cell, variable, Show);
            cell.RegisterCallback<AttachToPanelEvent>(_ => CatalogChanged += Update);
            cell.RegisterCallback<DetachFromPanelEvent>(_ => CatalogChanged -= Update);

            void Update()
            {
                Show(GetName(variable));
            }

            void Show(string name)
            {
                m_Catalog.TryGet(name, out VariableDeclaration declaration);
                var state = declaration != null
                    ? $"{declaration.Type}|{declaration.DefaultText}|{declaration.Description}"
                    : string.Empty;
                if (state == shown)
                    return;

                shown = state;
                changed(declaration);
            }
        }

        private string GetNameError(SerializedProperty variable, int index)
        {
            var name = GetName(variable);
            var error = m_Catalog.CheckName(name, m_Scope, out _);
            if (error != null)
                return error;

            return GetNames().IndexOf(name) < index ? $"variable '{name}' is listed twice" : null;
        }
    }
}

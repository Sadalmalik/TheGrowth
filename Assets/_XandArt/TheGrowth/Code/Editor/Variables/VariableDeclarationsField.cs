using System;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Variables
{
    /// <summary>
    /// Объявления переменных таблицей: имя, область, тип, значение по умолчанию, описание; у выбранной строки снизу -
    /// описание целиком и прежние имена. Имя правится целиком (Enter, потеря фокуса): переименование меняет и прежние имена
    /// (<see cref="VariableDeclarationEditing.Rename"/>). Ошибка прежнего имени видна и у имени: у невыбранной строки чипов
    /// нет.
    /// </summary>
    public sealed class VariableDeclarationsField : VisualElement
    {
        private const float NameWidth = 100f;
        private const float ScopeWidth = 84f;
        private const float TypeWidth = 60f;
        private const float DefaultWidth = 48f;
        private const float MaxTableHeight = 480f;

        private readonly SerializedProperty m_Variables;
        private readonly VariableDeclarationErrors m_Errors;

        public VariableDeclarationsField(SerializedProperty variables, VariableDeclarationErrors errors)
        {
            m_Variables = variables.Copy();
            m_Errors = errors;
            Table = new PropertyTable(
                variables,
                "Variables",
                new PropertyTableColumn("Name", NameWidth, CreateName) { GetError = GetNameError },
                new PropertyTableColumn("Scope", ScopeWidth, CreateScope) { GetError = GetScopeError },
                new PropertyTableColumn("Type", TypeWidth, CreateType) { GetError = GetTypeError },
                new PropertyTableColumn("Default", DefaultWidth, CreateDefault),
                new PropertyTableColumn("Description", 0f, CreateDescription))
            {
                MaxHeight = MaxTableHeight,
                CreateDetails = CreateDetails,
                ErrorsUpdating = UpdateErrors,
            };

            Table.AddButton.tooltip = "Add variable";
            Add(Table);
        }

        public PropertyTable Table { get; }

        private VisualElement CreateName(SerializedProperty declaration)
        {
            var name = declaration.FindPropertyRelative(VariableDeclarationEditing.NameField);
            var field = new TextField { isDelayed = true };
            field.RegisterValueChangedCallback(evt => Rename(declaration, evt.newValue, field));
            Follow(field, name, property => field.SetValueWithoutNotify(property.stringValue));
            return field;
        }

        private void Rename(SerializedProperty declaration, string newName, TextField field)
        {
            bool ownsName = m_Errors.OwnsName(GetIndex(declaration));
            VariableDeclarationEditing.Rename(declaration, newName, keepOldName: ownsName);
            var name = declaration.FindPropertyRelative(VariableDeclarationEditing.NameField);
            field.SetValueWithoutNotify(name.stringValue);
        }

        private int GetIndex(SerializedProperty declaration)
        {
            for (var i = 0; i < m_Variables.arraySize; i++)
            {
                if (m_Variables.GetArrayElementAtIndex(i).propertyPath == declaration.propertyPath)
                    return i;
            }

            return -1;
        }

        private static VisualElement CreateScope(SerializedProperty declaration)
        {
            var scope = declaration.FindPropertyRelative(VariableDeclarationEditing.ScopeField);
            return new PropertyField(scope, string.Empty) { tooltip = scope.tooltip };
        }

        // Не PropertyField: вместе с типом меняется значение по умолчанию
        private static VisualElement CreateType(SerializedProperty declaration)
        {
            var type = declaration.FindPropertyRelative(VariableDeclarationEditing.TypeField);
            var field = new EnumField((VariableType)type.intValue);
            field.RegisterValueChangedCallback(
                evt => VariableDeclarationEditing.SetType(declaration, (VariableType)evt.newValue));
            Follow(field, type, property => field.SetValueWithoutNotify((VariableType)property.intValue));
            return field;
        }

        // Ошибку значения показывает само поле
        private static VisualElement CreateDefault(SerializedProperty declaration)
        {
            var field = new VariableValueField(declaration.FindPropertyRelative(VariableDeclarationEditing.DefaultField));
            var type = declaration.FindPropertyRelative(VariableDeclarationEditing.TypeField);
            Follow(field, type, property => SetType(field, (VariableType)property.intValue));
            return field;
        }

        private static void SetType(VariableValueField field, VariableType type)
        {
            field.SetType(type, type.GetZeroValue());
        }

        private static VisualElement CreateDescription(SerializedProperty declaration)
        {
            var label = new Label();
            label.AddToClassList("growth-variable__description");
            var description = declaration.FindPropertyRelative(VariableDeclarationEditing.DescriptionField);
            Follow(label, description, property => SetDescription(label, property.stringValue));
            return label;
        }

        private static void SetDescription(Label label, string description)
        {
            label.text = description.Replace('\n', ' ');
            label.tooltip = description;
        }

        private static void Follow(VisualElement cell, SerializedProperty property, Action<SerializedProperty> changed)
        {
            changed(property);
            cell.TrackPropertyValue(property, changed);
        }

        private VisualElement CreateDetails(SerializedProperty declaration)
        {
            var details = new VisualElement();
            var description = new TextField("Description")
            {
                multiline = true,
                bindingPath = declaration.FindPropertyRelative(VariableDeclarationEditing.DescriptionField).propertyPath,
            };
            description.AddToClassList(TextField.alignedFieldUssClassName);
            description.AddToClassList("growth-variable__description-text");

            details.Add(description);
            details.Add(new PreviousNamesField(declaration, m_Errors));
            return details;
        }

        private void UpdateErrors()
        {
            m_Errors.Update();
            this.Q<PreviousNamesField>()?.Refresh();
        }

        private string GetNameError(SerializedProperty declaration, int index)
        {
            return GetError(declaration, VariableErrorField.Name) ?? GetError(declaration, VariableErrorField.PreviousNames);
        }

        private string GetScopeError(SerializedProperty declaration, int index)
        {
            return GetError(declaration, VariableErrorField.Scope);
        }

        private string GetTypeError(SerializedProperty declaration, int index)
        {
            return GetError(declaration, VariableErrorField.Type);
        }

        private string GetError(SerializedProperty declaration, VariableErrorField field)
        {
            var name = declaration.FindPropertyRelative(VariableDeclarationEditing.NameField).stringValue;
            return m_Errors.Get(field, name);
        }
    }
}

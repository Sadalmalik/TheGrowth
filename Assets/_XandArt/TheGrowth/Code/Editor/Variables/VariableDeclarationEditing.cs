using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Controls;
using UnityEditor;

namespace TheGrowth.EditorTools.Variables
{
    /// <summary>
    /// Правки объявления (<see cref="VariableDeclaration"/>, элемент массива), которые меняют несколько полей: каждая - один
    /// шаг Undo.
    /// </summary>
    public static class VariableDeclarationEditing
    {
        public const string NameField = "m_Name";
        public const string ScopeField = "m_Scope";
        public const string TypeField = "m_Type";
        public const string DefaultField = "m_Default";
        public const string DescriptionField = "m_Description";
        public const string PreviousNamesField = "m_PreviousNames";

        /// <summary>
        /// Переименовать: новое имя уходит из прежних, старое добавляется в них - по нему читаются старые сейвы.
        /// </summary>
        /// <param name="keepOldName">Старое имя - в прежние (<see cref="VariableDeclarationErrors.OwnsName"/>).</param>
        public static void Rename(SerializedProperty declaration, string name, bool keepOldName)
        {
            name = name.Trim();
            var oldName = declaration.FindPropertyRelative(NameField).stringValue;
            if (name == oldName)
                return;

            EditorControlTool.Edit(declaration, "Rename Variable", property =>
            {
                property.FindPropertyRelative(NameField).stringValue = name;
                var previousNames = property.FindPropertyRelative(PreviousNamesField);
                bool hasOldName = false;
                for (var i = previousNames.arraySize - 1; i >= 0; i--)
                {
                    var previousName = previousNames.GetArrayElementAtIndex(i).stringValue;
                    hasOldName |= previousName == oldName;
                    if (previousName == name)
                        previousNames.DeleteArrayElementAtIndex(i);
                }

                if (keepOldName && !hasOldName && oldName.Length > 0)
                    EditorControlTool.AppendString(previousNames, oldName);
            });
        }

        // Сменить тип; значение по умолчанию, которое к нему не подходит, очищается
        public static void SetType(SerializedProperty declaration, VariableType type)
        {
            EditorControlTool.Edit(declaration, "Change Variable Type", property =>
            {
                property.FindPropertyRelative(TypeField).intValue = (int)type;
                var defaultText = property.FindPropertyRelative(DefaultField);
                if (!VariableDeclaration.TryParse(type, defaultText.stringValue, out _, out _))
                    defaultText.stringValue = string.Empty;
            });
        }

        public static void AddPreviousName(SerializedProperty previousNames, string name)
        {
            EditorControlTool.Edit(previousNames, "Add Previous Name", names => EditorControlTool.AppendString(names, name));
        }

        public static void RemovePreviousName(SerializedProperty previousNames, int index)
        {
            EditorControlTool.Edit(previousNames, "Remove Previous Name", names => names.DeleteArrayElementAtIndex(index));
        }
    }
}

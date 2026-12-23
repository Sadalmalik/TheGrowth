using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Content;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    // Поле с [VariableName] - VariableField. В IMGUI-инспекторе - обычное поле
    [CustomPropertyDrawer(typeof(VariableNameAttribute))]
    public sealed class VariableNameDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var scope = ((VariableNameAttribute)attribute).Scope;
            return new VariableField(property, ContentCatalogTool.LoadVariables(), scope, preferredLabel);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.PropertyField(position, property, label);
        }
    }
}

using TheGrowth.Core.Tags;
using TheGrowth.EditorTools.Content;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    // Поле с [TagName]: список - TagListField, строка - TagNameField. В IMGUI-инспекторе - обычное поле
    [CustomPropertyDrawer(typeof(TagNameAttribute))]
    public sealed class TagNameDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var catalog = ContentCatalogTool.LoadTags();
            if (property.isArray && property.propertyType != SerializedPropertyType.String)
                return new TagListField(property, catalog, preferredLabel);

            return new TagNameField(property, catalog, preferredLabel);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.PropertyField(position, property, label, includeChildren: true);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(property, label, includeChildren: true);
        }
    }
}

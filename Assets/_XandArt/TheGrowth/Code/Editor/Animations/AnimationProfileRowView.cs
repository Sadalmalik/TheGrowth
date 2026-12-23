using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Animations
{
    /// <summary>
    /// Строка раздела: подпись и поля ввода. Поля привязаны к <see cref="SerializedObject"/> и живут, пока открыт
    /// инспектор; строка только показывается и скрывается.
    /// </summary>
    internal sealed class AnimationProfileRowView : VisualElement
    {
        private const string RowClass = "animation-profile__row";
        private const string LabelClass = "animation-profile__label";
        private const string PartClass = "animation-profile__part";

        private readonly Label m_Label;
        private readonly List<FloatField> m_Numbers = new();

        // Первое поле строки - ее ключ в таблице
        public string Field { get; }

        public string Text => m_Label.text;
        public IReadOnlyList<FloatField> Numbers => m_Numbers;

        private AnimationProfileRowView(SerializedProperty property)
        {
            Field = property.name;
            AddToClassList(RowClass);
            m_Label = new Label { tooltip = property.tooltip };
            m_Label.AddToClassList(LabelClass);
            Add(m_Label);
        }

        public static AnimationProfileRowView Create(SerializedProperty property)
        {
            return Create(property, new PropertyField(property, string.Empty));
        }

        public static AnimationProfileRowView Create(SerializedProperty property, VisualElement field)
        {
            var row = new AnimationProfileRowView(property);
            row.AddPart(field);
            return row;
        }

        // Оси - отдельными полями: у нескольких профилей правка одной оси не меняет остальные
        public static AnimationProfileRowView CreateVector(SerializedProperty property)
        {
            var row = new AnimationProfileRowView(property);
            row.AddNumber("X", property.FindPropertyRelative("x"));
            row.AddNumber("Y", property.FindPropertyRelative("y"));
            row.AddNumber("Z", property.FindPropertyRelative("z"));
            return row;
        }

        public static AnimationProfileRowView CreateRange(SerializedProperty from, SerializedProperty to)
        {
            var row = new AnimationProfileRowView(from);
            row.AddNumber("from", from);
            row.AddNumber("to", to);
            return row;
        }

        public static AnimationProfileRowView CreateColors(SerializedProperty from, SerializedProperty to)
        {
            var row = new AnimationProfileRowView(from);
            row.AddPart(new ColorField { bindingPath = from.propertyPath });
            row.Add(new Label("→"));
            row.AddPart(new ColorField { bindingPath = to.propertyPath });
            return row;
        }

        private void AddNumber(string label, SerializedProperty property)
        {
            var field = new FloatField(label) { bindingPath = property.propertyPath };
            m_Numbers.Add(field);
            AddPart(field);
        }

        private void AddPart(VisualElement field)
        {
            field.AddToClassList(PartClass);
            Add(field);
        }

        public void SetNumberLabels(IReadOnlyList<string> labels)
        {
            for (var i = 0; i < m_Numbers.Count; i++)
                m_Numbers[i].label = labels[i];
        }

        public void Show(string label)
        {
            m_Label.text = label;
            style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            style.display = DisplayStyle.None;
        }
    }
}

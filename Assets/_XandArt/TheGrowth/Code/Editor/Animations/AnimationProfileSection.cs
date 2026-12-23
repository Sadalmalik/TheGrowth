using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Animations
{
    /// <summary>
    /// Раздел инспектора профиля: бокс с типом операции в заголовке и строками, которые действуют при этом типе. Строк нет
    /// (тип <c>None</c> или у выделенных профилей типы разные) - только заголовок.
    /// </summary>
    internal sealed class AnimationProfileSection : VisualElement
    {
        private const string CollapsedClass = "growth-section--collapsed";
        private const string NoneClass = "animation-profile__section--none";
        private const string TitleClass = "animation-profile__title";
        private const string TypeClass = "animation-profile__type";

        private readonly SerializedProperty m_Type;
        private readonly Func<int, IReadOnlyList<AnimationProfileRow>> m_GetRows;
        private readonly AnimationProfileRowView[] m_Views;
        private readonly VisualElement m_Header;
        private readonly VisualElement m_Body;

        public bool IsBodyVisible => m_Body.style.display != DisplayStyle.None;

        public IEnumerable<AnimationProfileRowView> VisibleRows
            => m_Views.Where(view => IsBodyVisible && view.style.display != DisplayStyle.None);

        // Раздел без типа: строки видны всегда
        public AnimationProfileSection(string title, params AnimationProfileRowView[] views)
        {
            name = title;
            m_Views = views;
            AddToClassList("growth-section");

            m_Header = new VisualElement();
            m_Header.AddToClassList("growth-section__header");
            var label = new Label(title);
            label.AddToClassList("growth-section__title");
            label.AddToClassList(TitleClass);
            m_Header.Add(label);
            Add(m_Header);

            m_Body = new VisualElement();
            m_Body.AddToClassList("growth-section__body");
            foreach (var view in views)
                m_Body.Add(view);

            Add(m_Body);
        }

        public AnimationProfileSection(
            string title,
            SerializedProperty type,
            Func<int, IReadOnlyList<AnimationProfileRow>> getRows,
            params AnimationProfileRowView[] views)
            : this(title, views)
        {
            m_Type = type;
            m_GetRows = getRows;
            var field = new PropertyField(type, string.Empty);
            field.AddToClassList(TypeClass);
            m_Header.Add(field);
        }

        public void Refresh()
        {
            bool isMixed = m_Type.hasMultipleDifferentValues;
            var rows = isMixed ? Array.Empty<AnimationProfileRow>() : m_GetRows(m_Type.intValue);
            bool isEmpty = rows.Count == 0;
            EnableInClassList(CollapsedClass, isEmpty);
            EnableInClassList(NoneClass, isEmpty && !isMixed);
            m_Body.style.display = isEmpty ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var view in m_Views)
            {
                var row = rows.FirstOrDefault(item => item.Fields[0] == view.Field);
                if (row != null)
                    view.Show(row.Label);
                else
                    view.Hide();
            }
        }
    }
}

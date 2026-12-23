using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Содержимое всплывающего списка: строка поиска, пункты группами, описание выделенного внизу. Клавиши: стрелки, Enter,
    /// Esc; фокус остается в поиске. Окно - <see cref="SearchPopup"/>.
    /// </summary>
    public sealed class SearchPopupView : VisualElement
    {
        private const float RowHeight = 22f;
        private const float GroupHeight = 20f;
        private const float DescriptionHeight = 68f;
        private const float MaxListHeight = 308f;
        private const int MinRows = 3;

        // Поиск, рамка и отступы
        private const float ChromeHeight = 42f;

        private readonly SearchPopupList m_List;
        private readonly string m_EmptyText;
        private readonly TextField m_Search = new TextField();
        private readonly ScrollView m_Scroll = new ScrollView(ScrollViewMode.Vertical);
        private readonly Label m_Description = new Label();
        private readonly List<VisualElement> m_Rows = new List<VisualElement>();

        public SearchPopupView(IEnumerable<SearchPopupItem> items, string placeholder, string emptyText)
        {
            m_List = new SearchPopupList(items);
            m_EmptyText = emptyText;
            EditorControlTool.AddStyles(this);
            AddToClassList("growth-popup");

            m_Search.AddToClassList("growth-popup__search");
            m_Search.textEdition.placeholder = placeholder;
            m_Search.RegisterValueChangedCallback(evt => SetQuery(evt.newValue));
            Add(m_Search);

            m_Scroll.AddToClassList("growth-popup__list");
            Add(m_Scroll);

            m_Description.AddToClassList("growth-popup__description");
            m_Description.EnableInClassList("growth-hidden", !HasDescriptions);
            Add(m_Description);

            RegisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
            RegisterCallback<NavigationMoveEvent>(evt => evt.StopPropagation(), TrickleDown.TrickleDown);
            Rebuild();
        }

        public event Action<SearchPopupItem> Picked;

        public event Action Cancelled;

        public SearchPopupList List => m_List;

        private bool HasDescriptions => m_List.Items.Any(item => !string.IsNullOrEmpty(item.Description));

        // Высота под все пункты без прокрутки, но не больше предела
        public float GetHeight()
        {
            var groupCount = m_List.Items
                .Select(item => item.Group)
                .Where(group => !string.IsNullOrEmpty(group))
                .Distinct()
                .Count();
            var listHeight = Mathf.Max(m_List.Items.Count, MinRows) * RowHeight + groupCount * GroupHeight;
            var descriptionHeight = HasDescriptions ? DescriptionHeight : 0f;
            return ChromeHeight + Mathf.Min(listHeight, MaxListHeight) + descriptionHeight;
        }

        public void FocusSearch()
        {
            m_Search.Focus();
        }

        public void SetQuery(string query)
        {
            m_List.SetQuery(query);
            Rebuild();
        }

        // Выбрать выделенный пункт; неактивный не выбирается
        public void PickHighlighted()
        {
            if (m_List.Highlighted is { IsEnabled: true } item)
                Picked?.Invoke(item);
        }

        private void Rebuild()
        {
            m_Scroll.Clear();
            m_Rows.Clear();
            string group = null;
            for (var i = 0; i < m_List.Visible.Count; i++)
            {
                var item = m_List.Visible[i];
                if (!string.IsNullOrEmpty(item.Group) && item.Group != group)
                    m_Scroll.Add(CreateText(item.Group, "growth-popup__group"));

                group = item.Group;
                var row = CreateRow(item, i);
                m_Rows.Add(row);
                m_Scroll.Add(row);
            }

            if (m_Rows.Count == 0)
                m_Scroll.Add(CreateText(m_List.Items.Count == 0 ? m_EmptyText : "Nothing found", "growth-popup__empty"));

            UpdateHighlight(scroll: true);
        }

        private VisualElement CreateRow(SearchPopupItem item, int index)
        {
            var row = new VisualElement();
            row.AddToClassList("growth-popup__item");
            row.EnableInClassList("growth-popup__item--disabled", !item.IsEnabled);
            if (m_List.Items.Any(other => other.IsCurrent))
                row.Add(CreateText(item.IsCurrent ? "✓" : string.Empty, "growth-popup__mark"));

            var content = item.CreateContent?.Invoke() ?? new Label(item.Name);
            content.AddToClassList("growth-popup__content");
            row.Add(content);
            row.Add(CreateText(item.DisabledReason ?? item.Note, "growth-popup__note"));

            // Move, а не Enter: при прокрутке с клавиатуры Enter приходит под неподвижным курсором
            row.RegisterCallback<PointerMoveEvent>(_ => Highlight(index));
            row.RegisterCallback<ClickEvent>(_ => Pick(index));
            return row;
        }

        private void Pick(int index)
        {
            Highlight(index);
            PickHighlighted();
        }

        private static Label CreateText(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        private void Highlight(int index)
        {
            if (index == m_List.HighlightedIndex)
                return;

            m_List.Highlight(index);
            UpdateHighlight(scroll: false);
        }

        private void UpdateHighlight(bool scroll)
        {
            for (var i = 0; i < m_Rows.Count; i++)
                m_Rows[i].EnableInClassList("growth-popup__item--highlighted", i == m_List.HighlightedIndex);

            m_Description.text = m_List.Highlighted?.Description;
            if (scroll && m_List.HighlightedIndex >= 0)
                EditorControlTool.ScrollTo(m_Scroll, m_Rows[m_List.HighlightedIndex]);
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.DownArrow:
                    MoveHighlight(1);
                    break;
                case KeyCode.UpArrow:
                    MoveHighlight(-1);
                    break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    PickHighlighted();
                    break;
                case KeyCode.Escape:
                    Cancelled?.Invoke();
                    break;
                default:
                    return;
            }

            evt.StopImmediatePropagation();
            focusController?.IgnoreEvent(evt);
        }

        private void MoveHighlight(int direction)
        {
            m_List.Move(direction);
            UpdateHighlight(scroll: true);
        }
    }
}

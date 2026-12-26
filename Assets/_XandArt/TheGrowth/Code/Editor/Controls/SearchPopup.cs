using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Всплывающий список с поиском (<see cref="SearchPopupView"/>) у элемента инспектора. Окно - <see cref="EditorWindow"/> с
    /// <c>ShowAsDropDown</c>: закрывается при потере фокуса, само встает над элементом, если снизу нет места.
    /// </summary>
    public sealed class SearchPopup : EditorWindow
    {
        private const float DefaultWidth = 280f;

        private SearchPopupView m_View;

        /// <param name="anchor">Элемент, под которым открывается список.</param>
        /// <param name="picked">Вызывается после закрытия списка; отмена - не вызывается.</param>
        /// <param name="placeholder">Серый текст пустого поиска.</param>
        /// <param name="emptyText">Вместо списка, если пунктов нет совсем.</param>
        /// <param name="isRightAligned">По правому краю <paramref name="anchor"/>, а не по левому.</param>
        public static SearchPopup Open(
            VisualElement anchor,
            IEnumerable<SearchPopupItem> items,
            Action<SearchPopupItem> picked,
            string placeholder = "Search",
            string emptyText = "Nothing to choose",
            float width = DefaultWidth,
            bool isRightAligned = false)
        {
            var window = CreateInstance<SearchPopup>();
            var view = new SearchPopupView(items, placeholder, emptyText);
            view.Cancelled += window.Close;
            view.Picked += item =>
            {
                window.Close();
                picked(item);
            };
            window.m_View = view;
            window.rootVisualElement.Add(view);
            var bounds = anchor.worldBound;
            if (isRightAligned)
                bounds.xMin = bounds.xMax - width;

            window.ShowAsDropDown(GUIUtility.GUIToScreenRect(bounds), new Vector2(width, view.GetHeight()));
            view.FocusSearch();
            return window;
        }

        private void OnFocus()
        {
            m_View?.FocusSearch();
        }

        // После перезагрузки скриптов содержимого и обработчиков нет
        private void CreateGUI()
        {
            if (m_View == null)
                Close();
        }
    }
}

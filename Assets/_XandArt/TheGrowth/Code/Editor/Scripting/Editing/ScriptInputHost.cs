using System;
using System.Collections.Generic;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Список выбора и поле ввода редактора скрипта: открыто не больше одного. Привязаны к строкам на экране, поэтому перед
    /// перерисовкой закрываются без записи (<see cref="Close"/>).
    /// </summary>
    internal sealed class ScriptInputHost
    {
        private readonly ScriptView m_View;
        private SearchPopup m_Popup;
        private ScriptLiteralField m_Field;

        public ScriptInputHost(ScriptView view)
        {
            m_View = view;
        }

        /// <param name="picked">Данные пункта (<see cref="SearchPopupItem.Value"/>).</param>
        public void OpenList(
            VisualElement anchor,
            IEnumerable<SearchPopupItem> items,
            Action<object> picked,
            string placeholder,
            float width,
            bool isRightAligned = false)
        {
            Close();
            var document = m_View.Document;
            var window = EditorWindow.focusedWindow;
            m_Popup = SearchPopup.Open(
                anchor,
                items,
                item =>
                {
                    m_Popup = null;

                    // Скрипт перерисован, пока список был открыт: выбирали для прежнего текста
                    if (m_View.Document != document)
                        return;

                    if (window != null)
                        window.Focus();

                    picked(item.Value);
                },
                placeholder,
                "Nothing fits here",
                width,
                isRightAligned);
        }

        /// <summary>Поле с текстом: Enter и потеря фокуса записывают, Esc отменяет.</summary>
        /// <param name="submit">Возвращает причину, если текст не подходит.</param>
        /// <param name="show">Поставить поле на экран.</param>
        /// <param name="hide">Ввод закончен: убрать поле.</param>
        public void BeginInput(
            string text,
            Func<string, string> submit,
            Action<ScriptLiteralField> show,
            Action hide)
        {
            Close();
            m_Field = new ScriptLiteralField(
                text,
                submit,
                () =>
                {
                    m_Field = null;
                    hide();
                    m_View.schedule.Execute(FocusViewIfNone);
                });
            show(m_Field);
            m_Field.FocusInput();
        }

        // Ввод закончен клавишей - фокуса нет ни у чего; кликом в другое поле - он уже там
        private void FocusViewIfNone()
        {
            if (m_View.focusController is { focusedElement: null })
                m_View.Focus();
        }

        // Закрыть список и поле без записи
        public void Close()
        {
            var popup = m_Popup;
            m_Popup = null;
            if (popup != null)
                popup.Close();

            m_Field?.Cancel();
        }
    }
}

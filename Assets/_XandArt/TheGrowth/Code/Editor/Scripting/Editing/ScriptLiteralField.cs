using System;
using TheGrowth.EditorTools.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Число или строка на месте параметра: Enter и потеря фокуса записывают, Esc отменяет. Неподходящий текст остается в поле
    /// с причиной; при потере фокуса - отменяется.
    /// </summary>
    public sealed class ScriptLiteralField : VisualElement
    {
        private const float CharWidth = 7.5f;
        private const float Padding = 14f;
        private const float MinWidth = 36f;
        private const float MaxWidth = 260f;

        private readonly TextField m_Field = new TextField();
        private readonly Func<string, string> m_Submit;
        private readonly Action m_Close;
        private readonly string m_Initial;
        private bool m_IsClosed;

        public TextField Input => m_Field;

        /// <param name="submit">Записать текст; возвращает причину, если он не подходит.</param>
        /// <param name="close">Ввод закончен: записан или отменен; вызывается один раз.</param>
        public ScriptLiteralField(string text, Func<string, string> submit, Action close)
        {
            m_Initial = text;
            m_Submit = submit;
            m_Close = close;
            AddToClassList("script-literal");
            m_Field.SetValueWithoutNotify(text);
            m_Field.AddToClassList("script-literal__input");
            m_Field.RegisterValueChangedCallback(HandleValueChanged);
            m_Field.RegisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
            m_Field.RegisterCallback<FocusOutEvent>(_ => HandleFocusOut());

            // Инспектор закрывают или перезагружаются скрипты: писать файл уже нельзя
            RegisterCallback<DetachFromPanelEvent>(_ => Cancel());
            Add(m_Field);
            UpdateWidth();
        }

        private void HandleValueChanged(ChangeEvent<string> evt)
        {
            evt.StopPropagation();
            EditorControlTool.SetError(m_Field, null);
            UpdateWidth();
        }

        // Кнопка ▾: вместо числа или строки - узел из списка
        public void AddListButton(Action opened)
        {
            var arrow = new Label("▾") { tooltip = "Choose an expression" };
            arrow.AddToClassList("script-literal__list");
            arrow.RegisterCallback<PointerDownEvent>(evt =>
            {
                evt.StopPropagation();
                Cancel();
                opened();
            });
            Add(arrow);
        }

        public void FocusInput()
        {
            m_Field.Focus();
            m_Field.SelectAll();
        }

        // Причина, по которой текст не подходит; null - записан или не изменился
        public string Submit()
        {
            if (m_IsClosed)
                return null;

            if (m_Field.value == m_Initial)
            {
                Cancel();
                return null;
            }

            // Запись перерисовывает скрипт: потеря фокуса поля не должна записать еще раз
            m_IsClosed = true;
            var error = m_Submit(m_Field.value);
            EditorControlTool.SetError(m_Field, error);
            if (error == null)
                m_Close();
            else
                m_IsClosed = false;

            return error;
        }

        // Закрыть без записи
        public void Cancel()
        {
            if (m_IsClosed)
                return;

            m_IsClosed = true;
            m_Close();
        }

        private void HandleFocusOut()
        {
            if (Submit() != null)
                Cancel();
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    Submit();
                    break;
                case KeyCode.Escape:
                    Cancel();
                    break;
                default:
                    return;
            }

            evt.StopPropagation();
        }

        private void UpdateWidth()
        {
            var width = m_Field.value.Length * CharWidth + Padding;
            m_Field.style.width = Mathf.Clamp(width, MinWidth, MaxWidth);
        }
    }
}

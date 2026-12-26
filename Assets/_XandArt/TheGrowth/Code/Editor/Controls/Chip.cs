using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Чип: короткий текст на скругленном фоне. По умолчанию нейтральный серый; свой фон - <see cref="SetColor"/>, ошибка -
    /// <see cref="EditorControlTool.SetError"/>. Место под <c>✕</c> занято всегда: чип под курсором не меняет ширину, и строка
    /// чипов не переносится.
    /// </summary>
    public class Chip : VisualElement
    {
        private Color? m_Color;

        public Chip(string text)
        {
            EditorControlTool.AddStyles(this);
            AddToClassList("growth-chip");
            Text = text;
            Add(new Label(text));
            RegisterCallback<PointerEnterEvent>(_ => ApplyColor(hover: true));
            RegisterCallback<PointerLeaveEvent>(_ => ApplyColor(hover: false));
        }

        public string Text { get; }

        public void SetColor(Color background)
        {
            m_Color = background;
            style.color = ChipColorTool.GetText(background);
            ApplyColor(hover: false);
        }

        public Chip OnClick(Action clicked)
        {
            AddToClassList("growth-chip--clickable");
            this.AddManipulator(new Clickable(clicked));
            return this;
        }

        // ✕ на чипе под курсором
        public Chip OnRemove(string tooltip, Action removed)
        {
            AddToClassList("growth-chip--removable");

            // Не Button: цвет текста должен наследоваться от чипа
            var cross = new Label("✕") { tooltip = tooltip };
            cross.AddToClassList("growth-chip__remove");
            cross.AddManipulator(new Clickable(removed));
            Add(cross);
            return this;
        }

        private void ApplyColor(bool hover)
        {
            if (m_Color is { } color)
                style.backgroundColor = hover ? ChipColorTool.GetHover(color) : color;
        }
    }
}

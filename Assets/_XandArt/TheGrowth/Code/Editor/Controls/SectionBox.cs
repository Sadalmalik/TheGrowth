using System;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Раздел инспектора: заголовок плиткой (стрелка, имя, серая подпись, справа место под кнопки) и содержимое, которое
    /// сворачивается кликом по заголовку. Дочерние элементы добавляются в содержимое.
    /// </summary>
    public sealed class SectionBox : VisualElement
    {
        private readonly string m_StateKey;
        private readonly Label m_Arrow = new Label();
        private readonly Label m_Note = new Label();
        private readonly VisualElement m_Body = new VisualElement();
        private bool m_IsExpanded;

        /// <param name="stateKey">Свернутость в <see cref="SessionState"/> до закрытия Unity; null - не хранится.</param>
        public SectionBox(string title, string stateKey = null, bool expanded = true)
        {
            m_StateKey = stateKey;
            EditorControlTool.AddStyles(this);
            AddToClassList("growth-section");

            var header = new VisualElement();
            header.AddToClassList("growth-section__header");
            m_Arrow.AddToClassList("growth-section__arrow");
            header.Add(m_Arrow);
            var titleLabel = new Label(title);
            titleLabel.AddToClassList("growth-section__title");
            header.Add(titleLabel);
            m_Note.AddToClassList("growth-section__note");
            header.Add(m_Note);
            Buttons.AddToClassList("growth-section__buttons");

            // Недоступная кнопка сама событие не останавливает
            Buttons.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());
            header.Add(Buttons);
            header.AddManipulator(new Clickable(() => IsExpanded = !IsExpanded));
            hierarchy.Add(header);

            m_Body.AddToClassList("growth-section__body");
            hierarchy.Add(m_Body);

            // Без записи: значение по умолчанию - не выбор пользователя
            ApplyExpanded(stateKey != null ? SessionState.GetBool(stateKey, expanded) : expanded);
        }

        // Свернули или развернули - после создания раздела
        public event Action<bool> ExpandedChanged;

        public override VisualElement contentContainer => m_Body;

        // Кнопки справа в заголовке; клик по ним и между ними раздел не сворачивает
        public VisualElement Buttons { get; } = new VisualElement();

        // Серая подпись после имени: ключ компонента, счетчик
        public string Note
        {
            get => m_Note.text;
            set => m_Note.text = value;
        }

        public bool IsExpanded
        {
            get => m_IsExpanded;
            set
            {
                ApplyExpanded(value);
                if (m_StateKey != null)
                    SessionState.SetBool(m_StateKey, value);

                ExpandedChanged?.Invoke(value);
            }
        }

        private void ApplyExpanded(bool isExpanded)
        {
            m_IsExpanded = isExpanded;
            m_Arrow.text = isExpanded ? "▾" : "▸";
            m_Body.EnableInClassList("growth-hidden", !isExpanded);
            EnableInClassList("growth-section--collapsed", !isExpanded);
        }
    }
}

using TheGrowth.EditorTools.Controls;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Секция или свойство: плитка-заголовок и блоки под ней. Секция с заголовком <c>///</c> по умолчанию свернута; содержимое
    /// создается при первом развороте.
    /// </summary>
    public sealed class ScriptSectionView : VisualElement
    {
        private readonly ScriptView m_Owner;
        private readonly SectionBox m_Box;
        private readonly VisualElement m_Body = new VisualElement();
        private ScriptGroupView m_Tree;

        internal ScriptSectionView(ScriptView owner, ScriptSectionBlock section)
        {
            m_Owner = owner;
            Section = section;
            AddToClassList("script-section");

            m_Box = new SectionBox(section.Name, owner.State.GetFoldKey(section.Key), expanded: section.Title == null);
            if (section.Title != null)
            {
                m_Box.Note = $"— {section.Title}";
                var note = m_Box.Q<Label>(className: "growth-section__note");
                note.enableRichText = false;
                note.tooltip = section.Title;
            }

            Summary.AddToClassList("script-section__summary");
            Summary.Add(new Label(ScriptView.FormatLines(section.LineCount)) { pickingMode = PickingMode.Ignore });

            // Клик по правой части заголовка тоже сворачивает: кнопок здесь нет
            Summary.pickingMode = PickingMode.Ignore;
            m_Box.Buttons.pickingMode = PickingMode.Ignore;
            m_Box.Buttons.Add(Summary);

            m_Body.AddToClassList("script-section__body");
            Side.AddToClassList("script-section__side");
            m_Body.Add(Side);
            m_Box.Add(m_Body);
            Add(m_Box);

            m_Box.ExpandedChanged += HandleExpandedChanged;
            HandleExpandedChanged(m_Box.IsExpanded);
        }

        public ScriptSectionBlock Section { get; }

        public bool IsExpanded
        {
            get => m_Box.IsExpanded;
            set => m_Box.IsExpanded = value;
        }

        public VisualElement Header => m_Box.Q(className: "growth-section__header");

        // Справа в заголовке свернутой секции: число строк
        public VisualElement Summary { get; } = new VisualElement();

        // Справа от блоков развернутой секции: превью фигуры
        public VisualElement Side { get; } = new VisualElement();

        private void HandleExpandedChanged(bool isExpanded)
        {
            EnableInClassList("script-section--expanded", isExpanded);
            Summary.EnableInClassList("growth-hidden", isExpanded);
            if (!isExpanded || m_Tree != null)
                return;

            m_Tree = new ScriptGroupView(m_Owner, Section.Group);
            m_Tree.AddToClassList("script-section__tree");
            m_Body.Insert(0, m_Tree);
        }
    }
}

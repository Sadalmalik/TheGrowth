using System.Linq;
using TheGrowth.Core.Scripting;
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
        // В более узкой секции превью - под деревом
        private const float MinWidthForSide = 380f;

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
            Summary.Add(CreateSummary(section));

            // Клик по правой части заголовка тоже сворачивает: кнопок здесь нет
            Summary.pickingMode = PickingMode.Ignore;
            m_Box.Buttons.pickingMode = PickingMode.Ignore;
            m_Box.Buttons.Add(Summary);

            m_Body.AddToClassList("script-section__body");
            if (section.Preview != null)
                m_Body.RegisterCallback<GeometryChangedEvent>(PlaceSide);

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

        // Справа в заголовке свернутой секции: миниатюра фигуры или число строк
        public VisualElement Summary { get; } = new VisualElement();

        // Справа от блоков развернутой секции, в узком инспекторе - под ними: превью фигуры
        public VisualElement Side { get; } = new VisualElement();

        private static VisualElement CreateSummary(ScriptSectionBlock section)
        {
            if (section.Preview is { IsEmpty: false })
                return new ShapeGridView(section.Preview, isMiniature: true);

            return new Label(ScriptView.FormatLines(section.LineCount)) { pickingMode = PickingMode.Ignore };
        }

        private void PlaceSide(GeometryChangedEvent evt)
        {
            m_Body.EnableInClassList("script-section__body--narrow", evt.newRect.width < MinWidthForSide);
        }

        private void HandleExpandedChanged(bool isExpanded)
        {
            EnableInClassList("script-section--expanded", isExpanded);
            Summary.EnableInClassList("growth-hidden", isExpanded);
            if (!isExpanded || m_Tree != null)
                return;

            m_Tree = new ScriptGroupView(m_Owner, Section.Group);
            m_Tree.AddToClassList("script-section__tree");

            // В пустой секции выбирать нечего: кнопка видна всегда
            if (Section.Section is { Commands: { Count: 0 } })
            {
                var add = ScriptBlockView.CreateCommandRow(m_Owner, Section.Group.Place, 0);
                add.AddToClassList("script-add--always");
                m_Tree.Add(add);
            }

            m_Body.Insert(0, m_Tree);
            if (Section.Preview == null)
                return;

            Side.Add(new ShapePreviewView(Section.Preview));
            HighlightFigures();
        }

        // Фигура под строкой - вместе с линией слева, операнд - только фоном: линия у операндов общая
        private void HighlightFigures()
        {
            foreach (var view in m_Tree.Query<ScriptBlockView>().ToList())
            {
                if (view.Block.Place.GetNode() is not ScriptNode node || !Section.Preview.Nodes.Contains(node))
                    continue;

                var element = view.parent is ScriptGroupView { Group: { Kind: ScriptGroupKind.Value } } group
                    ? group
                    : (VisualElement)view;
                element.AddToClassList("script-figure");
            }
        }
    }
}

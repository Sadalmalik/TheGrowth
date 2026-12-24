using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Блок редактора скрипта: строки команды или узла и вложенные блоки. Под курсором и выбранный - двумя частями: первая
    /// строка и остальной блок. Блок с заголовком <c>///</c> - строка заголовка, команда под ней с отступом; содержимое
    /// создается при первом развороте.
    /// </summary>
    public sealed class ScriptBlockView : VisualElement
    {
        private const string HeadClass = "script-row--head";
        private const string HiddenClass = "growth-hidden";

        private readonly ScriptView m_Owner;
        private readonly List<ScriptRowView> m_Rows = new List<ScriptRowView>();
        private readonly VisualElement m_TitleRow;
        private readonly VisualElement m_Body;
        private readonly Label m_Arrow;
        private readonly Label m_Note;

        internal ScriptBlockView(ScriptView owner, ScriptBlock block)
        {
            m_Owner = owner;
            Block = block;
            AddToClassList("script-block");
            owner.Register(this);
            if (block.Title == null)
            {
                m_Body = this;
                CreateContent();
                AddNextRow();
                return;
            }

            m_Arrow = new Label();
            m_Note = new Label(GetNote(block));
            m_TitleRow = CreateTitleRow(block.Title);
            Add(m_TitleRow);
            m_Body = CreateGroup();
            m_Body.AddToClassList("script-block__body");
            Add(m_Body);
            ApplyExpanded(owner.State.IsExpanded(block));
            AddNextRow();
        }

        public ScriptBlock Block { get; }

        // Строки команды или узла; пусто, пока блок с заголовком не разворачивали
        public IReadOnlyList<ScriptRowView> Rows => m_Rows;

        // Строка заголовка ///; null - заголовка нет
        public VisualElement TitleRow => m_TitleRow;

        public VisualElement Head => m_TitleRow ?? m_Rows[0];

        public bool IsExpanded { get; private set; } = true;

        public void SetExpanded(bool isExpanded)
        {
            if (m_TitleRow == null || isExpanded == IsExpanded)
                return;

            m_Owner.State.SetExpanded(Block, isExpanded);
            ApplyExpanded(isExpanded);
        }

        private void ApplyExpanded(bool isExpanded)
        {
            IsExpanded = isExpanded;
            if (isExpanded && m_Rows.Count == 0)
                CreateContent();

            m_Arrow.text = isExpanded ? "▾" : "▸";
            m_Note.EnableInClassList(HiddenClass, isExpanded);
            m_Body.EnableInClassList(HiddenClass, !isExpanded);
        }

        private VisualElement CreateTitleRow(string title)
        {
            var row = new VisualElement();
            row.AddToClassList("script-row");
            row.AddToClassList(HeadClass);
            var handle = ScriptRowView.CreateHandleSpace();
            ScriptRowView.AddHandle(handle);
            row.Add(handle);
            m_Arrow.AddToClassList("script-row__arrow");
            row.Add(m_Arrow);

            var text = new Label(title) { enableRichText = false, tooltip = title };
            text.AddToClassList("script-row__title");
            row.Add(text);
            m_Note.AddToClassList("script-row__note");
            row.Add(m_Note);
            row.Add(ScriptRowView.CreateRemoveButton(() => m_Owner.RequestDelete(Block)));
            return row;
        }

        // Что внутри свернутого: if · 5 lines
        private static string GetNote(ScriptBlock block)
        {
            var word = block.IsBroken ? "not parsed" : block.Rows[0].Segments[0].ToString();
            return $"{word} · {ScriptView.FormatLines(block.LineCount)}";
        }

        private void CreateContent()
        {
            if (Block.Lead != null)
                m_Body.Add(new ScriptBlockView(m_Owner, Block.Lead));

            foreach (var row in Block.Rows)
            {
                var view = new ScriptRowView(row, m_Owner.Tags);
                bool isHead = m_TitleRow == null && m_Rows.Count == 0;
                view.EnableInClassList(HeadClass, isHead);
                if (isHead && Block.CanMove)
                    view.AddHandle();

                if (isHead && Block.CanDelete)
                    view.Add(ScriptRowView.CreateRemoveButton(() => m_Owner.RequestDelete(Block)));

                m_Rows.Add(view);
                m_Body.Add(view);
                for (var i = 0; i < row.Groups.Count; i++)
                {
                    var group = new ScriptGroupView(m_Owner, row.Groups[i]);
                    group.EnableInClassList("script-group--next", i > 0);
                    if (row.Groups[i].Kind == ScriptGroupKind.Operands)
                        group.Add(CreateAddRow("+ operand", _ => m_Owner.RequestOperand(Block)));
                    else if (row.Groups[i].Kind == ScriptGroupKind.Commands)
                        group.Add(CreateCommandRow(m_Owner, row.Groups[i].Place, row.Groups[i].Blocks.Count));

                    m_Body.Add(group);
                }
            }

            foreach (var line in Block.MissingLines)
                m_Body.Add(CreateAddRow($"+ {line.Text}", anchor => m_Owner.RequestCommand(line.Place, 0, anchor)));

            if (Block.IsBroken)
                m_Body.Add(ScriptRowView.CreateErrorNote(Block.Errors));
        }

        // У команды без блоков "+ command" - следующая за ней; у остальных - внутри блоков
        private void AddNextRow()
        {
            bool hasBlocks = Block.Rows.SelectMany(row => row.Groups).Any(group => group.Kind == ScriptGroupKind.Commands);
            if (Block.Command != null && !hasBlocks)
                Add(CreateCommandRow(m_Owner, Block.Place.GetList(), Block.Place.Index.Value + 1));
        }

        internal static VisualElement CreateCommandRow(ScriptView owner, ScriptPlace list, int index)
        {
            return CreateAddRow("+ command", anchor => owner.RequestCommand(list, index, anchor));
        }

        // Строка-кнопка; видна, пока блок выбран. В clicked - сама кнопка: к ней привязывают список
        private static VisualElement CreateAddRow(string text, Action<VisualElement> clicked)
        {
            var row = new VisualElement();
            row.AddToClassList("script-row");
            row.AddToClassList("script-add");
            row.Add(ScriptRowView.CreateHandleSpace());
            var button = new Button { text = text };
            button.clicked += () => clicked(button);
            button.AddToClassList("script-add__button");
            row.Add(button);
            return row;
        }

        internal static VisualElement CreateGroup()
        {
            var group = new VisualElement();
            group.AddToClassList("script-group");
            return group;
        }
    }

    // Блоки с линией слева: под плиткой секции или под строкой
    public sealed class ScriptGroupView : VisualElement
    {
        internal ScriptGroupView(ScriptView owner, ScriptGroup group)
        {
            Group = group;
            AddToClassList("script-group");
            foreach (var block in group.Blocks)
                Add(CreateBlock(owner, block));
        }

        public ScriptGroup Group { get; }

        private static VisualElement CreateBlock(ScriptView owner, ScriptBlock block)
        {
            var view = new ScriptBlockView(owner, block);
            if (!block.IsIndented)
                return view;

            var indent = ScriptBlockView.CreateGroup();
            indent.AddToClassList("script-group--operand");
            indent.Add(view);
            return indent;
        }
    }
}

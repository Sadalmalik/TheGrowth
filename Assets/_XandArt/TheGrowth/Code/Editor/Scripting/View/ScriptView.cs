using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Скрипт блоками (<see cref="ScriptDocument"/>): секции плитками, строки текстом, подсветка под курсором, выбор, свёртка,
    /// переход по ссылкам <c>call</c>. По элементу строки находятся узел и параметр: <see cref="ScriptSegmentView.Segment"/>,
    /// <see cref="ScriptBlockView.Block"/>. О файле на диске не знает (<see cref="ScriptFileView"/>).
    /// </summary>
    public sealed class ScriptView : VisualElement
    {
        private const string StylePath = ContentRegistryBuilder.ContentRoot + "/Code/Editor/Scripting/View/ScriptView.uss";
        private const string HoveredClass = "script-block--hovered";
        private const string SelectedClass = "script-block--selected";
        private const string ReadOnlyClass = "script-view--readonly";
        private const string HiddenClass = "growth-hidden";

        // Сдвиг указателя, после которого нажатие - уже не клик
        private const float ClickDistance = 4f;

        private readonly Dictionary<ScriptBlock, ScriptBlockView> m_Blocks = new Dictionary<ScriptBlock, ScriptBlockView>();
        private readonly List<ScriptSectionView> m_Sections = new List<ScriptSectionView>();
        private readonly ScriptBlockDragging m_Dragging;
        private ScriptBlockView m_Hovered;
        private ScriptRowView m_UnderlinedRow;
        private ScriptSegmentView m_Pressed;
        private Vector2 m_PressPosition;
        private bool m_IsPressed;

        public ScriptView()
        {
            AddStyles(this);
            AddToClassList("script-view");

            // Клавиши и команды меню Edit; Tab сюда не ведет
            focusable = true;
            tabIndex = -1;
            m_Dragging = new ScriptBlockDragging(this);
            RegisterCallback<PointerOverEvent>(evt => Hover(evt.target as VisualElement));
            RegisterCallback<PointerLeaveEvent>(_ => Hover(null));
            RegisterCallback<PointerDownEvent>(HandlePointerDown);
            RegisterCallback<PointerUpEvent>(HandlePointerUp);

            // Цель самого события меню - ScriptView; под курсором - цель нажатия
            this.AddManipulator(new ContextualMenuManipulator(
                evt => FillMenu(evt.menu, evt.triggerEvent?.target as VisualElement)));
        }

        // Ctrl+клик по ссылке на секцию другого файла
        public event Action<SectionRef> LinkOpened;

        // Клик по сегменту, у которого есть место (ScriptSegment.Place)
        public event Action<ScriptSegmentView> SegmentClicked;

        // ✕ у блока
        public event Action<ScriptBlock> DeleteRequested;

        // "+ operand" у списка or / and
        public event Action<ScriptBlock> OperandRequested;

        // "+ command", "+ else": список, место в нем и кнопка
        public event Action<ScriptPlace, int, VisualElement> CommandRequested;

        // "+ Hook or property"
        public event Action<VisualElement> SectionRequested;

        // Блок перетащили: список и место в нем, пока блок стоит на прежнем
        public event Action<ScriptBlock, ScriptDropSlot> MoveRequested;

        // Контекстное меню заголовка секции или свойства
        public event Action<DropdownMenu, ScriptSectionView> SectionMenuOpening;

        // Контекстное меню блока; место - под курсором, null - у слов команды, комментария и неразобранной строки
        public event Action<DropdownMenu, ScriptBlock, ScriptPlace> MenuOpening;

        // false - только просмотр: кнопок правки нет, клик по параметру лишь выбирает блок
        public bool IsEditable
        {
            get => !ClassListContains(ReadOnlyClass);
            set => EnableInClassList(ReadOnlyClass, !value);
        }

        public ScriptDocument Document { get; private set; }

        public ScriptViewState State { get; private set; }

        public TagCatalog Tags { get; private set; }

        // Секции на экране; пусто, если вместо дерева исходный текст
        public IReadOnlyList<ScriptSectionView> Sections => m_Sections;

        // Выбранный блок; null - нет
        public ScriptBlock Selected { get; private set; }

        // Фокус у самого редактора, а не у поля или кнопки внутри
        internal bool HasKeyboardFocus => focusController?.focusedElement == this;

        internal static void AddStyles(VisualElement element)
        {
            EditorControlTool.AddStyles(element);
            element.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
        }

        internal static string FormatLines(int count)
        {
            return count == 1 ? "1 line" : $"{count} lines";
        }

        // Нарисовать файл; свернутость и выбор - сохраненные (ScriptViewState)
        public void Show(ScriptDocument document, TagCatalog tags)
        {
            m_Dragging.Cancel();
            Clear();
            m_Blocks.Clear();
            m_Sections.Clear();
            m_Hovered = null;
            m_UnderlinedRow = null;
            m_Pressed = null;
            Selected = null;
            Document = document;
            Tags = tags;
            State = new ScriptViewState(document.FileId);
            if (document.Blocker != null)
            {
                Add(new ScriptSourceView(document));
                return;
            }

            if (document.Sections.Count == 0)
            {
                var empty = new Label("The script is empty");
                empty.AddToClassList("script-view__empty");
                Add(empty);
            }

            foreach (var section in document.Sections)
            {
                var view = new ScriptSectionView(this, section);
                m_Sections.Add(view);
                Add(view);
            }

            Add(CreateSectionButton());

            // Сразу на новом месте: следующая правка файла ищет блок уже от него
            var selected = State.FindSelection(document);
            if (selected != null)
                Select(selected);
        }

        private Button CreateSectionButton()
        {
            var button = new Button { text = "+ Hook or property ▾" };
            button.AddToClassList("script-view__add-section");
            button.clicked += () => SectionRequested?.Invoke(button);
            return button;
        }

        internal void Register(ScriptBlockView view)
        {
            m_Blocks[view.Block] = view;
            view.EnableInClassList(SelectedClass, view.Block == Selected);
        }

        // null - снять выбор
        public void Select(ScriptBlock block)
        {
            if (Selected != null && m_Blocks.TryGetValue(Selected, out ScriptBlockView previous))
                previous.RemoveFromClassList(SelectedClass);

            Selected = block;
            State.SaveSelection(block);
            if (block != null && m_Blocks.TryGetValue(block, out ScriptBlockView view))
                view.AddToClassList(SelectedClass);
        }

        // Элемент под курсором: блок, в котором он лежит, подсвечен целиком, параметр подчеркнут; null - курсора нет
        public void Hover(VisualElement element)
        {
            var block = element?.GetFirstOfType<ScriptBlockView>();
            if (block != m_Hovered)
            {
                m_Hovered?.RemoveFromClassList(HoveredClass);
                block?.AddToClassList(HoveredClass);
                m_Hovered = block;
            }

            var row = element?.GetFirstOfType<ScriptRowView>();
            if (row != m_UnderlinedRow)
                m_UnderlinedRow?.Underline(null);

            m_UnderlinedRow = row;
            var place = element?.GetFirstOfType<ScriptSegmentView>()?.Segment.Place;
            row?.Underline(IsEditable ? place : null);
        }

        internal void RequestDelete(ScriptBlock block)
        {
            DeleteRequested?.Invoke(block);
        }

        internal void RequestOperand(ScriptBlock block)
        {
            OperandRequested?.Invoke(block);
        }

        internal void RequestCommand(ScriptPlace list, int index, VisualElement anchor)
        {
            CommandRequested?.Invoke(list, index, anchor);
        }

        internal void RequestMove(ScriptBlock block, ScriptDropSlot slot)
        {
            MoveRequested?.Invoke(block, slot);
        }

        // Элемент редактора не внутри свернутого
        internal bool IsUnfolded(VisualElement element)
        {
            for (var current = element; current != null && current != this; current = current.hierarchy.parent)
            {
                if (current.ClassListContains(HiddenClass))
                    return false;
            }

            return element != null;
        }

        // null - блок не на экране: секция или блок с заголовком свернуты
        internal ScriptBlockView FindView(ScriptBlock block)
        {
            return block != null && m_Blocks.TryGetValue(block, out ScriptBlockView view) ? view : null;
        }

        private void HandlePointerDown(PointerDownEvent evt)
        {
            var element = evt.target as VisualElement;
            var view = element?.GetFirstOfType<ScriptBlockView>();
            m_IsPressed = false;
            if (evt.button != 0 || !IsShown(view) || element.GetFirstOfType<ScriptLiteralField>() != null)
                return;

            // Хэндл - только перетаскивание: блок с заголовком он не разворачивает
            if (element.ClassListContains(ScriptRowView.HandleClass))
            {
                m_Dragging.Press(evt, view);
                return;
            }

            var segmentView = element.GetFirstOfType<ScriptSegmentView>();
            var segment = segmentView?.Segment;
            if (evt.actionKey && segment is { Kind: ScriptSegmentKind.Link })
            {
                OpenLink((SectionRef)segment.Place.GetValue());
                return;
            }

            m_IsPressed = true;
            m_Pressed = segmentView;
            m_PressPosition = evt.position;
            Select(view.Block);
            if (view.TitleRow != null && (element == view.TitleRow || view.TitleRow.Contains(element)))
                view.SetExpanded(!view.IsExpanded);
        }

        // Клик - по нажатому сегменту: выбор блока сдвигает строки. Нажатие перерисовало скрипт - по сегменту под указателем
        private void HandlePointerUp(PointerUpEvent evt)
        {
            bool isClick = m_IsPressed && Vector2.Distance(m_PressPosition, evt.position) < ClickDistance;
            m_IsPressed = false;
            if (evt.button != 0 || !isClick)
                return;

            var element = evt.target as VisualElement;
            var segment = m_Pressed ?? element?.GetFirstOfType<ScriptSegmentView>();
            var block = segment?.GetFirstAncestorOfType<ScriptBlockView>();
            m_Pressed = null;
            if (!IsShown(block))
                return;

            if (block.Block != Selected)
                Select(block.Block);

            if (IsEditable && segment.Segment.Place != null)
                SegmentClicked?.Invoke(segment);
        }

        // Блок текущего документа: элементы прежнего еще приходят в событиях
        private bool IsShown(ScriptBlockView view)
        {
            return view != null && FindView(view.Block) == view;
        }

        // Меню блока или заголовка секции, в котором лежит element
        internal void FillMenu(DropdownMenu menu, VisualElement element)
        {
            var section = element?.GetFirstOfType<ScriptSectionView>();
            bool isHeader = section != null && (element == section.Header || section.Header.Contains(element));
            if (isHeader && m_Sections.Contains(section))
            {
                SectionMenuOpening?.Invoke(menu, section);
                return;
            }

            var view = element?.GetFirstOfType<ScriptBlockView>();
            if (!IsShown(view) || element.GetFirstOfType<ScriptLiteralField>() != null)
                return;

            Select(view.Block);
            var expression = view.Block is { Command: null, IsBroken: false } ? view.Block.Place : null;
            var place = element.GetFirstOfType<ScriptSegmentView>()?.Segment.Place ?? expression;
            MenuOpening?.Invoke(menu, view.Block, place);
        }

        // Ссылка call / goto: секция этого файла или LinkOpened
        public void OpenLink(SectionRef target)
        {
            if (target.File == null || target.File == Document.FileId)
                GoToSection(target.Section);
            else
                LinkOpened?.Invoke(target);
        }

        // Развернуть секцию и прокрутить к ней; false - такой секции нет (предупреждение в логе)
        public bool GoToSection(string name)
        {
            var view = m_Sections.FirstOrDefault(item => item.Section.Section != null && item.Section.Name == name);
            if (view == null)
            {
                Debug.LogWarning($"[Scripts] Section '{name}' is not found in '{Document.FileId}'");
                return false;
            }

            view.IsExpanded = true;
            ScrollTo(view.Header);
            return true;
        }

        // Выбрать первую строку с ошибкой и показать ее; в исходном тексте - прокрутить к строке
        public void GoToFirstError()
        {
            if (this.Q<ScriptSourceView>()?.FirstError is { } line)
            {
                ScrollTo(line);
                return;
            }

            var row = Document.FindFirstError();
            if (row == null)
                return;

            Select(row.Block);
            Reveal(row.Block);
        }

        // Развернуть все, внутри чего лежит блок, и прокрутить к его первой строке
        public ScriptBlockView Reveal(ScriptBlock block)
        {
            m_Sections.First(view => view.Section == block.Section).IsExpanded = true;
            var parents = new Stack<ScriptBlock>();
            for (var current = block; current != null; current = current.Parent)
                parents.Push(current);

            foreach (var parent in parents)
                m_Blocks[parent].SetExpanded(true);

            var result = m_Blocks[block];
            ScrollTo(result.Head);
            return result;
        }

        private void ScrollTo(VisualElement element)
        {
            // Редактор еще не в окне: прокручивать нечего
            if (panel == null)
            {
                RegisterCallbackOnce<AttachToPanelEvent>(_ => ScrollTo(element));
                return;
            }

            var scroll = GetFirstAncestorOfType<ScrollView>();
            if (scroll != null)
                EditorControlTool.ScrollTo(scroll, element);
        }
    }
}

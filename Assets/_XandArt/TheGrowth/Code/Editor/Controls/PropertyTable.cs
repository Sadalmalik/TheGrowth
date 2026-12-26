using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Таблица по <see cref="SerializedProperty"/> массива классов <c>[Serializable]</c>: рамка с заголовком, колонки
    /// (<see cref="PropertyTableColumn"/>), <c>≡</c> - перетаскивание строки, <c>✕</c> - удаление, <c>+</c> справа под рамкой.
    /// Строки прокручиваются внутри рамки (<see cref="MaxHeight"/>), заголовки остаются на месте. Ошибка ячейки - красная
    /// обводка с причиной в подсказке. С <see cref="CreateDetails"/> строка выбирается кликом, под выбранной - дополнительная
    /// область. Правки - с Undo.
    /// </summary>
    public sealed class PropertyTable : VisualElement
    {
        private const float DefaultMaxHeight = 240f;

        private readonly SerializedProperty m_Array;
        private readonly PropertyTableColumn[] m_Columns;
        private readonly VisualElement m_Frame = new VisualElement();
        private readonly ScrollView m_Scroll = new ScrollView(ScrollViewMode.Vertical);
        private readonly VisualElement m_DropLine = new VisualElement();
        private readonly List<Row> m_Rows = new List<Row>();
        private VisualElement m_Footer;
        private Action m_ErrorsUpdating;
        private int m_SelectedIndex = -1;

        public PropertyTable(SerializedProperty array, string title, params PropertyTableColumn[] columns)
        {
            m_Array = array.Copy();
            m_Columns = columns;
            EditorControlTool.AddStyles(this);
            AddToClassList("growth-table");

            m_Frame.AddToClassList("growth-table__frame");
            Add(m_Frame);
            var titleLabel = new Label(title);
            titleLabel.AddToClassList("growth-table__title");
            m_Frame.Add(titleLabel);
            CreateColumnTitles();

            m_Scroll.AddToClassList("growth-table__rows");
            m_Scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(AlignColumnTitles);
            m_Frame.Add(m_Scroll);
            m_DropLine.AddToClassList("growth-table__drop-line");

            AddButton = EditorControlTool.CreateAddButton("Add row", HandleAdd);
            AddButton.AddToClassList("growth-table__add");
            MaxHeight = DefaultMaxHeight;
            if (m_Array.serializedObject.isEditingMultipleObjects)
            {
                m_Scroll.Add(EditorControlTool.CreateMultiEditNote());
                return;
            }

            Add(AddButton);
            Rebuild();
            this.TrackSerializedObjectValue(m_Array.serializedObject, _ => Refresh());
        }

#region Settings

        // Предел высоты строк, дальше - прокрутка
        public float MaxHeight
        {
            get => m_Scroll.style.maxHeight.value.value;
            set => m_Scroll.style.maxHeight = value;
        }

        // Клик по "+"; параметр - кнопка (к ней привязывают список). null - добавить пустую строку
        public Action<VisualElement> AddRequested { get; set; }

        // Область под выбранной строкой; null - строки не выбираются. Пока число строк прежнее, за свойствами следит сама
        public Func<SerializedProperty, VisualElement> CreateDetails { get; set; }

        // Перед каждой проверкой ячеек и при установке: общие данные для GetError, Footer. Первая проверка - еще в конструкторе
        public Action ErrorsUpdating
        {
            get => m_ErrorsUpdating;
            set
            {
                m_ErrorsUpdating = value;
                UpdateErrors();
            }
        }

        public Button AddButton { get; }

        // Строка внутри рамки под таблицей: итоги
        public VisualElement Footer
        {
            get
            {
                if (m_Footer != null)
                    return m_Footer;

                m_Footer = new VisualElement();
                m_Footer.AddToClassList("growth-table__footer");
                m_Frame.Add(m_Footer);
                return m_Footer;
            }
        }

#endregion

        public int RowCount => m_Rows.Count;

        // Строка с областью CreateDetails; -1 - не выбрана
        public int SelectedIndex
        {
            get => m_SelectedIndex;
            set => Select(value);
        }

#region Editing

        // Сама Unity копирует последнюю строку, здесь - новый экземпляр с начальными значениями полей; setup задает остальное
        public void AppendRow(Action<SerializedProperty> setup = null)
        {
            EditorControlTool.Edit(m_Array, "Add Row", array =>
            {
                array.arraySize++;
                var element = array.GetArrayElementAtIndex(array.arraySize - 1);
                element.boxedValue = Activator.CreateInstance(element.boxedValue.GetType());
                setup?.Invoke(element);
            });
            m_SelectedIndex = m_Array.arraySize - 1;
            Rebuild();
            EditorControlTool.ScrollTo(m_Scroll, m_Rows[m_Rows.Count - 1].Root);
        }

        public void RemoveRow(int index)
        {
            EditorControlTool.Edit(m_Array, "Remove Row", array => array.DeleteArrayElementAtIndex(index));
            if (index == m_SelectedIndex)
                m_SelectedIndex = -1;
            else if (index < m_SelectedIndex)
                m_SelectedIndex--;

            Rebuild();
        }

        public void MoveRow(int from, int to)
        {
            if (from == to)
                return;

            EditorControlTool.Edit(m_Array, "Move Row", array => array.MoveArrayElement(from, to));
            m_SelectedIndex = RowReorderTool.Follow(m_SelectedIndex, from, to);
            Rebuild();
        }

        // Перечитать объект: изменилось число строк - строки создаются заново, иначе обновляются только ошибки
        public void Refresh()
        {
            if (m_Array.serializedObject.isEditingMultipleObjects)
                return;

            if (m_Array.arraySize != m_Rows.Count)
                Rebuild();
            else
                UpdateErrors();
        }

        private void HandleAdd(VisualElement anchor)
        {
            if (AddRequested != null)
                AddRequested(anchor);
            else
                AppendRow();
        }

#endregion


#region Rows

        private void Rebuild()
        {
            CancelDrag();
            m_Scroll.Clear();
            m_Rows.Clear();
            for (var i = 0; i < m_Array.arraySize; i++)
            {
                var row = CreateRow(i);
                m_Rows.Add(row);
                m_Scroll.Add(row.Root);
            }

            if (m_Rows.Count == 0)
            {
                var empty = new Label("Empty");
                empty.AddToClassList("growth-table__empty");
                m_Scroll.Add(empty);
            }

            if (m_SelectedIndex >= m_Rows.Count || CreateDetails == null)
                m_SelectedIndex = -1;

            ShowDetails();
            UpdateErrors();
        }

        private Row CreateRow(int index)
        {
            var property = m_Array.GetArrayElementAtIndex(index);
            var row = new Row(property);
            row.Line.Add(CreateHandle(index));
            foreach (var column in m_Columns)
            {
                var cell = new VisualElement();
                cell.AddToClassList("growth-table__cell");
                ApplyStyle(cell, column);
                cell.Add(column.CreateCell(property.Copy()));

                // После отпускания: выбор по нажатию сворачивает область другой строки, и элемент уезжает из-под указателя
                cell.RegisterCallback<ClickEvent>(_ => Select(index));
                cell.RegisterCallback<PointerDownEvent>(evt => SelectByDropdown(evt, index), TrickleDown.TrickleDown);
                row.Cells.Add(cell);
                row.Line.Add(cell);
            }

            var remove = EditorControlTool.CreateIconButton("✕", "Remove row", () => RemoveRow(index));
            remove.AddToClassList("growth-table__remove");
            row.Line.Add(remove);
            row.Line.Bind(m_Array.serializedObject);
            return row;
        }

        private void UpdateErrors()
        {
            m_ErrorsUpdating?.Invoke();
            for (var i = 0; i < m_Rows.Count; i++)
            {
                for (var column = 0; column < m_Columns.Length; column++)
                {
                    if (m_Columns[column].GetError is { } getError)
                        EditorControlTool.SetError(m_Rows[i].Cells[column], getError(m_Rows[i].Property, i));
                }
            }
        }

        // Меню выпадающего списка забирает отпускание: ClickEvent не приходит
        private void SelectByDropdown(PointerDownEvent evt, int index)
        {
            if (evt.button != 0)
                return;

            for (var element = evt.target as VisualElement; element != evt.currentTarget; element = element.hierarchy.parent)
            {
                if (!element.ClassListContains(EnumField.ussClassName)
                    && !element.ClassListContains(BasePopupField<string, string>.ussClassName))
                    continue;

                // После события: поле в области прежней строки сначала теряет фокус и применяет набранное
                m_Rows[index].Root.schedule.Execute(() => Select(index));
                return;
            }
        }

        private void Select(int index)
        {
            if (CreateDetails == null || index == m_SelectedIndex)
                return;

            if (m_SelectedIndex >= 0)
                m_Rows[m_SelectedIndex].HideDetails();

            m_SelectedIndex = index >= 0 && index < m_Rows.Count ? index : -1;
            ShowDetails();
            if (m_SelectedIndex >= 0)
                EditorControlTool.ScrollTo(m_Scroll, m_Rows[m_SelectedIndex].Details);
        }

        private void ShowDetails()
        {
            if (m_SelectedIndex < 0)
                return;

            var row = m_Rows[m_SelectedIndex];
            row.ShowDetails(CreateDetails(row.Property.Copy()));
            row.Details.Bind(m_Array.serializedObject);
        }

#endregion


#region Column titles

        private readonly VisualElement m_ColumnTitles = new VisualElement();

        private void CreateColumnTitles()
        {
            if (m_Columns.All(column => column.Title == null))
                return;

            m_ColumnTitles.AddToClassList("growth-table__column-titles");
            foreach (var column in m_Columns)
            {
                var label = new Label(column.Title);
                label.AddToClassList("growth-table__column-title");
                ApplyStyle(label, column);
                m_ColumnTitles.Add(label);
            }

            m_Frame.Add(m_ColumnTitles);
        }

        // Полоса прокрутки сужает строки: заголовки - по ширине строк
        private void AlignColumnTitles(GeometryChangedEvent evt)
        {
            m_ColumnTitles.style.width = evt.newRect.width;
        }

        private static void ApplyStyle(VisualElement element, PropertyTableColumn column)
        {
            if (column.ClassName != null)
                element.AddToClassList(column.ClassName);

            if (column.Width > 0f)
                element.style.width = column.Width;
            else
                element.AddToClassList("growth-table__grow");
        }

#endregion


#region Drag

        private const float DragThreshold = 4f;
        private const float DragScrollZone = 16f;
        private const float DragScrollStep = 6f;
        private const long DragScrollInterval = 30;

        // Как height у growth-table__drop-line в стилях
        private const float DropLineHeight = 2f;

        private int m_DragIndex = -1;
        private bool m_IsDragging;
        private Vector2 m_DragStart;
        private Vector2 m_DragPosition;

        private VisualElement CreateHandle(int index)
        {
            var handle = new VisualElement { tooltip = "Drag to reorder" };
            handle.AddToClassList("growth-handle");
            for (var i = 0; i < 3; i++)
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.AddToClassList("growth-handle__line");
                handle.Add(line);
            }

            handle.RegisterCallback<PointerDownEvent>(evt => BeginDrag(evt, handle, index));
            handle.RegisterCallback<PointerMoveEvent>(HandleDrag);
            handle.RegisterCallback<PointerUpEvent>(evt => EndDrag(evt, handle));
            handle.RegisterCallback<PointerCaptureOutEvent>(_ => CancelDrag());
            return handle;
        }

        private void BeginDrag(PointerDownEvent evt, VisualElement handle, int index)
        {
            if (evt.button != 0)
                return;

            m_DragIndex = index;
            m_DragStart = evt.position;
            handle.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void HandleDrag(PointerMoveEvent evt)
        {
            if (m_DragIndex < 0)
                return;

            m_DragPosition = evt.position;
            if (!m_IsDragging)
            {
                if (Vector2.Distance(m_DragStart, m_DragPosition) < DragThreshold)
                    return;

                m_IsDragging = true;
                m_Rows[m_DragIndex].Root.AddToClassList("growth-table__row--dragged");
                m_Scroll.Add(m_DropLine);
                m_Scroll.schedule.Execute(ScrollWhileDragging).Every(DragScrollInterval).Until(() => !m_IsDragging);
            }

            UpdateDropLine();
        }

        private void EndDrag(PointerUpEvent evt, VisualElement handle)
        {
            if (m_DragIndex < 0)
                return;

            m_DragPosition = evt.position;
            var from = m_DragIndex;
            var to = m_IsDragging ? RowReorderTool.GetTargetIndex(from, GetInsertIndex()) : from;

            // Захват снимается до переноса: перенос создает строки заново вместе с ручкой
            CancelDrag();
            handle.ReleasePointer(evt.pointerId);
            MoveRow(from, to);
        }

        private void CancelDrag()
        {
            if (m_DragIndex < 0)
                return;

            m_Rows[m_DragIndex].Root.RemoveFromClassList("growth-table__row--dragged");
            m_DropLine.RemoveFromHierarchy();
            m_DragIndex = -1;
            m_IsDragging = false;
        }

        private int GetInsertIndex()
        {
            var rows = m_Rows.Select(row => row.Root.layout).ToList();
            return RowReorderTool.GetInsertIndex(rows, m_Scroll.contentContainer.WorldToLocal(m_DragPosition).y);
        }

        private void UpdateDropLine()
        {
            var index = GetInsertIndex();
            m_DropLine.style.top = index < m_Rows.Count
                ? m_Rows[index].Root.layout.yMin
                : m_Rows[m_Rows.Count - 1].Root.layout.yMax - DropLineHeight;
        }

        // Курсор у края рамки прокручивает список
        private void ScrollWhileDragging()
        {
            if (!m_IsDragging)
                return;

            var viewport = m_Scroll.contentViewport.worldBound;
            if (m_DragPosition.y < viewport.yMin + DragScrollZone)
                m_Scroll.verticalScroller.value -= DragScrollStep;
            else if (m_DragPosition.y > viewport.yMax - DragScrollZone)
                m_Scroll.verticalScroller.value += DragScrollStep;
            else
                return;

            UpdateDropLine();
        }

#endregion

        private sealed class Row
        {
            public Row(SerializedProperty property)
            {
                Property = property;
                Root.AddToClassList("growth-table__row");
                Line.AddToClassList("growth-table__line");
                Root.Add(Line);
            }

            public SerializedProperty Property { get; }

            public VisualElement Root { get; } = new VisualElement();

            public VisualElement Line { get; } = new VisualElement();

            public List<VisualElement> Cells { get; } = new List<VisualElement>();

            public VisualElement Details { get; private set; }

            public void ShowDetails(VisualElement details)
            {
                Details = details;
                Details.AddToClassList("growth-table__details");
                Root.AddToClassList("growth-table__row--selected");
                Root.Add(Details);
            }

            public void HideDetails()
            {
                Details.RemoveFromHierarchy();
                Details = null;
                Root.RemoveFromClassList("growth-table__row--selected");
            }
        }
    }
}

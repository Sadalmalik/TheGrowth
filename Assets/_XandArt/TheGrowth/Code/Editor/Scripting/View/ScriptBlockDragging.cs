using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Перетаскивание блока за <c>≡</c>: за курсором - первая строка, блок на старом месте бледный, линия - куда он встанет.
    /// Команда - в любой развернутый список команд, кроме своих; операнд - в пределах своего списка. Esc отменяет. Сам перенос -
    /// <see cref="ScriptView.MoveRequested"/>.
    /// </summary>
    internal sealed class ScriptBlockDragging
    {
        private const float DragThreshold = 4f;
        private const float ScrollZone = 16f;
        private const float ScrollStep = 6f;
        private const long ScrollInterval = 30;

        // Насколько выше и ниже редактора курсор еще выбирает место: у края идет прокрутка
        private const float OutsideMargin = 24f;

        // Место под хэндл и отступ группы: линия начинается под первой буквой
        private const float LineIndent = 14f;
        private const float GhostOffset = 12f;

        private const string DraggedClass = "script-block--dragged";

        private readonly ScriptView m_View;
        private readonly VisualElement m_Line = new VisualElement { pickingMode = PickingMode.Ignore };
        private ScriptBlockView m_Block;
        private VisualElement m_Ghost;
        private ScrollView m_Scroll;
        private int m_PointerId;
        private Vector2 m_Start;
        private Vector2 m_Pointer;

        public ScriptBlockDragging(ScriptView view)
        {
            m_View = view;
            m_Line.AddToClassList("script-drop-line");
            view.RegisterCallback<PointerMoveEvent>(HandleMove);
            view.RegisterCallback<PointerUpEvent>(HandleUp);
            view.RegisterCallback<PointerCaptureOutEvent>(_ => Cancel());
            view.RegisterCallback<KeyDownEvent>(HandleKeyDown);
        }

        private bool IsDragging => m_Ghost != null;

        // Нажат хэндл блока
        public void Press(PointerDownEvent evt, ScriptBlockView block)
        {
            Cancel();
            if (!m_View.IsEditable)
                return;

            m_Block = block;
            m_Start = evt.position;
            m_PointerId = evt.pointerId;
            m_View.CapturePointer(m_PointerId);
        }

        private void HandleMove(PointerMoveEvent evt)
        {
            if (m_Block == null)
                return;

            // Кнопку отпустили в другом окне: отпускание сюда не пришло
            if (evt.pressedButtons == 0)
            {
                Cancel();
                return;
            }

            m_Pointer = evt.position;
            if (!IsDragging)
            {
                if (Vector2.Distance(m_Start, m_Pointer) < DragThreshold)
                    return;

                Begin();
            }

            UpdatePosition();
        }

        private void Begin()
        {
            m_Block.AddToClassList(DraggedClass);
            m_Ghost = CreateGhost(m_Block.Block);
            m_View.Add(m_Line);
            m_View.Add(m_Ghost);
            m_Scroll = m_View.GetFirstAncestorOfType<ScrollView>();
            if (m_Scroll == null)
                return;

            m_Scroll.verticalScroller.valueChanged += HandleScrolled;
            m_View.schedule.Execute(ScrollAtEdge).Every(ScrollInterval).Until(() => !IsDragging);
        }

        // Первая строка блока на экране: заголовок или, у except, его левая часть
        private VisualElement CreateGhost(ScriptBlock block)
        {
            var ghost = new VisualElement { pickingMode = PickingMode.Ignore };
            ghost.AddToClassList("script-drag-ghost");
            if (block.Title != null)
            {
                ghost.Add(new Label(block.Title) { enableRichText = false });
                return ghost;
            }

            while (block.Lead != null)
                block = block.Lead;

            var row = new ScriptRowView(block.Rows[0], m_View.Tags);
            row.AddHandle();
            ghost.Add(row);
            return ghost;
        }

        private void HandleUp(PointerUpEvent evt)
        {
            if (m_Block == null)
                return;

            m_Pointer = evt.position;
            var block = m_Block.Block;
            var slot = IsDragging ? FindSlot() : null;
            bool isClick = !IsDragging;

            // До переноса: он рисует скрипт заново
            Cancel();
            if (isClick)
                m_View.Select(block);
            else if (slot != null)
                m_View.RequestMove(block, slot);
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (m_Block == null || evt.keyCode != KeyCode.Escape)
                return;

            Cancel();
            evt.StopPropagation();
        }

        public void Cancel()
        {
            if (m_Block == null)
                return;

            m_Block.RemoveFromClassList(DraggedClass);
            m_Block = null;
            m_Line.RemoveFromHierarchy();
            m_Ghost?.RemoveFromHierarchy();
            m_Ghost = null;
            if (m_Scroll != null)
                m_Scroll.verticalScroller.valueChanged -= HandleScrolled;

            m_Scroll = null;
            if (m_View.HasPointerCapture(m_PointerId))
                m_View.ReleasePointer(m_PointerId);
        }

        private void UpdatePosition()
        {
            var local = m_View.WorldToLocal(m_Pointer);
            m_Ghost.style.left = local.x + GhostOffset;
            m_Ghost.style.top = local.y + GhostOffset;

            var slot = FindSlot();
            m_Line.EnableInClassList("growth-hidden", slot == null);
            if (slot == null)
                return;

            var position = m_View.WorldToLocal(slot.Position);
            m_Line.style.left = position.x + LineIndent;
            m_Line.style.top = position.y - 1f;
        }

        // null - курсор вне редактора
        private ScriptDropSlot FindSlot()
        {
            return IsPointerInside() ? ScriptDropTool.Find(GetSlots(), m_Pointer) : null;
        }

        private bool IsPointerInside()
        {
            var bounds = m_View.worldBound;
            if (m_Scroll != null)
            {
                var viewport = m_Scroll.contentViewport.worldBound;
                bounds.yMin = Mathf.Max(bounds.yMin, viewport.yMin);
                bounds.yMax = Mathf.Min(bounds.yMax, viewport.yMax);
            }

            bounds.yMin -= OutsideMargin;
            bounds.yMax += OutsideMargin;
            return bounds.Contains(m_Pointer);
        }

        private List<ScriptDropSlot> GetSlots()
        {
            var slots = new List<ScriptDropSlot>();
            if (m_Block.Block.Command == null)
            {
                AddSlots(slots, m_Block.GetFirstAncestorOfType<ScriptGroupView>());
                return slots;
            }

            var groups = m_View.Query<ScriptGroupView>().Where(IsTarget).ToList();
            foreach (var group in groups)
                AddSlots(slots, group);

            return slots;
        }

        // Внутрь самого блока нельзя
        private bool IsTarget(ScriptGroupView view)
        {
            return view.Group.Kind == ScriptGroupKind.Commands && !m_Block.Contains(view) && m_View.IsUnfolded(view);
        }

        private void AddSlots(List<ScriptDropSlot> slots, ScriptGroupView view)
        {
            var bounds = view.worldBound;
            var blocks = view.Group.Blocks;
            for (var i = 0; i < blocks.Count; i++)
                slots.Add(new ScriptDropSlot(view.Group, i, new Vector2(bounds.xMin, GetBounds(blocks[i]).yMin)));

            var end = blocks.Count > 0 ? GetBounds(blocks[blocks.Count - 1]).yMax : bounds.yMin;
            slots.Add(new ScriptDropSlot(view.Group, blocks.Count, new Vector2(bounds.xMin, end)));
        }

        // У except среди операндов - вместе с дополнительным отступом
        private Rect GetBounds(ScriptBlock block)
        {
            var view = m_View.FindView(block);
            return (block.IsIndented ? view.parent : view).worldBound;
        }

        // Курсор у края инспектора прокручивает его
        private void ScrollAtEdge()
        {
            if (m_Scroll == null)
                return;

            var viewport = m_Scroll.contentViewport.worldBound;
            if (m_Pointer.y < viewport.yMin + ScrollZone)
                m_Scroll.verticalScroller.value -= ScrollStep;
            else if (m_Pointer.y > viewport.yMax - ScrollZone)
                m_Scroll.verticalScroller.value += ScrollStep;
        }

        // У края или колесом: строки уехали из-под неподвижного курсора
        private void HandleScrolled(float value)
        {
            UpdatePosition();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Действия игрока с картами на сцене, общие для мыши, касания и геймпада: наведение, взять, вести, положить, отменить; для
    /// касания - выделить карту и сходить ею тапами (<see cref="Tap"/>). Правила - у <see cref="ExpeditionSystem"/>: взять или
    /// выделить можно карту с непустым <c>GetAllowedMoves</c>, бросок или тап на такой слот - <c>Play</c>, иначе карта
    /// возвращается на место, модель не меняется. Ввод заблокирован или действие больше не принимается - взятая карта
    /// возвращается, выделение снимается. Устройство ввода каждый кадр вызывает <see cref="Update"/> для взятой карты и
    /// <see cref="CheckSelection"/> для выделенной.
    /// <para>Карту вьюхи слота с фильтром (<see cref="SlotFilter"/>, столбец экрана старта) не берут, а нажимают
    /// (<see cref="Click"/>).</para>
    /// <para>В хабе взять можно карту развёрнутого инвентаря (<see cref="InventoryHand"/>); мест для неё нет, поэтому она всегда
    /// возвращается.</para>
    /// </summary>
    public sealed class CardInteraction : SharedObject, ISceneCancel
    {
        // Подсвеченные слоты и карты, повторяющие реакцию, пока карта взята или выделена
        private readonly List<SlotView> m_HighlightedSlots = new List<SlotView>();
        private readonly List<Entity> m_ReactingCards = new List<Entity>();

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private ExpeditionSystem m_Expedition;

        [Inject]
        private SlotSystem m_Slots;

        [Inject]
        private SlotPresenter m_Presenter;

        [Inject]
        private InventoryHand m_Inventory;

        [Inject]
        private CardViewPool m_Cards;

        [Inject]
        private LocationAreas m_Areas;

        [Inject]
        private InputService m_Input;

        [Inject]
        private IContentRegistry m_Content;

        [Inject]
        private SceneCancel m_SceneCancel;
#pragma warning restore CS0649

        private CardDragMotion m_Motion;
        private SlotSet m_Allowed = SlotSet.Empty;
        private Entity m_Pointed;
        private bool m_WasActive;

        // Слот и ход, в которых карта выделена
        private Slot m_SelectedSlot;
        private int m_SelectedTurn;

        private CardAnimationSet Animations => m_Cards.Config.Animations;

        // Модель переместила или уничтожила взятую карту - вести ее больше нельзя
        private bool CanHold => IsActive && m_Presenter.IsHeld(Held);

        // Действия с картами доступны; UI от этого не зависит
        public bool IsActive => !m_Input.IsBlocked && (m_Expedition.CanAct || m_Inventory.CanAct);

        // Карта под указателем, которую можно взять или нажать
        public Entity Hovered { get; private set; }

        // Открытая карта под указателем или выделенная тапом, даже если взять ее нельзя
        public Entity Focused { get; private set; }

        public Entity Held { get; private set; }

        // Выделенная тапом карта: приподнята, ее допустимые места подсвечены
        public Entity Selected { get; private set; }

        public override void Init()
        {
            m_SceneCancel.Attach(this);
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            m_SceneCancel?.Detach(this);
            Hovered = null;
            Focused = null;
            Held = null;
            Selected = null;
            m_SelectedSlot = null;
            m_HighlightedSlots.Clear();
            m_ReactingCards.Clear();
        }

        // Карта под указателем или null; у касания наведения нет, поэтому выделение снимается
        public void Point(Entity card)
        {
            if (m_Inventory.IsHidden(card))
                card = null;

            Deselect();
            bool isActive = IsActive;
            bool canPoint = Held == null && isActive;

            // Карта могла открыться под указателем
            SetFocused(canPoint ? card : null);
            if (card == m_Pointed && isActive == m_WasActive)
                return;

            m_Pointed = card;
            m_WasActive = isActive;
            SetHovered(canPoint && (CanTake(card) || CanClick(card)) ? card : null);
        }

        // Выделение остается
        public void ClearHovered()
        {
            m_Pointed = null;
            SetHovered(null);
            SetFocused(Selected);
        }

        // Закрытая карта не выделяется
        private void SetFocused(Entity card)
        {
            if (card?.Get<CardBrain>() is not { IsFaceUp: true })
                card = null;

            if (Focused == card)
                return;

            Focus(Focused, isFocused: false);
            Focused = card;
            Focus(Focused, isFocused: true);
        }

        private void Focus(Entity card, bool isFocused)
        {
            var view = card != null ? m_Presenter.FindCard(card) : null;
            if (view != null)
                view.SetFocused(isFocused);
        }

        private void SetHovered(Entity card)
        {
            if (Hovered == card)
                return;

            Hover(Hovered, isHovered: false);
            Hovered = card;
            Hover(Hovered, isHovered: true);
        }

        private void Hover(Entity card, bool isHovered)
        {
            var view = card != null ? m_Presenter.FindCard(card) : null;
            if (view != null)
                view.SetHovered(isHovered);
        }

        private bool CanTake(Entity card)
        {
            return card != null && (m_Inventory.Contains(card) || !m_Expedition.GetAllowedMoves(card).IsEmpty);
        }

        private bool CanClick(Entity card)
        {
            return card != null && m_Presenter.FindFilter(card) != null;
        }

        // Клики не принимаются или карта не из вьюхи с фильтром - ничего
        public void Click(Entity card)
        {
            if (IsActive && Held == null && CanClick(card))
                m_Presenter.FindFilter(card).Click(card);
        }

        public IEnumerable<Entity> GetClickableCards()
        {
            return IsActive ? m_Presenter.GetFilteredCards() : Enumerable.Empty<Entity>();
        }

        public IEnumerable<Entity> GetTakeableCards()
        {
            return IsActive
                ? m_Expedition.GetTakeableCards().Concat(m_Inventory.VisibleCards)
                : Enumerable.Empty<Entity>();
        }

        public void SkipTurn()
        {
            if (IsActive && Held == null)
                m_Expedition.SkipTurn().Forget();
        }

        // false - карту взять нельзя
        public bool TryTake(Entity card)
        {
            if (Held != null || !TryShowTargets(card, canBeEmpty: m_Inventory.Contains(card)))
                return false;

            Held = card;
            var start = m_Areas.Current.ToLocal(m_Presenter.Hold(card));
            var scale = m_Presenter.FindCard(card).transform.lossyScale.x;
            m_Motion = new CardDragMotion(Animations.Drag, Animations.Take, Animations.MoveTime, start, scale);
            return true;
        }

        // Подсветить допустимые места вместо прежнего выделения, canBeEmpty - их может не быть; false - карту взять нельзя
        private bool TryShowTargets(Entity card, bool canBeEmpty = false)
        {
            if (card == null || !IsActive || m_Presenter.FindCard(card) == null)
                return false;

            var allowed = m_Expedition.GetAllowedMoves(card);
            if (allowed.IsEmpty && !canBeEmpty)
                return false;

            Deselect();
            SetHovered(null);
            SetFocused(null);
            m_Allowed = allowed;
            foreach (var slot in m_Allowed)
                SetTarget(slot);

            return true;
        }

        // Верхняя карта слота повторяет реакцию, пустой слот подсвечен
        private void SetTarget(Slot slot)
        {
            var view = m_Presenter.FindSlot(slot.Id);
            if (view == null)
                return;

            var card = slot.IsEmpty ? null : slot.Entities[slot.Count - 1];
            var top = card != null ? m_Presenter.FindCard(card) : null;
            if (top == null)
            {
                view.SetHighlighted(true);
                m_HighlightedSlots.Add(view);
                return;
            }

            top.React(Animations.Target, loop: true);
            m_ReactingCards.Add(card);
        }

        // Кадр: вести взятую карту по лучу из камеры над плоскостью области, на высоте из настроек
        public void Update(Ray pointer, float deltaTime)
        {
            if (Held == null)
                return;

            if (!CanHold)
            {
                Cancel();
                return;
            }

            var area = m_Areas.Current;
            if (area.TryGetPoint(pointer, Animations.Drag.Height, out Vector3 target))
                m_Motion.Update(target, deltaTime);

            m_Presenter.FindCard(Held).Drag(area.ToWorld(m_Motion.Pose), m_Motion.Scale, m_Motion.Tilt);
        }

        // Положить на слот под указателем; true - действие принято
        public bool Drop(Ray pointer)
        {
            if (Held == null)
                return false;

            var slot = CanHold ? FindDropSlot(pointer) : null;
            if (slot == null)
            {
                Cancel();
                return false;
            }

            var card = Held;
            ClearHeld();
            m_Expedition.Play(card, slot).Forget();

            // Действие принято - карта уже перемещена, и презентер ведет ее в новый слот; иначе возвращает на место
            return !m_Presenter.Release(card);
        }

        // Ближайший допустимый слот, карта в котором оказалась бы под указателем
        private Slot FindDropSlot(Ray pointer)
        {
            var size = FieldConfig.GetCardSize(m_Content);
            Slot found = null;
            var min = float.MaxValue;
            foreach (var slot in m_Allowed)
            {
                var view = m_Presenter.FindSlot(slot.Id);
                if (view == null || !view.TryGetDistance(pointer, size, out float distance) || distance >= min)
                    continue;

                found = slot;
                min = distance;
            }

            return found;
        }

        // Вернуть взятую карту на место
        public void Cancel()
        {
            if (Held == null)
                return;

            var card = Held;
            ClearHeld();
            m_Presenter.Release(card);
        }

        // Взятая карта возвращается, следующая отмена сворачивает инвентарь
        public bool TryCancel()
        {
            if (Held == null)
                return m_Inventory.Close();

            Cancel();
            return true;
        }

        private void ClearHeld()
        {
            ClearTargets();
            m_Motion = null;
            Held = null;
        }

        private void ClearTargets()
        {
            foreach (var slot in m_HighlightedSlots)
                slot.SetHighlighted(false);

            foreach (var card in m_ReactingCards)
            {
                var view = m_Presenter.FindCard(card);
                if (view != null)
                    view.StopReaction();
            }

            m_HighlightedSlots.Clear();
            m_ReactingCards.Clear();
            m_Allowed = SlotSet.Empty;
            m_Pointed = null;
        }


#region Selection

        // Карта под пальцем или null; тап мимо карт и допустимых мест выделение не снимает. true - тап использован
        public bool Tap(Entity card, Ray pointer)
        {
            if (Held != null)
                return false;

            CheckSelection();
            var selected = Selected;
            var slot = selected != null ? FindTapSlot(card, pointer) : null;
            if (slot != null)
            {
                Deselect();
                m_Expedition.Play(selected, slot).Forget();
                return true;
            }

            if (card == null || card != selected)
                return Select(card);

            Deselect();
            return true;
        }

        // Рука перекрывает клетки, поэтому у карты под пальцем смотрим только ее слот
        private Slot FindTapSlot(Entity card, Ray pointer)
        {
            if (card == null)
                return FindDropSlot(pointer);

            var slot = m_Slots.GetSlot(card);
            return m_Allowed.Contains(slot) ? slot : null;
        }

        private bool Select(Entity card)
        {
            if (!TryShowTargets(card))
                return false;

            Selected = card;
            m_SelectedSlot = m_Slots.GetSlot(card);
            m_SelectedTurn = m_Expedition.TurnNumber;
            Hover(card, isHovered: true);
            SetFocused(card);
            return true;
        }

        // Ход мог пройти между кадрами, а модель - переместить или уничтожить карту
        public void CheckSelection()
        {
            if (!IsActive
                || m_Expedition.TurnNumber != m_SelectedTurn
                || m_Slots.GetSlot(Selected) != m_SelectedSlot)
                Deselect();
        }

        private void Deselect()
        {
            if (Selected == null)
                return;

            var card = Selected;
            Selected = null;
            m_SelectedSlot = null;
            ClearTargets();
            Hover(card, isHovered: false);
            SetFocused(null);
        }

#endregion
    }
}

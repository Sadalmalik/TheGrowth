using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Slots;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Действия игрока с картами на сцене, общие для мыши, касания и геймпада: наведение, взять, вести, положить, отменить.
    /// Правила - у <see cref="ExpeditionSystem"/>: взять можно карту с непустым <c>GetAllowedMoves</c>, бросок на такой слот -
    /// <c>Play</c>, иначе карта возвращается на место, модель не меняется. Ввод заблокирован или действие больше не принимается -
    /// взятая карта возвращается. Устройство ввода вызывает <see cref="Update"/> каждый кадр.
    /// </summary>
    public sealed class CardInteraction : SharedObject
    {
        // Подсвеченные слоты и карты, повторяющие реакцию, пока карта взята
        private readonly List<SlotView> m_HighlightedSlots = new List<SlotView>();
        private readonly List<Entity> m_ReactingCards = new List<Entity>();

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private ExpeditionSystem m_Expedition;

        [Inject]
        private SlotPresenter m_Presenter;

        [Inject]
        private CardViewPool m_Cards;

        [Inject]
        private InputService m_Input;

        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        private CardDragMotion m_Motion;
        private SlotSet m_Allowed = SlotSet.Empty;
        private Entity m_Pointed;
        private bool m_WasActive;

        private CardAnimationSet Animations => m_Cards.Config.Animations;

        // Модель переместила или уничтожила взятую карту - вести ее больше нельзя
        private bool CanHold => IsActive && m_Presenter.IsHeld(Held);

        // Действия с картами доступны; UI от этого не зависит
        public bool IsActive => !m_Input.IsBlocked && m_Expedition.CanAct;

        // Карта под указателем, которую можно взять
        public Entity Hovered { get; private set; }

        public Entity Held { get; private set; }

        public override void Dispose()
        {
            Hovered = null;
            Held = null;
            m_HighlightedSlots.Clear();
            m_ReactingCards.Clear();
        }

        // Карта под указателем или null
        public void Point(Entity card)
        {
            bool isActive = IsActive;
            if (card == m_Pointed && isActive == m_WasActive)
                return;

            m_Pointed = card;
            m_WasActive = isActive;
            SetHovered(Held == null && isActive && CanTake(card) ? card : null);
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
            return card != null && !m_Expedition.GetAllowedMoves(card).IsEmpty;
        }

        public IEnumerable<Entity> GetTakeableCards()
        {
            return IsActive ? m_Expedition.GetTakeableCards() : Enumerable.Empty<Entity>();
        }

        public void SkipTurn()
        {
            if (IsActive && Held == null)
                m_Expedition.SkipTurn().Forget();
        }

        // false - карту взять нельзя
        public bool TryTake(Entity card)
        {
            if (Held != null
                || card == null
                || !IsActive
                || m_Presenter.FindCard(card) == null)
                return false;

            m_Allowed = m_Expedition.GetAllowedMoves(card);
            if (m_Allowed.IsEmpty)
                return false;

            SetHovered(null);
            Held = card;
            m_Motion = new CardDragMotion(Animations.Drag, Animations.Take, Animations.MoveTime, m_Presenter.Hold(card));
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

        // Кадр: вести взятую карту по лучу из камеры на высоте из настроек
        public void Update(Ray pointer, float deltaTime)
        {
            if (Held == null)
                return;

            if (!CanHold)
            {
                Cancel();
                return;
            }

            if (TryGetPoint(pointer, Animations.Drag.Height, out Vector3 target))
                m_Motion.Update(target, deltaTime);

            m_Presenter.FindCard(Held).Drag(m_Motion.Pose, m_Motion.Tilt);
        }

        private static bool TryGetPoint(Ray ray, float height, out Vector3 point)
        {
            bool isHit = new Plane(Vector3.up, Vector3.up * height).Raycast(ray, out float distance);
            point = ray.GetPoint(distance);
            return isHit;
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

        private void ClearHeld()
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
            m_Motion = null;
            m_Pointed = null;
            Held = null;
        }
    }
}

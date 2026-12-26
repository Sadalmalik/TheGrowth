using System.Collections.Generic;
using System.Linq;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Инвентарь на экране (область локации), общий для устройств ввода: развернуть и свернуть, листать ряд, что под указателем.
    /// Как интерфейс, доступен и во время скриптов, пока игровой ввод не заблокирован; брать карты во время скриптов нельзя
    /// (<see cref="CanAct"/>). Развёрнут ли он - состояние вьюхи (<see cref="InventoryLayout"/>): модель о нём не знает, при
    /// входе в локацию свёрнут. У локации нет вьюхи инвентаря - ничего не делает.
    /// </summary>
    public sealed class InventoryHand : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private SlotPresenter m_Presenter;

        [Inject]
        private LocationAreas m_Areas;

        [Inject]
        private InputService m_Input;

        [Inject]
        private ScriptRunner m_Runner;

        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        // null - инвентаря на экране нет
        private SlotView m_View;
        private InventoryLayout m_Layout;

        // Развернуть, свернуть и листать можно
        public bool IsAvailable => m_Layout != null && !m_Input.IsBlocked;

        // Карты можно брать: скрипты, влияющие на игру, не идут; ввод проверяет вызывающий
        public bool CanAct => m_Layout != null && !m_Runner.HasGameplayRuns;

        public bool IsOpen => m_Layout != null && m_Layout.IsOpen;

        // Карт больше, чем помещается
        public bool CanScroll => IsOpen && m_Layout.GetMaxScroll(Cards.Count) > 0f;

        // Карты в порядке раскладки; взятой среди них нет
        private List<Entity> Cards => m_Presenter.GetCards(m_View);

        // Карты ряда на экране, слева направо
        public IEnumerable<Entity> VisibleCards
        {
            get
            {
                if (!IsOpen)
                    return Enumerable.Empty<Entity>();

                var cards = Cards;
                return cards.Where((_, index) => m_Layout.IsVisible(index, cards.Count));
            }
        }

        public override void Init()
        {
            m_View = m_Presenter.FindSlot(SlotIds.Inventory);
            m_Layout = m_View != null ? m_View.Layout as InventoryLayout : null;
            UpdateWidth();
        }

        public override void Dispose()
        {
            m_View = null;
            m_Layout = null;
        }

        // Каждый кадр: размер окна мог измениться
        public void UpdateWidth()
        {
            if (m_Layout == null)
                return;

            var camera = m_Areas.Camera;
            var scale = m_Layout.transform.lossyScale.x / camera.ScreenNode.lossyScale.x;
            if (m_Layout.SetWidth(camera.ScreenWidth / scale))
                m_Presenter.Rearrange(m_View, isInstant: true);
        }

        // Карта развернутого ряда
        public bool Contains(Entity card)
        {
            return IsOpen && IsInInventory(card);
        }

        // Карта свернутой колоды: лежит рубашкой вверх, хотя в модели может быть открыта
        public bool IsHidden(Entity card)
        {
            return m_Layout != null && !m_Layout.IsOpen && IsInInventory(card);
        }

        private bool IsInInventory(Entity card)
        {
            return card != null && m_Presenter.FindSlot(card) == m_View;
        }

        // Место колоды, в том числе пустое, когда ряд развернут
        public bool IsDeck(Ray pointer)
        {
            return m_Layout != null
                && SlotView.TryGetDistance(m_Layout.Deck, pointer, FieldConfig.GetCardSize(m_Content), out _);
        }

        public void Toggle()
        {
            if (IsAvailable)
                SetOpen(!IsOpen);
        }

        // Свернуть, даже если ввод заблокирован; false - не развернут
        public bool Close()
        {
            if (!IsOpen)
                return false;

            SetOpen(false);
            return true;
        }

        private void SetOpen(bool isOpen)
        {
            m_Layout.IsOpen = isOpen;
            m_Layout.Scroll = 0f;
            m_Presenter.Rearrange(m_View, m_Layout.GetFoldInterval(Cards.Count));
        }

        // Ряд движется вместе с указателем; прежняя и новая точки
        public void Drag(Ray from, Ray to)
        {
            if (IsAvailable && CanScroll && TryGetX(from, out float start) && TryGetX(to, out float end))
                ScrollTo(m_Layout.Scroll + start - end, isInstant: true);
        }

        private bool TryGetX(Ray pointer, out float x)
        {
            var node = m_Layout.transform;
            bool isHit = new Plane(node.up, node.position).Raycast(pointer, out float distance);
            x = node.InverseTransformPoint(pointer.GetPoint(distance)).x;
            return isHit;
        }

        // Колесо: вниз - к следующим картам
        public void ScrollByWheel(float notches)
        {
            if (IsAvailable && CanScroll)
                ScrollTo(m_Layout.Scroll - notches * m_Layout.WheelStep * m_Layout.Step, isInstant: false);
        }

        private void ScrollTo(float scroll, bool isInstant)
        {
            m_Layout.Scroll = Mathf.Clamp(scroll, 0f, m_Layout.GetMaxScroll(Cards.Count));
            m_Presenter.Rearrange(m_View, isInstant: isInstant);
        }

        // Соседняя карта ряда, прокрученного так, чтобы она была видна; у края - та же карта; null - карта не из ряда
        public Entity SelectNext(Entity card, int direction)
        {
            if (!IsAvailable || !IsOpen)
                return null;

            var cards = Cards;
            var current = cards.IndexOf(card);
            if (current < 0)
                return null;

            var index = Mathf.Clamp(current + direction, 0, cards.Count - 1);
            if (CanScroll)
                ScrollTo(m_Layout.GetScrollTo(index, cards.Count), isInstant: false);

            return cards[index];
        }
    }
}

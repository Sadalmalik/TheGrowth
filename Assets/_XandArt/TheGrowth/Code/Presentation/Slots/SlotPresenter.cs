using System;
using System.Collections.Generic;
using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.Utils;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Mechanics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Показывает слоты модели на сцене локации: сущности слотов, у которых есть <see cref="SlotView"/>, - вьюхами в местах
    /// раскладки. При создании области строит всё из текущего состояния (старт и загрузка сохранения - одинаково), дальше
    /// следит за событиями модели. Вьюхи слотов ищутся по ID, поэтому слоты модели могут появиться позже (экспедиция
    /// начинается после загрузки сцены). Сущность в слоте без вьюхи не показывается.
    /// </summary>
    public sealed class SlotPresenter : SharedObject
    {
        private readonly Dictionary<string, SlotView> m_Slots = new Dictionary<string, SlotView>();
        private readonly Dictionary<Entity, EntityPlace> m_Places = new Dictionary<Entity, EntityPlace>();

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LocationRoot m_Root;

        [Inject]
        private CardViewPool m_Cards;

        [Inject]
        private SlotSystem m_SlotSystem;

        [Inject]
        private EntityRegistry m_Entities;

        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        public override void Init()
        {
            foreach (var view in m_Root.GetComponentsInChildren<SlotView>(includeInactive: true))
            {
                if (!m_Slots.TryAdd(view.SlotId, view))
                    Debug.LogWarning($"[Slots] '{view.name}': another view shows the slot '{view.SlotId}'", view);
            }

            foreach (var slot in m_SlotSystem.Slots)
            {
                foreach (var entity in slot.Entities)
                    Show(entity, slot);

                Arrange(slot.Id);
            }

            m_SlotSystem.Moved += HandleMoved;
            m_Entities.Created += HandleCreated;
            m_Entities.Destroyed += HandleDestroyed;
        }

        private void HandleMoved(EntityMoved moved)
        {
            Show(moved.Entity, moved.To);
            Arrange(moved.From.Id);
            if (moved.To != moved.From)
                Arrange(moved.To.Id);
        }

        private void HandleCreated(EntityCreated created)
        {
            var slot = m_SlotSystem.GetSlot(created.Entity);
            if (slot == null)
                return;

            Show(created.Entity, slot);
            Arrange(slot.Id);
        }

        private void HandleDestroyed(EntityDestroyed destroyed)
        {
            if (!m_Places.Remove(destroyed.Entity, out EntityPlace place))
                return;

            Release(place);
            Arrange(place.Slot.SlotId);
        }

        // У слота нет вьюхи - сущность убирается со сцены
        private void Show(Entity entity, Slot slot)
        {
            var view = FindSlot(slot.Id);
            m_Places.TryGetValue(entity, out EntityPlace place);
            if (view == null)
            {
                if (place != null)
                {
                    m_Places.Remove(entity);
                    Release(place);
                }

                return;
            }

            if (place == null)
            {
                if (!TryCreate(entity, view.transform, out place))
                    return;

                m_Places.Add(entity, place);
            }

            place.Slot = view;
            place.Node.SetParent(view.transform, worldPositionStays: false);
        }

        private void Arrange(string slotId)
        {
            var view = FindSlot(slotId);
            if (view == null || !m_SlotSystem.TryGet(slotId, out Slot slot))
                return;

            if (slot.IsEmpty)
                return;

            var thickness = CardViewConfig.Get(m_Content).Thickness;
            for (var i = 0; i < slot.Count; i++)
            {
                // Вьюха не создалась: ошибка контента, уже в логе
                if (!m_Places.TryGetValue(slot.Entities[i], out EntityPlace place))
                    continue;

                var pose = view.Layout.GetPose(i, slot.Count, thickness);
                place.Node.SetLocalPositionAndRotation(pose.position, pose.rotation);
                if (place.Card != null)
                    place.Card.SetSortingOrder(view.Layout.GetSortingOrder(i));
            }
        }

        // Ошибка вьюхи не должна прерывать операцию модели, из события которой она создается
        private bool TryCreate(Entity entity, Transform parent, out EntityPlace place)
        {
            place = null;
            try
            {
                place = Create(entity, parent);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, parent);
            }

            return place != null;
        }

        private EntityPlace Create(Entity entity, Transform parent)
        {
            if (entity.Kind == EntityKind.Card)
            {
                var card = m_Cards.Get(entity, parent);
                return new EntityPlace(card.transform, card);
            }

            var prefab = entity.Get<MechanicVisual>()?.Settings.Prefab;
            var node = prefab != null
                ? Object.Instantiate(prefab, parent).transform
                : new GameObject().transform;
            node.name = $"{entity.Model.Id} {entity.InstanceId}";
            return new EntityPlace(node, null);
        }

        private void Release(EntityPlace place)
        {
            if (place.Card != null)
                m_Cards.Release(place.Card);
            else if (place.Node != null)
                HierarchyUtils.SafeDestroy(place.Node.gameObject);
        }

        // Вьюха слота по ID; нет на сцене - null
        public SlotView FindSlot(string slotId)
        {
            return m_Slots.TryGetValue(slotId, out SlotView view) ? view : null;
        }

        // Вьюха карты; не показана - null
        public CardView FindCard(Entity card)
        {
            return m_Places.TryGetValue(card, out EntityPlace place) ? place.Card : null;
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            if (m_SlotSystem == null || m_Entities == null)
                return;

            m_SlotSystem.Moved -= HandleMoved;
            m_Entities.Created -= HandleCreated;
            m_Entities.Destroyed -= HandleDestroyed;
            foreach (var place in m_Places.Values)
                Release(place);

            m_Places.Clear();
            m_Slots.Clear();
        }

        // Card - только у карты
        private sealed class EntityPlace
        {
            public Transform Node { get; }

            public CardView Card { get; }

            public SlotView Slot { get; set; }

            public EntityPlace(Transform node, CardView card)
            {
                Node = node;
                Card = card;
            }
        }
    }
}

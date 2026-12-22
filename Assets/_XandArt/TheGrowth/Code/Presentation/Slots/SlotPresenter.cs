using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.Architecture.Utils;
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
        // Взятая карта - поверх руки
        private const int HeldSortingOrder = 1000;

        private readonly Dictionary<string, SlotView> m_Slots = new Dictionary<string, SlotView>();
        private readonly Dictionary<Entity, EntityPlace> m_Places = new Dictionary<Entity, EntityPlace>();

        // Убраны из слотов, доигрывают исчезновение
        private readonly List<CardView> m_Leaving = new List<CardView>();

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LocationRoot m_Root;

        [Inject]
        private CardViewPool m_Cards;

        [Inject]
        private SlotSystem m_SlotSystem;

        [Inject]
        private EntityRegistry m_Entities;
#pragma warning restore CS0649

        private CardAnimationSet Animations => m_Cards.Config.Animations;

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
            if (moved.To == moved.From)
            {
                Arrange(moved.To.Id, isInstant: true);
                return;
            }

            Arrange(moved.From.Id);
            if (FindSlot(moved.To.Id) == null)
                return;

            bool isDealt = moved.From.Id == SlotIds.Deck;
            if (isDealt)
                RaiseToTop(moved.Entity, moved.From);

            Arrange(moved.To.Id, moved.Entity, isDealt ? Animations.Deal : Animations.Move, Animations.Land);
        }

        // Карта взята из середины колоды, а вылетает с ее верха
        private void RaiseToTop(Entity entity, Slot deck)
        {
            var view = FindSlot(deck.Id);
            if (view == null || !m_Places.TryGetValue(entity, out EntityPlace place))
                return;

            var top = view.Layout.GetPose(deck.Count, deck.Count + 1, m_Cards.Config.Thickness);
            place.Node.position = view.transform.TransformPoint(top.position);
        }

        private void HandleCreated(EntityCreated created)
        {
            var slot = m_SlotSystem.GetSlot(created.Entity);
            if (slot == null)
                return;

            Show(created.Entity, slot);
            Arrange(slot.Id, created.Entity);
        }

        private void HandleDestroyed(EntityDestroyed destroyed)
        {
            if (!m_Places.Remove(destroyed.Entity, out EntityPlace place))
                return;

            Remove(place);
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
                    Remove(place);
                }

                return;
            }

            if (place == null)
            {
                if (!TryCreate(entity, view.transform, out place))
                    return;

                m_Places.Add(entity, place);
            }

            place.IsHeld = false;
            if (place.Slot == view)
                return;

            place.Slot = view;
            place.Pose = null;
            place.Node.SetParent(view.transform, worldPositionStays: true);
        }

        // Карта main едет по profile и приземляется по land, остальные - по профилю сдвига; впервые показанные встают сразу
        private void Arrange(
            string slotId,
            Entity main = null,
            AnimationProfile profile = null,
            AnimationProfile land = null,
            bool isInstant = false)
        {
            var view = FindSlot(slotId);
            if (view == null || !m_SlotSystem.TryGet(slotId, out Slot slot))
                return;

            // Вьюхи может не быть: ошибка контента, уже в логе
            var places = new List<EntityPlace>();
            foreach (var entity in slot.Entities)
            {
                if (m_Places.TryGetValue(entity, out EntityPlace place) && !place.IsHeld)
                    places.Add(place);
            }

            for (var i = 0; i < places.Count; i++)
            {
                var place = places[i];
                var pose = view.Layout.GetPose(i, places.Count, m_Cards.Config.Thickness);
                if (place.Card != null)
                    place.Card.SetSortingOrder(view.Layout.GetSortingOrder(i));

                if (place.Pose == pose)
                    continue;

                place.Pose = pose;
                if (place.Card == null)
                    place.Node.SetLocalPositionAndRotation(pose.position, pose.rotation);
                else
                    Place(place, pose, place.Card.Entity == main, profile, land, isInstant);

                place.IsNew = false;
            }
        }

        private void Place(
            EntityPlace place,
            Pose pose,
            bool isMain,
            AnimationProfile profile,
            AnimationProfile land,
            bool isInstant)
        {
            if (!isInstant && !place.IsNew)
            {
                if (isMain)
                    place.Card.MoveTo(pose, profile, land);
                else
                    place.Card.MoveTo(pose, Animations.Shift);

                return;
            }

            place.Card.PlaceAt(pose);

            // Колода наполняется до раздачи: ее карты появляются сразу
            if (isMain && place.IsNew && place.Slot.SlotId != SlotIds.Deck)
                place.Card.Play(Animations.Appear).Forget();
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

        // Карта исчезает по профилю, потом ее вьюха освобождается
        private void Remove(EntityPlace place)
        {
            if (place.Card != null)
                LeaveAsync(place.Card).Forget();
            else
                ReleaseView(place);
        }

        private async UniTaskVoid LeaveAsync(CardView card)
        {
            m_Leaving.Add(card);
            try
            {
                await card.Play(Animations.Disappear);
            }
            finally
            {
                // Локация закрыта раньше - вьюха уже освобождена
                if (m_Leaving.Remove(card))
                    m_Cards.Release(card);
            }
        }

        private void ReleaseView(EntityPlace place)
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

        // Вьюха карты, в том числе исчезающей; нет - null
        public CardView FindAnimatedCard(Entity card)
        {
            var view = FindCard(card);
            return view != null ? view : m_Leaving.Find(leaving => leaving.Entity == card);
        }

        // Карта взята и не перемещена с тех пор моделью
        public bool IsHeld(Entity card)
        {
            return m_Places.TryGetValue(card, out EntityPlace place) && place.IsHeld;
        }

        // Дальше карту ведет указатель, остальные карты слота смыкаются; результат - мировые координаты карты
        public Pose Hold(Entity card)
        {
            var place = m_Places[card];
            place.IsHeld = true;
            place.Pose = null;
            place.Card.SetSortingOrder(HeldSortingOrder);
            Arrange(place.Slot.SlotId);
            return new Pose(place.Node.position, place.Node.rotation);
        }

        // Вернуть взятую карту в слот; false - карта уже не взята: ее переместила модель
        public bool Release(Entity card)
        {
            if (!IsHeld(card))
                return false;

            var place = m_Places[card];
            place.IsHeld = false;
            Arrange(place.Slot.SlotId, card, Animations.Return);
            return true;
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
                ReleaseView(place);

            // Освобождение завершает исчезновение, а оно меняет список
            var leaving = m_Leaving.ToArray();
            m_Leaving.Clear();
            foreach (var card in leaving)
                m_Cards.Release(card);

            m_Places.Clear();
            m_Slots.Clear();
        }

        // Card - только у карты; Pose - место в слоте, куда сущность поставлена или едет, null - места еще нет
        private sealed class EntityPlace
        {
            public Transform Node { get; }

            public CardView Card { get; }

            public SlotView Slot { get; set; }

            public Pose? Pose { get; set; }

            // Еще не ставилась: встает на место без анимации
            public bool IsNew { get; set; } = true;

            public bool IsHeld { get; set; }

            public EntityPlace(Transform node, CardView card)
            {
                Node = node;
                Card = card;
            }
        }
    }
}

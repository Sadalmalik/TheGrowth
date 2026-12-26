using System;
using System.Collections.Generic;
using System.Linq;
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
    /// начинается после загрузки сцены). Сущность в слоте без вьюхи не показывается. Вьюх с <see cref="SlotFilter"/> у слота
    /// может быть несколько: пока активна их область, подходящие им карты лежат в них.
    /// </summary>
    public sealed class SlotPresenter : SharedObject
    {
        // Взятая карта - поверх руки
        private const int HeldSortingOrder = 1000;

        // Вьюхи слотов без фильтра
        private readonly Dictionary<string, SlotView> m_Slots = new Dictionary<string, SlotView>();

        // По порядку в иерархии
        private readonly List<SlotFilter> m_Filters = new List<SlotFilter>();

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

        [Inject]
        private LocationAreas m_Areas;
#pragma warning restore CS0649

        private CardAnimationSet Animations => m_Cards.Config.Animations;

        public override void Init()
        {
            foreach (var view in m_Root.GetComponentsInChildren<SlotView>(includeInactive: true))
                AddView(view);

            foreach (var slot in m_SlotSystem.Slots)
                Refresh(slot);

            m_SlotSystem.Moved += HandleMoved;
            m_Entities.Created += HandleCreated;
            m_Entities.Destroyed += HandleDestroyed;
            m_Areas.ActiveChanged += HandleActiveAreaChanged;
            foreach (var filter in m_Filters)
                filter.Changed += HandleFilterChanged;
        }

        private void AddView(SlotView view)
        {
            if (view.TryGetComponent(out SlotFilter filter))
            {
                if (filter.Area != null)
                    m_Filters.Add(filter);
                else
                    Debug.LogWarning($"[Slots] '{view.name}': the filter has no area, the view is not used", view);

                return;
            }

            if (!m_Slots.TryAdd(view.SlotId, view))
                Debug.LogWarning($"[Slots] '{view.name}': another view shows the slot '{view.SlotId}'", view);
        }

        // Входят в область - карты вылетают по очереди, уходят - возвращаются сразу
        private void HandleActiveAreaChanged()
        {
            RefreshFiltered(m_Areas.Active == null ? 0f : null);
        }

        // Без очереди: в ней нажатая карта тронулась бы последней
        private void HandleFilterChanged()
        {
            RefreshFiltered(interval: 0f);
        }

        // Место карт слотов с фильтрами могло измениться
        private void RefreshFiltered(float? interval)
        {
            foreach (var slotId in m_Filters.Select(filter => filter.View.SlotId).Distinct())
            {
                if (m_SlotSystem.TryGet(slotId, out Slot slot))
                    Refresh(slot, interval);
            }
        }

        // Взятой карте место выбирает Release
        private void Refresh(Slot slot, float? interval = null)
        {
            foreach (var entity in slot.Entities)
            {
                if (!IsHeld(entity))
                    Show(entity, slot);
            }

            ArrangeAll(slot.Id, interval: interval);
        }

        private void HandleMoved(EntityMoved moved)
        {
            // Show меняет вьюху места, а у нового слота ее может не быть: тогда Show убирает карту
            m_Places.TryGetValue(moved.Entity, out EntityPlace removed);
            var from = removed?.Slot;
            Show(moved.Entity, moved.To);
            if (moved.To == moved.From)
            {
                ArrangeAll(moved.To.Id, isInstant: true);
                return;
            }

            if (from != null)
                Arrange(from, removed: removed);

            var to = FindSlot(moved.Entity);
            if (to == null)
                return;

            bool isDealt = moved.From.Id == SlotIds.Deck;
            if (isDealt)
                RaiseToTop(moved.Entity, moved.From);

            Arrange(to, moved.Entity, isDealt ? Animations.Deal : Animations.Move, Animations.Land);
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
            var view = FindSlot(created.Entity);
            if (view != null)
                Arrange(view, created.Entity);
        }

        private void HandleDestroyed(EntityDestroyed destroyed)
        {
            if (!m_Places.Remove(destroyed.Entity, out EntityPlace place))
                return;

            Remove(place);
            Arrange(place.Slot, removed: place);
        }

        // У слота нет вьюхи - сущность убирается со сцены
        private void Show(Entity entity, Slot slot)
        {
            var view = FindView(entity, slot.Id);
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

        // Раскладка слота изменилась: карты едут к новым местам с паузой interval между ними или встают сразу
        public void Rearrange(SlotView view, float interval = 0f, bool isInstant = false)
        {
            Arrange(view, isInstant: isInstant, interval: interval);
        }

        // Все вьюхи слота
        private void ArrangeAll(string slotId, bool isInstant = false, float? interval = null)
        {
            var main = FindSlot(slotId);
            if (main != null)
                Arrange(main, isInstant: isInstant, interval: interval);

            foreach (var filter in m_Filters)
            {
                if (filter.View.SlotId == slotId)
                    Arrange(filter.View, isInstant: isInstant, interval: interval);
            }
        }

        // main едет по profile и land, новые встают сразу, остальные сдвигаются - очередью от main или removed с паузой interval
        private void Arrange(
            SlotView view,
            Entity main = null,
            AnimationProfile profile = null,
            AnimationProfile land = null,
            bool isInstant = false,
            EntityPlace removed = null,
            float? interval = null)
        {
            var filter = FindFilter(view);
            var places = GetPlaces(view);
            var shifted = new List<EntityPlace>();

            // Место вынутой карты - между ее соседями в новом ряду
            var change = removed != null ? removed.Index - 0.5f : 0f;
            for (var i = 0; i < places.Count; i++)
            {
                var place = places[i];
                bool isMain = place.Card != null && place.Card.Entity == main;
                place.Index = i;
                if (isMain)
                    change = i;

                var pose = view.Layout.GetPose(i, places.Count, m_Cards.Config.Thickness);
                if (place.Card != null)
                {
                    place.Card.SetSortingOrder(view.Layout.GetSortingOrder(i));
                    place.Card.SetDimmed(filter != null && filter.GetRank(place.Card.Entity) == 0);
                }

                if (place.Pose == pose)
                    continue;

                place.Pose = pose;
                if (place.Card == null)
                    place.Node.SetLocalPositionAndRotation(pose.position, pose.rotation);
                else if (isInstant || place.IsNew)
                    PlaceAtOnce(place, pose, isMain);
                else if (isMain)
                    MoveMain(place, pose, profile, land);
                else
                    shifted.Add(place);

                place.IsNew = false;
            }

            Shift(shifted, interval ?? (view.Layout.IsRow ? Animations.ShiftInterval : 0f), change);
        }

        // Сущности слота, показанные в view, по порядку, без взятой. У сущности может не быть вьюхи: ошибка контента, уже в логе
        private List<EntityPlace> GetPlaces(SlotView view)
        {
            var places = new List<EntityPlace>();
            if (!m_SlotSystem.TryGet(view.SlotId, out Slot slot))
                return places;

            var filter = FindFilter(view);
            var entities = filter != null ? slot.Entities.OrderBy(filter.GetRank) : slot.Entities.AsEnumerable();
            foreach (var entity in entities)
            {
                if (m_Places.TryGetValue(entity, out EntityPlace place) && place.Slot == view && !place.IsHeld)
                    places.Add(place);
            }

            return places;
        }

        private static void MoveMain(EntityPlace place, Pose pose, AnimationProfile profile, AnimationProfile land)
        {
            place.Card.SetCovered(place.IsFaceDown, delay: 0f);
            place.Card.MoveTo(pose, profile, land);
        }

        // Очередь - только у стоящих карт, едущая сразу поворачивает к новому месту
        private void Shift(List<EntityPlace> places, float interval, float change)
        {
            var queue = new List<EntityPlace>();
            foreach (var place in places)
            {
                var pose = place.Pose.Value;
                if (place.Card.IsMoving)
                {
                    ShiftTo(place, delay: 0f);
                }
                else if (place.Card.IsAt(pose))
                {
                    // Ряд вернулся к прежнему виду
                    place.Card.SetCovered(place.IsFaceDown, delay: 0f);
                    place.Card.CancelDelayedShift();
                }
                else
                {
                    queue.Add(place);
                }
            }

            var indices = queue.ConvertAll(place => place.Index);
            var turns = RowShiftTool.GetTurns(indices, Animations.ShiftOrder, change);
            for (var i = 0; i < queue.Count; i++)
                ShiftTo(queue[i], turns[i] * interval);
        }

        // Карта поворачивается вместе со сдвигом
        private static void ShiftTo(EntityPlace place, float delay)
        {
            place.Card.SetCovered(place.IsFaceDown, delay);
            place.Card.ShiftTo(place.Pose.Value, delay);
        }

        private void PlaceAtOnce(EntityPlace place, Pose pose, bool isMain)
        {
            place.Card.SetCoveredAtOnce(place.IsFaceDown);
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
            card.CancelDelayedShift();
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

        // Фильтр вьюхи, в которой показана карта; карта не показана или вьюха без фильтра - null
        public SlotFilter FindFilter(Entity card)
        {
            var view = FindSlot(card);
            return view != null ? FindFilter(view) : null;
        }

        // null - у вьюхи нет фильтра
        private SlotFilter FindFilter(SlotView view)
        {
            return m_Filters.Find(filter => filter.View == view);
        }

        // Вьюха слота, в которой должна лежать карта; нет на сцене - null
        private SlotView FindView(Entity entity, string slotId)
        {
            var accepting = m_Filters.Find(
                filter => filter.View.SlotId == slotId && filter.Area == m_Areas.Active && filter.Accepts(entity));
            return accepting != null ? accepting.View : FindSlot(slotId);
        }

        // Вьюха слота без фильтра по ID; нет на сцене - null
        public SlotView FindSlot(string slotId)
        {
            return m_Slots.TryGetValue(slotId, out SlotView view) ? view : null;
        }

        // Вьюха слота, в которой показана карта; не показана - null
        public SlotView FindSlot(Entity card)
        {
            return m_Places.TryGetValue(card, out EntityPlace place) ? place.Slot : null;
        }

        // Карты слота в порядке раскладки: только показанные, без взятой
        public List<Entity> GetCards(SlotView view)
        {
            var cards = new List<Entity>();
            foreach (var place in GetPlaces(view))
            {
                if (place.Card != null)
                    cards.Add(place.Card.Entity);
            }

            return cards;
        }

        // Карты, показанные во вьюхах с фильтром
        public IEnumerable<Entity> GetFilteredCards()
        {
            return m_Filters.SelectMany(filter => GetCards(filter.View));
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
            place.Card.SetCovered(place.IsFaceDown, delay: 0f);
            place.Card.CancelDelayedShift();
            place.Card.SetSortingOrder(HeldSortingOrder);
            place.Card.SetDimmed(false);
            Arrange(place.Slot, removed: place);
            return new Pose(place.Node.position, place.Node.rotation);
        }

        // Вернуть взятую карту в слот; false - карта уже не взята: ее переместила модель
        public bool Release(Entity card)
        {
            if (!IsHeld(card))
                return false;

            // Пока карту держали, область или фильтр могли смениться
            Show(card, m_SlotSystem.GetSlot(card));
            var view = FindSlot(card);
            if (view != null)
                Arrange(view, card, Animations.Return);

            return true;
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            if (m_SlotSystem == null || m_Entities == null || m_Areas == null)
                return;

            m_SlotSystem.Moved -= HandleMoved;
            m_Entities.Created -= HandleCreated;
            m_Entities.Destroyed -= HandleDestroyed;
            m_Areas.ActiveChanged -= HandleActiveAreaChanged;
            foreach (var filter in m_Filters)
                filter.Changed -= HandleFilterChanged;

            foreach (var place in m_Places.Values)
                ReleaseView(place);

            // Освобождение завершает исчезновение, а оно меняет список
            var leaving = m_Leaving.ToArray();
            m_Leaving.Clear();
            foreach (var card in leaving)
                m_Cards.Release(card);

            m_Places.Clear();
            m_Slots.Clear();
            m_Filters.Clear();
        }

        // Card - только у карты; Pose - место в слоте, куда сущность поставлена или едет, null - места еще нет
        private sealed class EntityPlace
        {
            public Transform Node { get; }

            public CardView Card { get; }

            public SlotView Slot { get; set; }

            public Pose? Pose { get; set; }

            // Номер среди показанных сущностей слота; у вынутой - последний, пока была в слоте
            public int Index { get; set; }

            // Еще не ставилась: встает на место без анимации
            public bool IsNew { get; set; } = true;

            public bool IsHeld { get; set; }

            public bool IsFaceDown => Slot.Layout.IsFaceDown;

            public EntityPlace(Transform node, CardView card)
            {
                Node = node;
                Card = card;
            }
        }
    }
}

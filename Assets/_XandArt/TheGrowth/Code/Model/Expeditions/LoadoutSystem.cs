using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Saves;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using UnityEngine;

namespace TheGrowth.Model.Expeditions
{
    /// <summary>
    /// Выбор для экспедиции (система сессии, секция <c>loadout</c>): что игрок возьмёт с собой. Позиции - герой
    /// (<see cref="Hero"/>) и рука (<see cref="Hand"/>, <c>hand[0..N]</c>, N - ёмкость руки экспедиции из <see cref="SlotsConfig"/>;
    /// 0 - без ограничения) - ссылаются на карты, как быстрые слоты в RPG. Владение и выбор - разные связи: выбор карту не
    /// перемещает, она остаётся там, где лежит (инвентарь); связь хранится только здесь. Кроме карт выбрана локация
    /// (<see cref="Location"/>).
    /// <list type="bullet">
    /// <item>Назначение (<see cref="SetHero"/>, <see cref="SetHand"/>) проверяет: живая карта сессии; на героя - карта героя
    /// (<see cref="HeroCard"/>), в руку - карта способности (<see cref="AbilityCard"/>), подходящая выбранному герою (героя нет -
    /// только способности игрока); одна карта - одна позиция. Нарушение - исключение, ничего не меняется; null - очистить
    /// позицию. Правила по конфигам карт - <see cref="HeroRules"/>.</item>
    /// <item>Смена героя очищает позиции руки со способностями, которые новому герою не подходят.</item>
    /// <item>Выбор на экране старта (<see cref="PickHero"/>, <see cref="PickAbility"/>): новая способность встаёт в конец руки, лишняя
    /// первая вытесняется. Пустые позиции заполняют подходящие карты инвентаря (<see cref="Fill"/>).</item>
    /// <item>Локация (<see cref="SetLocation"/>) - только из открытых (<see cref="OpenLocationsSystem"/>); закрыли - не выбрана.</item>
    /// <item>Карта уничтожена - её позиция пустеет; герой - вместе со своими способностями. Старт и конец экспедиции
    /// ссылки не меняют: после экспедиции герой и способности снова в инвентаре, выбор прежний.</item>
    /// <item>Старт (<see cref="CanStartExpedition"/>, <see cref="StartExpedition"/>): локация - экспедиция, герой выбран, все карты
    /// выбора - в инвентаре, проверки <see cref="ExpeditionSystem.CanStart"/>; затем <see cref="ExpeditionSystem.Start"/> с героем и
    /// способностями выбора.</item>
    /// </list>
    /// Сейв - <c>InstanceId</c> по позициям; связывается с сущностями в <see cref="OnSessionReady"/> (после слотов: они уничтожают
    /// сущности без слота). Карта не восстановлена или её нельзя выбрать на позицию (<see cref="CanSetHero"/>,
    /// <see cref="CanSetHand"/>: не того вида, не подходит герою, повторяется, позиция за ёмкостью руки) - предупреждение, позиция
    /// пуста. Локация - по ID; её нет в контенте или она не открыта - предупреждение, локация не выбрана.
    /// </summary>
    public sealed class LoadoutSystem : SaveableSystem<LoadoutSave>, ISessionReady
    {
        public const string Key = "loadout";

        // После секций сущностей и слотов
        public const int Order = ExpeditionSystem.Order + 10;

        private const string LogSource = "[Saves] Section '" + Key + "'";

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private SlotSystem m_Slots;

        [Inject]
        private EntityRegistry m_Entities;

        [Inject]
        private ExpeditionSystem m_Expedition;

        [Inject]
        private OpenLocationsSystem m_OpenLocations;

        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        private readonly List<Entity> m_Hand = new List<Entity>();
        private LoadoutSave m_Pending;

        public override string SaveKey => Key;

        public override int LoadOrder => Order;

        // Выбранная карта героя; null - герой не выбран
        public Entity Hero { get; private set; }

        // Выбранная локация экспедиции; null - не выбрана
        public LocationModel Location { get; private set; }

        /// <summary>
        /// Позиции руки по порядку, пустая - null: с ограничением ёмкости - ровно <see cref="HandCapacity"/> позиций, без
        /// ограничения - до последней заданной.
        /// </summary>
        public IReadOnlyList<Entity> Hand => m_Hand;

        // Число позиций руки - емкость руки экспедиции (SlotSystem.HandRules); 0 - без ограничения
        public int HandCapacity => m_Slots.HandRules.Capacity;

        // Выбранные карты способностей по порядку позиций, без пустых
        public IReadOnlyList<Entity> Abilities
        {
            get
            {
                var abilities = new List<Entity>();
                foreach (var card in m_Hand)
                {
                    if (card != null)
                        abilities.Add(card);
                }

                return abilities;
            }
        }

        // Выбор изменился: один раз на операцию, при загрузке - нет
        public event Action Changed;

        public override void Init()
        {
            m_Entities.Detaching += HandleDetaching;
            m_OpenLocations.Changed += HandleOpenLocationsChanged;
        }

        // Недособранная сессия (ошибка инжекта) тоже уничтожается: реестра может не быть
        public override void Dispose()
        {
            if (m_Entities != null)
                m_Entities.Detaching -= HandleDetaching;

            if (m_OpenLocations != null)
                m_OpenLocations.Changed -= HandleOpenLocationsChanged;
        }

#region Selection

        // Карту можно выбрать героем: живая карта сессии с HeroCard, не выбрана в руку. null - очистка, можно
        public bool CanSetHero(Entity card, out string reason)
        {
            reason = null;
            if (card == null)
                return true;

            if (!CheckCard(card, out reason) || !HeroRules.CanBeHero(card.Model, out reason))
                return false;

            var index = m_Hand.IndexOf(card);
            if (index < 0)
                return true;

            reason = $"{card} is already selected at hand[{index}]";
            return false;
        }

        /// <summary>
        /// Выбрать героя (null - очистить позицию); способности руки, которые ему не подходят, убираются из выбора. Нарушение
        /// (<see cref="CanSetHero"/>) - <see cref="InvalidOperationException"/>, ничего не меняется.
        /// </summary>
        public void SetHero(Entity card)
        {
            if (ChangeHero(card))
                Changed?.Invoke();
        }

        // Выбрать героя и заполнить пустые позиции (Fill); нарушения - как в SetHero
        public void PickHero(Entity card)
        {
            bool isHeroChanged = ChangeHero(card);
            bool isFilled = FillEmpty();
            if (isHeroChanged || isFilled)
                Changed?.Invoke();
        }

        // Без события; результат - выбор изменился
        private bool ChangeHero(Entity card)
        {
            if (!CanSetHero(card, out string reason))
                throw new InvalidOperationException($"Can't select {card} as the hero: {reason}");

            if (Hero == card)
                return false;

            ReplaceHero(card);
            return true;
        }

        // Способности, которые новому герою не подходят, убираются из руки. Без проверок и события
        private void ReplaceHero(Entity card)
        {
            Hero = card;
            for (var i = 0; i < m_Hand.Count; i++)
            {
                if (m_Hand[i] != null && !HeroRules.CanBeInHand(m_Hand[i].Model, card?.Model, out _))
                    m_Hand[i] = null;
            }
        }

        /// <summary>
        /// Карту можно выбрать на позицию руки <paramref name="index"/>: позиция в руке (до <see cref="HandCapacity"/>), живая карта
        /// сессии с <see cref="AbilityCard"/>, подходит выбранному герою, не выбрана на другую позицию. null - очистка, можно.
        /// </summary>
        public bool CanSetHand(int index, Entity card, out string reason)
        {
            if (!IsInHand(index, HandCapacity, out reason))
                return false;

            if (card == null)
                return true;

            if (!CheckAbility(card, out reason))
                return false;

            var other = m_Hand.IndexOf(card);
            if (other < 0 || other == index)
                return true;

            reason = $"{card} is already selected at hand[{other}]";
            return false;
        }

        /// <summary>
        /// Выбрать способность на позицию руки (null - очистить позицию). Позиция вне руки -
        /// <see cref="ArgumentOutOfRangeException"/>, другое нарушение (<see cref="CanSetHand"/>) -
        /// <see cref="InvalidOperationException"/>; ничего не меняется.
        /// </summary>
        public void SetHand(int index, Entity card)
        {
            if (!IsInHand(index, HandCapacity, out string reason))
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    $"Can't select {card} at hand[{index}]: {reason}");

            if (!CanSetHand(index, card, out reason))
                throw new InvalidOperationException($"Can't select {card} at hand[{index}]: {reason}");

            if (index < m_Hand.Count && m_Hand[index] == card)
                return;

            Place(index, card);
            Changed?.Invoke();
        }

        /// <summary>
        /// Выбрать способность последней в руке, уже выбранную - тоже: остальные сдвигаются к началу без пустых между ними. Рука
        /// полна - первая вытесняется. Карта не подходит (<see cref="CanSetHand"/>) - <see cref="InvalidOperationException"/>,
        /// ничего не меняется.
        /// </summary>
        public void PickAbility(Entity card)
        {
            if (!CheckAbility(card, out string reason))
                throw new InvalidOperationException($"Can't select {card}: {reason}");

            var hand = new List<Entity>(Abilities);
            hand.Remove(card);
            hand.Add(card);
            if (HandCapacity > 0 && hand.Count > HandCapacity)
                hand.RemoveAt(0);

            while (hand.Count < HandCapacity)
                hand.Add(null);

            if (hand.SequenceEqual(m_Hand))
                return;

            m_Hand.Clear();
            m_Hand.AddRange(hand);
            Changed?.Invoke();
        }

        /// <summary>
        /// Заполнить пустые позиции подходящими картами инвентаря по их порядку: сначала герой, затем способности. Выбранные карты
        /// остаются на своих позициях; рука без ограничения - все подходящие.
        /// </summary>
        public void Fill()
        {
            if (FillEmpty())
                Changed?.Invoke();
        }

        // Без события; результат - выбор изменился
        private bool FillEmpty()
        {
            var cards = m_Slots.Inventory.Entities;
            bool isChanged = false;
            if (Hero == null)
            {
                var hero = cards.FirstOrDefault(card => CanSetHero(card, out _));
                isChanged = hero != null;
                if (isChanged)
                    ReplaceHero(hero);
            }

            foreach (var card in cards)
            {
                var index = m_Hand.IndexOf(null);
                if (index < 0)
                    index = m_Hand.Count;

                if (!CanSetHand(index, card, out _))
                    continue;

                Place(index, card);
                isChanged = true;
            }

            return isChanged;
        }

        // Позиция есть в руке емкостью capacity (0 - без ограничения)
        internal static bool IsInHand(int index, int capacity, out string reason)
        {
            reason = null;
            if (index < 0)
                reason = "the position is negative";
            else if (capacity > 0 && index >= capacity)
                reason = $"the position is beyond the hand capacity {capacity}";

            return reason == null;
        }

        private bool CheckCard(Entity card, out string reason)
        {
            reason = null;
            if (m_Entities.Contains(card))
                return true;

            reason = $"{card} is destroyed or not from this session";
            return false;
        }

        // Карту можно взять в руку, позиция не проверяется
        private bool CheckAbility(Entity card, out string reason)
        {
            if (!CheckCard(card, out reason) || !HeroRules.CanBeInHand(card.Model, Hero?.Model, out reason))
                return false;

            if (card != Hero)
                return true;

            reason = $"{card} is selected as the hero";
            return false;
        }

        private void Place(int index, Entity card)
        {
            while (m_Hand.Count <= index)
                m_Hand.Add(null);

            m_Hand[index] = card;
        }

        private void HandleDetaching(Entity entity)
        {
            var index = m_Hand.IndexOf(entity);
            if (Hero != entity && index < 0)
                return;

            if (Hero == entity)
                ReplaceHero(null);

            if (index >= 0)
                m_Hand[index] = null;

            Changed?.Invoke();
        }

#endregion


#region Location

        // Локацию можно выбрать: она открыта для экспедиции. null - очистка, можно
        public bool CanSetLocation(LocationModel location, out string reason)
        {
            bool isAllowed = location == null || m_OpenLocations.Locations.Contains(location);
            reason = isAllowed ? null : $"{location} is not open";
            return isAllowed;
        }

        // Выбрать локацию (null - очистить); нарушение (CanSetLocation) - InvalidOperationException, ничего не меняется
        public void SetLocation(LocationModel location)
        {
            if (!CanSetLocation(location, out string reason))
                throw new InvalidOperationException($"Can't select the location {location}: {reason}");

            if (Location == location)
                return;

            Location = location;
            Changed?.Invoke();
        }

        private void HandleOpenLocationsChanged()
        {
            if (!CanSetLocation(Location, out _))
                SetLocation(null);
        }

#endregion


#region Start

        // С выбором можно начать экспедицию в выбранной локации
        public bool CanStartExpedition(out string reason)
        {
            if (Location != null)
                return CanStartExpedition(Location, out reason);

            reason = "no location is selected";
            return false;
        }

        /// <summary>
        /// С выбором можно начать экспедицию в локации - проверки до любых изменений: локация - экспедиция, герой выбран, герой и
        /// способности - в инвентаре (<see cref="SlotSystem.Inventory"/>), проверки <see cref="ExpeditionSystem.CanStart"/>.
        /// Способности подходят герою по построению: назначение, смена героя и загрузка отбрасывают неподходящие.
        /// </summary>
        public bool CanStartExpedition(LocationModel location, out string reason)
        {
            if (location.Type != LocationType.Expedition)
            {
                reason = $"{location} is not an expedition";
                return false;
            }

            if (Hero == null)
            {
                reason = "no hero is selected";
                return false;
            }

            if (!IsInInventory(Hero, out reason))
                return false;

            foreach (var card in m_Hand)
            {
                if (card != null && !IsInInventory(card, out reason))
                    return false;
            }

            return m_Expedition.CanStart(location, Hero, out reason);
        }

        /// <summary>
        /// Начать экспедицию по выбору: <see cref="ExpeditionSystem.Start"/> с героем и способностями (раскладка перемещает их из
        /// инвентаря), затем <c>OnExpeditionStarted</c>. Нарушение (<see cref="CanStartExpedition"/>) -
        /// <see cref="InvalidOperationException"/>, ничего не меняется.
        /// </summary>
        public UniTask StartExpedition(LocationModel location)
        {
            if (!CanStartExpedition(location, out var reason))
                return UniTask.FromException(
                    new InvalidOperationException($"Can't start an expedition in {location}: {reason}"));

            return m_Expedition.Start(location, Hero, Abilities);
        }

        private bool IsInInventory(Entity card, out string reason)
        {
            reason = null;
            var slot = m_Slots.GetSlot(card);
            if (slot != null && slot == m_Slots.Inventory)
                return true;

            reason = $"{card} is not in the inventory ({slot?.Id ?? "no slot"})";
            return false;
        }

#endregion


#region Save

        protected override LoadoutSave Write()
        {
            var save = new LoadoutSave { Hero = Hero?.InstanceId, Location = Location != null ? Location.Id : null };
            foreach (var card in m_Hand)
                save.Hand.Add(card?.InstanceId);

            return save;
        }

        // Позиции пусты; ссылки из сейва - в OnSessionReady
        protected override void Read(LoadoutSave save)
        {
            Reset();
            m_Pending = save;
        }

        protected override void ReadDefaults()
        {
            Reset();
            m_Pending = null;
        }

        // Ссылки из сейва: сначала герой (по нему проверяются способности), затем рука
        public void OnSessionReady()
        {
            var pending = m_Pending;
            m_Pending = null;
            if (pending == null)
                return;

            if (pending.Hero is { } hero)
                RestoreHero(hero);

            var hand = pending.Hand ?? new List<int?>();
            for (var i = 0; i < hand.Count; i++)
            {
                if (hand[i] is { } id)
                    RestoreHand(i, id);
            }

            if (pending.Location != null)
                RestoreLocation(pending.Location);
        }

        private void RestoreHero(int id)
        {
            if (!m_Entities.TryGet(id, out var card))
            {
                Debug.LogWarning($"{LogSource}: hero {id} is not restored, the hero is not selected");
                return;
            }

            if (CanSetHero(card, out var reason))
                Hero = card;
            else
                Debug.LogWarning($"{LogSource}: hero {card}: {reason}, the hero is not selected");
        }

        private void RestoreHand(int index, int id)
        {
            if (!m_Entities.TryGet(id, out var card))
            {
                Debug.LogWarning($"{LogSource}: hand[{index}]: entity {id} is not restored, the position is empty");
                return;
            }

            if (CanSetHand(index, card, out var reason))
                Place(index, card);
            else
                Debug.LogWarning($"{LogSource}: hand[{index}]: {reason}, the position is empty");
        }

        private void RestoreLocation(string id)
        {
            if (!m_Content.TryGet<LocationModel>(id, out LocationModel location))
            {
                Debug.LogWarning($"{LogSource}: location '{id}' is not in the content, the location is not selected");
                return;
            }

            if (CanSetLocation(location, out string reason))
                Location = location;
            else
                Debug.LogWarning($"{LogSource}: location: {reason}, the location is not selected");
        }

        // Ничего не выбрано, рука - HandCapacity пустых позиций
        private void Reset()
        {
            Hero = null;
            Location = null;
            m_Hand.Clear();
            for (var i = 0; i < HandCapacity; i++)
                m_Hand.Add(null);
        }

#endregion
    }
}

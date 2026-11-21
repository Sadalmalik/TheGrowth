using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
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
    /// Выбор для экспедиции (система сессии, секция <c>loadout</c>): что игрок возьмёт с собой. Позиции — герой
    /// (<see cref="Hero"/>) и рука (<see cref="Hand"/>, <c>hand[0..N]</c>, N — ёмкость руки экспедиции из <see cref="SlotsConfig"/>;
    /// 0 — без ограничения) — ссылаются на карты, как быстрые слоты в RPG. Владение и выбор — разные связи: выбор карту не
    /// перемещает, она остаётся там, где лежит (инвентарь); связь хранится только здесь, инвентарь не перебирается.
    /// <list type="bullet">
    /// <item>Назначение (<see cref="SetHero"/>, <see cref="SetHand"/>) проверяет: живая карта сессии; на героя — карта героя
    /// (<see cref="HeroCard"/>), в руку — карта способности (<see cref="AbilityCard"/>), подходящая выбранному герою (героя нет —
    /// только способности игрока); одна карта — одна позиция. Нарушение — исключение, ничего не меняется; null — очистить
    /// позицию.</item>
    /// <item>Смена героя очищает позиции руки со способностями, которые новому герою не подходят.</item>
    /// <item>Карта уничтожена — её позиция пустеет. Старт и конец экспедиции ссылки не меняют: после экспедиции герой и
    /// способности снова в инвентаре, выбор прежний.</item>
    /// <item>Старт (<see cref="CanStartExpedition"/>, <see cref="StartExpedition"/>): локация — экспедиция, герой выбран, все карты
    /// выбора — в инвентаре, проверки <see cref="ExpeditionSystem.CanStart"/>; затем <see cref="ExpeditionSystem.Start"/> с героем и
    /// способностями выбора.</item>
    /// </list>
    /// Сейв — <c>InstanceId</c> по позициям; связывается с сущностями в <see cref="OnSessionReady"/> (после слотов: они уничтожают
    /// сущности без слота). Карта не восстановлена или её нельзя выбрать на позицию (<see cref="CanSetHero"/>,
    /// <see cref="CanSetHand"/>: не того вида, не подходит герою, повторяется, позиция за ёмкостью руки) — предупреждение, позиция
    /// пуста.
    /// </summary>
    public sealed class LoadoutSystem : SaveableSystem<LoadoutSave>, ISessionReady
    {
        public const string Key = "loadout";

        /// <summary>После секций сущностей и слотов.</summary>
        public const int Order = ExpeditionSystem.Order + 10;

        private const string LogSource = "[Saves] Section '" + Key + "'";

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private SlotSystem m_Slots;

        [Inject]
        private EntityRegistry m_Entities;

        [Inject]
        private ExpeditionSystem m_Expedition;
#pragma warning restore CS0649

        private readonly List<Entity> m_Hand = new List<Entity>();
        private LoadoutSave m_Pending;

        public override string SaveKey => Key;

        public override int LoadOrder => Order;

        /// <summary>Выбранная карта героя; null — герой не выбран.</summary>
        public Entity Hero { get; private set; }

        /// <summary>
        /// Позиции руки по порядку, пустая — null: с ограничением ёмкости — ровно <see cref="HandCapacity"/> позиций, без
        /// ограничения — до последней заданной.
        /// </summary>
        public IReadOnlyList<Entity> Hand => m_Hand;

        /// <summary>Число позиций руки — ёмкость руки экспедиции (<see cref="SlotSystem.HandRules"/>); 0 — без ограничения.</summary>
        public int HandCapacity => m_Slots.HandRules.Capacity;

        /// <summary>Выбранные карты способностей по порядку позиций, без пустых.</summary>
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

        public override void Init()
        {
            m_Entities.Detaching += HandleDetaching;
        }

        /// <summary>Недособранная сессия (ошибка инжекта) тоже уничтожается: реестра может не быть.</summary>
        public override void Dispose()
        {
            if (m_Entities != null)
                m_Entities.Detaching -= HandleDetaching;
        }

#region Selection

        /// <summary>Карту можно выбрать героем: живая карта сессии с <see cref="HeroCard"/>, не выбрана в руку. null — очистка, можно.</summary>
        public bool CanSetHero(Entity card, out string reason)
        {
            reason = null;
            if (card == null)
                return true;

            if (!CheckCard(card, out reason))
                return false;

            if (!card.TryGet<HeroCard>(out _))
            {
                reason = $"{card} is not a hero card";
                return false;
            }

            var index = m_Hand.IndexOf(card);
            if (index < 0)
                return true;

            reason = $"{card} is already selected at hand[{index}]";
            return false;
        }

        /// <summary>
        /// Выбрать героя (null — очистить позицию); способности руки, которые ему не подходят, убираются из выбора. Нарушение
        /// (<see cref="CanSetHero"/>) — <see cref="InvalidOperationException"/>, ничего не меняется.
        /// </summary>
        public void SetHero(Entity card)
        {
            if (!CanSetHero(card, out var reason))
                throw new InvalidOperationException($"Can't select {card} as the hero: {reason}");

            Hero = card;
            for (var i = 0; i < m_Hand.Count; i++)
            {
                if (m_Hand[i] != null && !Fits(m_Hand[i], card))
                    m_Hand[i] = null;
            }
        }

        /// <summary>
        /// Карту можно выбрать на позицию руки <paramref name="index"/>: позиция в руке (до <see cref="HandCapacity"/>), живая карта
        /// сессии с <see cref="AbilityCard"/>, подходит выбранному герою, не выбрана на другую позицию. null — очистка, можно.
        /// </summary>
        public bool CanSetHand(int index, Entity card, out string reason)
        {
            if (!IsInHand(index, out reason))
                return false;

            if (card == null)
                return true;

            if (!CheckCard(card, out reason))
                return false;

            if (!card.TryGet<AbilityCard>(out var ability))
            {
                reason = $"{card} is not an ability card";
                return false;
            }

            if (!ability.Fits(Hero))
            {
                reason = Hero == null
                    ? $"{card} belongs to {ability.Owner.Id}, no hero is selected (only player abilities fit)"
                    : $"{card} does not fit the hero {Hero}";
                return false;
            }

            if (card == Hero)
            {
                reason = $"{card} is selected as the hero";
                return false;
            }

            var other = m_Hand.IndexOf(card);
            if (other < 0 || other == index)
                return true;

            reason = $"{card} is already selected at hand[{other}]";
            return false;
        }

        /// <summary>
        /// Выбрать способность на позицию руки (null — очистить позицию). Позиция вне руки —
        /// <see cref="ArgumentOutOfRangeException"/>, другое нарушение (<see cref="CanSetHand"/>) —
        /// <see cref="InvalidOperationException"/>; ничего не меняется.
        /// </summary>
        public void SetHand(int index, Entity card)
        {
            if (!IsInHand(index, out var reason))
                throw new ArgumentOutOfRangeException(nameof(index), index, $"Can't select {card} at hand[{index}]: {reason}");

            if (!CanSetHand(index, card, out reason))
                throw new InvalidOperationException($"Can't select {card} at hand[{index}]: {reason}");

            Place(index, card);
        }

        /// <summary>
        /// С выбором можно начать экспедицию в локации — проверки до любых изменений: локация — экспедиция, герой выбран, герой и
        /// способности — в инвентаре (<see cref="SlotSystem.Inventory"/>), проверки <see cref="ExpeditionSystem.CanStart"/>.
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
        /// инвентаря), затем <c>OnExpeditionStarted</c>. Нарушение (<see cref="CanStartExpedition"/>) —
        /// <see cref="InvalidOperationException"/>, ничего не меняется.
        /// </summary>
        public UniTask StartExpedition(LocationModel location)
        {
            if (!CanStartExpedition(location, out var reason))
                return UniTask.FromException(new InvalidOperationException($"Can't start an expedition in {location}: {reason}"));

            return m_Expedition.Start(location, Hero, Abilities);
        }

        private bool CheckCard(Entity card, out string reason)
        {
            reason = null;
            if (m_Entities.Contains(card) && card.Kind == EntityKind.Card)
                return true;

            reason = $"{card} is destroyed, not from this session or not a card";
            return false;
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

        private static bool Fits(Entity card, Entity hero)
        {
            return card.TryGet<AbilityCard>(out var ability) && ability.Fits(hero);
        }

        private bool IsInHand(int index, out string reason)
        {
            var capacity = HandCapacity;
            reason = null;
            if (index < 0)
                reason = "the position is negative";
            else if (capacity > 0 && index >= capacity)
                reason = $"the position is beyond the hand capacity {capacity}";

            return reason == null;
        }

        private void Place(int index, Entity card)
        {
            while (m_Hand.Count <= index)
                m_Hand.Add(null);

            m_Hand[index] = card;
        }

        private void HandleDetaching(Entity entity)
        {
            if (Hero == entity)
                Hero = null;

            for (var i = 0; i < m_Hand.Count; i++)
            {
                if (m_Hand[i] == entity)
                    m_Hand[i] = null;
            }
        }

#endregion

#region Save

        protected override LoadoutSave Write()
        {
            var save = new LoadoutSave { Hero = Hero?.InstanceId };
            foreach (var card in m_Hand)
                save.Hand.Add(card?.InstanceId);

            return save;
        }

        /// <summary>Позиции пусты; ссылки из сейва — в <see cref="OnSessionReady"/>.</summary>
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

        /// <summary>Ссылки из сейва: сначала герой (по нему проверяются способности), затем рука.</summary>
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

        /// <summary>Позиции пусты: герой не выбран, рука — <see cref="HandCapacity"/> пустых позиций.</summary>
        private void Reset()
        {
            Hero = null;
            m_Hand.Clear();
            for (var i = 0; i < HandCapacity; i++)
                m_Hand.Add(null);
        }

#endregion
    }
}

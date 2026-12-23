using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Rng;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Slots;
using UnityEngine;

namespace TheGrowth.Model.Decks
{
    /// <summary>
    /// Начальная раскладка поля экспедиции (система сессии, без состояния). Экспедиция уже создана
    /// (<see cref="SlotSystem.CreateExpedition"/>), карта героя - живая карта в любом слоте (например, в инвентаре).
    /// <list type="number">
    /// <item>Объекты механики связей графа (<see cref="GraphLink.Mechanic"/>, стены) создаются в слотах связей - до колоды.</item>
    /// <item>Колода экспедиции наполняется картами строк колоды локации (<c>LocationModel.Deck</c>, создание в
    /// <see cref="SlotIds.Deck"/>) и перемешивается ГСЧ сессии (<see cref="RngSystem"/>). Раздача идёт сверху колоды; карты строк
    /// "не раскладывать" остаются в колоде.</item>
    /// <item>Клетка героя выбирается сразу - случайная свободная клетка с тегом <see cref="PlayerSpawnTag"/>, чтобы её не заняли
    /// карты с <c>SpawnSlot</c>; свободной нет - <see cref="InvalidOperationException"/> до любых изменений.</item>
    /// <item>Карты со свойством <c>SpawnSlot</c> - первыми: каждая занимает случайную свободную клетку поля из набора свойства
    /// (слоты набора не на поле не учитываются); свободной нет - карта остаётся в колоде, предупреждение в лог.</item>
    /// <item>Остальные - по одной в случайные свободные клетки без тега <see cref="PlayerSpawnTag"/>; клетки кончились -
    /// остаток в колоде.</item>
    /// <item>Карт меньше, чем клеток, - на оставшиеся клетки раздаются карты-заполнители (<see cref="DeckModel.FillerCard"/>), их
    /// <c>SpawnSlot</c> не действует; заполнителя нет - клетки пустые. Клетки обычных карт от заполнителя не зависят, а порядок
    /// раздачи общий и случайный: по нему не видно, какие закрытые карты - заполнители.</item>
    /// <item>Герой - последним, лицом вверх; <see cref="SlotSystem.SetHero"/>.</item>
    /// <item>Способности героя перемещаются (не копируются) в руку экспедиции (<see cref="SlotIds.Hand"/>, лицом вверх) в
    /// переданном порядке - после раскладки поля, до хуков: хуки уже видят их в руке. <c>OnPlacedFirstTime</c> у них нет (рука -
    /// не клетка поля).</item>
    /// <item><c>OnPlacedFirstTime</c> (<see cref="CardSystem.InvokeHook"/>) - отдельным циклом в порядке раздачи, у героя
    /// последним. Хук каждой карты - отдельный запуск: ошибка в хуке одной карты не прерывает раскладку.</item>
    /// </list>
    /// Карты двигаются через <see cref="SlotSystem"/> напрямую - без хуков размещения, с паузой между картами
    /// (<see cref="CardAnimationSystem"/>); карты со <c>SpawnSlot</c> - вместе, пауза после них. Вся раскладка - один запуск
    /// <see cref="ScriptRunner.RunCode"/>: пока она идёт, точки сохранения нет.
    /// </summary>
    public sealed class DealSystem : SharedObject
    {
        // Тег клеток поля, где начинает герой; обычные карты на них не раскладываются
        public const string PlayerSpawnTag = "PlayerSpawn";

        private const string LogSource = "[Deal]";

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private SlotSystem m_Slots;

        [Inject]
        private EntityRegistry m_Entities;

        [Inject]
        private CardSystem m_Cards;

        [Inject]
        private RngSystem m_Rng;

        [Inject]
        private ScriptRunner m_Runner;

        [Inject]
        private CardAnimationSystem m_Animations;
#pragma warning restore CS0649

        /// <summary>
        /// Разложить колоду локации экспедиции, героя и его способности (в руку). Экспедиции нет, герой не живая карта, на поле
        /// нет свободной клетки <see cref="PlayerSpawnTag"/>, способность не живая карта, не карта способности
        /// (<see cref="AbilityCard"/>), повторяется, не подходит герою (<see cref="AbilityCard.Fits"/>) или способностей больше,
        /// чем места в руке, - <see cref="InvalidOperationException"/>, ничего не меняется.
        /// </summary>
        /// <param name="abilities">Карты способностей (например, из инвентаря); null - без способностей.</param>
        public UniTask Deal(Entity hero, IReadOnlyList<Entity> abilities = null)
        {
            var expedition = m_Slots.Expedition;
            if (expedition == null)
                return UniTask.FromException(
                    new InvalidOperationException(
                        "Can't deal: there are no expedition slots (create the expedition first)"));

            if (!m_Entities.Contains(hero) || hero.Kind != EntityKind.Card)
                return UniTask.FromException(
                    new InvalidOperationException(
                        $"Can't deal {expedition.Location}: the hero {hero?.ToString() ?? "null"} is destroyed, not from this session or not a card"));

            var list = abilities?.ToList() ?? new List<Entity>();
            if (!CheckAbilities(expedition, hero, list, out var reason))
                return UniTask.FromException(
                    new InvalidOperationException($"Can't deal {expedition.Location}: {reason}"));

            var spawns = expedition.Field.Cells.Where(cell => cell.IsEmpty && cell.HasTag(PlayerSpawnTag)).ToList();
            if (spawns.Count == 0)
            {
                var total = expedition.Field.Cells.Count(cell => cell.HasTag(PlayerSpawnTag));
                return UniTask.FromException(new InvalidOperationException(
                    $"Can't deal {expedition.Location}: no free field slot tagged {PlayerSpawnTag} for the hero {hero} ({total} slot(s) with the tag in the graph)"));
            }

            return m_Runner.RunCode(
                $"deal {expedition.Location.Id}",
                context => DealAsync(expedition, hero, list, spawns, context));
        }

        private async UniTask DealAsync(
            ExpeditionSlots expedition,
            Entity hero,
            List<Entity> abilities,
            List<Slot> spawns,
            ScriptContext context)
        {
            PlaceMechanics(expedition);
            var kept = Fill(expedition);
            Shuffle(expedition.Deck);
            var heroCell = spawns[m_Rng.Index(spawns.Count)];

            var cells = new HashSet<Slot>(expedition.Field.Cells);
            var order = expedition.Deck.Entities.Reverse().Where(card => !kept.Contains(card)).ToList();
            var dealt = new List<Entity>();
            var ordinary = new List<Entity>();
            foreach (var card in order)
            {
                if (!HasSpawnSlot(card))
                {
                    ordinary.Add(card);
                    continue;
                }

                var spawn = m_Cards.TryEvaluate<SlotSet>(card, CardProperties.SpawnSlot, out var set)
                    ? set
                    : SlotSet.Empty;
                var free = spawn.Where(slot => slot != heroCell && slot.IsEmpty && cells.Contains(slot)).ToList();
                if (free.Count == 0)
                {
                    Debug.LogWarning($"{LogSource} {expedition.Location}: {card} has no free field slot in its {CardProperties.SpawnSlot} {spawn}, the card stays in the deck");
                    continue;
                }

                m_Slots.Move(card, free[m_Rng.Index(free.Count)]);
                dealt.Add(card);
            }

            var open = expedition.Field.Cells.Where(cell => cell.IsEmpty && !cell.HasTag(PlayerSpawnTag)).ToList();
            var placements = new List<Placement>();
            foreach (var card in ordinary)
            {
                if (open.Count == 0)
                    break;

                var index = m_Rng.Index(open.Count);
                placements.Add(new Placement(card, open[index]));
                open.RemoveAt(index);
            }

            var fillers = CreateFillers(expedition, open);
            if (fillers.Count > 0)
            {
                placements.AddRange(fillers);
                Shuffle(placements);
            }

            // Пауза после карт со SpawnSlot - только здесь, чтобы колода не росла на глазах у игрока
            if (dealt.Count > 0)
                await WaitInterval(dealt[^1], context);

            foreach (var placement in placements)
            {
                m_Slots.Move(placement.Card, placement.Cell);
                dealt.Add(placement.Card);
                await WaitInterval(placement.Card, context);
            }

            m_Slots.Move(hero, heroCell);
            if (hero.TryGet<CardBrain>(out var brain))
                brain.SetFaceUp(true);

            m_Slots.SetHero(hero);
            foreach (var ability in abilities)
                m_Slots.Move(ability, expedition.Hand);

            foreach (var card in dealt.Append(hero).Concat(abilities))
                await m_Animations.Wait(card);

            foreach (var card in dealt)
            {
                context.Cancellation.ThrowIfCancellationRequested();
                await m_Cards.InvokeHook(card, CardHooks.OnPlacedFirstTime);
            }

            context.Cancellation.ThrowIfCancellationRequested();
            await m_Cards.InvokeHook(hero, CardHooks.OnPlacedFirstTime);
        }

        private async UniTask WaitInterval(Entity card, ScriptContext context)
        {
            await m_Animations.WaitDealInterval(card);
            context.Cancellation.ThrowIfCancellationRequested();
        }

        /// <summary>
        /// Способности можно положить в руку: живые карты с <see cref="AbilityCard"/>, без повторов, не герой, подходят герою,
        /// помещаются в руку все вместе (карты, уже лежащие в руке, место повторно не занимают) и подходят правилам руки.
        /// </summary>
        private bool CheckAbilities(ExpeditionSlots expedition, Entity hero, List<Entity> abilities, out string reason)
        {
            reason = null;
            var hand = expedition.Hand;
            var seen = new HashSet<Entity>();
            var incoming = 0;
            foreach (var ability in abilities)
            {
                if (!m_Entities.Contains(ability) || ability.Kind != EntityKind.Card)
                    reason = $"the ability {ability?.ToString() ?? "null"} is destroyed, not from this session or not a card";
                else if (ability == hero)
                    reason = $"{ability} is the hero, not an ability";
                else if (!seen.Add(ability))
                    reason = $"the ability {ability} is listed twice";
                else if (!ability.TryGet<AbilityCard>(out var card))
                    reason = $"{ability} is not an ability card (no {nameof(AbilityCard)} component)";
                else if (!card.Fits(hero))
                    reason = $"the ability {ability} of character '{card.Owner.Id}' doesn't fit the hero {hero} (character '{DescribeCharacter(hero)}')";

                if (reason != null)
                    return false;

                if (m_Slots.GetSlot(ability) != hand)
                    incoming++;
            }

            var capacity = hand.Rules.Capacity;
            if (capacity > 0 && hand.Count + incoming > capacity)
            {
                reason = $"{incoming} abilities don't fit the hand: capacity {capacity}, {hand.Count} card(s) in it already";
                return false;
            }

            foreach (var ability in abilities)
            {
                if (m_Slots.GetSlot(ability) == hand || m_Slots.CanMove(ability, hand, out var rule))
                    continue;

                reason = $"the ability {ability} can't be put into the hand: {rule}";
                return false;
            }

            return true;
        }

        private static string DescribeCharacter(Entity hero)
        {
            var character = hero.Get<HeroCard>()?.Character;
            return character != null ? character.Id : "none";
        }

        /// <summary>
        /// Объекты механики связей графа (<see cref="GraphLink.Mechanic"/>) - в слоты связей, до колоды: <c>SpawnSlot</c> и хуки
        /// раскладки видят стены. Не объект механики - предупреждение, связь пуста.
        /// </summary>
        private void PlaceMechanics(ExpeditionSlots expedition)
        {
            foreach (var link in expedition.Field.Links)
            {
                var model = link.GraphLink.Mechanic;
                if (model == null)
                    continue;

                if (!m_Slots.CanCreate(model, link, out var reason))
                {
                    Debug.LogWarning($"{LogSource} {expedition.Location}: {link.GraphLink}: {reason}, the link stays empty");
                    continue;
                }

                m_Slots.Create(model, link);
            }
        }

        // Карты строк колоды локации - в колоду экспедиции; результат - карты строк "не раскладывать"
        private HashSet<Entity> Fill(ExpeditionSlots expedition)
        {
            var kept = new HashSet<Entity>();
            var deck = expedition.Location.Deck;
            if (deck == null)
                return kept;

            foreach (var entry in deck.Entries)
            {
                if (entry?.Model == null || entry.Count < 1)
                {
                    Debug.LogWarning($"{LogSource} {deck}: row '{entry?.ToString() ?? "null"}' has no card or count below 1, skipped");
                    continue;
                }

                for (var i = 0; i < entry.Count; i++)
                {
                    var card = m_Slots.Create(entry.Model, expedition.Deck);
                    if (entry.KeepInDeck)
                        kept.Add(card);
                }
            }

            return kept;
        }

        // По заполнителю на клетку, создаются в колоде экспедиции; заполнитель не задан - пусто
        private List<Placement> CreateFillers(ExpeditionSlots expedition, List<Slot> cells)
        {
            var fillers = new List<Placement>();
            var deck = expedition.Location.Deck;
            if (deck == null || deck.FillerCard == null)
                return fillers;

            foreach (var cell in cells)
            {
                var card = m_Slots.Create(deck.FillerCard, expedition.Deck);
                fillers.Add(new Placement(card, cell));
            }

            return fillers;
        }

        // Перемешать слот: новый порядок собирается перемещениями в конец слота
        private void Shuffle(Slot slot)
        {
            var cards = slot.Entities.ToList();
            Shuffle(cards);
            foreach (var card in cards)
                m_Slots.Move(card, slot);
        }

        // Фишер - Йетс
        private void Shuffle<T>(List<T> items)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = m_Rng.Index(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        private bool HasSpawnSlot(Entity card)
        {
            return m_Cards.TryGetScript(card, out var file) && file.TryGetProperty(CardProperties.SpawnSlot, out _);
        }

        private readonly struct Placement
        {
            public Placement(Entity card, Slot cell)
            {
                Card = card;
                Cell = cell;
            }

            public Entity Card { get; }

            public Slot Cell { get; }
        }
    }
}

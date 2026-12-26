using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Rng;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Slots;
using UnityEngine;

namespace TheGrowth.Model.Cards
{
#region Slots

    // Слот карты; карта пуста или не в слоте - пусто
    [Script("slot_of", "slot of [Card]")]
    [ScriptInfo(ScriptCategory.FromAnother, "Слот, в котором лежит карта: клетка поля, рука, колода или другой.")]
    public sealed class SlotOfEvaluator : Evaluator<Slot>
    {
        public Evaluator<Entity> Card;

        public override Slot Evaluate(ScriptContext context)
        {
            return context.Get<SlotSystem>().GetSlot(Card.Evaluate(context));
        }
    }

    // Колода экспедиции; нет экспедиции - пусто
    [Script("deck", "deck")]
    [ScriptInfo(
        ScriptCategory.Decks,
        "Колода экспедиции: карты, не попавшие на поле, и положенные скриптом. Карта ложится рубашкой вверх, OnFlipped не срабатывает. Вне экспедиции — пусто.")]
    public sealed class DeckEvaluator : Evaluator<Slot>
    {
        public override Slot Evaluate(ScriptContext context)
        {
            return context.Get<SlotSystem>().Expedition?.Deck;
        }
    }

    // Рука экспедиции; нет экспедиции - пусто
    [Script("hand", "hand")]
    [ScriptInfo(
        ScriptCategory.Decks,
        "Рука: здесь начинают экспедицию карты способностей. Карта ложится лицом вверх, OnFlipped не срабатывает. Вне экспедиции — пусто.")]
    public sealed class HandEvaluator : Evaluator<Slot>
    {
        public override Slot Evaluate(ScriptContext context)
        {
            return context.Get<SlotSystem>().Expedition?.Hand;
        }
    }

    // Сброс экспедиции; нет экспедиции - пусто
    [Script("discard", "discard")]
    [ScriptInfo(
        ScriptCategory.Decks,
        "Сброс: после экспедиции карты из него пропадают, кроме героя и способностей. Карта ложится лицом вверх, OnFlipped не срабатывает. Вне экспедиции — пусто.")]
    public sealed class DiscardEvaluator : Evaluator<Slot>
    {
        public override Slot Evaluate(ScriptContext context)
        {
            return context.Get<SlotSystem>().Expedition?.Discard;
        }
    }

    // Рюкзак экспедиции; нет экспедиции - пусто
    [Script("backpack", "backpack")]
    [ScriptInfo(
        ScriptCategory.Decks,
        "Рюкзак: при победе всё из него переходит в инвентарь, при поражении — только герой и способности. Вне экспедиции — пусто.")]
    public sealed class BackpackEvaluator : Evaluator<Slot>
    {
        public override Slot Evaluate(ScriptContext context)
        {
            return context.Get<SlotSystem>().Expedition?.Backpack;
        }
    }

    // Инвентарь игрока (колода хаба), есть всегда
    [Script("inventory", "inventory")]
    [ScriptInfo(ScriptCategory.Decks, "Инвентарь игрока — его колода в хабе. Доступен всегда, в том числе в экспедиции.")]
    public sealed class InventoryEvaluator : Evaluator<Slot>
    {
        public override Slot Evaluate(ScriptContext context)
        {
            return context.Get<SlotSystem>().Inventory;
        }
    }

    /// <summary>
    /// Ближайший к карте слот набора: по числу проходимых связей графа от слота карты (стены обходятся,
    /// <see cref="FieldSlots.IsPassable"/>); при равенстве - по расстоянию между позициями слотов, затем по порядку набора.
    /// Слоты, недостижимые по графу (не клетки поля, за стенами), не учитываются. Карта не на поле или
    /// подходящих нет - пусто.
    /// </summary>
    [Script("nearest_slot", "nearest of [Slots] to [Card]")]
    [ScriptInfo(
        ScriptCategory.NearCard,
        "Слот набора, до которого от карты меньше всего шагов в обход стен; её собственная клетка — ноль шагов. Дойти нельзя или карта не на поле — пусто.")]
    public sealed class NearestSlotEvaluator : Evaluator<Slot>
    {
        private const float Epsilon = 1e-6f;

        public Evaluator<SlotSet> Slots;
        public Evaluator<Entity> Card;

        public override Slot Evaluate(ScriptContext context)
        {
            var system = context.Get<SlotSystem>();
            var field = system.Expedition?.Field;
            var from = system.GetSlot(Card.Evaluate(context));
            var slots = Slots.Evaluate(context);
            if (field == null || from?.GraphSlot == null)
                return null;

            var distances = field.GetDistances(from);
            Slot best = null;
            var bestSteps = 0;
            var bestDistance = 0f;
            foreach (var slot in slots)
            {
                if (!distances.TryGetValue(slot, out var steps))
                    continue;

                var distance = (slot.GraphSlot.Position - from.GraphSlot.Position).sqrMagnitude;
                if (best != null && (steps > bestSteps || steps == bestSteps && distance >= bestDistance - Epsilon))
                    continue;

                best = slot;
                bestSteps = steps;
                bestDistance = distance;
            }

            return best;
        }
    }

    // Случайный слот набора (ГСЧ сессии, RngSystem); пустой набор - пусто, ГСЧ не используется
    [Script("random_slot", "random slot of [Slots]")]
    [ScriptInfo(ScriptCategory.Random, "Случайный слот из набора, шансы равны. Если набор пустой — пусто.")]
    public sealed class RandomSlotEvaluator : Evaluator<Slot>
    {
        public Evaluator<SlotSet> Slots;

        public override Slot Evaluate(ScriptContext context)
        {
            var slots = Slots.Evaluate(context);
            return slots.IsEmpty ? null : slots[context.Get<RngSystem>().Index(slots.Count)];
        }
    }

#endregion


#region Slot sets

    // Клетки поля экспедиции по порядку графа; нет экспедиции - пусто
    [Script("field_slots", "field slots")]
    [ScriptInfo(ScriptCategory.Field, "Все клетки поля экспедиции.")]
    public sealed class FieldSlotsEvaluator : Evaluator<SlotSet>
    {
        public override SlotSet Evaluate(ScriptContext context)
        {
            var field = context.Get<SlotSystem>().Expedition?.Field;
            return field == null ? SlotSet.Empty : new SlotSet(field.Cells);
        }
    }

    // Клетки поля без карт, по порядку графа
    [Script("free_slots", "free slots")]
    [ScriptInfo(ScriptCategory.Field, "Клетки поля, на которых нет карт.")]
    public sealed class FreeSlotsEvaluator : Evaluator<SlotSet>
    {
        public override SlotSet Evaluate(ScriptContext context)
        {
            var field = context.Get<SlotSystem>().Expedition?.Field;
            return field == null ? SlotSet.Empty : new SlotSet(field.Cells.Where(cell => cell.IsEmpty));
        }
    }

    // Клетки поля с тегом (теги слотов - из графа), по порядку графа
    [Script("slots_tagged", "slots tagged [Tag]")]
    [ScriptInfo(ScriptCategory.Field, "Клетки поля с тегом. Теги клеток задаются в редакторе поля.")]
    public sealed class SlotsTaggedEvaluator : Evaluator<SlotSet>
    {
        public Tag Tag;

        public override SlotSet Evaluate(ScriptContext context)
        {
            var field = context.Get<SlotSystem>().Expedition?.Field;
            return field == null ? SlotSet.Empty : new SlotSet(field.Cells.Where(cell => cell.HasTag(Tag.Name)));
        }
    }

    /// <summary>
    /// Клетки поля в пределах N проходимых связей от клетки карты (<see cref="FieldSlots.IsPassable"/>), без её собственной, по
    /// порядку графа. Карта не на поле или N меньше 1 - пусто.
    /// </summary>
    [Script("slots_around", "slots around [Card] within [Distance]")]
    [ScriptInfo(
        ScriptCategory.NearCard,
        "Клетки поля не дальше указанного числа переходов от карты, без её собственной. Стены на связях нужно обходить, карты проходу не мешают.")]
    public sealed class SlotsAroundEvaluator : Evaluator<SlotSet>, ICellArea
    {
        public Evaluator<Entity> Card;
        public Evaluator<int> Distance;

        public override SlotSet Evaluate(ScriptContext context)
        {
            var system = context.Get<SlotSystem>();
            var center = system.GetSlot(Card.Evaluate(context));
            return GetCells(context, system.Expedition?.Field, center, default);
        }

        Evaluator<Entity> ICellArea.Center => Card;

        // Расстояние - в переходах: размеры не нужны
        public SlotSet GetCells(ScriptContext context, FieldSlots field, Slot center, FieldMetrics metrics)
        {
            var distance = Distance.Evaluate(context);
            if (field == null || center == null || distance < 1)
                return SlotSet.Empty;

            var distances = field.GetDistances(center, distance);
            return new SlotSet(field.Cells.Where(cell => cell != center && distances.ContainsKey(cell)));
        }
    }

    // Слоты карт набора, в порядке первого появления
    [Script("slots_of", "slots of [Cards]")]
    [ScriptInfo(ScriptCategory.FromAnother, "Слоты, в которых лежат карты набора, без повторов.")]
    public sealed class SlotsOfEvaluator : Evaluator<SlotSet>
    {
        public Evaluator<CardSet> Cards;

        public override SlotSet Evaluate(ScriptContext context)
        {
            var system = context.Get<SlotSystem>();
            var slots = new List<Slot>();
            foreach (var card in Cards.Evaluate(context))
                slots.Add(system.GetSlot(card));

            return new SlotSet(slots);
        }
    }

    // Операция над двумя наборами слотов
    public abstract class SlotSetOperation : Evaluator<SlotSet>
    {
        public Evaluator<SlotSet> A;
        public Evaluator<SlotSet> B;

        public override SlotSet Evaluate(ScriptContext context)
        {
            return Combine(A.Evaluate(context), B.Evaluate(context));
        }

        public abstract SlotSet Combine(SlotSet a, SlotSet b);
    }

    // Слоты A, которых нет в B; порядок A
    [Script("slots_except", "[A] except [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Слоты первого набора, которых нет во втором.")]
    public sealed class SlotsExcept : SlotSetOperation
    {
        public override SlotSet Combine(SlotSet a, SlotSet b)
        {
            return a.Except(b);
        }
    }

    // Слоты A, затем слоты B, которых нет в A
    [Script("slots_or", "[A] or [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Слоты, которые есть хотя бы в одном из наборов, без повторов.")]
    public sealed class SlotsOr : SlotSetOperation
    {
        public override SlotSet Combine(SlotSet a, SlotSet b)
        {
            return a.Or(b);
        }
    }

    // Слоты A, которые есть и в B; порядок A
    [Script("slots_and", "[A] and [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Слоты, которые есть в обоих наборах.")]
    public sealed class SlotsAnd : SlotSetOperation
    {
        public override SlotSet Combine(SlotSet a, SlotSet b)
        {
            return a.And(b);
        }
    }

    // Число слотов в наборе. Не count of [Slots]: скелет совпал бы с count of [Cards]
    [Script("count_slots", "count of slots in [Slots]")]
    [ScriptInfo(ScriptCategory.Count, "Сколько слотов в наборе.")]
    public sealed class CountSlots : Evaluator<int>
    {
        public Evaluator<SlotSet> Slots;

        public override int Evaluate(ScriptContext context)
        {
            return Slots.Evaluate(context).Count;
        }
    }

#endregion
}

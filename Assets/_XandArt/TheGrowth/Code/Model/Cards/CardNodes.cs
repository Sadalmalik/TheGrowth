using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Rng;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Model.Slots;

namespace TheGrowth.Model.Cards
{
#region Cards

    // Карта, чей хук выполняется или чье свойство вычисляется; вне хука - пусто
    [Script("active_card", "active card")]
    [ScriptInfo(
        ScriptCategory.Context,
        "Карта, чей скрипт выполняется, — в том числе в секции, вызванной через call. В игровых событиях — пусто.")]
    public sealed class ActiveCardEvaluator : Evaluator<Entity>
    {
        public override Entity Evaluate(ScriptContext context)
        {
            return context.GetOptional<ActiveCard>()?.Card;
        }
    }

    // В OnCovered - карта, которая легла сверху; в OnUnCovered - карта, которая ушла; иначе пусто
    [Script("covering_card", "covering card")]
    [ScriptInfo(
        ScriptCategory.Context,
        "В OnCovered — карта, которая легла сверху, в OnUnCovered — карта, которая ушла. В остальных хуках — пусто.")]
    public sealed class CoveringCardEvaluator : Evaluator<Entity>
    {
        public override Entity Evaluate(ScriptContext context)
        {
            return context.GetOptional<CoveringCard>()?.Card;
        }
    }

    // Текущая карта цикла for each card in [...]; вне цикла - пусто
    [Script("iterating_card", "iterating card")]
    [ScriptInfo(ScriptCategory.Context, "Текущая карта цикла for each card. Вне цикла — пусто.")]
    public sealed class IteratingCardEvaluator : Evaluator<Entity>
    {
        public override Entity Evaluate(ScriptContext context)
        {
            return context.GetOptional<IteratingCard>()?.Card;
        }
    }

    /// <summary>
    /// Карта героя экспедиции - явная ссылка в состоянии экспедиции (<see cref="SlotSystem.SetHero"/>, ставит раскладка),
    /// без перебора поля; героя или экспедиции нет - пусто.
    /// </summary>
    [Script("hero", "hero")]
    [ScriptInfo(
        ScriptCategory.Context,
        "Карта героя экспедиции. Пусто вне экспедиции, при расчёте SpawnSlot (героя ещё нет на поле) и если карту героя уничтожили.")]
    public sealed class HeroEvaluator : Evaluator<Entity>
    {
        public override Entity Evaluate(ScriptContext context)
        {
            return context.Get<SlotSystem>().Expedition?.Hero;
        }
    }

    // Сущность непосредственно под картой в ее слоте; карта внизу, не в слоте или пусто - пусто
    [Script("card_under", "card under [Card]")]
    [ScriptInfo(ScriptCategory.FromAnother, "Карта сразу под указанной, в том же слоте. Если под ней ничего нет — пусто.")]
    public sealed class CardUnderEvaluator : Evaluator<Entity>
    {
        public Evaluator<Entity> Card;

        public override Entity Evaluate(ScriptContext context)
        {
            var card = Card.Evaluate(context);
            var slot = context.Get<SlotSystem>().GetSlot(card);
            var index = slot?.IndexOf(card) ?? -1;
            return index > 0 ? slot.Entities[index - 1] : null;
        }
    }

    // Верхняя карта слота; слот пуст, сверху не карта (объект механики) или слота нет - пусто
    [Script("top_card", "top card of [Slot]")]
    [ScriptInfo(ScriptCategory.FromAnother, "Карта, которая лежит в слоте сверху. Если в слоте ничего нет — пусто.")]
    public sealed class TopCardEvaluator : Evaluator<Entity>
    {
        public Evaluator<Slot> Slot;

        public override Entity Evaluate(ScriptContext context)
        {
            var slot = Slot.Evaluate(context);
            if (slot is not { Count: > 0 })
                return null;

            var top = slot.Entities[slot.Count - 1];
            return top.Kind == EntityKind.Card ? top : null;
        }
    }

    // Случайная карта набора (ГСЧ сессии, RngSystem); пустой набор - пусто, ГСЧ не используется
    [Script("random_card", "random card of [Cards]")]
    [ScriptInfo(ScriptCategory.Random, "Случайная карта из набора, шансы равны. Если набор пустой — пусто.")]
    public sealed class RandomCardEvaluator : Evaluator<Entity>
    {
        public Evaluator<CardSet> Cards;

        public override Entity Evaluate(ScriptContext context)
        {
            var cards = Cards.Evaluate(context);
            return cards.IsEmpty ? null : cards[context.Get<RngSystem>().Index(cards.Count)];
        }
    }

#endregion


#region Card sets

    // Карты слотов набора: по порядку слотов, в слоте - снизу вверх
    [Script("cards_in", "cards in [Slots]")]
    [ScriptInfo(ScriptCategory.FromAnother, "Все карты указанных слотов, не только верхние: в каждом слоте — снизу вверх.")]
    public sealed class CardsInEvaluator : Evaluator<CardSet>
    {
        public Evaluator<SlotSet> Slots;

        public override CardSet Evaluate(ScriptContext context)
        {
            return CardSet.InSlots(Slots.Evaluate(context));
        }
    }

    // Карты с тегом на поле экспедиции: по порядку клеток графа, в клетке - снизу вверх; нет экспедиции - пусто
    [Script("cards_tagged", "cards tagged [Tag]")]
    [ScriptInfo(ScriptCategory.Field, "Все карты с тегом на поле экспедиции, включая накрытые и лежащие рубашкой вверх.")]
    public sealed class CardsTaggedEvaluator : Evaluator<CardSet>
    {
        public Tag Tag;

        public override CardSet Evaluate(ScriptContext context)
        {
            var field = context.Get<SlotSystem>().Expedition?.Field;
            if (field == null)
                return CardSet.Empty;

            var cards = new List<Entity>();
            foreach (var card in CardSet.InSlots(field.Cells))
            {
                if (card.HasTag(Tag.Name))
                    cards.Add(card);
            }

            return new CardSet(cards);
        }
    }

    // Карты A, которых нет в B; порядок A
    [Script("cards_except", "[A] except [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Карты первого набора, которых нет во втором.")]
    public sealed class CardsExcept : Evaluator<CardSet>
    {
        public Evaluator<CardSet> A;
        public Evaluator<CardSet> B;

        public override CardSet Evaluate(ScriptContext context)
        {
            return A.Evaluate(context).Except(B.Evaluate(context));
        }
    }

    // Карты A, затем карты B, которых нет в A
    [Script("cards_or", "[A] or [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Карты, которые есть хотя бы в одном из наборов, без повторов.")]
    public sealed class CardsOr : Evaluator<CardSet>
    {
        public Evaluator<CardSet> A;
        public Evaluator<CardSet> B;

        public override CardSet Evaluate(ScriptContext context)
        {
            return A.Evaluate(context).Or(B.Evaluate(context));
        }
    }

    // Карты A, которые есть и в B; порядок A
    [Script("cards_and", "[A] and [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Карты, которые есть в обоих наборах.")]
    public sealed class CardsAnd : Evaluator<CardSet>
    {
        public Evaluator<CardSet> A;
        public Evaluator<CardSet> B;

        public override CardSet Evaluate(ScriptContext context)
        {
            return A.Evaluate(context).And(B.Evaluate(context));
        }
    }

    // Число карт в наборе
    [Script("count_cards", "count of [Cards]")]
    [ScriptInfo(ScriptCategory.Count, "Сколько карт в наборе.")]
    public sealed class CountCards : Evaluator<int>
    {
        public Evaluator<CardSet> Cards;

        public override int Evaluate(ScriptContext context)
        {
            return Cards.Evaluate(context).Count;
        }
    }

#endregion
}

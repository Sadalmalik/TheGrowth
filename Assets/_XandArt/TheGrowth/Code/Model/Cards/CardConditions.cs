using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Slots;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Тег у карты (из конфига) или у слота (клетка поля - из графа). Один шаблон на карту и слот: два шаблона
    /// <c>[] has tag []</c> совпали бы скелетом. Пусто - false.
    /// </summary>
    [Script("has_tag", "[Target] has tag [Tag]")]
    [ScriptInfo(ScriptCategory.CardOrSlot, "У карты или слота есть тег. Если карты или слота нет — ложь.")]
    public sealed class HasTagCondition : Condition
    {
        [ScriptResult("card or slot", typeof(Entity), typeof(Slot))]
        public IEvaluator Target;

        public Tag Tag;

        public override bool Check(ScriptContext context)
        {
            return Target.Evaluate(context) switch
            {
                Entity entity => entity.HasTag(Tag.Name),
                Slot slot => slot.HasTag(Tag.Name),
                _ => false,
            };
        }
    }

    // Карта лежит лицом вверх. Пустая или уничтоженная карта - false
    [Script("is_revealed", "[Card] is revealed")]
    [ScriptInfo(ScriptCategory.CardOrSlot, "Карта открыта (лежит лицом вверх). Если карты нет или она уничтожена — ложь.")]
    public sealed class IsRevealedCondition : Condition
    {
        public Evaluator<Entity> Card;

        public override bool Check(ScriptContext context)
        {
            var card = Card.Evaluate(context);
            return CardCommandUtility.IsAlive(card) && card.Get<CardBrain>() is { IsFaceUp: true };
        }
    }

    // В слоте нет сущностей. Пусто - false
    [Script("is_empty", "[Slot] is empty")]
    [ScriptInfo(ScriptCategory.CardOrSlot, "В слоте ничего не лежит. Если самого слота нет — ложь.")]
    public sealed class IsEmptyCondition : Condition
    {
        public Evaluator<Slot> Slot;

        public override bool Check(ScriptContext context)
        {
            return Slot.Evaluate(context) is { IsEmpty: true };
        }
    }

    /// <summary>
    /// Ёмкость слота исчерпана (<see cref="Slots.Slot.IsFull"/>): <c>move</c> и <c>create</c> в него ничего не сделают. Слот без
    /// ограничения полным не бывает. Пусто - false.
    /// </summary>
    [Script("is_full", "[Slot] is full")]
    [ScriptInfo(
        ScriptCategory.CardOrSlot,
        "В слоте нет места: move и create в него не сработают. Слот без ограничения полным не бывает.")]
    public sealed class IsFullCondition : Condition
    {
        public Evaluator<Slot> Slot;

        public override bool Check(ScriptContext context)
        {
            return Slot.Evaluate(context) is { IsFull: true };
        }
    }

    // Карта или слот найдены (значение не пустое)
    [Script("exists", "[Value] exists")]
    [ScriptInfo(
        ScriptCategory.CardOrSlot,
        "Карта или слот нашлись; ложь, если значение пустое. Уничтоженные active card, covering card и iterating card всё ещё считаются найденными.")]
    public sealed class ExistsCondition : Condition
    {
        [ScriptResult("card or slot", typeof(Entity), typeof(Slot))]
        public IEvaluator Value;

        public override bool Check(ScriptContext context)
        {
            return Value.Evaluate(context) != null;
        }
    }
}

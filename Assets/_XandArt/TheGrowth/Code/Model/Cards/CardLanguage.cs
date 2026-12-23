using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Slots;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Расширение языка скриптов карт: карта и слот - типы значений (<c>[A] == [B]</c>, <c>exists</c>, <c>has tag</c>),
    /// одиночная карта и слот там, где ждут набор, - набор из одного, свойства файла карты (<see cref="CardProperties"/>).
    /// </summary>
    public sealed class CardLanguage : ScriptExtension
    {
        public override void Declare(ScriptDeclarations declarations)
        {
            declarations.AddValueType<Entity>();
            declarations.AddValueType<Slot>();
            declarations.AddConversion<Entity, CardSet>(CardSet.Of);
            declarations.AddConversion<Slot, SlotSet>(SlotSet.Of);
            declarations.AddProperty<SlotSet>(
                CardProperties.AllowedMoves,
                "Куда игрок может положить карту: действует у героя и карт в руке. Не задано — любая клетка поля. Нет свойства или подходящих слотов — карту не взять.",
                unset: new FieldSlotsEvaluator());
            declarations.AddProperty<SlotSet>(
                CardProperties.SpawnSlot,
                "Где карта появится при раскладке: случайная свободная клетка поля из набора. Если свободной нет, карта останется в колоде.");
        }
    }
}

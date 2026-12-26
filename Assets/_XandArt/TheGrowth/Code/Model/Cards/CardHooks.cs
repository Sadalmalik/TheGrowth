using System.Collections.Generic;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Хуки карты - секции файла скрипта карты. Секции нет - хук ничего не делает. Вызывает <see cref="CardSystem"/>:
    /// хуки размещения - при перемещении, создании и уничтожении через неё в слотах с <c>SlotRules.InvokePlaceEvent</c>,
    /// <see cref="OnFlipped"/> - при смене стороны, <see cref="OnStep"/> и <see cref="OnPlacedFirstTime"/> - ход экспедиции и
    /// раскладка (<see cref="CardSystem.InvokeHook"/>).
    /// </summary>
    public static class CardHooks
    {
        // После начальной раскладки, в порядке раздачи, у героя - последним
        public const string OnPlacedFirstTime = "OnPlacedFirstTime";

        // Карту положили в слот (перемещение, создание)
        public const string OnPlaced = "OnPlaced";

        // Карта сменила сторону (лицом вверх / рубашкой)
        public const string OnFlipped = "OnFlipped";

        // Ход экспедиции
        public const string OnStep = "OnStep";

        // На карту (верхнюю в слоте) легла другая карта: [covering card]
        public const string OnCovered = "OnCovered";

        // Карта стала верхней: верхнюю карту убрали (перемещение, уничтожение) - [covering card]
        public const string OnUnCovered = "OnUnCovered";

        public static readonly IReadOnlyList<ScriptSectionDeclaration> All = new[]
        {
            new ScriptSectionDeclaration(
                OnPlacedFirstTime,
                "Начальная раскладка закончилась, карта на поле; у героя — последним. У карт колоды и руки и у созданных позже не сработает, даже если они лягут на поле."),
            new ScriptSectionDeclaration(
                OnPlaced,
                "Карту положили на клетку поля: ход игрока, move или create. При начальной раскладке не срабатывает."),
            new ScriptSectionDeclaration(OnFlipped, "Карту открыли или закрыли командой flip, reveal или hide."),
            new ScriptSectionDeclaration(OnStep, "Конец хода. Срабатывает, если карта открыта и лежит на поле сверху."),
            new ScriptSectionDeclaration(OnCovered, "На эту карту на поле легла другая — covering card."),
            new ScriptSectionDeclaration(
                OnUnCovered,
                "Карту, лежавшую на поле поверх этой, убрали или уничтожили. Ушедшая карта — covering card."),
        };
    }
}

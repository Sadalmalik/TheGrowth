using System.Collections.Generic;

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

        public static readonly IReadOnlyList<string> All = new[]
        {
            OnPlacedFirstTime,
            OnPlaced,
            OnFlipped,
            OnStep,
            OnCovered,
            OnUnCovered,
        };
    }
}

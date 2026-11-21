using System;
using TheGrowth.Core.Saves;

namespace TheGrowth.Game.Flow
{
    // Неудачная загрузка слота (GameFlow.LoadFailed)
    public sealed class LoadGameFailure
    {
        public LoadGameFailure(string slotId, Exception exception, bool returnedToMenu)
        {
            SlotId = slotId;
            Exception = exception;
            ReturnedToMenu = returnedToMenu;
        }

        public string SlotId { get; }

        public Exception Exception { get; }

        // Причина для игрока: вид SaveException или SaveErrorKind.Unknown
        public SaveErrorKind Kind
            => SaveException.KindOf(Exception);

        // Ошибка после уничтожения старой сессии: игра вернулась в главное меню. Иначе состояние не менялось
        public bool ReturnedToMenu { get; }

        public override string ToString()
        {
            return $"Slot '{SlotId}': {Kind}{(ReturnedToMenu ? ", returned to main menu" : string.Empty)}";
        }
    }
}

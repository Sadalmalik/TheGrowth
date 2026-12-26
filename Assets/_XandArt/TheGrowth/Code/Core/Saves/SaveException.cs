using System;

namespace TheGrowth.Core.Saves
{
    /// <summary>
    /// Сейв нельзя прочитать или записать: слота нет, архив или секция повреждены, версия новее кода, нет шага миграции.
    /// Причина для игрока - <see cref="Kind"/>.
    /// </summary>
    public sealed class SaveException : Exception
    {
        public SaveException(SaveErrorKind kind, string message, Exception inner = null) : base(message, inner)
        {
            Kind = kind;
        }

        public SaveErrorKind Kind { get; }

        // Причина ошибки загрузки: у SaveException - ее вид, у остальных - SaveErrorKind.Unknown
        public static SaveErrorKind KindOf(Exception exception)
        {
            return exception is SaveException save ? save.Kind : SaveErrorKind.Unknown;
        }
    }
}

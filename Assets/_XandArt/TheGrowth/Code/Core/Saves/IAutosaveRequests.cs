using TheGrowth.Architecture.IOC;

namespace TheGrowth.Core.Saves
{
    /// <summary>
    /// Запрос автосейва из нижних слоёв (команда <c>autosave</c>): реализует Game (<c>GameFlow</c>, глобальная область) -
    /// запрос встаёт в очередь сохранений и исполняется в ближайшей точке сохранения, после скриптов. Вызывающий не ждёт
    /// сохранения: пока идёт скрипт, точки сохранения нет. Несколько запросов до точки сохранения - один автосейв.
    /// </summary>
    public interface IAutosaveRequests : ISharedInterface
    {
        void RequestAutosave();
    }
}

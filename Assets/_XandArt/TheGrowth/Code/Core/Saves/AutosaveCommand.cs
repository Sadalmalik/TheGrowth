using TheGrowth.Core.Scripting;

namespace TheGrowth.Core.Saves
{
    /// <summary>
    /// <c>autosave</c> - запросить автосейв (<see cref="IAutosaveRequests"/>) и продолжить скрипт, не дожидаясь сохранения:
    /// оно исполнится в ближайшей точке сохранения, после скриптов. Разрешена в любых скриптах. В сессии без реализации
    /// запроса (headless-тесты без Game) - ошибка исполнения.
    /// </summary>
    [Script("autosave", "autosave")]
    [ScriptInfo(
        ScriptCategory.Game,
        "Просит игру сделать автосохранение. Скрипт не ждёт: игра сохранится, когда закончатся все скрипты.")]
    public sealed class AutosaveCommand : InstantCommand
    {
        protected override void Run(ScriptContext context)
        {
            context.Get<IAutosaveRequests>().RequestAutosave();
        }
    }
}

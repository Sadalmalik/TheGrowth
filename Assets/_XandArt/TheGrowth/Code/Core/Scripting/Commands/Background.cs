using System.Collections.Generic;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Запускает команды отдельным запуском и не ждёт их. Запуск отслеживается исполнителем и отменяется вместе со scope,
    /// а не с родительским скриптом. Ввод карт и сохранение ждут его, если в блоке не только команды показа
    /// (<see cref="Command.IsPresentation"/>).
    /// </summary>
    [Script("background", "background {Commands}")]
    [ScriptInfo(
        ScriptCategory.Flow,
        "Запускает команды блока по порядку и не ждёт их. Если там только анимации моделей и паузы, без вложенных блоков, не ждёт их и игрок.")]
    public sealed class Background : InstantCommand
    {
        public List<Command> Commands = new List<Command>();

        protected override void Run(ScriptContext context)
        {
            if (Commands is { Count: > 0 })
                context.Runner.StartBackground(Commands, context);
        }
    }
}

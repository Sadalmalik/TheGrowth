using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.Expeditions
{
    /// <summary>
    /// <c>start expedition</c> - начать экспедицию по выбору (<see cref="LoadoutSystem"/>: локация, герой, способности). Начать нельзя -
    /// предупреждение, скрипт продолжается. Иначе локация выгружается и скрипт отменяется.
    /// </summary>
    [Script("start_expedition", "start expedition", Context = CommandContext.GameplayOnly)]
    [ScriptInfo(
        ScriptCategory.Expedition,
        "Начинает экспедицию, выбранную на экране старта. Должна быть последней: следующие команды не исполнятся. Если начать нельзя, ничего не делает.")]
    public sealed class StartExpeditionCommand : InstantCommand
    {
        protected override void Run(ScriptContext context)
        {
            var loadout = context.Get<LoadoutSystem>();
            if (loadout.CanStartExpedition(out string reason))
                context.Get<IExpeditionRequests>().RequestStart(loadout.Location.Id);
            else
                ExpeditionNodeUtility.Warn(this, "start expedition", reason);
        }
    }
}

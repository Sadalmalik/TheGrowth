using Cysharp.Threading.Tasks;
using TheGrowth.Core.Scripting;
using UnityEngine;

namespace TheGrowth.Model.Locations
{
    // Перейти в другую область сцены (LocationSystem.EnterArea). Такой области в сцене нет - предупреждение в лог
    [Script("enter_area", "enter area [Area]", Context = CommandContext.GameplayOnly)]
    [ScriptInfo(
        ScriptCategory.Game,
        "Переводит в другую комнату или экран хаба через затемнение и ждёт конца перехода. Имя — у области в сцене. Уже там — ничего не делает.")]
    public sealed class EnterAreaCommand : Command
    {
        public string Area;

        public override UniTask Execute(ScriptContext context)
        {
            var locations = context.Get<LocationSystem>();
            if (locations.HasArea(Area))
                return locations.EnterArea(Area);

            Debug.LogWarning($"[Locations] {Location}: enter area: the scene has no area '{Area}', the command does nothing");
            return UniTask.CompletedTask;
        }
    }
}

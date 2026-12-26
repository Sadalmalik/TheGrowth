using Cysharp.Threading.Tasks;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Entities;
using UnityEngine;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Команды анимаций модели сущности (<see cref="ISpineAnimated"/>). Пустая или уничтоженная сущность - ничего; анимации с
    /// таким именем нет - ничего, предупреждение в лог.
    /// </summary>
    internal static class SpineCommandUtility
    {
        public static bool TryGetAnimated(
            Command command,
            Entity target,
            string animation,
            string action,
            out ISpineAnimated animated)
        {
            animated = null;
            if (!CardCommandUtility.IsAlive(target))
                return false;

            animated = target.Get<ISpineAnimated>();
            if (animated != null && animated.HasAnimation(animation))
                return true;

            Debug.LogWarning($"[Spine] {command.Location}: {action}: {target} has no animation '{animation}'");
            return false;
        }
    }

    /// <summary>
    /// Проиграть анимацию один раз и дождаться конца; сущность не показана - сразу. Прервала другая анимация: обычный скрипт
    /// идёт дальше, фоновый показ (<see cref="ScriptExecution.IsPresentation"/>) отменяется - его остаток перебил бы новую.
    /// </summary>
    [Script("spine_play", "spine play [Animation] in [Target]")]
    [ScriptInfo(
        ScriptCategory.Cards,
        "Один раз проигрывает анимацию модели Spine и ждёт её конца, затем снова Idle. Прерывает анимацию, которая шла. Карта или объект не на экране - не ждёт.")]
    public sealed class PlaySpineAnimation : Command
    {
        public string Animation;
        public Evaluator<Entity> Target;

        public override bool IsPresentation => true;

        public override async UniTask Execute(ScriptContext context)
        {
            var target = Target.Evaluate(context);
            if (!SpineCommandUtility.TryGetAnimated(this, target, Animation, "spine play", out _))
                return;

            bool isCompleted = await context.Get<CardAnimationSystem>().PlaySpine(target, Animation);
            if (!isCompleted && context.Execution.IsPresentation)
                context.Execution.Cancel();
        }
    }

    // Сменить анимацию покоя; хранится в сейве, идущую анимацию не прерывает
    [Script("spine_set", "spine set [Animation] in [Target]")]
    [ScriptInfo(
        ScriptCategory.Cards,
        "Меняет анимацию покоя (Idle) модели Spine, в том числе у карты или объекта не на экране; сохраняется. Идущую анимацию не прерывает.")]
    public sealed class SetSpineIdle : InstantCommand
    {
        public string Animation;
        public Evaluator<Entity> Target;

        protected override void Run(ScriptContext context)
        {
            var target = Target.Evaluate(context);
            if (SpineCommandUtility.TryGetAnimated(this, target, Animation, "spine set", out ISpineAnimated animated))
                animated.SetIdle(Animation);
        }
    }
}

using System;
using Cysharp.Threading.Tasks;

namespace TheGrowth.Core.Scripting
{
    // Пауза в секундах игрового времени: wait 0.1s; 0 и меньше - без паузы
    [Script("wait", "wait [Duration]s")]
    [ScriptInfo(ScriptCategory.Flow, "Пауза в секундах игрового времени. Ноль и меньше — без паузы.")]
    public sealed class Wait : Command
    {
        [ScriptDefault(1f)]
        public Evaluator<float> Duration;

        public override bool IsPresentation => true;

        public override UniTask Execute(ScriptContext context)
        {
            var duration = Duration.Evaluate(context);
            if (duration <= 0f)
                return UniTask.CompletedTask;

            // Отмена области ждет, что ее запуски завершатся сразу, а не в следующем кадре
            return UniTask.Delay(
                TimeSpan.FromSeconds(duration),
                cancellationToken: context.Cancellation,
                cancelImmediately: true);
        }
    }
}

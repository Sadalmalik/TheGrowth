using Cysharp.Threading.Tasks;

namespace TheGrowth.Core.Scripting
{
    // Возврат из call. Вне вызова - конец запуска (во вложенном запуске - конец вложенного)
    [Script("return", "return")]
    public sealed class Return : ControlCommand
    {
        public override UniTask<ControlStep> Next(ScriptContext context)
        {
            return UniTask.FromResult(ControlStep.Return);
        }
    }
}

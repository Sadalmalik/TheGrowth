using Cysharp.Threading.Tasks;

namespace TheGrowth.Core.Scripting
{
    // Возврат из call. Вне вызова - конец запуска (во вложенном запуске - конец вложенного)
    [Script("return", "return")]
    [ScriptInfo(
        ScriptCategory.Flow,
        "Заканчивает секцию, после call — возврат к месту вызова. В for each card — к следующей карте, в parallel — конец одной его команды, в background — его блока.")]
    public sealed class Return : ControlCommand
    {
        public override UniTask<ControlStep> Next(ScriptContext context)
        {
            return UniTask.FromResult(ControlStep.Return);
        }
    }
}

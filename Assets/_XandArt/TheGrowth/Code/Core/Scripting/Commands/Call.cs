using Cysharp.Threading.Tasks;

namespace TheGrowth.Core.Scripting
{
    // Вызов секции с возвратом: после конца секции или return - следующая команда
    [Script("call", "call [Target]")]
    [ScriptInfo(
        ScriptCategory.Flow,
        "Выполняет другую секцию и возвращается к следующей команде. Секция из другого файла — Файл.Секция.")]
    public sealed class Call : ControlCommand
    {
        public SectionRef Target;

        public override UniTask<ControlStep> Next(ScriptContext context)
        {
            return UniTask.FromResult(ControlStep.Call(Target));
        }
    }
}

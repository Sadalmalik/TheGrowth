using TheGrowth.Core.Scripting;

namespace TheGrowth.Core.Variables
{
    // Записать значение в переменную любого типа; тип значения - как у переменной (проверяется при разборе)
    [Script("set", "set [Variable] to [Value]")]
    [ScriptInfo(
        ScriptCategory.Variables,
        "Записывает значение в переменную. Переменная экспедиции вне экспедиции не меняется. Если карты, чья это переменная, нет — ошибка, скрипт прервётся.")]
    public sealed class SetVariable : InstantCommand
    {
        public VariableReference Variable;

        [ScriptTypeOf(nameof(Variable))]
        public IEvaluator Value;

        protected override void Run(ScriptContext context)
        {
            Variable.SetValue(context, Value.Evaluate(context));
        }
    }

    /// <summary>
    /// Прибавить число к переменной int; вычитание - отрицательным числом. Переполнение - ошибка исполнения. Переменная
    /// экспедиции вне экспедиции - ничего, предупреждение в лог.
    /// </summary>
    [Script("add", "add [Amount] to [Variable]")]
    [ScriptInfo(
        ScriptCategory.Variables,
        "Прибавляет к числу в переменной; отрицательное отнимает. Вне экспедиции её переменные не меняются. Карты, чья это переменная, нет — ошибка, скрипт прервётся.")]
    public sealed class AddToVariable : InstantCommand
    {
        public Evaluator<int> Amount;
        public VariableReference<int> Variable;

        protected override void Run(ScriptContext context)
        {
            var amount = Amount.Evaluate(context);
            var store = Variable.GetStore(context);
            if (store == null)
                return;

            store.Set(Variable.Declaration, checked(store.Get<int>(Variable.Declaration) + amount));
        }
    }
}

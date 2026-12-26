namespace TheGrowth.Core.Scripting
{
    // Сумма; переполнение int - ошибка исполнения
    [Script("plus", "[A] + [B]")]
    [ScriptInfo(ScriptCategory.Math, "Сумма двух чисел.")]
    public sealed class Plus : Evaluator<int>
    {
        public Evaluator<int> A;
        public Evaluator<int> B;

        public override int Evaluate(ScriptContext context)
        {
            return checked(A.Evaluate(context) + B.Evaluate(context));
        }
    }

    // Разность; переполнение int - ошибка исполнения
    [Script("minus", "[A] - [B]")]
    [ScriptInfo(ScriptCategory.Math, "Первое число минус второе.")]
    public sealed class Minus : Evaluator<int>
    {
        public Evaluator<int> A;
        public Evaluator<int> B;

        public override int Evaluate(ScriptContext context)
        {
            return checked(A.Evaluate(context) - B.Evaluate(context));
        }
    }
}

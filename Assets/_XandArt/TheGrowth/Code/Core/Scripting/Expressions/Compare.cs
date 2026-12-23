using System;

namespace TheGrowth.Core.Scripting
{
    public enum CompareOperator
    {
        [ScriptToken(">")]
        Greater,

        [ScriptToken("<")]
        Less,

        [ScriptToken(">=")]
        GreaterOrEqual,

        [ScriptToken("<=")]
        LessOrEqual,
    }

    // Сравнение чисел. Равенство - Equal / NotEqual (любой тип значения)
    [Script("compare", "[A] [Operator] [B]")]
    [ScriptInfo(
        ScriptCategory.Compare,
        "Сравнивает два числа: больше, меньше, не меньше, не больше. Равенство — отдельные условия == и !=.")]
    public sealed class Compare : Condition
    {
        public Evaluator<int> A;
        public CompareOperator Operator;
        public Evaluator<int> B;

        public override bool Check(ScriptContext context)
        {
            var a = A.Evaluate(context);
            var b = B.Evaluate(context);
            return Operator switch
            {
                CompareOperator.Greater => a > b,
                CompareOperator.Less => a < b,
                CompareOperator.GreaterOrEqual => a >= b,
                CompareOperator.LessOrEqual => a <= b,
                _ => throw new ArgumentOutOfRangeException(nameof(Operator), Operator, "Unknown compare operator"),
            };
        }
    }

    /// <summary>
    /// Равенство значений одного типа (<c>int</c>, <c>bool</c>, <c>string</c> и типы значений расширений - карта, слот);
    /// тип B - как у A. Пустое значение (карта или слот не найдены) с одной из сторон - false.
    /// </summary>
    [Script("equal", "[A] == [B]")]
    [ScriptInfo(
        ScriptCategory.Compare,
        "Значения равны: числа, строки, true / false, карты или слоты. Если карты или слота нет — ложь.")]
    public sealed class Equal : Condition
    {
        public IEvaluator A;

        [ScriptTypeOf(nameof(A))]
        public IEvaluator B;

        public override bool Check(ScriptContext context)
        {
            var a = A.Evaluate(context);
            var b = B.Evaluate(context);
            return a != null && b != null && Equals(a, b);
        }
    }

    /// <summary>
    /// Неравенство значений одного типа (<c>int</c>, <c>bool</c>, <c>string</c> и типы значений расширений - карта, слот);
    /// тип B - как у A. Пустое значение с одной из сторон - false (условие на пустом).
    /// </summary>
    [Script("not_equal", "[A] != [B]")]
    [ScriptInfo(
        ScriptCategory.Compare,
        "Значения различаются: числа, строки, true / false, карты или слоты. Если карты или слота нет — тоже ложь.")]
    public sealed class NotEqual : Condition
    {
        public IEvaluator A;

        [ScriptTypeOf(nameof(A))]
        public IEvaluator B;

        public override bool Check(ScriptContext context)
        {
            var a = A.Evaluate(context);
            var b = B.Evaluate(context);
            return a != null && b != null && !Equals(a, b);
        }
    }
}

namespace TheGrowth.Core.Scripting
{
    [Script("not", "not [Condition]")]
    public sealed class Not : Condition
    {
        public Condition Condition;

        public override bool Check(ScriptContext context)
        {
            return !Condition.Check(context);
        }
    }

    // Логическое "и"; B не вычисляется, если A ложно
    [Script("and", "[A] and [B]")]
    public sealed class And : Condition
    {
        public Condition A;
        public Condition B;

        public override bool Check(ScriptContext context)
        {
            return A.Check(context) && B.Check(context);
        }
    }

    // Логическое "или"; B не вычисляется, если A истинно
    [Script("or", "[A] or [B]")]
    public sealed class Or : Condition
    {
        public Condition A;
        public Condition B;

        public override bool Check(ScriptContext context)
        {
            return A.Check(context) || B.Check(context);
        }
    }
}

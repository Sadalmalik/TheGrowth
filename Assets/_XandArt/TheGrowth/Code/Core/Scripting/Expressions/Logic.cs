namespace TheGrowth.Core.Scripting
{
    [Script("not", "not [Condition]")]
    [ScriptInfo(ScriptCategory.Logic, "Истинно, когда условие ложно.")]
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
    [ScriptInfo(ScriptCategory.Logic, "Истинно, когда истинны оба условия.")]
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
    [ScriptInfo(ScriptCategory.Logic, "Истинно, когда истинно хотя бы одно условие.")]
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

namespace TheGrowth.Core.Scripting
{
    // Условие. Синхронно
    public abstract class Condition
    {
        public abstract bool Check(ScriptContext context);
    }
}

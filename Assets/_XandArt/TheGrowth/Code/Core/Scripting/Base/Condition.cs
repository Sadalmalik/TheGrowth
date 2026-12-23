namespace TheGrowth.Core.Scripting
{
    // Условие. Синхронно
    public abstract class Condition : ScriptNode
    {
        public abstract bool Check(ScriptContext context);
    }
}

using System;

namespace TheGrowth.Core.Scripting
{
    // Незаданный владелец переменной: [].имя. Владелец - часть записи переменной, а не параметр шаблона
    public sealed class UnsetOwner : IEvaluator
    {
        public Type ResultType { get; }

        public UnsetOwner(Type resultType)
        {
            ResultType = resultType;
        }

        public object Evaluate(ScriptContext context)
        {
            throw new InvalidOperationException("The owner of the variable is not set");
        }
    }
}

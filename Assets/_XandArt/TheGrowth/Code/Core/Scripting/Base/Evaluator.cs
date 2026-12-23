using System;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Эвалуатор без параметра типа: для поиска эвалуаторов рефлексией (парсер, каталог) и для узлов, тип результата
    /// которых известен только при разборе (значение переменной в <c>set</c>, владелец переменных).
    /// </summary>
    public interface IEvaluator
    {
        // T эвалуатора
        Type ResultType { get; }

        // Значение, упакованное в object
        object Evaluate(ScriptContext context);
    }

    // Вычисляет значение параметра команды. Синхронно
    public abstract class Evaluator<T> : ScriptNode, IEvaluator
    {
        Type IEvaluator.ResultType
            => typeof(T);

        public abstract T Evaluate(ScriptContext context);

        object IEvaluator.Evaluate(ScriptContext context)
        {
            return Evaluate(context);
        }
    }
}
